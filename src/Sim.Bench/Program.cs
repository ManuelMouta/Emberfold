using System.Diagnostics;
using System.Globalization;
using Banished2.Sim;
using Banished2.Sim.Core;
using Banished2.Sim.Data;
using Banished2.Sim.Navigation;
using Banished2.Sim.World;

// Headless performance harness for the simulation core.
//
//   dotnet run -c Release --project src/Sim.Bench            print measurements
//   dotnet run -c Release --project src/Sim.Bench -- --check also fail if a budget is exceeded
//
// The budgets are the performance contract of the project (docs/05-arquitetura.md).
// Raise one only on purpose, and write down why.

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;

bool check = args.Contains("--check");
ulong seed = 12345;
for (int i = 0; i < args.Length - 1; i++)
{
    if (args[i] == "--seed")
    {
        seed = ulong.Parse(args[i + 1], CultureInfo.InvariantCulture);
    }
}

var results = new List<Measurement>();

#if DEBUG
Console.WriteLine("WARNING: Debug build. Numbers are meaningless; use -c Release.");
#endif

// --- Data ---------------------------------------------------------------
long startTicks = Stopwatch.GetTimestamp();
GameData data = GameData.LoadFromDirectory(DataLocator.FindDataDirectory());
results.Add(new Measurement("Carregar dados", ElapsedMs(startTicks), "ms", 100));

// --- Map generation -----------------------------------------------------
MapGenerator.Generate(new MapGenParams(seed + 99)); // warm-up (JIT)
double mapGenMs = 0;
const int MapRuns = 3;
GeneratedMap? map = null;
for (int i = 0; i < MapRuns; i++)
{
    startTicks = Stopwatch.GetTimestamp();
    map = MapGenerator.Generate(new MapGenParams(seed + (ulong)i));
    mapGenMs += ElapsedMs(startTicks);
}

results.Add(new Measurement("Gerar mapa 512x512", mapGenMs / MapRuns, "ms", 400));

// --- Simulation ---------------------------------------------------------
var parameters = new NewGameParams(new MapGenParams(seed), "fair", "hard");
Simulation simulation = Simulation.CreateNew(data, parameters);
WorldGrid grid = simulation.Grid;
PrintMapStats(grid, simulation);

int ticksPerYear = simulation.Clock.TicksPerYear;
simulation.Run(2000); // warm-up
int treesBefore = grid.CountTrees();

const int Years = 3;
double worstTickMs = 0;
long gcBefore = GC.GetAllocatedBytesForCurrentThread();
startTicks = Stopwatch.GetTimestamp();
for (int i = 0; i < ticksPerYear * Years; i++)
{
    long tickStart = Stopwatch.GetTimestamp();
    simulation.Tick();
    double tickMs = ElapsedMs(tickStart);
    if (tickMs > worstTickMs)
    {
        worstTickMs = tickMs;
    }
}

double simMs = ElapsedMs(startTicks);
long allocated = GC.GetAllocatedBytesForCurrentThread() - gcBefore;
simulation.Events.Clear();

results.Add(new Measurement("Tick médio (8 aldeões sem ordens)", simMs * 1000 / (ticksPerYear * Years), "us", 20));
results.Add(new Measurement("Pior tick", worstTickMs * 1000, "us", 2000));
results.Add(new Measurement("Um ano de jogo", simMs / Years, "ms", 800));
results.Add(new Measurement("Memória alocada por ano", allocated / 1024.0 / Years, "KB", 64));
Console.WriteLine($"Árvores: {treesBefore} -> {grid.CountTrees()} em {Years} anos");

// --- Hash, save, load ---------------------------------------------------
startTicks = Stopwatch.GetTimestamp();
ulong hash = simulation.ComputeStateHash();
results.Add(new Measurement("Hash do estado", ElapsedMs(startTicks), "ms", 10));

SaveGame.Capture(simulation); // warm-up
startTicks = Stopwatch.GetTimestamp();
SaveGame.Snapshot snapshot = SaveGame.Capture(simulation);
results.Add(new Measurement("Gravar: cópia no fio do jogo", ElapsedMs(startTicks), "ms", 2));

using var saveStream = new MemoryStream();
startTicks = Stopwatch.GetTimestamp();
snapshot.WriteTo(saveStream);
results.Add(new Measurement("Gravar: escrita em segundo plano", ElapsedMs(startTicks), "ms", 100));
results.Add(new Measurement("Tamanho da gravação", saveStream.Length / 1024.0, "KB", 2048));

saveStream.Position = 0;
startTicks = Stopwatch.GetTimestamp();
Simulation loaded = SaveGame.Load(saveStream, data);
results.Add(new Measurement("Carregar jogo", ElapsedMs(startTicks), "ms", 100));
if (loaded.ComputeStateHash() != hash)
{
    Console.WriteLine("ERRO: o jogo carregado difere do gravado.");
    return 2;
}

// --- Pathfinding --------------------------------------------------------
NavMap nav = simulation.Navigation;
nav.InvalidateRegions();
startTicks = Stopwatch.GetTimestamp();
int startRegion = nav.RegionOf(grid.Index(simulation.StartX, simulation.StartY));
results.Add(new Measurement("Mapa de conectividade", ElapsedMs(startTicks), "ms", 20));
Console.WriteLine($"Regiões ligadas: {nav.RegionCount}");

// Collect cells of the start region so every query is reachable.
var reachable = new List<int>();
for (int i = 0; i < grid.CellCount; i++)
{
    if (nav.RegionOf(i) == startRegion)
    {
        reachable.Add(i);
    }
}

var pathFinder = new PathFinder(grid.CellCount);
var path = new List<int>(2048);
var rng = new Rng(seed, 77);

// Typical trips in a village are short; long trips cross the whole map.
(double shortAvg, double shortWorst, double shortExpansions) = MeasurePaths(maxDistance: 60, queries: 2000);
(double longAvg, double longWorst, double longExpansions) = MeasurePaths(maxDistance: int.MaxValue, queries: 300);

results.Add(new Measurement("Caminho curto (até 60 células), médio", shortAvg, "us", 150));
results.Add(new Measurement("Caminho curto, pior", shortWorst, "us", 3000));
results.Add(new Measurement("Caminho longo (mapa inteiro), médio", longAvg, "us", 8000));
results.Add(new Measurement("Caminho longo, pior", longWorst, "us", 40000));

// --- 300 villagers at work -------------------------------------------------
// The target population of the MVP, all labourers, with a large area of
// forest, stone and ore marked around the start. Measures one game year.
Simulation crowd = Simulation.CreateNew(data, new NewGameParams(new MapGenParams(seed), "fair", "easy"));
int crowdStart = crowd.Grid.Index(crowd.StartX, crowd.StartY);
int spawned = crowd.Villagers.Store.Slots.Count;
for (int radius = 1; spawned < 300 && radius < 80; radius++)
{
    for (int dy = -radius; dy <= radius && spawned < 300; dy++)
    {
        for (int dx = -radius; dx <= radius && spawned < 300; dx += 3)
        {
            int x = crowd.StartX + dx;
            int y = crowd.StartY + dy;
            if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius || !crowd.Grid.InBounds(x, y))
            {
                continue;
            }

            int cell = crowd.Grid.Index(x, y);
            if (crowd.Navigation.CostAt(cell) != NavMap.Blocked && crowd.Navigation.Reachable(crowdStart, cell))
            {
                crowd.Villagers.Spawn(spawned % 40, cell, 0);
                spawned++;
            }
        }
    }
}

crowd.Commands.Enqueue(new MarkGatherCommand(crowd.StartX - 90, crowd.StartY - 90, crowd.StartX + 90, crowd.StartY + 90));
crowd.Run(200); // warm-up: first decisions and paths
int log = data.Resource("log").Index;
int logsBefore = crowd.Buildings.TotalStock(log);

double crowdWorstMs = 0;
long crowdAllocBefore = GC.GetAllocatedBytesForCurrentThread();
startTicks = Stopwatch.GetTimestamp();
for (int i = 0; i < ticksPerYear; i++)
{
    long tickStart = Stopwatch.GetTimestamp();
    crowd.Tick();
    crowdWorstMs = Math.Max(crowdWorstMs, ElapsedMs(tickStart));
}

double crowdMs = ElapsedMs(startTicks);
long crowdAllocated = GC.GetAllocatedBytesForCurrentThread() - crowdAllocBefore;
crowd.Events.Clear();
Console.WriteLine(
    $"300 aldeões: {crowd.Villagers.Store.Slots.Count} vivos, {crowd.Buildings.TotalStock(log) - logsBefore} toros recolhidos num ano, "
    + $"{crowd.Tasks.Slots.Count} tarefas por fazer, {crowd.Villagers.Paths.SearchCount} pesquisas de caminho");

results.Add(new Measurement("300 aldeões: tick médio", crowdMs * 1000 / ticksPerYear, "us", 300));
results.Add(new Measurement("300 aldeões: pior tick", crowdWorstMs * 1000, "us", 8000));
results.Add(new Measurement("300 aldeões: memória alocada por ano", crowdAllocated / 1024.0, "KB", 512));

startTicks = Stopwatch.GetTimestamp();
SaveGame.Capture(crowd);
results.Add(new Measurement("300 aldeões: cópia para gravar", ElapsedMs(startTicks), "ms", 4));
Console.WriteLine($"Células expandidas: curto {shortExpansions:F0}, longo {longExpansions:F0}");

// --- Report -------------------------------------------------------------
Console.WriteLine();
Console.WriteLine($"{"Medição",-40} {"Valor",12} {"Orçamento",12}  Estado");
bool failed = false;
foreach (Measurement m in results)
{
    bool over = m.Value > m.Budget;
    failed |= over;
    Console.WriteLine($"{m.Name,-40} {m.Value,9:F1} {m.Unit,-2} {m.Budget,9:F0} {m.Unit,-2}  {(over ? "EXCEDIDO" : "ok")}");
}

return check && failed ? 1 : 0;

(double AverageUs, double WorstUs, double AverageExpansions) MeasurePaths(int maxDistance, int queries)
{
    double total = 0;
    double worst = 0;
    long expansions = 0;
    int done = 0;
    while (done < queries)
    {
        int from = reachable[rng.NextInt(reachable.Count)];
        int to = reachable[rng.NextInt(reachable.Count)];
        int dx = Math.Abs((from % grid.Width) - (to % grid.Width));
        int dy = Math.Abs((from / grid.Width) - (to / grid.Width));
        if (Math.Max(dx, dy) > maxDistance)
        {
            continue;
        }

        long queryStart = Stopwatch.GetTimestamp();
        bool found = pathFinder.FindPath(nav, from, to, path);
        double us = ElapsedMs(queryStart) * 1000;
        if (!found)
        {
            throw new InvalidOperationException("A reachable pair had no path.");
        }

        total += us;
        worst = Math.Max(worst, us);
        expansions += pathFinder.LastExpansions;
        done++;
    }

    return (total / queries, worst, (double)expansions / queries);
}

static double ElapsedMs(long startTimestamp) => Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;

static void PrintMapStats(WorldGrid grid, Simulation simulation)
{
    double cells = grid.CellCount;
    Console.WriteLine($"Mapa {grid.Width}x{grid.Height}, início em ({simulation.StartX}, {simulation.StartY})");
    Console.WriteLine(
        $"Terreno: relva {grid.CountTerrain(TerrainType.Grass) / cells:P0}, margem {grid.CountTerrain(TerrainType.Shore) / cells:P0}, "
        + $"água {grid.CountTerrain(TerrainType.Water) / cells:P0}, montanha {grid.CountTerrain(TerrainType.Mountain) / cells:P0}");
    Console.WriteLine(
        $"Elementos: {grid.CountTrees()} árvores, {grid.CountFeature(FeatureKind.BerryBush)} arbustos, "
        + $"{grid.CountFeature(FeatureKind.Stone)} pedras, {grid.CountFeature(FeatureKind.IronOre)} ferro");
}

internal sealed record Measurement(string Name, double Value, string Unit, double Budget);

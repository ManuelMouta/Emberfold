using System.Diagnostics;
using System.Globalization;
using Emberfold.Sim;
using Emberfold.Sim.Core;
using Emberfold.Sim.Data;
using Emberfold.Sim.Navigation;
using Emberfold.Sim.Villagers;
using Emberfold.Sim.World;

// Headless performance harness for the simulation core.
//
//   dotnet run -c Release --project src/Sim.Bench            print measurements
//   dotnet run -c Release --project src/Sim.Bench -- --check also fail if a budget is exceeded
//   dotnet run -c Release --project src/Sim.Bench -- --fingerprint   state hashes to compare computers
//
// The budgets are the performance contract of the project (docs/05-arquitetura.md).
// Raise one only on purpose, and write down why.

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;

if (args.Contains("--fingerprint"))
{
    Emberfold.Sim.Bench.Fingerprint.Print(GameData.LoadFromDirectory(DataLocator.FindDataDirectory()));
    return 0;
}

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
results.Add(new Measurement("Carregar dados", ElapsedMs(startTicks), "ms", 150)); // 150 since task 21.9 (cold load, doc 05)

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

// --- Fish (Phase 8) ---------------------------------------------------------
// Fish.UpdateDay runs once a game day over every chunk; Catch once per fishing trip.
{
    Emberfold.Sim.Fishing.FishSystem fish = simulation.Fish;
    FishingDef dock = data.Building("fishing_dock").Fishing!;
    int riverX = -1;
    int riverY = grid.Height / 2;
    for (int x = 0; x < grid.Width && riverX < 0; x++)
    {
        riverX = grid.Terrain[grid.Index(x, riverY)] == (byte)TerrainType.Water ? x : -1;
    }

    const int Days = 3600;
    startTicks = Stopwatch.GetTimestamp();
    for (int day = 0; day < Days; day++)
    {
        fish.UpdateDay();
    }

    results.Add(new Measurement("Peixe: crescimento diário", ElapsedMs(startTicks) * 1000 / Days, "us", 50));
    const int Trips = 2000;
    long fishAlloc = GC.GetAllocatedBytesForCurrentThread();
    startTicks = Stopwatch.GetTimestamp();
    for (int trip = 0; trip < Trips; trip++)
    {
        fish.Catch(grid, Math.Max(0, riverX - 2), riverY, 20, dock);
    }

    results.Add(new Measurement("Peixe: uma pescaria", ElapsedMs(startTicks) * 1000 / Trips, "us", 100));
    results.Add(new Measurement("Peixe: memória por pescaria", (GC.GetAllocatedBytesForCurrentThread() - fishAlloc) / (double)Trips, "B", 0.5));
}

// --- Orchards and pastures (Phase 8): their daily update over a village with 20 of each ---
{
    Simulation farm = Simulation.CreateNew(data, new NewGameParams(new MapGenParams(seed), "fair", "easy"));
    int placed = 0;
    foreach (string id in (ReadOnlySpan<string>)["orchard", "pasture"])
    {
        BuildingDef def = data.Building(id);
        for (int y = 8; y < farm.Grid.Height - 20 && placed < (id == "orchard" ? 20 : 40); y += 13)
        {
            for (int x = 8; x < farm.Grid.Width - 20 && placed < (id == "orchard" ? 20 : 40); x += 13)
            {
                if (farm.Buildings.CheckPlacement(def, x, y, 12, 12) == Emberfold.Sim.Buildings.PlacementResult.Ok)
                {
                    int slot = farm.Buildings.Add(def, x, y, 12, 12).Slot;
                    farm.Buildings.SetCrop(slot, Emberfold.Sim.Buildings.CropStage.Growing, 0, 24, 0, 100);
                    farm.Buildings.SetOrchardAge(slot, 8 * 360);
                    placed++;
                }
            }
        }
    }

    const int FarmDays = 3600;
    long farmAlloc = GC.GetAllocatedBytesForCurrentThread();
    startTicks = Stopwatch.GetTimestamp();
    for (int day = 0; day < FarmDays; day++)
    {
        Emberfold.Sim.Farming.OrchardSystem.UpdateDay(farm.Buildings, data.Config, farm.Seeds, day % 360 == 0, 15);
        Emberfold.Sim.Farming.LivestockSystem.UpdateDay(farm.Buildings, farm.Grid, data.Config, farm.Seeds, day % 360 == 0);
    }

    Console.WriteLine($"Pomares e pastos medidos: {placed}");
    results.Add(new Measurement("Pomares e pastos (40): um dia", ElapsedMs(startTicks) * 1000 / FarmDays, "us", 50));
    results.Add(new Measurement("Pomares e pastos: memória por dia", (GC.GetAllocatedBytesForCurrentThread() - farmAlloc) / (double)FarmDays, "B", 0.5));
}

// --- Boarding houses (Phase 9): the morning's home assignment with 60 families in 12 boarding houses ---
{
    Simulation town = Simulation.CreateNew(data, new NewGameParams(new MapGenParams(seed), "fair", "easy"));
    BuildingDef boarding = data.Building("boarding_house");
    int inns = 0;
    for (int y = 8; y < town.Grid.Height - 12 && inns < 12; y += 8)
    {
        for (int x = 8; x < town.Grid.Width - 12 && inns < 12; x += 9)
        {
            if (town.Buildings.CheckPlacement(boarding, x, y, boarding.Width, boarding.Height) == Emberfold.Sim.Buildings.PlacementResult.Ok)
            {
                town.Buildings.Add(boarding, x, y, boarding.Width, boarding.Height);
                inns++;
            }
        }
    }

    int start = town.SettlementCell;
    for (int f = 0; f < 60; f++)
    {
        int family = town.Villagers.NewFamily();
        for (int p = 0; p < 5; p++)
        {
            town.Villagers.SpawnPerson(0, start, 0, family, p % 2 == 0 ? Sex.Male : Sex.Female, p < 2 ? 25 : 4);
        }
    }

    long day = town.Data.Config.Time.TicksPerDay;
    town.Villagers.Tick(day, true, 10f); // first assignment
    const int Mornings = 200;
    long innAlloc = GC.GetAllocatedBytesForCurrentThread();
    startTicks = Stopwatch.GetTimestamp();
    for (int m = 2; m < Mornings + 2; m++)
    {
        town.Villagers.Tick(m * day, true, 10f);
    }

    long innBytes = GC.GetAllocatedBytesForCurrentThread() - innAlloc;
    results.Add(new Measurement("Pensões (12, 300 aldeões): uma manhã", ElapsedMs(startTicks) * 1000 / Mornings, "us", 3000));
    results.Add(new Measurement("Pensões: memória por manhã", innBytes / (double)Mornings, "B", 64));
    Console.WriteLine($"Pensões medidas: {inns}, {town.Villagers.Store.Slots.Count} aldeões");

    // Phase 10: a day of happiness for everyone (each villager's target once),
    // and one round of contagion from 30 patients among them.
    VillagerStore people = town.Villagers.Store;
    const int MoodDays = 100;
    int checksum = 0;
    void MoodDay()
    {
        for (int v = 0; v < people.Slots.HighWater; v++)
        {
            checksum += people.Slots.IsAlive(v) ? town.Villagers.TargetHappiness(v, town.Clock.Tick) : 0;
        }
    }

    MoodDay(); // warm-up: first-use buffers and code
    long moodAlloc = GC.GetAllocatedBytesForCurrentThread();
    startTicks = Stopwatch.GetTimestamp();
    for (int d = 0; d < MoodDays; d++)
    {
        MoodDay();
    }

    long moodBytes = GC.GetAllocatedBytesForCurrentThread() - moodAlloc; // before the results allocate anything
    results.Add(new Measurement("Felicidade de 300 aldeões: um dia", ElapsedMs(startTicks) * 1000 / MoodDays, "us", 3000));
    results.Add(new Measurement("Felicidade: memória por dia", moodBytes / (double)MoodDays, "B", 0.5));

    // Task 24.2: what one look at every building costs the status icons (four times a second).
    const int StatusLooks = 40;
    var staff = new int[town.Buildings.Slots.HighWater];
    void Look()
    {
        town.Villagers.CountWorkers(staff);
        for (int b = 0; b < town.Buildings.Slots.HighWater; b++)
        {
            checksum += town.Buildings.Slots.IsAlive(b) ? (int)town.Villagers.StopOf(b, staff[b]).Reason : 0;
        }
    }

    Look(); // warm-up
    long lookAlloc = GC.GetAllocatedBytesForCurrentThread();
    startTicks = Stopwatch.GetTimestamp();
    for (int i = 0; i < StatusLooks; i++)
    {
        Look();
    }

    long lookBytes = GC.GetAllocatedBytesForCurrentThread() - lookAlloc;
    results.Add(new Measurement("Ícones: estado de todos os edifícios", ElapsedMs(startTicks) * 1000 / StatusLooks, "us", 2000));
    results.Add(new Measurement("Ícones: memória por varredura", lookBytes / (double)StatusLooks, "B", 0.5));

    var patients = new List<int>();
    for (int v = 0; v < people.Slots.HighWater && patients.Count < 30; v += 10)
    {
        if (people.Slots.IsAlive(v))
        {
            patients.Add(v);
        }
    }

    const int Rounds = 50;
    void OutbreakRound()
    {
        for (int v = 0; v < people.Slots.HighWater; v++)
        {
            people.Disease[v] = 0;
        }

        for (int i = 0; i < patients.Count; i++)
        {
            town.Villagers.Infect(patients[i], 10, town.Clock.Tick);
        }

        for (int i = 0; i < patients.Count; i++)
        {
            town.Villagers.SpreadFrom(patients[i], town.Clock.Tick);
        }
    }

    OutbreakRound(); // warm-up
    long outbreakAlloc = GC.GetAllocatedBytesForCurrentThread();
    startTicks = Stopwatch.GetTimestamp();
    for (int round = 0; round < Rounds; round++)
    {
        OutbreakRound();
    }

    long outbreakBytes = GC.GetAllocatedBytesForCurrentThread() - outbreakAlloc;
    results.Add(new Measurement("Surto: contágio de 30 doentes entre 300", ElapsedMs(startTicks) * 1000 / Rounds, "us", 2000));
    results.Add(new Measurement("Surto: memória por ronda", outbreakBytes / (double)Rounds, "B", 0.5));
    Console.WriteLine($"(soma de controlo {checksum})");
}

// --- Markets and merchants (Phase 11) ----------------------------------------
{
    // A village with a stocked barn, a market and 20 vendors: its average tick.
    Simulation trading = Simulation.CreateNew(data, new NewGameParams(new MapGenParams(seed), "fair", "easy"));
    int cx = trading.StartX;
    int cy = trading.StartY;
    BuildingDef barnDef = data.Building("storage_barn");
    BuildingDef marketDef = data.Building("market");
    int barn = -1;
    int market = -1;
    for (int r = 6; r < 80 && (barn < 0 || market < 0); r += 2)
    {
        for (int d = -r; d <= r && (barn < 0 || market < 0); d += 2)
        {
            if (barn < 0 && trading.Buildings.CheckPlacement(barnDef, cx + d, cy - r, barnDef.Width, barnDef.Height) == Emberfold.Sim.Buildings.PlacementResult.Ok)
            {
                barn = trading.Buildings.Add(barnDef, cx + d, cy - r, barnDef.Width, barnDef.Height).Slot;
            }
            else if (market < 0 && trading.Buildings.CheckPlacement(marketDef, cx + d, cy + r, marketDef.Width, marketDef.Height) == Emberfold.Sim.Buildings.PlacementResult.Ok)
            {
                market = trading.Buildings.Add(marketDef, cx + d, cy + r, marketDef.Width, marketDef.Height).Slot;
            }
        }
    }

    foreach (ResourceDef resource in data.Resources)
    {
        if (resource.Category is ResourceCategory.Food or ResourceCategory.Fuel or ResourceCategory.Tool)
        {
            trading.Buildings.Deposit(barn, resource.Index, 100);
        }
    }

    for (int i = 0; i < 20; i++)
    {
        trading.Villagers.SpawnPerson(0, trading.SettlementCell, 0, -1, Sex.Male, 25);
    }

    trading.Commands.Enqueue(new SetWorkersCommand(market, trading.Buildings.Slots.IdOf(market).Generation, 20));
    trading.Run(300);
    const int MarketTicks = 3000;
    startTicks = Stopwatch.GetTimestamp();
    trading.Run(MarketTicks);
    Console.WriteLine($"Mercado: {trading.Villagers.Store.CountWith(Profession.Vendor)} vendedores, {trading.Buildings.StoredWeight(market)} no mercado");
    results.Add(new Measurement("Mercado com 20 vendedores: tick médio da aldeia", ElapsedMs(startTicks) * 1000 / MarketTicks, "us", 300));

    // Merchants' visits: a year of days for 10 trading posts.
    BuildingDef postDef = data.Building("trading_post");
    for (int i = 0; i < 10; i++)
    {
        trading.Buildings.Add(postDef, 4 + (i * 8), 4, postDef.Width, postDef.Height);
    }

    const int TradeDays = 360;
    int day = data.Config.Time.TicksPerDay;
    for (int d = 0; d < TradeDays; d++)
    {
        trading.Trade.UpdateDay(trading.Clock.Tick - ((TradeDays - d) * (long)day), day, trading.Seeds, trading.Events, _ => false); // warm-up: first visits
        trading.Events.Clear();
    }

    long tradeAlloc = GC.GetAllocatedBytesForCurrentThread();
    startTicks = Stopwatch.GetTimestamp();
    for (int d = 0; d < TradeDays; d++)
    {
        trading.Trade.UpdateDay(trading.Clock.Tick + (d * (long)day), day, trading.Seeds, trading.Events, _ => false);
        trading.Events.Clear();
    }

    long tradeBytes = GC.GetAllocatedBytesForCurrentThread() - tradeAlloc;
    results.Add(new Measurement("Mercadores (10 postos): um dia", ElapsedMs(startTicks) * 1000 / TradeDays, "us", 100));
    results.Add(new Measurement("Mercadores: memória por dia", tradeBytes / (double)TradeDays, "B", 0.5));
}

// --- School and nomads (Phase 12) ------------------------------------------
{
    // A school with its teacher and 20 pupils among 100 people: the village's average tick.
    Simulation schooling = Simulation.CreateNew(data, new NewGameParams(new MapGenParams(seed), "fair", "easy"));
    BuildingDef schoolDef = data.Building("school");
    BuildingDef hallDef = data.Building("town_hall");
    int school = -1;
    int hall = -1;
    for (int r = 6; r < 80 && (school < 0 || hall < 0); r += 2)
    {
        for (int d = -r; d <= r && (school < 0 || hall < 0); d += 2)
        {
            if (school < 0 && schooling.Buildings.CheckPlacement(schoolDef, schooling.StartX + d, schooling.StartY - r, schoolDef.Width, schoolDef.Height) == Emberfold.Sim.Buildings.PlacementResult.Ok)
            {
                school = schooling.Buildings.Add(schoolDef, schooling.StartX + d, schooling.StartY - r, schoolDef.Width, schoolDef.Height).Slot;
            }
            else if (hall < 0 && schooling.Buildings.CheckPlacement(hallDef, schooling.StartX + d, schooling.StartY + r, hallDef.Width, hallDef.Height) == Emberfold.Sim.Buildings.PlacementResult.Ok)
            {
                hall = schooling.Buildings.Add(hallDef, schooling.StartX + d, schooling.StartY + r, hallDef.Width, hallDef.Height).Slot;
            }
        }
    }

    for (int i = 0; i < 80; i++)
    {
        schooling.Villagers.SpawnPerson(0, schooling.SettlementCell, 0, -1, i % 2 == 0 ? Sex.Male : Sex.Female, i < 25 ? 10 + (i % 6) : 25);
    }

    schooling.Commands.Enqueue(new SetWorkersCommand(school, schooling.Buildings.Slots.IdOf(school).Generation, 1));
    schooling.Run(data.Config.Time.TicksPerDay);
    const int SchoolTicks = 3000;
    startTicks = Stopwatch.GetTimestamp();
    schooling.Run(SchoolTicks);
    Console.WriteLine($"Escola: {schooling.Villagers.PupilsAt(school)} alunos, {schooling.Villagers.Store.Slots.Count} aldeões");
    results.Add(new Measurement("Escola com 20 alunos (100 aldeões): tick médio", ElapsedMs(startTicks) * 1000 / SchoolTicks, "us", 300));

    // Nomads: a year of days with a town hall (arrivals, waiting, leaving), then
    // the largest group (30% of the village) taken in at once.
    const int NomadDays = 360;
    int day = data.Config.Time.TicksPerDay;
    for (int d = 0; d < NomadDays; d++)
    {
        schooling.Nomads.UpdateDay(schooling.Clock.Tick + (d * (long)day), day, schooling.Events); // warm-up
        schooling.Events.Clear();
    }

    long nomadAlloc = GC.GetAllocatedBytesForCurrentThread();
    startTicks = Stopwatch.GetTimestamp();
    for (int d = 0; d < NomadDays; d++)
    {
        schooling.Nomads.UpdateDay(schooling.Clock.Tick + ((NomadDays + d) * (long)day), day, schooling.Events);
        schooling.Events.Clear();
    }

    long nomadBytes = GC.GetAllocatedBytesForCurrentThread() - nomadAlloc;
    results.Add(new Measurement("Nómadas: um dia", ElapsedMs(startTicks) * 1000 / NomadDays, "us", 50));
    results.Add(new Measurement("Nómadas: memória por dia", nomadBytes / (double)NomadDays, "B", 0.5));

    long waitUntil = schooling.Clock.Tick + (3L * NomadDays * day);
    for (long t = schooling.Clock.Tick + (2L * NomadDays * day); schooling.Nomads.Waiting == 0 && t < waitUntil; t += day)
    {
        schooling.Nomads.UpdateDay(t, day, schooling.Events);
    }

    int group = schooling.Nomads.Waiting;
    startTicks = Stopwatch.GetTimestamp();
    schooling.Nomads.Accept(schooling.Clock.Tick, day, schooling.Events);
    results.Add(new Measurement($"Nómadas: aceitar um grupo ({group} pessoas)", ElapsedMs(startTicks) * 1000, "us", 2000));
}

// --- Disasters (Phase 13) -------------------------------------------------
{
    // A house on fire with a well beside it and 60 villagers around: the average tick while it burns.
    var fireGrid = new WorldGrid(128, 128);
    Array.Fill(fireGrid.Fertility, (byte)50);
    Simulation burning = Simulation.CreateEmpty(data, fireGrid, "mild", disasters: true);
    BuildingDef cartDef = data.Building(GameData.SettlersCartId);
    int cart = burning.Buildings.Add(cartDef, 2, 2, cartDef.Width, cartDef.Height).Slot;
    burning.Buildings.Deposit(cart, data.Resource("berries").Index, 50_000);
    BuildingDef houseDef = data.Building("wooden_house");
    BuildingDef wellDef = data.Building("well");
    var houses = new List<int>();
    for (int i = 0; i < 8; i++)
    {
        houses.Add(burning.Buildings.Add(houseDef, 40 + ((i % 4) * 6), 40 + ((i / 4) * 6), houseDef.Width, houseDef.Height).Slot);
    }

    burning.Buildings.Add(wellDef, 50, 54, wellDef.Width, wellDef.Height);
    for (int i = 0; i < 60; i++)
    {
        burning.Villagers.SpawnPerson(0, fireGrid.Index(30 + (i % 30), 30 + (i / 30)), 0, -1, i % 2 == 0 ? Sex.Male : Sex.Female, 25);
    }

    burning.Run(50);
    const int FireTicks = 1000;
    int lit = 0;
    double fireMs = 0;
    for (int t = 0; t < FireTicks; t++)
    {
        if (burning.Fire.Count == 0)
        {
            burning.Fire.Ignite(houses[lit++ % houses.Count], burning.Clock.Tick, burning.Events); // keep a fire going
        }

        startTicks = Stopwatch.GetTimestamp();
        burning.Tick();
        fireMs += ElapsedMs(startTicks);
        burning.Events.Clear();
    }

    int fighters = 0;
    for (int v = 0; v < burning.Villagers.Store.Slots.HighWater; v++)
    {
        fighters += burning.Villagers.Store.Slots.IsAlive(v) && burning.Villagers.Store.FireTarget[v] >= 0 ? 1 : 0;
    }

    Console.WriteLine($"Fogo: {lit} fogos acesos, {fighters} a combater no fim");
    results.Add(new Measurement("Fogo numa casa com 60 aldeões perto: tick médio", fireMs * 1000 / FireTicks, "us", 300));

    // A forest fire in a 90x90 wood: the worst tick until it burns out.
    var woodGrid = new WorldGrid(128, 128);
    Simulation forest = Simulation.CreateEmpty(data, woodGrid, "mild", disasters: true);
    for (int y = 19; y < 109; y++)
    {
        for (int x = 19; x < 109; x++)
        {
            woodGrid.SetFeature(x, y, FeatureKind.Conifer, 200);
        }
    }

    forest.Fire.IgniteTree(woodGrid.Index(64, 64));
    double worstForest = 0;
    for (int t = 0; t < 20_000 && forest.Fire.BurningTrees > 0; t++)
    {
        startTicks = Stopwatch.GetTimestamp();
        forest.Tick();
        worstForest = Math.Max(worstForest, ElapsedMs(startTicks));
    }

    results.Add(new Measurement("Fogo na floresta: pior tick", worstForest, "ms", 2));

    // A tornado across the village with the fire's 60 villagers: its average tick.
    burning.Tornado.Start(0, 45, 1, 0, burning.Clock.Tick, burning.Events);
    const int TornadoTicks = 600;
    startTicks = Stopwatch.GetTimestamp();
    for (int t = 0; t < TornadoTicks; t++)
    {
        burning.Tick();
        burning.Events.Clear();
    }

    results.Add(new Measurement("Tornado na aldeia: tick médio", ElapsedMs(startTicks) * 1000 / TornadoTicks, "us", 300));
}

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
int startRegion = nav.RegionOf(simulation.SettlementCell);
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
int stockpilesPlaced = DevScenarios.AddCrowd(crowd);
Console.WriteLine($"300 aldeões: {stockpilesPlaced} pilhas colocadas");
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
int starved = 0;
int frozen = 0;
int oldAge = 0;
long firstDeath = -1;
foreach (SimEvent e in crowd.Events.Pending)
{
    if (e.Type == SimEventType.VillagerDied)
    {
        starved += e.B == (int)DeathCause.Starvation ? 1 : 0;
        frozen += e.B == (int)DeathCause.Cold ? 1 : 0;
        oldAge += e.B == (int)DeathCause.OldAge ? 1 : 0;
        firstDeath = firstDeath < 0 ? e.Tick : firstDeath;
    }
}

crowd.Events.Clear();
Console.WriteLine($"300 aldeões, 1.º ano: {starved} mortos de fome, {frozen} de frio (primeiro no tick {firstDeath})");
Console.WriteLine(
    $"300 aldeões: {crowd.Villagers.Store.Slots.Count} vivos, {crowd.Buildings.Slots.Count} edifícios, {crowd.Buildings.TotalStock(log) - logsBefore} toros recolhidos num ano, "
    + $"{crowd.Tasks.Slots.Count} tarefas por fazer, {crowd.Villagers.Paths.SearchCount} pesquisas de caminho");

results.Add(new Measurement("300 aldeões: tick médio", crowdMs * 1000 / ticksPerYear, "us", 300));
results.Add(new Measurement("300 aldeões: pior tick", crowdWorstMs * 1000, "us", 8000));
results.Add(new Measurement("300 aldeões: memória alocada, 1.º ano", crowdAllocated / 1024.0, "KB", 512));

// Second year: buffers have reached their working size, so steady-state
// play should allocate (almost) nothing.
crowdAllocBefore = GC.GetAllocatedBytesForCurrentThread();
crowd.Run(ticksPerYear);
int deathsSecondYear = 0;
foreach (SimEvent e in crowd.Events.Pending)
{
    deathsSecondYear += e.Type == SimEventType.VillagerDied ? 1 : 0;
}

crowd.Events.Clear();
results.Add(new Measurement("300 aldeões: memória alocada, 2.º ano", (GC.GetAllocatedBytesForCurrentThread() - crowdAllocBefore) / 1024.0, "KB", 64));

// With houses, food and firewood the crowd must live: otherwise the numbers
// above would measure an empty village.
results.Add(new Measurement("300 aldeões: mortos em 2 anos", starved + frozen + oldAge + deathsSecondYear, "", 6));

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
            throw new InvalidOperationException(
                $"A reachable pair had no path: {from % grid.Width},{from / grid.Width} (region {nav.RegionOf(from)}, cost {nav.CostAt(from)}) -> "
                + $"{to % grid.Width},{to / grid.Width} (region {nav.RegionOf(to)}, cost {nav.CostAt(to)}), expansions {pathFinder.LastExpansions}.");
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

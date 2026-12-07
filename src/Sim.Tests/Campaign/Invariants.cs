using System.Globalization;
using Banished2.Sim.Buildings;
using Banished2.Sim.Data;
using Banished2.Sim.Statistics;
using Banished2.Sim.Villagers;
using Banished2.Sim.World;

namespace Banished2.Sim.Tests.Campaign;

/// <summary>
/// Section C: many villages checked from inside. Every day it looks for villagers
/// whose action does not move; every month it checks the stores, homes, tasks,
/// reservations, footprints and statistics against each other. Settings as the
/// matrix (B2_DIFF, B2_STRATEGY, B2_SEEDS, B2_YEARS...); B2_CLIMATE, B2_STYLE and
/// B2_SIZE are rotated over the seeds. Writes out/campaign/&lt;B2_NAME&gt;.txt.
/// </summary>
internal static class Invariants
{
    private const int StuckDays = 10;

    public static void Run(Action<string> log)
    {
        var specs = new List<VillageSpec>();
        string[] climates = CampaignOptions.List("B2_CLIMATE", "mild,fair,harsh");
        string[] styles = CampaignOptions.List("B2_STYLE", "Valleys,Mountains");
        string[] sizes = CampaignOptions.List("B2_SIZE", "256,384");
        int n = 0;
        foreach (string strategy in CampaignOptions.List("B2_STRATEGY", "ref,competent,nomadsall"))
        {
            foreach (string difficulty in CampaignOptions.List("B2_DIFF", "easy,medium,hard"))
            {
                foreach (ulong seed in CampaignOptions.Seeds("B2_SEEDS", "201-220"))
                {
                    specs.Add(new VillageSpec(
                        difficulty, BotSkill.Expert, climates[n % climates.Length], Enum.Parse<TerrainStyle>(styles[n % styles.Length]),
                        int.Parse(sizes[n % sizes.Length], CultureInfo.InvariantCulture), CampaignOptions.Get("B2_DIS", "1") == "1",
                        true, seed, CampaignOptions.Int("B2_YEARS", 20), strategy));
                    n++;
                }
            }
        }

        var found = new SortedDictionary<string, (int Count, int Villages, string First)>(StringComparer.Ordinal);
        var totals = new SortedDictionary<string, double>(StringComparer.Ordinal);
        object gate = new();
        GameData data = Matrix.Data();
        Parallel.ForEach(
            System.Collections.Concurrent.Partitioner.Create(specs, System.Collections.Concurrent.EnumerablePartitionerOptions.NoBuffering),
            CampaignOptions.Parallelism,
            spec =>
            {
                var checker = new Checker(spec);
                try
                {
                    var run = new VillageRun { Observer = checker.Observe };
                    run.Play(data, spec);
                }
                catch (Exception e)
                {
                    checker.Report("EXCEPTION " + e.GetType().Name, $"{e.Message} {e.StackTrace}".ReplaceLineEndings(" | "), 0);
                }

                lock (gate)
                {
                    foreach ((string key, (int count, string first)) in checker.Found)
                    {
                        found.TryGetValue(key, out (int Count, int Villages, string First) all);
                        found[key] = (all.Count + count, all.Villages + 1, all.First ?? first);
                    }

                    foreach ((string key, double value) in checker.Totals)
                    {
                        totals[key] = totals.GetValueOrDefault(key) + value;
                    }
                }
            });

        string path = Path.Combine(CampaignOptions.OutputDirectory(), CampaignOptions.Get("B2_NAME", "invariants") + ".txt");
        using var writer = new StreamWriter(path);
        writer.WriteLine($"villages {specs.Count}, years {specs[0].Years}");
        foreach ((string key, (int count, int villages, string first)) in found)
        {
            writer.WriteLine($"{key}: {count} times in {villages} villages. First: {first}");
        }

        writer.WriteLine("--- totals");
        foreach ((string key, double value) in totals)
        {
            writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{key}: {value:0}"));
        }

        log($"invariants: {specs.Count} villages, {found.Count} kinds of violation -> {path}");
    }

    private sealed class Checker(VillageSpec spec)
    {
        private readonly Dictionary<int, (long Signature, int Days)> _still = [];
        private readonly Dictionary<int, int> _idleBuffer = [];

        public SortedDictionary<string, (int Count, string First)> Found { get; } = new(StringComparer.Ordinal);

        public SortedDictionary<string, double> Totals { get; } = new(StringComparer.Ordinal);

        public void Report(string key, string detail, long tick)
        {
            Found.TryGetValue(key, out (int Count, string First) entry);
            Found[key] = (entry.Count + 1, entry.First ?? string.Create(CultureInfo.InvariantCulture, $"[{spec} y{tick / (double)VillageRun.TicksPerYear:0.00}] {detail}"));
        }

        private void Add(string key, double value) => Totals[key] = Totals.GetValueOrDefault(key) + value;

        public void Observe(Simulation simulation, int tick)
        {
            if (simulation.Events.DroppedCount > 0)
            {
                Report("events-dropped", $"{simulation.Events.DroppedCount}", tick);
            }

            if (tick % 100 == 99)
            {
                Stuck(simulation, tick);
            }

            if (tick % 3000 == 2999)
            {
                People(simulation, tick);
                Stores(simulation, tick);
                Tasks(simulation, tick);
                Statistics(simulation, tick);
            }
        }

        private void Stuck(Simulation simulation, int tick)
        {
            VillagerStore store = simulation.Villagers.Store;
            for (int v = 0; v < store.Slots.HighWater; v++)
            {
                if (!store.Slots.IsAlive(v) || store.ActionCount[v] == 0)
                {
                    _still.Remove(v);
                    continue;
                }

                int front = store.FrontIndex(v);
                long signature = HashCode.Combine(
                    HashCode.Combine((int)store.ActionKind[front], store.ActionTarget[front], store.ActionData1[front], store.ActionCount[v]),
                    store.FromCell[v], store.PathIndex[v], store.Progress[v], store.CarryAmount[v], store.BirthTick[v]);
                if (!_still.TryGetValue(v, out (long Signature, int Days) was) || was.Signature != signature)
                {
                    _still[v] = (signature, 0);
                    continue;
                }

                _still[v] = (signature, was.Days + 1);
                if (was.Days + 1 == StuckDays && store.ActionKind[front] != ActionType.Treat)
                {
                    int width = simulation.Grid.Width;
                    Report(
                        // Bucket trips of exactly a day look the same at every daily check: kept apart.
                        $"stuck-{store.ActionKind[front]}{(store.FireTarget[v] >= 0 ? "-firefighting" : string.Empty)}",
                        $"villager {v} age {simulation.Villagers.AgeOf(v)} {store.Profession[v]} at {store.FromCell[v] % width},{store.FromCell[v] / width} to {store.ToCell[v] % width},{store.ToCell[v] / width} plan {store.FrontKind(v)}>{store.NextKind(v)} target {store.ActionTarget[front]} data1 {store.ActionData1[front]} full {store.Fullness[v]} warmth {store.Warmth[v]}",
                        tick);
                }
            }
        }

        private void People(Simulation simulation, int tick)
        {
            VillagerStore store = simulation.Villagers.Store;
            BuildingStore buildings = simulation.Buildings;
            NeedsConfig needs = simulation.Data.Config.Needs;
            int homeless = 0;
            var workers = new int[buildings.Slots.HighWater];
            for (int v = 0; v < store.Slots.HighWater; v++)
            {
                if (!store.Slots.IsAlive(v))
                {
                    continue;
                }

                homeless += simulation.Villagers.HomeOf(v) < 0 ? 1 : 0;
                if (store.Fullness[v] < 0 || store.Fullness[v] > needs.MaxFullness || store.Warmth[v] < 0 || store.Warmth[v] > needs.MaxWarmth
                    || store.Health[v] <= 0 || store.Health[v] > needs.MaxHealth || store.Happiness[v] is < 0 or > 100
                    || store.CarryAmount[v] < 0 || (store.CarryAmount[v] > 0 && store.CarryResource[v] < 0))
                {
                    Report("villager-out-of-range", $"villager {v} full {store.Fullness[v]} warmth {store.Warmth[v]} health {store.Health[v]} happy {store.Happiness[v]} carry {store.CarryAmount[v]}x{store.CarryResource[v]}", tick);
                }

                int spouse = simulation.Villagers.SpouseOf(v);
                if (spouse >= 0 && simulation.Villagers.SpouseOf(spouse) != v)
                {
                    Report("spouse-not-mutual", $"{v} -> {spouse} -> {simulation.Villagers.SpouseOf(spouse)}", tick);
                }

                int work = store.Workplace[v];
                if (work >= 0 && work < workers.Length && buildings.Slots.IsAlive(new Entities.EntityId(work, store.WorkplaceGeneration[v])))
                {
                    workers[work]++;
                }
            }

            int residents = 0;
            for (int b = 0; b < buildings.Slots.HighWater; b++)
            {
                if (!buildings.Slots.IsAlive(b))
                {
                    continue;
                }

                BuildingDef def = buildings.DefOf(b);
                if (def.IsHouse && buildings.IsComplete(b))
                {
                    int here = simulation.Villagers.ResidentsOf(b);
                    residents += here;
                    if (here > def.HousingCapacity)
                    {
                        Report("house-over-capacity", $"{def.Id} slot {b} holds {here}/{def.HousingCapacity}", tick);
                    }

                    if (here == 0)
                    {
                        Add("empty-house-months", 1);
                        Add("food-in-empty-houses (unit-months)", buildings.AmountOfCategory(b, ResourceCategory.Food));
                        Add("fuel-in-empty-houses (unit-months)", buildings.AmountOfCategory(b, ResourceCategory.Fuel));
                    }
                }

                if (def.IsWorkplace && buildings.IsComplete(b))
                {
                    if (workers[b] > buildings.WorkerLimit(b))
                    {
                        Add($"workplace-over-limit-months ({def.Id})", 1);
                    }

                    // Food a workplace holds with nobody working there: nobody fetches it.
                    int food = def.IsHouse ? 0 : buildings.AmountOfCategory(b, ResourceCategory.Food);
                    if (food > 0 && workers[b] == 0)
                    {
                        _idleBuffer[b] = _idleBuffer.GetValueOrDefault(b) + 1;
                        if (_idleBuffer[b] == 12)
                        {
                            Report("food-stranded-a-year", $"{food} food in {def.Id} slot {b} with no workers for 12 months", tick);
                        }
                    }
                    else
                    {
                        _idleBuffer[b] = 0;
                    }
                }
            }

            if (residents + homeless != store.Slots.Count)
            {
                Report("population-sum", $"residents {residents} + homeless {homeless} != {store.Slots.Count}", tick);
            }

            Add("homeless-villager-months", homeless);
            Add("villager-months", store.Slots.Count);
        }

        private void Stores(Simulation simulation, int tick)
        {
            BuildingStore buildings = simulation.Buildings;
            WorldGrid grid = simulation.Grid;
            VillagerStore store = simulation.Villagers.Store;
            int resources = simulation.Data.Resources.Count;
            var promised = new Dictionary<(int, int), int>();
            for (int v = 0; v < store.Slots.HighWater; v++)
            {
                if (store.Slots.IsAlive(v) && store.SiteSlot[v] >= 0 && store.SiteAmount[v] > 0
                    && buildings.Slots.IsAlive(new Entities.EntityId(store.SiteSlot[v], store.SiteGeneration[v])))
                {
                    (int, int) key = (store.SiteSlot[v], store.SiteResource[v]);
                    promised[key] = promised.GetValueOrDefault(key) + store.SiteAmount[v];
                }
            }

            for (int b = 0; b < buildings.Slots.HighWater; b++)
            {
                if (!buildings.Slots.IsAlive(b))
                {
                    continue;
                }

                BuildingDef def = buildings.DefOf(b);
                int weight = 0;
                for (int r = 0; r < resources; r++)
                {
                    int amount = buildings.AmountOf(b, r);
                    int reserved = buildings.ReservedAmount(b, r);
                    if (amount < 0 || reserved < 0)
                    {
                        Report("negative-stock", $"{def.Id} slot {b} {simulation.Data.Resources[r].Id} {amount}, reserved {reserved}", tick);
                    }

                    weight += amount * simulation.Data.Resources[r].Weight;
                    if (!buildings.IsComplete(b) && reserved != promised.GetValueOrDefault((b, r)))
                    {
                        Report("site-reservation-mismatch", $"{def.Id} slot {b} {simulation.Data.Resources[r].Id} reserved {reserved}, carriers {promised.GetValueOrDefault((b, r))}", tick);
                    }
                }

                if (buildings.IsComplete(b) && (weight != buildings.StoredWeight(b) || (weight > buildings.Capacity(b) && weight > 0)))
                {
                    Report($"stored-weight ({def.Id})", $"slot {b} holds {weight}, counted {buildings.StoredWeight(b)}, capacity {buildings.Capacity(b)}", tick);
                }

                (int x, int y, int width, int height) = buildings.RectOf(b);
                for (int cy = y; cy < y + height; cy++)
                {
                    for (int cx = x; cx < x + width; cx++)
                    {
                        if (!grid.InBounds(cx, cy) || buildings.Occupancy[grid.Index(cx, cy)] != b + 1)
                        {
                            Report($"footprint-not-owned ({def.Id})", $"slot {b} cell {cx},{cy} owner {(grid.InBounds(cx, cy) ? buildings.Occupancy[grid.Index(cx, cy)] - 1 : -2)}", tick);
                            cy = y + height;
                            break;
                        }
                    }
                }
            }
        }

        private void Tasks(Simulation simulation, int tick)
        {
            Banished2.Sim.Tasks.TaskBoard tasks = simulation.Tasks;
            VillagerStore store = simulation.Villagers.Store;
            int oldOpen = 0;
            for (int t = 0; t < tasks.Slots.HighWater; t++)
            {
                if (!tasks.Slots.IsAlive(t))
                {
                    continue;
                }

                int holder = tasks.ReservedBy(t);
                if (holder >= 0 && (!store.Slots.IsAlive(holder) || store.TaskSlot[holder] != t))
                {
                    Report("task-held-by-nobody", $"task {t} reserved by {holder} (alive {store.Slots.IsAlive(holder)}, its task {store.TaskSlot[Math.Max(0, holder)]})", tick);
                }

                int cell = tasks.CellOf(t);
                var kind = (FeatureKind)simulation.Grid.Feature[cell];
                // Urgent tasks clear a building site, which also covers bushes and saplings.
                if (tasks.PriorityOf(t) == 0 && !MarkGatherCommand.Matches(kind, GatherFilter.All))
                {
                    Report("task-without-feature", $"task {t} on cell {cell} with {kind}", tick);
                }

                if (tasks.TaskAtCell[cell] != t + 1)
                {
                    Report("task-map-mismatch", $"task {t} cell {cell}", tick);
                }

                if (holder < 0 && simulation.Clock.Tick - tasks.CreatedTick(t) > 2L * VillageRun.TicksPerYear)
                {
                    oldOpen++;
                    Add(
                        simulation.Navigation.Reachable(simulation.SettlementCell, cell) ? "old-task-months (cell walkable and reachable)" : "old-task-months (cell not reachable itself)",
                        1);
                }
            }

            Add("task-months-open-over-2-years", oldOpen);
        }

        private void Statistics(Simulation simulation, int tick)
        {
            VillageStatistics statistics = simulation.Statistics;
            int last = statistics.Count - 1;
            foreach (StatSeries series in Enum.GetValues<StatSeries>())
            {
                int value = statistics.Value(series, last);
                if (value < 0 || (series is StatSeries.Happiness or StatSeries.Health && value > 100))
                {
                    Report("statistic-out-of-range", $"{series} = {value}", tick);
                }
            }

            int people = statistics.Value(StatSeries.Population, last);
            int stages = statistics.Value(StatSeries.Adults, last) + statistics.Value(StatSeries.Students, last) + statistics.Value(StatSeries.Children, last);
            if (people != stages)
            {
                Report("statistic-stages-sum", $"population {people}, adults+students+children {stages}", tick);
            }
        }
    }
}

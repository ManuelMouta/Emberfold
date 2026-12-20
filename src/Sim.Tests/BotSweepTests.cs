using Emberfold.Sim.Villagers;

namespace Emberfold.Sim.Tests;

/// <summary>
/// A sweep of the reference bot over many seeds, for balance work only: runs
/// when <c>B2_BOT_SWEEP=years[,seeds]</c> is set, e.g.
/// <c>B2_BOT_SWEEP=8,20 dotnet test src/Sim.Tests -c Release --filter BotSweep --logger "console;verbosity=detailed"</c>.
/// One line per run: deaths by cause, with the years they came.
/// </summary>
public class BotSweepTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private const int TicksPerYear = 100 * 30 * 12;

    [Fact]
    public void BotSweep()
    {
        // The test campaign (docs/08) shares this entry point, so the test count stays the same.
        if (Environment.GetEnvironmentVariable("B2_CAMPAIGN") is { Length: > 0 } campaign)
        {
            Campaign.CampaignRunner.Run(campaign, output.WriteLine);
            return;
        }

        string? setting = Environment.GetEnvironmentVariable("B2_BOT_SWEEP");
        if (string.IsNullOrEmpty(setting))
        {
            return;
        }

        string[] parts = setting.Split(',');
        int years = int.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture);
        int seeds = parts.Length > 1 ? int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture) : 20;
        bool disasters = Environment.GetEnvironmentVariable("B2_BOT_SWEEP_DISASTERS") == "1";
        string[] difficulties = (Environment.GetEnvironmentVariable("B2_BOT_SWEEP_DIFF") ?? "hard,medium,easy").Split(',');
        var runs = new List<(string Difficulty, ulong Seed)>();
        foreach (string difficulty in difficulties)
        {
            ulong first = ulong.Parse(Environment.GetEnvironmentVariable("B2_BOT_FIRST") ?? "1", System.Globalization.CultureInfo.InvariantCulture);
            for (ulong seed = first; seed < first + (ulong)seeds; seed++)
            {
                runs.Add((difficulty, seed));
            }
        }

        string[] lines = new string[runs.Count];
        Parallel.For(0, runs.Count, i => lines[i] = Run(runs[i].Difficulty, runs[i].Seed, years, disasters));
        foreach (string line in lines)
        {
            output.WriteLine(line);
        }

        foreach (string line in _coldDeaths)
        {
            output.WriteLine("COLD " + line);
        }
    }

    /// <summary>
    /// The five-year contract of <see cref="ReferenceBotTests"/> as a sweep
    /// (B2_BOT_CONTRACT=seeds): one line per run with the criteria it fails,
    /// then how many runs failed each criterion. B2_BOT_SWEEP_DISASTERS=1 for disasters.
    /// </summary>
    [Fact]
    public void ContractSweep()
    {
        string? setting = Environment.GetEnvironmentVariable("B2_BOT_CONTRACT");
        if (string.IsNullOrEmpty(setting))
        {
            return;
        }

        string[] range = setting.Split('-');
        int first = range.Length > 1 ? int.Parse(range[0], System.Globalization.CultureInfo.InvariantCulture) : 1;
        int last = int.Parse(range[^1], System.Globalization.CultureInfo.InvariantCulture);
        bool disasters = Environment.GetEnvironmentVariable("B2_BOT_SWEEP_DISASTERS") == "1";
        var runs = new List<(string Difficulty, int Least, int Most, ulong Seed)>();
        foreach ((string difficulty, int least, int most) in new[] { ("hard", 32, 48), ("medium", 40, 60), ("easy", 48, 72) })
        {
            for (int seed = first; seed <= last; seed++)
            {
                runs.Add((difficulty, least, most, (ulong)seed));
            }
        }

        var failed = new List<string>[runs.Count];
        Parallel.For(0, runs.Count, i => failed[i] = Contract(runs[i].Difficulty, runs[i].Seed, runs[i].Least, runs[i].Most, disasters));
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < runs.Count; i++)
        {
            output.WriteLine($"{runs[i].Difficulty,-6} seed {runs[i].Seed,2}: {(failed[i].Count == 0 ? "ok" : string.Join("; ", failed[i]))}");
            foreach (string criterion in failed[i])
            {
                string key = criterion.Split(' ')[0];
                counts[key] = counts.GetValueOrDefault(key) + 1;
            }
        }

        output.WriteLine($"SUMMARY runs {runs.Count}, failing {failed.Count(f => f.Count > 0)}: {string.Join(", ", counts.Select(c => $"{c.Key} {c.Value}"))}");
    }

    private static List<string> Contract(string difficulty, ulong seed, int least, int most, bool disasters)
    {
        Simulation simulation = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new World.MapGenParams(seed, 256, 256), "fair", difficulty, "Teste", disasters));
        var bot = new ReferenceBot();
        int deaths = 0, accidents = 0, illness = 0, tornadoDeaths = 0, births = 0, joined = 0, otherProtein = 0;
        int lowestMood = 100;
        string[] proteins = ["fish", "beef", "mutton", "chicken", "eggs", "chestnut", "pecan", "walnut"];
        int tailorMonths = 0, tailorStaffed = 0, mostCoats = 0;
        for (int i = 0; i <= 5 * TicksPerYear; i++)
        {
            bot.Update(simulation);
            simulation.Tick();
            VillagerStore people = simulation.Villagers.Store;
            if (i % 3000 == 0 && i > 0)
            {
                int sum = 0;
                for (int v = 0; v < people.Slots.HighWater; v++)
                {
                    sum += people.Slots.IsAlive(v) ? people.Happiness[v] : 0;
                }

                lowestMood = Math.Min(lowestMood, sum / Math.Max(1, people.Slots.Count));
                int coatsNow = 0;
                for (int v = 0; v < people.Slots.HighWater; v++)
                {
                    coatsNow += people.Slots.IsAlive(v) && people.Coat[v] >= 0 ? 1 : 0;
                }

                mostCoats = Math.Max(mostCoats, coatsNow);
                for (int b = 0; b < simulation.Buildings.Slots.HighWater; b++)
                {
                    if (simulation.Buildings.Slots.IsAlive(b) && simulation.Buildings.IsComplete(b) && simulation.Buildings.DefOf(b).Id == "tailor")
                    {
                        tailorMonths++;
                        for (int v = 0; v < people.Slots.HighWater; v++)
                        {
                            if (people.Slots.IsAlive(v) && people.Workplace[v] == b)
                            {
                                tailorStaffed++;
                                break;
                            }
                        }
                    }
                }
            }

            if (i % 3000 == 0)
            {
                foreach (string protein in proteins)
                {
                    otherProtein += simulation.Buildings.TotalStock(simulation.Data.Resource(protein).Index);
                }
            }

            foreach (SimEvent e in simulation.Events.Pending)
            {
                deaths += e.Type == SimEventType.VillagerDied && e.B is not (int)DeathCause.OldAge and not (int)DeathCause.Accident and not (int)DeathCause.Disease and not (int)DeathCause.Tornado ? 1 : 0;
                tornadoDeaths += e.Type == SimEventType.VillagerDied && e.B == (int)DeathCause.Tornado ? 1 : 0;
                illness += e.Type == SimEventType.VillagerDied && e.B == (int)DeathCause.Disease ? 1 : 0;
                accidents += e.Type == SimEventType.VillagerDied && e.B == (int)DeathCause.Accident ? 1 : 0;
                births += e.Type == SimEventType.VillagerBorn ? 1 : 0;
                joined += e.Type == SimEventType.NomadsJoined ? e.A : 0;
            }

            simulation.Events.Clear();
        }

        var failed = new List<string>();
        void Check(bool ok, string what)
        {
            if (!ok)
            {
                failed.Add(what);
            }
        }

        int grown = simulation.Villagers.Store.Slots.Count - joined + illness + accidents + tornadoDeaths;
        Check(deaths == 0, $"deaths {deaths}");
        Check(tornadoDeaths <= 6, $"tornado {tornadoDeaths}");
        Check(accidents <= 3, $"accidents {accidents}");
        Check(illness <= 10, $"illness {illness}");
        Check(lowestMood >= 55, $"mood {lowestMood}");
        Check(births > 15, $"births {births}");
        Check(grown >= least && grown <= most, $"band {grown}");
        if (!disasters)
        {
            var built = new Dictionary<string, int>(StringComparer.Ordinal);
            var crops = new HashSet<int>();
            for (int b = 0; b < simulation.Buildings.Slots.HighWater; b++)
            {
                if (simulation.Buildings.Slots.IsAlive(b) && simulation.Buildings.IsComplete(b))
                {
                    string id = simulation.Buildings.DefOf(b).Id;
                    built[id] = built.GetValueOrDefault(id) + 1;
                    if (simulation.Buildings.DefOf(b).IsField)
                    {
                        crops.Add(simulation.Buildings.CropOf(b));
                    }
                }
            }

            int coats = 0;
            for (int v = 0; v < simulation.Villagers.Store.Slots.HighWater; v++)
            {
                coats += simulation.Villagers.Store.Slots.IsAlive(v) && simulation.Villagers.Store.Coat[v] >= 0 ? 1 : 0;
            }

            int cloth = simulation.Buildings.TotalStock(simulation.Data.Resource("leather").Index) + simulation.Buildings.TotalStock(simulation.Data.Resource("wool").Index);
            Check(built.GetValueOrDefault("quarry") + built.GetValueOrDefault("mine") > 0, "quarry/mine");
            Check(built.GetValueOrDefault("stone_house") > 0, "stone_house");
            Check(built.GetValueOrDefault("school") > 0, "school");
            Check(built.GetValueOrDefault("market") > 0, "market");
            Check(built.GetValueOrDefault("herbalist") > 0, "herbalist");
            Check(built.GetValueOrDefault("chapel") + built.GetValueOrDefault("tavern") > 0, "chapel/tavern");
            Check(built.GetValueOrDefault("cemetery") > 0, "cemetery");
            Check(cloth == 0 || built.GetValueOrDefault("tailor") > 0, "tailor");
            Check(cloth == 0 || coats > 0, $"coats (tailor staffed {tailorStaffed}/{tailorMonths} months)");
            Check(cloth == 0 || mostCoats > 0, "coatsEver");
            Check(crops.Count >= 2, $"crops {crops.Count}");
            Check(otherProtein > 0, "protein");
        }

        return failed;
    }

    /// <summary>How long a planted sapling takes to grow (B2_TREE_GROWTH=1): the share mature and old by month.</summary>
    [Fact]
    public void TreeGrowthSweep()
    {
        if (Environment.GetEnvironmentVariable("B2_TREE_GROWTH") != "1")
        {
            return;
        }

        Simulation simulation = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new World.MapGenParams(2, 256, 256), "fair", "hard"));
        World.WorldGrid grid = simulation.Grid;
        var planted = new List<int>();
        for (int y = 10; y < grid.Height - 10 && planted.Count < 400; y += 7)
        {
            for (int x = 10; x < grid.Width - 10 && planted.Count < 400; x += 7)
            {
                int cell = grid.Index(x, y);
                if (grid.Terrain[cell] == (byte)World.TerrainType.Grass && grid.Feature[cell] == 0)
                {
                    grid.SetFeature(x, y, World.FeatureKind.Conifer, 1);
                    planted.Add(cell);
                }
            }
        }

        for (int i = 0; i <= 6 * TicksPerYear; i++)
        {
            simulation.Tick();
            simulation.Events.Clear();
            if (i % (TicksPerYear / 4) == 0)
            {
                int mature = 0;
                int old = 0;
                int alive = 0;
                foreach (int cell in planted)
                {
                    if (World.Features.IsTree((World.FeatureKind)grid.Feature[cell]))
                    {
                        alive++;
                        World.TreeStage stage = World.Features.StageOf(grid.FeatureData[cell]);
                        mature += stage >= World.TreeStage.Mature ? 1 : 0;
                        old += stage == World.TreeStage.Old ? 1 : 0;
                    }
                }

                output.WriteLine($"year {i / (double)TicksPerYear:0.00}: alive {alive}/{planted.Count}, mature {mature}, old {old}");
            }
        }
    }

    private static readonly List<string> _trace = [];

    private static string Housemates(Simulation simulation, int self, int home)
    {
        if (home < 0)
        {
            return "";
        }

        VillagerStore store = simulation.Villagers.Store;
        var mates = new List<string>();
        for (int v = 0; v < store.Slots.HighWater; v++)
        {
            if (v != self && store.Slots.IsAlive(v) && simulation.Villagers.HomeOf(v) == home)
            {
                mates.Add($"{simulation.Villagers.AgeOf(v)}:{store.Profession[v]}:{store.FrontKind(v)}:w{store.Warmth[v]}:dist{Math.Abs((store.FromCell[v] % simulation.Grid.Width) - (store.FromCell[self] % simulation.Grid.Width)) + Math.Abs((store.FromCell[v] / simulation.Grid.Width) - (store.FromCell[self] / simulation.Grid.Width))}");
            }
        }

        return string.Join(" ", mates);
    }
    private static readonly List<string> _coldDeaths = [];

    /// <summary>One line a month for the run named in B2_BOT_TRACE (difficulty,seed).</summary>
    private static void Trace(Simulation simulation, int tick)
    {
        Buildings.BuildingStore buildings = simulation.Buildings;
        int Stock(string id) => buildings.TotalStock(simulation.Data.Resource(id).Index);
        VillagerStore store = simulation.Villagers.Store;
        var jobs = new SortedDictionary<string, int>(StringComparer.Ordinal);
        for (int v = 0; v < store.Slots.HighWater; v++)
        {
            if (store.Slots.IsAlive(v))
            {
                string p = store.Profession[v].ToString();
                jobs[p] = jobs.GetValueOrDefault(p) + 1;
            }
        }

        var cutters = new List<string>();
        int sites = 0;
        for (int b = 0; b < buildings.Slots.HighWater; b++)
        {
            if (!buildings.Slots.IsAlive(b))
            {
                continue;
            }

            sites += buildings.IsComplete(b) ? 0 : 1;
            if (!buildings.IsComplete(b))
            {
                cutters.Add($"{buildings.DefOf(b).Id}(needs log {buildings.MissingAmount(b, simulation.Data.Resource("log").Index)})");
            }

            if (buildings.DefOf(b).Id is "wood_cutter" or "forester_lodge" or "crop_field" or "gatherers_hut" or "hunting_cabin" or "fishing_dock" or "tailor" or "trading_post" or "town_hall" && buildings.IsComplete(b))
            {
                int working = 0;
                for (int v = 0; v < store.Slots.HighWater; v++)
                {
                    working += store.Slots.IsAlive(v) && store.Workplace[v] == b ? 1 : 0;
                }

                cutters.Add($"{buildings.DefOf(b).Id}:{working}/{buildings.WorkerLimit(b)}");
            }
        }

        var tasks = new SortedDictionary<string, int>(StringComparer.Ordinal);
        int center = simulation.SettlementCell;
        int w = simulation.Grid.Width;
        long treeDistance = 0;
        int treeTasks = 0;
        for (int t = 0; t < simulation.Tasks.Slots.HighWater; t++)
        {
            if (simulation.Tasks.Slots.IsAlive(t))
            {
                int cell = simulation.Tasks.CellOf(t);
                var kind = (World.FeatureKind)simulation.Grid.Feature[cell];
                string k = World.Features.IsTree(kind) ? "tree" : kind.ToString();
                tasks[k] = tasks.GetValueOrDefault(k) + 1;
                if (simulation.Tasks.ReservedBy(t) >= 0)
                {
                    tasks[k + "*"] = tasks.GetValueOrDefault(k + "*") + 1;
                }
                if (k == "tree")
                {
                    treeTasks++;
                    treeDistance += Math.Max(Math.Abs((cell % w) - (center % w)), Math.Abs((cell / w) - (center / w)));
                }
            }
        }

        var doing = new SortedDictionary<string, int>(StringComparer.Ordinal);
        for (int v = 0; v < store.Slots.HighWater; v++)
        {
            int age = store.Slots.IsAlive(v) ? simulation.Villagers.AgeOf(v) : 0;
            Data.PopulationConfig population = simulation.Data.Config.Population;
            bool forester = store.Slots.IsAlive(v) && store.Profession[v] == Profession.Forester;
            if (forester || (store.Slots.IsAlive(v) && store.Profession[v] == Profession.Laborer && age >= population.AdultAge && age < population.RetireAge))
            {
                string a = (forester ? "F-" : "") + store.FrontKind(v).ToString() + (forester ? "-" + store.LastKind(v) : "");
                doing[a] = doing.GetValueOrDefault(a) + 1;
            }
        }

        var food = new SortedDictionary<string, int>(StringComparer.Ordinal);
        for (int r = 0; r < simulation.Data.Resources.Count; r++)
        {
            if (simulation.Data.Resources[r].Category == Data.ResourceCategory.Food && buildings.TotalStock(r) > 0)
            {
                food[simulation.Data.Resources[r].Id] = buildings.TotalStock(r);
            }
        }

        _trace.Add($"y{tick / (double)TicksPerYear:0.00} food [{string.Join(" ", food.Select(f => $"{f.Key}:{f.Value}"))}] people {store.Slots.Count} firewood {Stock("firewood")} log {Stock("log")} stone {Stock("stone")} sites {sites} cutters [{string.Join(" ", cutters)}] tasks {string.Join(" ", tasks.Select(j => $"{j.Key}:{j.Value}"))} jobs {string.Join(" ", jobs.Select(j => $"{j.Key}:{j.Value}"))} labourers {string.Join(" ", doing.Select(j => $"{j.Key}:{j.Value}"))}");
    }

    private static string Run(string difficulty, ulong seed, int years, bool disasters)
    {
        int size = int.Parse(Environment.GetEnvironmentVariable("B2_BOT_SIZE") ?? "256", System.Globalization.CultureInfo.InvariantCulture);
        Simulation simulation = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new World.MapGenParams(seed, size, size), "fair", difficulty, "Teste", disasters, Environment.GetEnvironmentVariable("B2_BOT_PERISHABLE") == "1"));
        var bot = new ReferenceBot(Enum.Parse<BotSkill>(Environment.GetEnvironmentVariable("B2_BOT_SKILL") ?? "Expert"));
        var causes = new SortedDictionary<string, List<int>>(StringComparer.Ordinal);
        int outbreaks = 0;
        int emigrants = 0;
        int repairs = 0;
        int collapses = 0;
        int peak = 0;
        int infections = 0;
        int mostSick = 0;
        int hospitalAt = -1;
        bool[] sick = new bool[4096];
        for (int i = 0; i <= years * TicksPerYear; i++)
        {
            bot.Update(simulation);
            VillagerStore people = simulation.Villagers.Store;
            var freezing = new Dictionary<int, string>();
            for (int v = 0; v < people.Slots.HighWater; v++)
            {
                if (people.Slots.IsAlive(v) && (people.Warmth[v] < simulation.Data.Config.Needs.FreezingAt || people.Fullness[v] < simulation.Data.Config.Needs.StarvingAt / 4 || people.Health[v] < 20))
                {
                    int home = simulation.Villagers.HomeOf(v);
                    freezing[(people.FirstName[v] << 16) | people.FamilyName[v]] =
                        $"age {simulation.Villagers.AgeOf(v)} {people.Profession[v]} disease {people.Disease[v]} health {people.Health[v]} warmth {people.Warmth[v]} full {people.Fullness[v]} doing {people.FrontKind(v)}>{people.NextKind(v)}>{people.LastKind(v)} actions {people.ActionCount[v]} carry {people.CarryAmount[v]}x{people.CarryResource[v]} homeFood {(simulation.Villagers.HomeOf(v) < 0 ? -1 : simulation.Buildings.AmountOfCategory(simulation.Villagers.HomeOf(v), Data.ResourceCategory.Food))} coat {people.Coat[v]} home {home} homeFuel {(home < 0 ? -1 : simulation.Buildings.AmountOfCategory(home, Data.ResourceCategory.Fuel))} heat {(home < 0 ? -1 : simulation.Buildings.HeatOf(home))} temp {simulation.Climate.TemperatureC:0} housemates [{Housemates(simulation, v, home)}]";
                }
            }

            simulation.Tick();
            foreach (SimEvent e in simulation.Events.Pending)
            {
                outbreaks += e.Type == SimEventType.Outbreak ? 1 : 0;
                emigrants += e.Type == SimEventType.VillagerLeft ? e.B : 0;
                repairs += e.Type == SimEventType.BuildingRepaired ? 1 : 0;
                collapses += e.Type == SimEventType.BuildingCollapsed ? 1 : 0;
                if (e.Type == SimEventType.VillagerDied && e.B is (int)DeathCause.Cold or (int)DeathCause.Starvation && Environment.GetEnvironmentVariable("B2_BOT_COLD") == "1")
                {
                    lock (_trace)
                    {
                        _coldDeaths.Add($"{(DeathCause)e.B} {difficulty} {seed} y{i / (double)TicksPerYear:0.00} firewood {simulation.Buildings.TotalStock(simulation.Data.Resource("firewood").Index)}: {freezing.GetValueOrDefault(e.A, "?")}");
                    }
                }

                if (e.Type == SimEventType.VillagerDied && e.B != (int)DeathCause.OldAge)
                {
                    string cause = ((DeathCause)e.B).ToString();
                    if (!causes.TryGetValue(cause, out List<int>? at))
                    {
                        causes[cause] = at = [];
                    }

                    at.Add(i / TicksPerYear);
                }
            }

            simulation.Events.Clear();
            peak = Math.Max(peak, simulation.Villagers.Store.Slots.Count);
            if (i % 10 == 0)
            {
                VillagerStore store = simulation.Villagers.Store;
                int sickNow = 0;
                for (int v = 0; v < store.Slots.HighWater; v++)
                {
                    bool ill = store.Slots.IsAlive(v) && store.Disease[v] != 0;
                    infections += ill && !sick[v] ? 1 : 0;
                    sick[v] = ill;
                    sickNow += ill ? 1 : 0;
                }

                mostSick = Math.Max(mostSick, sickNow);
                if (hospitalAt < 0 && i % 3000 == 0)
                {
                    for (int b = 0; b < simulation.Buildings.Slots.HighWater; b++)
                    {
                        hospitalAt = simulation.Buildings.Slots.IsAlive(b) && simulation.Buildings.IsComplete(b) && simulation.Buildings.DefOf(b).Beds > 0 ? i / TicksPerYear : hospitalAt;
                    }
                }
            }
            if (Environment.GetEnvironmentVariable("B2_BOT_TRACE") == $"{difficulty},{seed}" && i % (TicksPerYear / 12) == 0)
            {
                Trace(simulation, i);
            }
        }

        if (Environment.GetEnvironmentVariable("B2_BOT_TRACE") == $"{difficulty},{seed}")
        {
            File.WriteAllLines(Path.Combine(Path.GetTempPath(), "b2-trace.txt"), _trace);
        }

        string deaths = string.Join("; ", causes.Select(c => $"{c.Key} {c.Value.Count} (years {string.Join(",", c.Value.Distinct())})"));
        int firewood = simulation.Buildings.TotalStock(simulation.Data.Resource("firewood").Index);
        int food = simulation.Statistics.Value(Statistics.StatSeries.Food, simulation.Statistics.Count - 1);
        int halls = 0;
        for (int b = 0; b < simulation.Buildings.Slots.HighWater; b++)
        {
            halls += simulation.Buildings.Slots.IsAlive(b) && simulation.Buildings.IsComplete(b) && simulation.Buildings.DefOf(b).IsTownHall ? 1 : 0;
        }

        int happiness = 0;
        int counted = 0;
        for (int v = 0; v < simulation.Villagers.Store.Slots.HighWater; v++)
        {
            if (simulation.Villagers.Store.Slots.IsAlive(v))
            {
                happiness += simulation.Villagers.HappinessOf(v);
                counted++;
            }
        }

        bool nomads = simulation.Commands.Log.Any(logged => logged.Command is AcceptNomadsCommand);
        bool traded = simulation.Commands.Log.Any(logged => logged.Command is TradeCommand);
        return $"{difficulty,-6} seed {seed,2}: people {simulation.Villagers.Store.Slots.Count,3} (peak {peak,3}), firewood {firewood,5}, food {food,6}, collapsed {(simulation.Villagers.Store.Slots.Count * 2 < peak ? 1 : 0)} lost {(simulation.End.Ended ? 1 : 0)} left {emigrants} repairs {repairs} collapses {collapses} outbreak events {outbreaks,3} infections {infections,3} most sick {mostSick,3} hospital y{hospitalAt} hall {halls} nomads {(nomads ? 1 : 0)} traded {(traded ? 1 : 0)} happy {(counted == 0 ? 0 : happiness / counted),3} | {deaths}";
    }
}

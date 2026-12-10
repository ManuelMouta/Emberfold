using System.Diagnostics;
using System.Globalization;
using Emberfold.Sim.Data;
using Emberfold.Sim.Villagers;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Tests.Campaign;

/// <summary>
/// Section H: map sizes, commands the interface never sends, save names and damaged
/// save files. Everything is reported, nothing is asserted. B2_FUZZ sets how many
/// damaged files are tried (default 4000). Writes out/campaign/limits.txt.
/// </summary>
internal static class Limits
{
    public static void Run(Action<string> log)
    {
        var lines = new List<string>();
        GameData data = Matrix.Data();
        Maps(data, lines);
        Commands(data, lines);
        Names(data, lines);
        Files(data, lines);
        string path = Path.Combine(CampaignOptions.OutputDirectory(), "limits.txt");
        File.WriteAllLines(path, lines);
        log($"limits: {path}");
    }

    private static void Maps(GameData data, List<string> lines)
    {
        lines.Add("== maps");
        foreach ((int width, int height) in new[] { (0, 0), (-1, 64), (16, 16), (31, 31), (32, 32), (48, 48), (64, 64), (96, 96), (128, 128), (100, 77), (640, 640), (1024, 1024) })
        {
            foreach (TerrainStyle style in new[] { TerrainStyle.Valleys, TerrainStyle.Mountains })
            {
                var watch = Stopwatch.StartNew();
                int ok = 0;
                var problems = new SortedDictionary<string, int>(StringComparer.Ordinal);
                int seeds = width > 512 ? 1 : 10;
                int people = 0;
                for (ulong seed = 1; seed <= (ulong)seeds; seed++)
                {
                    try
                    {
                        Simulation simulation = Simulation.CreateNew(data, new NewGameParams(new MapGenParams(seed, width, height, style), "fair", "easy", "Teste", true, true));
                        var bot = new ReferenceBot();
                        int years = width is > 0 and <= 128 ? 2 : 0;
                        for (int i = 0; i < years * VillageRun.TicksPerYear; i++)
                        {
                            bot.Update(simulation);
                            simulation.Tick();
                            simulation.Events.Clear();
                        }

                        people += simulation.Villagers.Store.Slots.Count;
                        ok++;
                    }
                    catch (Exception e)
                    {
                        string key = $"{e.GetType().Name}: {e.Message.ReplaceLineEndings(" ")} @ {e.StackTrace?.Split('\n')[0].Trim()}";
                        problems[key] = problems.GetValueOrDefault(key) + 1;
                    }
                }

                lines.Add($"{width}x{height} {style}: {ok}/{seeds} ok, mean people {(ok == 0 ? 0 : people / ok)}, {watch.ElapsedMilliseconds / seeds} ms each{string.Concat(problems.Select(p => $"; {p.Value}x {p.Key}"))}");
            }
        }
    }

    private static void Commands(GameData data, List<string> lines)
    {
        lines.Add("== commands");
        const int Max = int.MaxValue;
        const int Min = int.MinValue;
        var cases = new List<(string Name, Func<Simulation, IEnumerable<SimCommand>> Build)>
        {
            ("demolish slot -1", _ => [new DemolishCommand(-1, 0)]),
            ("demolish slot 99999", _ => [new DemolishCommand(99999, 0)]),
            ("demolish wrong generation", _ => [new DemolishCommand(0, 99)]),
            ("demolish the same building twice", _ => [new DemolishCommand(1, 0), new DemolishCommand(1, 0)]),
            ("pause slot -5", _ => [new SetPausedCommand(-5, 0, true)]),
            ("workers -1 and 1e9", s => Enumerable.Range(0, s.Buildings.Slots.HighWater).SelectMany(b => new SimCommand[] { new SetWorkersCommand(b, 0, -1), new SetWorkersCommand(b, 0, Max) })),
            ("fallow on everything", s => Enumerable.Range(0, s.Buildings.Slots.HighWater).Select(b => (SimCommand)new SetFallowCommand(b, 0, true))),
            ("choose crop 9999 and -1", s => Enumerable.Range(0, s.Buildings.Slots.HighWater).SelectMany(b => new SimCommand[] { new ChooseCropCommand(b, 0, 9999), new ChooseCropCommand(b, 0, -1) })),
            ("gather outside the map", _ => [new MarkGatherCommand(-500, -500, -400, -400)]),
            ("gather int.Min..int.Max", _ => [new MarkGatherCommand(Min, Min, Max, Max)]),
            ("cancel gather int.Max..int.Min", _ => [new CancelGatherCommand(Max, Max, Min, Min)]),
            ("clear int.Min..int.Max", _ => [new ClearFeaturesCommand(Min, Min, Max, Max)]),
            ("gather filter 255", _ => [new MarkGatherCommand(0, 0, 50, 50, (GatherFilter)255)]),
            ("place unknown building", _ => [new PlaceBuildingCommand("nope", 10, 10, 4, 4)]),
            ("place a 100000-letter id", _ => [new PlaceBuildingCommand(new string('x', 100_000), 10, 10, 4, 4)]),
            ("place at -10,-10", _ => [new PlaceBuildingCommand("wooden_house", -10, -10, 4, 4)]),
            ("place at int.Max,int.Max", _ => [new PlaceBuildingCommand("wooden_house", Max, Max, 4, 4)]),
            ("place with size 0, -4, int.Max", s => [new PlaceBuildingCommand("stockpile", s.StartX, s.StartY, 0, 0), new PlaceBuildingCommand("stockpile", s.StartX, s.StartY, -4, -4), new PlaceBuildingCommand("stockpile", 10, 10, Max, Max)]),
            ("place rotation 1000", s => [new PlaceBuildingCommand("wooden_house", s.StartX + 8, s.StartY + 8, 4, 4, 1000)]),
            ("place the same house 1000 times in a tick", s => Enumerable.Repeat((SimCommand)new PlaceBuildingCommand("wooden_house", s.StartX + 6, s.StartY + 6, 4, 4), 1000)),
            ("place a settlers' cart", s => [new PlaceBuildingCommand("settlers_cart", s.StartX + 12, s.StartY + 12, 3, 3)]),
            ("20000 gather orders in a tick", s => Enumerable.Range(0, 20_000).Select(i => (SimCommand)new MarkGatherCommand(i % 200, i % 150, (i % 200) + 1, (i % 150) + 1))),
            ("profession 200", _ => [new SetProfessionCommand((Profession)200, 3)]),
            ("profession count -5 and int.Max", _ => [new SetProfessionCommand(Profession.Builder, -5), new SetProfessionCommand(Profession.Builder, Max)]),
            ("accept and refuse nomads with none", _ => [new AcceptNomadsCommand(), new RefuseNomadsCommand()]),
            ("trade target on slot -1, resource 999", _ => [new SetTradeTargetCommand(-1, 0, 999, 5), new SetTradeTargetCommand(0, 0, 999, -5)]),
            ("trade with nothing", _ => [new TradeCommand(-1, 0, [], [], [], []), new TradeCommand(0, 0, [999], [-1], [999], [-1])]),
            ("trade with mismatched arrays", _ => [new TradeCommand(0, 0, [1, 2, 3], [1], [1], [])]),
            ("dismiss merchant slot 99999", _ => [new DismissMerchantCommand(99999, 0)]),
            ("order seeds at a house", _ => [new PlaceOrderCommand(0, 0, Trade.OfferKind.Seeds, 999, -1)]),
        };

        foreach ((string name, Func<Simulation, IEnumerable<SimCommand>> build) in cases)
        {
            string result;
            try
            {
                Simulation simulation = Simulation.CreateNew(data, new NewGameParams(new MapGenParams(11, 256, 256), "fair", "easy", "Teste", true, true));
                simulation.Run(200);
                int before = simulation.Buildings.Slots.Count;
                foreach (SimCommand command in build(simulation))
                {
                    simulation.Commands.Enqueue(command);
                }

                var watch = Stopwatch.StartNew();
                simulation.Tick();
                double first = watch.Elapsed.TotalMilliseconds;
                simulation.Run(3000);
                using var stream = new MemoryStream();
                SaveGame.Save(simulation, stream);
                stream.Position = 0;
                bool same = SaveGame.Load(stream, data).ComputeStateHash() == simulation.ComputeStateHash();
                result = string.Create(CultureInfo.InvariantCulture, $"ok: tick {first:0.0} ms, buildings {before} -> {simulation.Buildings.Slots.Count}, tasks {simulation.Tasks.Slots.Count}, save {stream.Length / 1024} KB {(same ? "loads equal" : "LOADS DIFFERENT")}");
            }
            catch (Exception e)
            {
                result = $"{e.GetType().Name}: {e.Message.ReplaceLineEndings(" ")} @ {e.StackTrace?.Split('\n')[0].Trim()}";
            }

            lines.Add($"{name}: {result}");
        }
    }

    private static void Names(GameData data, List<string> lines)
    {
        lines.Add("== save names");
        var store = new SaveStore(Path.Combine(CampaignOptions.OutputDirectory(), "names"));
        if (Directory.Exists(store.Directory))
        {
            Directory.Delete(store.Directory, recursive: true);
        }

        SaveGame.Snapshot snapshot = SaveGame.Capture(Simulation.CreateNew(data, new NewGameParams(new MapGenParams(1, 128, 128), "fair", "easy")));
        string[] names =
        [
            "Aldeia", "aldeia", "a/b", "a_b", "..", ".", "   ", "", "../../fora", "autosave", "con:*?\"<>|", "nome\twith\ttabs", "nova\nlinha", "nul\0char",
            "🏡 Vila São João", new string('ã', 32), string.Concat(Enumerable.Repeat("🏡", 32)), new string('x', 255), new string('x', 400),
        ];
        foreach (string name in names)
        {
            string shown = name.ReplaceLineEndings("\\n").Replace("\0", "\\0").Replace("\t", "\\t");
            shown = shown.Length > 40 ? $"{shown[..20]}... ({name.Length} chars)" : shown;
            try
            {
                store.Write(snapshot, name);
                lines.Add($"'{shown}' -> '{Path.GetFileName(store.PathFor(name))[..Math.Min(48, Path.GetFileName(store.PathFor(name)).Length)]}', loads: {store.Load(name, data).Params.VillageName.Length > 0}");
            }
            catch (Exception e)
            {
                lines.Add($"'{shown}': {e.GetType().Name}: {e.Message.ReplaceLineEndings(" ")[..Math.Min(120, e.Message.Length)]}");
            }
        }

        lines.Add($"files written: {Directory.GetFiles(store.Directory).Length} (distinct names tried: {names.Length})");

        // One damaged header in the folder: does the whole list of saves survive it?
        byte[] broken = File.ReadAllBytes(store.PathFor("Aldeia"));
        broken.AsSpan(16, 6).Fill(0xFF); // the length of the village name
        File.WriteAllBytes(store.PathFor("estragado"), broken);
        try
        {
            lines.Add($"list with one damaged header: {store.List().Count} entries");
        }
        catch (Exception e)
        {
            lines.Add($"list with one damaged header: the whole list fails with {e.GetType().Name}");
        }

        Directory.Delete(store.Directory, recursive: true);
    }

    private static void Files(GameData data, List<string> lines)
    {
        lines.Add("== damaged files");
        Simulation simulation = Simulation.CreateNew(data, new NewGameParams(new MapGenParams(5, 128, 128), "fair", "medium", "Teste", true, true));
        var bot = new ReferenceBot();
        for (int i = 0; i < 2 * VillageRun.TicksPerYear; i++)
        {
            bot.Update(simulation);
            simulation.Tick();
            simulation.Events.Clear();
        }

        using var stream = new MemoryStream();
        SaveGame.Save(simulation, stream);
        byte[] good = stream.ToArray();

        // The body without its compression: damage there is what a bad write of an old version looks like.
        const int HeaderAndSummary = 56;
        var outcomes = new SortedDictionary<string, (int Count, string Example)>(StringComparer.Ordinal);
        double slowest = 0;
        ulong expected = simulation.ComputeStateHash(); // the state of the undamaged file being damaged

        void Try(string what, byte[] bytes)
        {
            var watch = Stopwatch.StartNew();
            string outcome;
            try
            {
                Simulation loaded = SaveGame.Load(new MemoryStream(bytes), data);
                outcome = loaded.ComputeStateHash() == expected ? "loaded, same state" : "LOADED A DIFFERENT STATE";
            }
            catch (Exception e)
            {
                outcome = e.GetType().Name;
            }

            slowest = Math.Max(slowest, watch.Elapsed.TotalMilliseconds);
            string group = $"{what.Split(' ')[0]}: {outcome}";
            outcomes.TryGetValue(group, out (int Count, string Example) entry);
            outcomes[group] = (entry.Count + 1, entry.Example ?? what);
        }

        var rng = new Random(99); // test code only: a fixed seed repeats the same damage
        int fuzz = CampaignOptions.Int("B2_FUZZ", 4000);
        Try("empty file", []);
        for (int length = 1; length < good.Length; length += Math.Max(1, length < 80 ? 1 : good.Length / 300))
        {
            Try($"truncated at {length}", good[..length]);
        }

        for (int i = 0; i < fuzz / 4; i++)
        {
            byte[] bytes = (byte[])good.Clone();
            int at = rng.Next(Math.Min(HeaderAndSummary, bytes.Length));
            bytes[at] ^= (byte)(1 + rng.Next(255));
            Try($"header byte {at} changed", bytes);
        }

        for (int i = 0; i < fuzz; i++)
        {
            byte[] bytes = (byte[])good.Clone();
            int at = HeaderAndSummary + rng.Next(bytes.Length - HeaderAndSummary);
            bytes[at] ^= (byte)(1 + rng.Next(255));
            Try($"body byte {at} changed", bytes);
        }

        foreach (int version in new[] { -1, 0, 6, SaveGame.Version + 1, 1000 })
        {
            byte[] bytes = (byte[])good.Clone();
            BitConverter.GetBytes(version).CopyTo(bytes, 4);
            Try($"version {version}", bytes);
        }

        // An old reference save has no hash check: what damage gets through?
        string? root = Path.GetDirectoryName(Path.GetDirectoryName(CampaignOptions.OutputDirectory()));
        byte[] old = File.ReadAllBytes(Path.Combine(root ?? ".", "src", "Sim.Tests", "saves", "v31.b2save"));
        expected = SaveGame.Load(new MemoryStream(old), data).ComputeStateHash();
        for (int i = 0; i < fuzz / 2; i++)
        {
            byte[] bytes = (byte[])old.Clone();
            int at = HeaderAndSummary + rng.Next(bytes.Length - HeaderAndSummary);
            bytes[at] ^= (byte)(1 + rng.Next(255));
            Try($"oldversion byte {at}", bytes);
        }

        foreach ((string group, (int count, string example)) in outcomes)
        {
            lines.Add($"{group}: {count} (first: {example})");
        }

        lines.Add(string.Create(CultureInfo.InvariantCulture, $"slowest load of a damaged file: {slowest:0} ms; good file {good.Length / 1024} KB"));

        // The load screen reads only the header of every file in the folder.
        var summaries = new SortedDictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < fuzz; i++)
        {
            byte[] bytes = (byte[])good.Clone();
            for (int k = 0; k <= rng.Next(4); k++)
            {
                bytes[rng.Next(HeaderAndSummary)] = (byte)rng.Next(256);
            }

            try
            {
                SaveGame.ReadSummary(new MemoryStream(bytes));
                summaries["read"] = summaries.GetValueOrDefault("read") + 1;
            }
            catch (Exception e)
            {
                summaries[e.GetType().Name] = summaries.GetValueOrDefault(e.GetType().Name) + 1;
            }
        }

        lines.Add("header only (load screen list): " + string.Join(", ", summaries.Select(s => $"{s.Key} {s.Value}")));
    }
}

using System.Globalization;
using Banished2.Sim.Data;
using Banished2.Sim.Villagers;
using Banished2.Sim.World;

namespace Banished2.Sim.Tests.Campaign;

/// <summary>
/// Section D: determinism and saves. For each village: the game is saved the first
/// time each hard moment happens (and with commands still pending), the save is
/// loaded, its hash compared, saved again, and played a year on with the commands
/// of the original game; the whole game is also replayed from its command log.
/// Then every reference save is loaded and played for two years. Settings:
/// B2_SEEDS, B2_YEARS, B2_DIFF, B2_STRATEGY. Writes out/campaign/&lt;B2_NAME&gt;.txt.
/// </summary>
internal static class SaveChecks
{
    private const int After = VillageRun.TicksPerYear;

    private sealed class Snapshot
    {
        public required string Moment { get; init; }

        public required long Tick { get; init; }

        public required byte[] Bytes { get; init; }

        public required ulong Hash { get; init; }

        public required int Pending { get; init; }

        public ulong LaterHash { get; set; }

        public long LaterTick { get; set; }
    }

    public static void Run(Action<string> log)
    {
        GameData data = Matrix.Data();
        var specs = new List<VillageSpec>();
        int n = 0;
        foreach (string strategy in CampaignOptions.List("B2_STRATEGY", "competent,nomadsall"))
        {
            foreach (string difficulty in CampaignOptions.List("B2_DIFF", "easy,medium,hard"))
            {
                foreach (ulong seed in CampaignOptions.Seeds("B2_SEEDS", "301-310"))
                {
                    specs.Add(new VillageSpec(
                        difficulty, BotSkill.Expert, (n % 3) switch { 0 => "mild", 1 => "fair", _ => "harsh" },
                        n % 2 == 0 ? TerrainStyle.Valleys : TerrainStyle.Mountains, n % 5 == 0 ? 384 : 256,
                        true, true, seed, CampaignOptions.Int("B2_YEARS", 12), strategy));
                    n++;
                }
            }
        }

        var lines = new List<string>();
        var moments = new SortedDictionary<string, (int Taken, int Failed)>(StringComparer.Ordinal);
        int replays = 0;
        int replayFailures = 0;
        object gate = new();
        Parallel.ForEach(
            System.Collections.Concurrent.Partitioner.Create(specs, System.Collections.Concurrent.EnumerablePartitionerOptions.NoBuffering),
            CampaignOptions.Parallelism,
            spec =>
            {
                try
                {
                    (List<Snapshot> snapshots, Simulation original) = Play(data, spec);
                    var results = new List<(string Moment, string? Problem)>();
                    foreach (Snapshot snapshot in snapshots)
                    {
                        results.Add((snapshot.Moment, Check(data, snapshot, original.Commands.Log)));
                    }

                    Simulation replay = Simulation.Replay(data, spec.Params, original.Commands.Log, original.Clock.Tick);
                    bool same = replay.ComputeStateHash() == original.ComputeStateHash();
                    lock (gate)
                    {
                        replays++;
                        replayFailures += same ? 0 : 1;
                        if (!same)
                        {
                            lines.Add($"REPLAY differs: {spec} ({original.Commands.Log.Count} commands)");
                        }

                        foreach ((string moment, string? problem) in results)
                        {
                            (int taken, int failed) = moments.GetValueOrDefault(moment);
                            moments[moment] = (taken + 1, failed + (problem is null ? 0 : 1));
                            if (problem is not null)
                            {
                                lines.Add($"{moment}: {spec}: {problem}");
                            }
                        }
                    }
                }
                catch (Exception e)
                {
                    lock (gate)
                    {
                        lines.Add($"EXCEPTION {spec}: {e.ToString().ReplaceLineEndings(" | ")}");
                    }
                }
            });

        lines.Add($"replays: {replays}, different: {replayFailures}");
        foreach ((string moment, (int taken, int failed)) in moments)
        {
            lines.Add($"save during {moment}: {taken} saves, {failed} failed");
        }

        ReferenceSaves(data, lines);
        string path = Path.Combine(CampaignOptions.OutputDirectory(), CampaignOptions.Get("B2_NAME", "saves") + ".txt");
        File.WriteAllLines(path, lines);
        log($"saves: {specs.Count} villages -> {path}");
    }

    private static (List<Snapshot>, Simulation) Play(GameData data, VillageSpec spec)
    {
        Simulation simulation = spec.Create(data);
        var player = new Player(spec.Skill, spec.Strategy);
        var snapshots = new List<Snapshot>();
        var taken = new HashSet<string>(StringComparer.Ordinal);
        long end = (long)spec.Years * VillageRun.TicksPerYear;
        while (simulation.Clock.Tick < end)
        {
            player.Update(simulation);
            if (simulation.Commands.Count > 0 && simulation.Clock.Tick > VillageRun.TicksPerYear && !taken.Contains("pending commands"))
            {
                Take(simulation, "pending commands", snapshots, taken);
            }

            simulation.Tick();
            simulation.Events.Clear();
            long tick = simulation.Clock.Tick;
            foreach (Snapshot snapshot in snapshots)
            {
                if (snapshot.LaterTick == tick)
                {
                    snapshot.LaterHash = simulation.ComputeStateHash();
                }
            }

            if (tick % 25 == 0 && tick + After <= end)
            {
                if (simulation.Fire.Count > 0)
                {
                    Take(simulation, "fire", snapshots, taken);
                }

                if (simulation.Tornado.Active)
                {
                    Take(simulation, "tornado", snapshots, taken);
                }

                if (simulation.Nomads.Waiting > 0)
                {
                    Take(simulation, "nomads waiting", snapshots, taken);
                }

                if (simulation.Ruins.Count > 0)
                {
                    Take(simulation, "ruins pending", snapshots, taken);
                }

                Watch(simulation, snapshots, taken);
                if (tick == VillageRun.TicksPerYear * 3)
                {
                    Take(simulation, "turn of the year", snapshots, taken);
                }

                if (tick == (VillageRun.TicksPerYear * 5) + 17_525)
                {
                    Take(simulation, "middle of a year", snapshots, taken);
                }
            }
        }

        return (snapshots, simulation);
    }

    private static void Watch(Simulation simulation, List<Snapshot> snapshots, HashSet<string> taken)
    {
        for (int b = 0; b < simulation.Buildings.Slots.HighWater; b++)
        {
            if (!simulation.Buildings.Slots.IsAlive(b))
            {
                continue;
            }

            if (simulation.Blight.IsBlighted(b))
            {
                Take(simulation, "blight", snapshots, taken);
            }

            if (simulation.Blight.IsSick(b))
            {
                Take(simulation, "sick herd", snapshots, taken);
            }

            if (simulation.Trade.MerchantAt(b) >= 0)
            {
                Take(simulation, "merchant moored", snapshots, taken);
            }

            if (!simulation.Buildings.IsComplete(b) && simulation.Clock.Tick > VillageRun.TicksPerYear)
            {
                Take(simulation, "construction site", snapshots, taken);
            }
        }

        VillagerStore store = simulation.Villagers.Store;
        for (int v = 0; v < store.Slots.HighWater; v++)
        {
            if (!store.Slots.IsAlive(v))
            {
                continue;
            }

            if (store.DueTick[v] > 0)
            {
                Take(simulation, "pregnancy", snapshots, taken);
            }

            if (store.Disease[v] != 0)
            {
                Take(simulation, "illness", snapshots, taken);
            }
        }
    }

    private static void Take(Simulation simulation, string moment, List<Snapshot> snapshots, HashSet<string> taken)
    {
        if (simulation.Clock.Tick + After > (long)CampaignOptions.Int("B2_YEARS", 12) * VillageRun.TicksPerYear || !taken.Add(moment))
        {
            return;
        }

        using var stream = new MemoryStream();
        SaveGame.Save(simulation, stream);
        snapshots.Add(new Snapshot
        {
            Moment = moment,
            Tick = simulation.Clock.Tick,
            Bytes = stream.ToArray(),
            Hash = simulation.ComputeStateHash(),
            Pending = simulation.Commands.Count,
            LaterTick = simulation.Clock.Tick + After,
        });
    }

    private static string? Check(GameData data, Snapshot snapshot, IReadOnlyList<LoggedCommand> log)
    {
        Simulation loaded = SaveGame.Load(new MemoryStream(snapshot.Bytes), data);
        if (loaded.ComputeStateHash() != snapshot.Hash)
        {
            return $"hash differs right after loading (tick {snapshot.Tick})";
        }

        using (var again = new MemoryStream())
        {
            SaveGame.Save(loaded, again);
            if (!again.ToArray().AsSpan().SequenceEqual(snapshot.Bytes))
            {
                return $"saving the loaded game gives a different file ({again.Length} vs {snapshot.Bytes.Length} bytes)";
            }
        }

        // The commands issued after the save, except those already pending inside it.
        int next = 0;
        while (next < log.Count && log[next].Tick < snapshot.Tick)
        {
            next++;
        }

        next += snapshot.Pending;
        while (loaded.Clock.Tick < snapshot.LaterTick)
        {
            while (next < log.Count && log[next].Tick == loaded.Clock.Tick)
            {
                loaded.Commands.Enqueue(log[next].Command);
                next++;
            }

            loaded.Tick();
            loaded.Events.Clear();
        }

        return loaded.ComputeStateHash() == snapshot.LaterHash ? null : string.Create(CultureInfo.InvariantCulture, $"differs a year after loading (saved at tick {snapshot.Tick})");
    }

    private static void ReferenceSaves(GameData data, List<string> lines)
    {
        string? root = Path.GetDirectoryName(Path.GetDirectoryName(CampaignOptions.OutputDirectory()));
        string folder = Path.Combine(root ?? ".", "src", "Sim.Tests", "saves");
        foreach (string path in Directory.EnumerateFiles(folder, "v*.b2save").Order(StringComparer.Ordinal))
        {
            try
            {
                Simulation simulation;
                using (FileStream stream = File.OpenRead(path))
                {
                    simulation = SaveGame.Load(stream, data);
                }

                int before = simulation.Villagers.Store.Slots.Count;
                var bot = new ReferenceBot();
                for (int i = 0; i < 3 * VillageRun.TicksPerYear; i++)
                {
                    bot.Update(simulation);
                    simulation.Tick();
                    simulation.Events.Clear();
                }

                using var resaved = new MemoryStream();
                SaveGame.Save(simulation, resaved);
                resaved.Position = 0;
                bool same = SaveGame.Load(resaved, data).ComputeStateHash() == simulation.ComputeStateHash();
                lines.Add($"reference {Path.GetFileName(path)}: ok, {before} -> {simulation.Villagers.Store.Slots.Count} people after 3 years, resave {(same ? "matches" : "DIFFERS")}");
            }
            catch (Exception e)
            {
                lines.Add($"reference {Path.GetFileName(path)}: FAILED {e.ToString().ReplaceLineEndings(" | ")}");
            }
        }
    }
}

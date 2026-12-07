using Banished2.Sim.Villagers;
using Banished2.Sim.World;

namespace Banished2.Sim.Tests.Campaign;

/// <summary>
/// Who stands still, and why (finding F-001). Checked every tick: a "replan loop" is
/// a plan thrown away and made again twenty ticks running; "walking without moving"
/// is a villager on the same spot of a walk for a whole day. Same settings as the
/// matrix. Written to out/campaign/stuck.txt.
/// </summary>
internal static class Stuck
{
    private const int LoopTicks = 20;
    private const int StillTicks = 100;

    private sealed class Watch
    {
        public long Birth;
        public int Cell;
        public int Progress;
        public int Still;
        public int Replans;
        public int SampleCell;
        public int SampleProgress;
        public int MovedTicks;
        public bool SampleWalking;
        public SortedSet<ActionType> Between = [];
    }

    public static void Run(Action<string> log)
    {
        var specs = new List<VillageSpec>();
        foreach (string difficulty in CampaignOptions.List("B2_DIFF", "easy,medium,hard"))
        {
            foreach (string climate in CampaignOptions.List("B2_CLIMATE", "mild,fair,harsh"))
            {
                foreach (ulong seed in CampaignOptions.Seeds("B2_SEEDS", "101-106"))
                {
                    specs.Add(new VillageSpec(
                        difficulty, Enum.Parse<BotSkill>(CampaignOptions.List("B2_SKILL", "Expert")[0]), climate, TerrainStyle.Valleys,
                        256, CampaignOptions.Get("B2_DIS", "0") == "1", true, seed, CampaignOptions.Int("B2_YEARS", 12),
                        CampaignOptions.List("B2_STRATEGY", "ref")[0]));
                }
            }
        }

        var kinds = new SortedDictionary<string, int>();
        var examples = new List<string>();
        object gate = new();
        Parallel.ForEach(specs, CampaignOptions.Parallelism, spec =>
        {
            var watches = new Dictionary<int, Watch>();
            var run = new VillageRun
            {
                Observer = (simulation, tick) =>
                {
                    VillagerStore store = simulation.Villagers.Store;
                    for (int v = 0; v < store.Slots.HighWater; v++)
                    {
                        if (!store.Slots.IsAlive(v))
                        {
                            continue;
                        }

                        if (!watches.TryGetValue(v, out Watch? watch) || watch.Birth != store.BirthTick[v])
                        {
                            watches[v] = watch = new Watch { Birth = store.BirthTick[v] };
                        }

                        bool replanned = store.ActionCount[v] > 0 && store.NextDecisionTick[v] == simulation.Clock.Tick;
                        watch.Replans = replanned ? watch.Replans + 1 : 0;
                        bool still = store.FrontKind(v) == ActionType.MoveTo && watch.Cell == store.FromCell[v] && watch.Progress == store.Progress[v];
                        watch.Still = still ? watch.Still + 1 : 0;
                        watch.MovedTicks += watch.Cell == store.FromCell[v] && watch.Progress == store.Progress[v] ? 0 : 1;
                        watch.Cell = store.FromCell[v];
                        watch.Progress = store.Progress[v];

                        // What the matrix counts as a standstill (walking, on the same spot, at two
                        // looks a day apart), split by what the villager did in between.
                        watch.Between.Add(store.FrontKind(v));
                        if (tick % StillTicks == 0)
                        {
                            bool walking = store.FrontKind(v) == ActionType.MoveTo;
                            if (walking && watch.SampleWalking && watch.SampleCell == watch.Cell && watch.SampleProgress == watch.Progress)
                            {
                                string seen = watch.MovedTicks > 0
                                    ? "matrix standstill: walked and was at the same spot again"
                                    : $"matrix standstill: did not move, did {string.Join('+', watch.Between)}";
                                lock (gate)
                                {
                                    kinds[seen] = kinds.GetValueOrDefault(seen) + 1;
                                }
                            }

                            (watch.SampleCell, watch.SampleProgress, watch.MovedTicks, watch.SampleWalking) = (watch.Cell, watch.Progress, 0, walking);
                            watch.Between.Clear();
                        }

                        string? what = watch.Replans == LoopTicks ? "replan loop" : watch.Still == StillTicks ? "walking without moving" : null;
                        if (what is null)
                        {
                            continue;
                        }

                        string kind = $"{what}: {store.FrontKind(v)}>{store.LastKind(v)}, path {(store.PathLength[v] == 0 ? "none" : "set")}";
                        string detail = $"{spec} tick {tick} #{v} age {simulation.Villagers.AgeOf(v)} {store.Profession[v]} cell {store.FromCell[v]} to {store.ToCell[v]} progress {store.Progress[v]}/{store.StepCost[v]} full {store.Fullness[v]} warmth {store.Warmth[v]} home {simulation.Villagers.HomeOf(v)} next {store.NextDecisionTick[v]}";
                        lock (gate)
                        {
                            kinds[kind] = kinds.GetValueOrDefault(kind) + 1;
                            if (examples.Count(e => e.StartsWith(kind, StringComparison.Ordinal)) < 4)
                            {
                                examples.Add(kind + " | " + detail);
                            }
                        }
                    }
                },
            };
            run.Play(Matrix.Data(), spec);
        });

        var lines = new List<string> { $"{specs.Count} villages" };
        lines.AddRange(kinds.Select(k => $"{k.Value,6} {k.Key}"));
        examples.Sort(StringComparer.Ordinal);
        lines.AddRange(examples);
        string path = Path.Combine(CampaignOptions.OutputDirectory(), CampaignOptions.Get("B2_NAME", "stuck") + ".txt");
        File.WriteAllLines(path, lines);
        log($"stuck: {path}");
        foreach (string line in lines)
        {
            log(line);
        }
    }
}

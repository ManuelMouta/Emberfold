using Emberfold.Sim.Villagers;

namespace Emberfold.Sim.Tests.Campaign;

/// <summary>
/// Plays a real save forward (B2_SAVE=path, B2_DAYS=n) and watches every villager tick by tick:
/// who is cold and stands still, who dies of cold or hunger and what they were doing
/// the tick before. Written to out/campaign/savewatch.txt. No bot: the village is left alone.
/// </summary>
internal static class SaveWatch
{
    private const int StillTicks = 60;

    private sealed class Watch
    {
        public long Birth;
        public bool Known;
        public int Cell;
        public int Progress;
        public int Still;
        public bool Reported;
        public string Last = string.Empty;
    }

    public static void Run(Action<string> log)
    {
        string path = CampaignOptions.Get("B2_SAVE", string.Empty);
        int days = CampaignOptions.Int("B2_DAYS", 360);
        var lines = new List<string>();
        using var stream = File.OpenRead(path);
        Simulation simulation = SaveGame.Load(stream, Matrix.Data());
        VillagerStore store = simulation.Villagers.Store;
        var needs = simulation.Data.Config.Needs;
        lines.Add($"start tick {simulation.Clock.Tick}, warmth max {needs.MaxWarmth} cold {needs.ColdAt} freezing {needs.FreezingAt}");
        lines.Add(Census(simulation, "start"));
        var buildings = simulation.Buildings;
        for (int b = 0; b < buildings.Slots.HighWater; b++)
        {
            if (buildings.Slots.IsAlive(b))
            {
                lines.Add($"  building {b} {buildings.DefOf(b).Id} {buildings.StateOf(b)} residents {simulation.Villagers.ResidentsOf(b)}/{buildings.DefOf(b).HousingCapacity} stored {buildings.StoredWeight(b)}");
            }
        }

        for (int r = 0; r < simulation.Data.Resources.Count; r++)
        {
            if (simulation.Data.Resources[r].Category == Emberfold.Sim.Data.ResourceCategory.Fuel)
            {
                int total = 0;
                for (int b = 0; b < buildings.Slots.HighWater; b++)
                {
                    total += buildings.Slots.IsAlive(b) ? buildings.AmountOf(b, r) : 0;
                }

                lines.Add($"  fuel {simulation.Data.Resources[r].Id}: {total} in all buildings");
            }
        }

        var watches = new Dictionary<int, Watch>();
        int deaths = 0;
        int ticks = days * 100;
        for (int i = 0; i < ticks; i++)
        {
            simulation.Tick();
            long now = simulation.Clock.Tick;
            for (int v = 0; v < store.Slots.HighWater; v++)
            {
                if (!watches.TryGetValue(v, out Watch? w))
                {
                    watches[v] = w = new Watch();
                }

                bool alive = store.Slots.IsAlive(v) && (!w.Known || w.Birth == store.BirthTick[v]);
                if (!alive)
                {
                    if (w.Known)
                    {
                        if (w.Last.Contains("DEADCHECK", StringComparison.Ordinal) || true)
                        {
                            lines.Add($"DEATH day {i / 100} tick {now}: last state before: {w.Last}");
                        }

                        deaths++;
                    }

                    watches[v] = store.Slots.IsAlive(v) ? new Watch { Birth = store.BirthTick[v], Known = true } : new Watch();
                    continue;
                }

                w.Birth = store.BirthTick[v];
                w.Known = true;
                bool cold = store.Warmth[v] < needs.ColdAt;
                bool moved = w.Cell != store.FromCell[v] || w.Progress != store.Progress[v];
                w.Still = !moved && cold ? w.Still + 1 : 0;
                w.Cell = store.FromCell[v];
                w.Progress = store.Progress[v];
                if (store.Warmth[v] < needs.ColdAt || store.Fullness[v] < needs.StarvingAt)
                {
                    w.Last = Describe(simulation, v, now);
                }

                if (w.Still == StillTicks && !w.Reported)
                {
                    w.Reported = true;
                    lines.Add($"STILL-COLD day {i / 100} tick {now}: {Describe(simulation, v, now)}");
                }

                if (w.Still == 0)
                {
                    w.Reported = false;
                }
            }

            if (i % (100 * 30) == 0)
            {
                lines.Add(Census(simulation, $"day {i / 100}"));
            }
        }

        lines.Add($"deaths in {days} days: {deaths}");
        string file = Path.Combine(CampaignOptions.OutputDirectory(), CampaignOptions.Get("B2_NAME", "savewatch") + ".txt");
        File.WriteAllLines(file, lines);
        foreach (string line in lines)
        {
            log(line);
        }
    }

    private static string Census(Simulation simulation, string label)
    {
        VillagerStore store = simulation.Villagers.Store;
        var needs = simulation.Data.Config.Needs;
        int alive = 0, cold = 0, freezing = 0, hungry = 0, idleCold = 0, homeless = 0;
        for (int v = 0; v < store.Slots.HighWater; v++)
        {
            if (!store.Slots.IsAlive(v))
            {
                continue;
            }

            alive++;
            cold += store.Warmth[v] < needs.ColdAt ? 1 : 0;
            freezing += store.Warmth[v] <= needs.FreezingAt ? 1 : 0;
            hungry += store.Fullness[v] < needs.StarvingAt ? 1 : 0;
            idleCold += store.Warmth[v] < needs.ColdAt && store.ActionCount[v] == 0 ? 1 : 0;
            homeless += simulation.Villagers.HomeOf(v) < 0 ? 1 : 0;
        }

        return $"{label}: alive {alive}, cold {cold}, freezing {freezing}, starving {hungry}, cold-without-plan {idleCold}, homeless {homeless}";
    }

    private static string Describe(Simulation simulation, int v, long now)
    {
        VillagerStore store = simulation.Villagers.Store;
        return $"#{v} age {simulation.Villagers.AgeOf(v)} {store.Profession[v]} front {store.FrontKind(v)} last {store.LastKind(v)} actions {store.ActionCount[v]} path {store.PathLength[v]} cell {store.FromCell[v]}->{store.ToCell[v]} progress {store.Progress[v]}/{store.StepCost[v]} full {store.Fullness[v]} warmth {store.Warmth[v]} health {store.Health[v]} home {simulation.Villagers.HomeOf(v)} next {store.NextDecisionTick[v] - now}";
    }
}

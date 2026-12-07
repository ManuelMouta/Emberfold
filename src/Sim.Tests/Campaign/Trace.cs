using System.Globalization;
using Banished2.Sim.Buildings;
using Banished2.Sim.Data;
using Banished2.Sim.Villagers;
using Banished2.Sim.World;

namespace Banished2.Sim.Tests.Campaign;

/// <summary>
/// One village under a magnifying glass (same settings as the matrix, first value of
/// each): a line a month, and, at the years in B2_AT ("11.48,11.5"), where the food is
/// and what every hungry or freezing villager is doing. Written to out/campaign.
/// </summary>
internal static class Trace
{
    public static void Run(Action<string> log)
    {
        var spec = new VillageSpec(
            CampaignOptions.List("B2_DIFF", "easy")[0],
            Enum.Parse<BotSkill>(CampaignOptions.List("B2_SKILL", "Expert")[0]),
            CampaignOptions.List("B2_CLIMATE", "fair")[0],
            Enum.Parse<TerrainStyle>(CampaignOptions.List("B2_STYLE", "Valleys")[0], ignoreCase: true),
            CampaignOptions.Int("B2_SIZE", 256),
            CampaignOptions.Get("B2_DIS", "0") == "1",
            CampaignOptions.Get("B2_PER", "1") == "1",
            CampaignOptions.Seeds("B2_SEEDS", "101")[0],
            CampaignOptions.Int("B2_YEARS", 12),
            CampaignOptions.List("B2_STRATEGY", "ref")[0]);
        int[] dumps = CampaignOptions.List("B2_AT", "")
            .Select(y => (int)(double.Parse(y, CultureInfo.InvariantCulture) * VillageRun.TicksPerYear)).ToArray();
        var lines = new List<string> { spec.ToString() };
        var where = new Dictionary<int, (int, int, long)>();
        int watched = CampaignOptions.Int("B2_WATCH", -1);
        int every = CampaignOptions.Int("B2_EVERY", 100);
        int[] window = CampaignOptions.List("B2_WINDOW", "0,0")
            .Select(y => (int)(double.Parse(y, CultureInfo.InvariantCulture) * VillageRun.TicksPerYear)).ToArray();
        int starved = 0, cold = 0, disease = 0, old = 0, born = 0;
        var run = new VillageRun
        {
            Observer = (simulation, i) =>
            {
                foreach (SimEvent e in simulation.Events.Pending)
                {
                    born += e.Type == SimEventType.VillagerBorn ? 1 : 0;
                    if (e.Type == SimEventType.VillagerDied)
                    {
                        starved += e.B == (int)DeathCause.Starvation ? 1 : 0;
                        cold += e.B == (int)DeathCause.Cold ? 1 : 0;
                        disease += e.B == (int)DeathCause.Disease ? 1 : 0;
                        old += e.B == (int)DeathCause.OldAge ? 1 : 0;
                    }
                }

                if (i % 3000 == 2999)
                {
                    lines.Add(Month(simulation, i) + $" | born {born} starved {starved} cold {cold} disease {disease} old {old}");
                    born = starved = cold = disease = old = 0;
                }

                // B2_WATCH=-2: every villager that has not moved for a day although walking.
                if (watched == -2 && i % 100 == 99)
                {
                    VillagerStore store = simulation.Villagers.Store;
                    for (int v = 0; v < store.Slots.HighWater; v++)
                    {
                        (int, int, long) now = store.Slots.IsAlive(v) && store.FrontKind(v) == ActionType.MoveTo
                            ? (store.FromCell[v], store.Progress[v], store.BirthTick[v]) : default;
                        if (now != default && where.TryGetValue(v, out (int, int, long) was) && was == now && lines.Count < 4000)
                        {
                            lines.Add(Villager(simulation, v, i));
                        }

                        where[v] = now;
                    }
                }

                // B2_WATCH=villager slot, every B2_EVERY ticks between the two years of B2_WINDOW.
                if (watched >= 0 && i % every == 0 && i >= window[0] && i <= window[^1])
                {
                    lines.Add(Villager(simulation, watched, i));
                }

                if (Array.IndexOf(dumps, i) >= 0)
                {
                    Dump(simulation, i, lines);
                }
            },
        };
        run.Play(Matrix.Data(), spec);
        string path = Path.Combine(CampaignOptions.OutputDirectory(), CampaignOptions.Get("B2_NAME", "trace") + ".txt");
        File.WriteAllLines(path, lines);
        log($"trace: {path}");
    }

    private static string Villager(Simulation simulation, int v, int tick)
    {
        VillagerStore store = simulation.Villagers.Store;
        if (!store.Slots.IsAlive(v))
        {
            return $"t{tick} #{v} not alive";
        }

        int width = simulation.Grid.Width;
        int front = store.FrontIndex(v);
        int home = simulation.Villagers.HomeOf(v);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"t{tick} y{tick / (double)VillageRun.TicksPerYear:0.000} temp {simulation.Climate.TemperatureC:0} #{v} age {simulation.Villagers.AgeOf(v)} {store.Profession[v]} {store.FromCell[v] % width},{store.FromCell[v] / width}->{store.ToCell[v] % width},{store.ToCell[v] / width} step {store.Progress[v]}/{store.StepCost[v]} path {store.PathIndex[v]}/{store.PathLength[v]} plan {store.FrontKind(v)}>{store.NextKind(v)}>{store.LastKind(v)}({store.ActionCount[v]}) data1 {(store.ActionCount[v] == 0 ? 0 : store.ActionData1[front])} target {(store.ActionCount[v] == 0 ? -1 : store.ActionTarget[front])} nextDecision {store.NextDecisionTick[v]} full {store.Fullness[v]} warmth {store.Warmth[v]} health {store.Health[v]} happy {store.Happiness[v]} disease {store.Disease[v]} home {home} {(home < 0 ? "" : $"at {simulation.Buildings.RectOf(home).X},{simulation.Buildings.RectOf(home).Y} food {simulation.Buildings.AmountOfCategory(home, ResourceCategory.Food)} fuel {simulation.Buildings.AmountOfCategory(home, ResourceCategory.Fuel)}")} carry {store.CarryAmount[v]}");
    }

    private static string Month(Simulation simulation, int tick)
    {
        VillagerStore store = simulation.Villagers.Store;
        BuildingStore buildings = simulation.Buildings;
        int farmers = 0, labourers = 0, children = 0, retired = 0;
        for (int v = 0; v < store.Slots.HighWater; v++)
        {
            if (!store.Slots.IsAlive(v))
            {
                continue;
            }

            int age = simulation.Villagers.AgeOf(v);
            children += age < simulation.Data.Config.Population.AdultAge ? 1 : 0;
            retired += age >= simulation.Data.Config.Population.RetireAge ? 1 : 0;
            farmers += store.Profession[v] == Profession.Farmer ? 1 : 0;
            labourers += store.Profession[v] == Profession.Laborer ? 1 : 0;
        }

        int food = 0, atHome = 0, fields = 0, cells = 0, houses = 0;
        long fertility = 0;
        for (int b = 0; b < buildings.Slots.HighWater; b++)
        {
            if (!buildings.Slots.IsAlive(b) || !buildings.IsComplete(b))
            {
                continue;
            }

            int here = buildings.AmountOfCategory(b, ResourceCategory.Food);
            food += here;
            atHome += buildings.DefOf(b).IsHouse ? here : 0;
            houses += buildings.DefOf(b).IsHouse ? 1 : 0;
            if (buildings.DefOf(b).IsField)
            {
                fields++;
                (int x, int y, int width, int height) = buildings.RectOf(b);
                for (int fy = y; fy < y + height; fy++)
                {
                    for (int fx = x; fx < x + width; fx++)
                    {
                        fertility += simulation.Grid.Fertility[simulation.Grid.Index(fx, fy)];
                        cells++;
                    }
                }
            }
        }

        return string.Create(
            CultureInfo.InvariantCulture,
            $"y{(tick + 1) / (double)VillageRun.TicksPerYear,5:0.00} people {store.Slots.Count,3} (children {children} retired {retired} farmers {farmers} labourers {labourers}) food {food,6} (homes {atHome}) firewood {buildings.TotalStock(simulation.Data.Resource("firewood").Index),5} tools {buildings.TotalStock(simulation.Data.Resource("tool").Index)} houses {houses} fields {fields} soil {(cells == 0 ? 0 : fertility / cells)}");
    }

    private static void Dump(Simulation simulation, int tick, List<string> lines)
    {
        BuildingStore buildings = simulation.Buildings;
        lines.Add($"--- dump at y{tick / (double)VillageRun.TicksPerYear:0.00}");
        for (int b = 0; b < buildings.Slots.HighWater; b++)
        {
            if (buildings.Slots.IsAlive(b) && !buildings.DefOf(b).IsHouse && buildings.AmountOfCategory(b, ResourceCategory.Food) > 0)
            {
                (int x, int y, _, _) = buildings.RectOf(b);
                lines.Add($"  food {buildings.AmountOfCategory(b, ResourceCategory.Food)} in {buildings.DefOf(b).Id} at {x},{y}");
            }
        }

        VillagerStore store = simulation.Villagers.Store;
        int width = simulation.Grid.Width;
        for (int v = 0; v < store.Slots.HighWater; v++)
        {
            if (!store.Slots.IsAlive(v) || (store.Fullness[v] >= 300 && store.Warmth[v] >= simulation.Data.Config.Needs.FreezingAt))
            {
                continue;
            }

            int home = simulation.Villagers.HomeOf(v);
            lines.Add($"  #{v} age {simulation.Villagers.AgeOf(v)} {store.Profession[v]} at {store.FromCell[v] % width},{store.FromCell[v] / width} full {store.Fullness[v]} warmth {store.Warmth[v]} health {store.Health[v]} plan {store.FrontKind(v)}>{store.NextKind(v)}>{store.LastKind(v)} actions {store.ActionCount[v]} home {home} homeFood {(home < 0 ? -1 : buildings.AmountOfCategory(home, ResourceCategory.Food))} carry {store.CarryAmount[v]}x{store.CarryResource[v]} disease {store.Disease[v]}");
        }
    }
}

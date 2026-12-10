using Emberfold.Sim.Data;
using Emberfold.Sim.Villagers;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Tests;

public class SnowTests
{
    private static int TicksToWalk(float snow)
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        simulation.Climate.SnowDepth = snow;
        int villager = Scenario.Villager(simulation, 10, 10);
        simulation.Villagers.Store.Enqueue(villager, ActionType.MoveTo, simulation.Grid.Index(30, 10), 0);
        int ticks = 0;
        while (simulation.Villagers.Store.ActionCount[villager] > 0 && ticks < 5000)
        {
            simulation.Climate.SnowDepth = snow; // the weather would melt it in the mild spring
            simulation.Tick();
            ticks++;
        }

        return ticks;
    }

    [Fact]
    public void DeepSnowSlowsWalking()
    {
        int clear = TicksToWalk(0f);
        int deep = TicksToWalk(1f);
        int percent = TestWorld.Data.Config.Villagers.SnowSlowdownPercent;
        Assert.InRange(deep, clear * (100 + percent) / 100 - 2, clear * (100 + percent) / 100 + 2);
    }

    [Fact]
    public void SnowStopsBerryPicking()
    {
        Simulation simulation = Scenario.Flat();
        BuildingDef hut = simulation.Data.Building("gatherers_hut");
        simulation.Buildings.Add(hut, 30, 30, hut.Width, hut.Height);
        BuildingDef barn = simulation.Data.Building("storage_barn");
        simulation.Buildings.Add(barn, 10, 10, barn.Width, barn.Height);
        simulation.Grid.SetFeature(34, 40, FeatureKind.BerryBush, 100);
        Scenario.Villager(simulation, 25, 30);
        Scenario.NoBuilders(simulation);
        for (int i = 0; i < 1500; i++)
        {
            simulation.Climate.SnowDepth = 0.5f;
            simulation.Tick();
        }

        Assert.Equal(100, simulation.Grid.FeatureData[simulation.Grid.Index(34, 40)]);
    }
}

public class ForesterTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private const int TicksPerYear = 100 * 30 * 12;

    private static int TreesAround(Simulation simulation, int cx, int cy, int radius)
    {
        int trees = 0;
        for (int y = cy - radius; y <= cy + radius; y++)
        {
            for (int x = cx - radius; x <= cx + radius; x++)
            {
                if (simulation.Grid.InBounds(x, y) && ((x - cx) * (x - cx)) + ((y - cy) * (y - cy)) <= radius * radius
                    && Features.IsTree(simulation.Grid.FeatureAt(x, y)))
                {
                    trees++;
                }
            }
        }

        return trees;
    }

    [Fact]
    public void ForestersKeepTheForestWhileLogsKeepComing()
    {
        Simulation simulation = Scenario.Flat(size: 96, climate: "fair");
        BuildingDef lodge = simulation.Data.Building("forester_lodge");
        simulation.Buildings.Add(lodge, 46, 46, lodge.Width, lodge.Height);
        int pile = Scenario.Stockpile(simulation, 40, 40, 4, 4);
        for (int y = 20; y < 80; y += 3)
        {
            for (int x = 20; x < 80; x += 3)
            {
                if (simulation.Buildings.Occupancy[simulation.Grid.Index(x, y)] == 0 && (x < 38 || x > 54 || y < 38 || y > 54))
                {
                    Scenario.Tree(simulation, x, y, 180);
                }
            }
        }

        int treesBefore = TreesAround(simulation, 48, 48, 30);
        BuildingDef house = simulation.Data.Building("wooden_house");
        simulation.Buildings.Add(house, 40, 56, house.Width, house.Height);
        int cart = simulation.Buildings.BuildingAt(simulation.Grid.Index(2, 93));
        simulation.Buildings.Deposit(cart, simulation.Data.Resource("firewood").Index, 400);
        int family = simulation.Villagers.NewFamily();
        for (int i = 0; i < 2; i++)
        {
            int villager = simulation.Villagers.Spawn(0, simulation.Grid.Index(44 + i, 52), 0, family).Slot;
            simulation.Villagers.Store.ToolWear[villager] = 1_000_000;
        }

        Scenario.NoBuilders(simulation);
        int logsPerYear = 0;
        int lastLogs = 0;
        for (int year = 0; year < 5; year++)
        {
            simulation.Run(TicksPerYear);
            simulation.Events.Clear();
            int logs = simulation.Buildings.TotalStock(simulation.Data.Resource("log").Index); // the pile fills up; the cart takes the rest
            logsPerYear = logs - lastLogs;
            lastLogs = logs;
            output.WriteLine($"year {year + 1}: logs {logs} (+{logsPerYear}), trees {TreesAround(simulation, 48, 48, 30)}, foresters {simulation.Villagers.Store.CountWith(Profession.Forester)}, alive {simulation.Villagers.Store.Slots.Count}");
        }

        int treesAfter = TreesAround(simulation, 48, 48, 30);
        Assert.True(logsPerYear > 40, $"logs in the fifth year: {logsPerYear}");
        Assert.True(treesAfter * 10 >= treesBefore * 7, $"trees {treesBefore} -> {treesAfter}");
        Assert.Equal(2, simulation.Villagers.Store.CountWith(Profession.Forester));
    }
}

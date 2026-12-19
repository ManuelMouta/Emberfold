using Emberfold.Sim.Buildings;
using Emberfold.Sim.Data;
using Emberfold.Sim.Navigation;
using Emberfold.Sim.Villagers;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Tests;

/// <summary>Small hand-made worlds where every number can be predicted.</summary>
internal static class Scenario
{
    /// <summary>
    /// A flat, mild world. Unless <paramref name="pantry"/> is false, a
    /// settlers' cart full of berries stands in a corner so that villagers can
    /// eat during long tests.
    /// </summary>
    public static Simulation Flat(int size = 64, bool pantry = true, string climate = "mild", bool disasters = false, bool perishable = false)
    {
        var grid = new WorldGrid(size, size);
        Array.Fill(grid.Fertility, (byte)50);
        Simulation simulation = Simulation.CreateEmpty(TestWorld.Data, grid, climate, disasters, perishable);
        if (pantry)
        {
            BuildingDef cart = simulation.Data.Building(GameData.SettlersCartId);
            int slot = simulation.Buildings.Add(cart, 1, size - cart.Height - 1, cart.Width, cart.Height).Slot;
            simulation.Buildings.Deposit(slot, simulation.Data.Resource("berries").Index, 20_000);
        }

        return simulation;
    }

    public static void Tree(Simulation simulation, int x, int y, byte growth = 200) =>
        simulation.Grid.SetFeature(x, y, FeatureKind.Conifer, growth);

    public static int Stockpile(Simulation simulation, int x, int y, int width = 4, int height = 4)
    {
        simulation.Commands.Enqueue(new PlaceBuildingCommand(GameData.StockpileId, x, y, width, height));
        simulation.Tick();
        int cell = simulation.Grid.Index(x, y);
        int slot = simulation.Buildings.BuildingAt(cell);
        Assert.True(slot >= 0, "The stockpile should have been placed.");
        return slot;
    }

    /// <summary>A villager with a tool (so work goes at full speed) unless <paramref name="tool"/> is false.</summary>
    public static int Villager(Simulation simulation, int x, int y, bool tool = true)
    {
        int slot = simulation.Villagers.Spawn(0, simulation.Grid.Index(x, y), simulation.Clock.Tick).Slot;
        simulation.Villagers.Store.ToolWear[slot] = tool ? simulation.Data.Config.Villagers.ToolDurabilityTicks : 0;
        return slot;
    }

    /// <summary>No builders, so that every villager is free for workplaces.</summary>
    public static void NoBuilders(Simulation simulation)
    {
        simulation.Commands.Enqueue(new SetProfessionCommand(Profession.Builder, 0));
        simulation.Tick();
    }

    public static int Logs(Simulation simulation, int building) =>
        simulation.Buildings.AmountOf(building, simulation.Data.Resource("log").Index);

    /// <summary>Runs until every task is done and every villager is empty-handed and idle.</summary>
    public static void RunUntilIdle(Simulation simulation, int maxTicks)
    {
        for (int i = 0; i < maxTicks; i++)
        {
            simulation.Tick();
            if (simulation.Tasks.Slots.Count == 0 && AllIdle(simulation))
            {
                return;
            }
        }

        Assert.Fail($"Not finished after {maxTicks} ticks.");
    }

    private static bool AllIdle(Simulation simulation)
    {
        VillagerStore store = simulation.Villagers.Store;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            if (store.Slots.IsAlive(slot) && (store.ActionCount[slot] > 0 || store.CarryAmount[slot] > 0))
            {
                return false;
            }
        }

        return true;
    }
}

public class LabourerTests
{
    [Fact]
    public void OneVillagerChopsTenTreesIntoTwentyLogs()
    {
        Simulation simulation = Scenario.Flat();
        int pile = Scenario.Stockpile(simulation, 10, 10);
        for (int i = 0; i < 10; i++)
        {
            Scenario.Tree(simulation, 20 + i, 30);
        }

        Scenario.Villager(simulation, 12, 12);
        simulation.Commands.Enqueue(new MarkGatherCommand(20, 30, 29, 30));
        Scenario.RunUntilIdle(simulation, 20_000);

        Assert.Equal(20, Scenario.Logs(simulation, pile));
        Assert.Equal(0, simulation.Tasks.Slots.Count);
        for (int i = 0; i < 10; i++)
        {
            // (Saplings may have seeded elsewhere meanwhile: the forest is alive.)
            Assert.Equal(FeatureKind.None, simulation.Grid.FeatureAt(20 + i, 30));
        }
    }

    [Fact]
    public void WalkingOneCellOfOpenGroundTakesTicksPerCell()
    {
        Simulation simulation = Scenario.Flat();
        int villager = Scenario.Villager(simulation, 10, 10);
        VillagerStore store = simulation.Villagers.Store;
        store.Enqueue(villager, ActionType.MoveTo, simulation.Grid.Index(30, 10), 0);

        int ticksPerCell = simulation.Data.Config.Villagers.TicksPerCell;
        simulation.Run((20 * ticksPerCell) - 1);
        Assert.NotEqual(simulation.Grid.Index(30, 10), store.FromCell[villager]);
        simulation.Run(1);
        Assert.Equal(simulation.Grid.Index(30, 10), store.FromCell[villager]);
        Assert.Equal(0, store.ActionCount[villager]);
    }

    [Fact]
    public void ForestSlowsWalking()
    {
        Simulation open = Scenario.Flat();
        Simulation forest = Scenario.Flat();

        // A band of forest across the whole map: there is no way round it.
        for (int y = 0; y < 64; y++)
        {
            for (int x = 15; x < 26; x++)
            {
                Scenario.Tree(forest, x, y);
            }
        }

        int ticksOpen = TicksToWalk(open);
        int ticksForest = TicksToWalk(forest);
        Assert.True(ticksForest > ticksOpen * 1.25, $"open {ticksOpen}, forest {ticksForest}");

        static int TicksToWalk(Simulation simulation)
        {
            int villager = Scenario.Villager(simulation, 10, 10);
            simulation.Villagers.Store.Enqueue(villager, ActionType.MoveTo, simulation.Grid.Index(30, 10), 0);
            for (int tick = 1; tick < 2000; tick++)
            {
                simulation.Tick();
                if (simulation.Villagers.Store.ActionCount[villager] == 0)
                {
                    return tick;
                }
            }

            return int.MaxValue;
        }
    }

    [Fact]
    public void StoneIsCarriedWithinTheWeightLimit()
    {
        Simulation simulation = Scenario.Flat();
        int pile = Scenario.Stockpile(simulation, 10, 10);
        simulation.Grid.SetFeature(20, 20, FeatureKind.IronOre, 5); // 5 x 25 = 125 > 100: two trips
        simulation.Grid.SetFeature(22, 20, FeatureKind.Stone, 6);   // 6 x 15 = 90: one trip
        Scenario.Villager(simulation, 12, 12);
        simulation.Commands.Enqueue(new MarkGatherCommand(18, 18, 24, 22));
        Scenario.RunUntilIdle(simulation, 20_000);

        Assert.Equal(5, simulation.Buildings.AmountOf(pile, simulation.Data.Resource("iron").Index));
        Assert.Equal(6, simulation.Buildings.AmountOf(pile, simulation.Data.Resource("stone").Index));
        Assert.Equal(FeatureKind.None, simulation.Grid.FeatureAt(20, 20));
    }

    [Fact]
    public void SeveralVillagersShareTheWorkWithoutDoubleBooking()
    {
        Simulation simulation = Scenario.Flat();
        int pile = Scenario.Stockpile(simulation, 30, 30);
        for (int i = 0; i < 30; i++)
        {
            Scenario.Tree(simulation, 10 + (i % 10), 10 + (i / 10));
        }

        for (int v = 0; v < 5; v++)
        {
            Scenario.Villager(simulation, 30 + v, 28);
        }

        simulation.Commands.Enqueue(new MarkGatherCommand(0, 0, 63, 63));
        Scenario.RunUntilIdle(simulation, 20_000);

        Assert.Equal(60, Scenario.Logs(simulation, pile));
    }

    [Fact]
    public void UnreachableTasksAreLeftOpenAndNotReserved()
    {
        Simulation simulation = Scenario.Flat(pantry: false); // needs play no part here
        for (int y = 0; y < 64; y++)
        {
            simulation.Grid.Terrain[simulation.Grid.Index(40, y)] = (byte)TerrainType.Water;
        }

        simulation.Navigation.InvalidateRegions();
        Scenario.Stockpile(simulation, 10, 10);
        Scenario.Tree(simulation, 50, 20);
        int villager = Scenario.Villager(simulation, 12, 12);
        simulation.Commands.Enqueue(new MarkGatherCommand(50, 20, 50, 20));
        simulation.Run(1000); // (well before the villager gets hungry)

        Assert.Equal(1, simulation.Tasks.Slots.Count);
        Assert.Equal(-1, simulation.Tasks.ReservedBy(0));
        Assert.Equal(Activity.Idle, simulation.Villagers.ActivityOf(villager));
        Assert.Equal(FeatureKind.Conifer, simulation.Grid.FeatureAt(50, 20));
    }

    [Fact]
    public void FreshTasksFarAwayWaitUntilTheyAreOld()
    {
        Simulation simulation = Scenario.Flat(128, pantry: false);
        Scenario.Stockpile(simulation, 2, 2);
        Scenario.Tree(simulation, 120, 120);
        int villager = Scenario.Villager(simulation, 4, 4);
        simulation.Commands.Enqueue(new MarkGatherCommand(120, 120, 120, 120));

        simulation.Run(200);
        Assert.Equal(Activity.Idle, simulation.Villagers.ActivityOf(villager));

        // The search radius grows every day the task waits: about 164 cells away,
        // it is taken after ~21 days, then the walk takes ~2 days more.
        simulation.Run(simulation.Data.Config.Time.TicksPerDay * 15);
        Assert.Equal(Activity.Idle, simulation.Villagers.ActivityOf(villager));
        simulation.Run(simulation.Data.Config.Time.TicksPerDay * 30);
        Assert.Equal(FeatureKind.None, simulation.Grid.FeatureAt(120, 120));
    }

    [Fact]
    public void CancellingAnOrderStopsTheWork()
    {
        Simulation simulation = Scenario.Flat();
        Scenario.Stockpile(simulation, 10, 10);
        Scenario.Tree(simulation, 40, 40);
        Scenario.Villager(simulation, 12, 12);
        simulation.Commands.Enqueue(new MarkGatherCommand(40, 40, 40, 40));
        simulation.Run(100); // on the way
        simulation.Commands.Enqueue(new CancelGatherCommand(35, 35, 45, 45));
        simulation.Run(3000);

        Assert.Equal(FeatureKind.Conifer, simulation.Grid.FeatureAt(40, 40));
        Assert.Equal(0, simulation.Tasks.Slots.Count);
    }

    [Fact]
    public void MarkedTreesWaitWhenThereIsNoStorageAtAll() // task 24.1: nobody fells what nothing would take
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        Scenario.Tree(simulation, 20, 20);
        int villager = Scenario.Villager(simulation, 12, 12);
        simulation.Commands.Enqueue(new MarkGatherCommand(20, 20, 20, 20));
        simulation.Run(1000);
        Assert.Equal(FeatureKind.Conifer, simulation.Grid.FeatureAt(20, 20));
        Assert.Equal(0, simulation.Villagers.Store.CarryAmount[villager]);

        int pile = Scenario.Stockpile(simulation, 30, 30);
        Scenario.RunUntilIdle(simulation, 2000);
        Assert.Equal(2, Scenario.Logs(simulation, pile));
    }

    [Fact]
    public void TheCartTakesGoodsOnlyWhenNoStockpileCan()
    {
        Simulation simulation = Scenario.Flat();
        int cart = simulation.Buildings.BuildingAt(simulation.Grid.Index(2, 61));
        Scenario.Tree(simulation, 20, 50);
        Scenario.Villager(simulation, 12, 50);
        simulation.Commands.Enqueue(new MarkGatherCommand(20, 50, 20, 50));
        Scenario.RunUntilIdle(simulation, 3000);
        Assert.Equal(2, Scenario.Logs(simulation, cart));

        int pile = Scenario.Stockpile(simulation, 30, 30);
        Scenario.Tree(simulation, 21, 50);
        simulation.Commands.Enqueue(new MarkGatherCommand(21, 50, 21, 50));
        Scenario.RunUntilIdle(simulation, 3000);
        Assert.Equal(2, Scenario.Logs(simulation, cart));
        Assert.Equal(2, Scenario.Logs(simulation, pile));
    }
}

public class BuildingTests
{
    [Fact]
    public void PlacementRules()
    {
        Simulation simulation = Scenario.Flat();
        BuildingStore buildings = simulation.Buildings;
        BuildingDef pile = simulation.Data.Building(GameData.StockpileId);
        BuildingDef cart = simulation.Data.Building(GameData.SettlersCartId);

        simulation.Grid.Terrain[simulation.Grid.Index(5, 5)] = (byte)TerrainType.Water;
        Scenario.Tree(simulation, 20, 20);

        Assert.Equal(PlacementResult.Ok, buildings.CheckPlacement(pile, 30, 30, 3, 5));
        Assert.Equal(PlacementResult.BadSize, buildings.CheckPlacement(pile, 30, 30, 1, 5));
        Assert.Equal(PlacementResult.BadSize, buildings.CheckPlacement(pile, 30, 30, 11, 5));
        Assert.Equal(PlacementResult.OutOfMap, buildings.CheckPlacement(pile, 62, 30, 4, 4));
        Assert.Equal(PlacementResult.Water, buildings.CheckPlacement(pile, 4, 4, 3, 3));
        Assert.Equal(PlacementResult.Ok, buildings.CheckPlacement(pile, 19, 19, 3, 3)); // trees are cleared first
        Assert.Equal(PlacementResult.NotBuildable, buildings.CheckPlacement(cart, 40, 40, 3, 2));

        Scenario.Stockpile(simulation, 30, 30, 3, 5);
        Assert.Equal(PlacementResult.Occupied, buildings.CheckPlacement(pile, 32, 32, 2, 2));
    }

    [Fact]
    public void RejectedPlacementRaisesAnEvent()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        simulation.Commands.Enqueue(new PlaceBuildingCommand(GameData.StockpileId, 62, 62, 4, 4));
        simulation.Tick();

        Assert.Equal(0, simulation.Buildings.Slots.Count);
        Assert.Contains(simulation.Events.Pending.ToArray(), e => e.Type == SimEventType.PlacementRejected && e.A == (int)PlacementResult.OutOfMap);
    }

    [Fact]
    public void StorageRespectsWeightAndCategories()
    {
        Simulation simulation = Scenario.Flat();
        int pile = Scenario.Stockpile(simulation, 10, 10, 2, 2); // 4 cells x 250 = 1000
        int log = simulation.Data.Resource("log").Index;
        int berries = simulation.Data.Resource("berries").Index;

        Assert.Equal(90, simulation.Buildings.Deposit(pile, log, 200)); // 90 x 11 = 990
        Assert.Equal(0, simulation.Buildings.Deposit(pile, log, 1));
        Assert.False(simulation.Buildings.Accepts(pile, berries));
        Assert.Equal(10, simulation.Buildings.Withdraw(pile, log, 10));
        Assert.Equal(880, simulation.Buildings.StoredWeight(pile));
    }

    [Fact]
    public void NonWalkableBuildingsBlockPaths()
    {
        Simulation simulation = Scenario.Flat();
        BuildingDef cart = simulation.Data.Building(GameData.SettlersCartId);
        simulation.Buildings.Add(cart, 20, 20, 3, 2);
        Assert.Equal(NavMap.Blocked, simulation.Navigation.CostAt(simulation.Grid.Index(21, 21)));

        int access = simulation.Buildings.AccessCell(0, simulation.Grid.Index(10, 10));
        Assert.NotEqual(NavMap.Blocked, simulation.Navigation.CostAt(access));
    }

    [Fact]
    public void TreesDoNotTakeRootOnBuildings()
    {
        Simulation simulation = Scenario.Flat();
        for (int y = 0; y < 64; y++)
        {
            for (int x = 0; x < 64; x++)
            {
                bool site = x >= 20 && x < 30 && y >= 20 && y < 30;
                if (!site && (x + y) % 3 == 0)
                {
                    Scenario.Tree(simulation, x, y, 200);
                }
            }
        }

        Scenario.Stockpile(simulation, 20, 20, 10, 10);
        simulation.Run(simulation.Clock.TicksPerYear * 4);

        for (int y = 20; y < 30; y++)
        {
            for (int x = 20; x < 30; x++)
            {
                Assert.Equal(FeatureKind.None, simulation.Grid.FeatureAt(x, y));
            }
        }
    }
}

public class SettlementTests
{
    [Theory]
    [InlineData("hard", 8 + 5)] // adults + children
    [InlineData("medium", 10 + 5)]
    [InlineData("easy", 12 + 6)]
    public void SettlersArriveWithTheirCart(string difficulty, int adults)
    {
        Simulation simulation = Simulation.CreateNew(TestWorld.Data, TestWorld.Params(seed: 71, size: 128) with { DifficultyId = difficulty });

        Assert.Equal(adults, simulation.Villagers.Store.Slots.Count);
        int cart = 0;
        Assert.Equal(GameData.SettlersCartId, simulation.Buildings.DefOf(cart).Id);

        DifficultyDef def = simulation.Data.Difficulty(difficulty);
        foreach ((string resource, int amount) in def.Resources)
        {
            Assert.Equal(amount, simulation.Buildings.AmountOf(cart, simulation.Data.Resource(resource).Index));
        }

        // Every settler can reach the cart.
        VillagerStore store = simulation.Villagers.Store;
        int access = simulation.Buildings.AccessCell(cart, store.FromCell[0]);
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            Assert.True(simulation.Navigation.Reachable(store.FromCell[slot], access));
        }

        Assert.False(string.IsNullOrWhiteSpace(simulation.Villagers.NameOf(0)));
    }
}

public class CoarseGraphTests
{
    [Fact]
    public void EstimatesAreCloseToRealPathCosts()
    {
        Simulation simulation = Simulation.CreateNew(TestWorld.Data, TestWorld.Params(seed: 3, size: 512));
        NavMap nav = simulation.Navigation;
        var finder = new PathFinder(simulation.Grid.CellCount);
        var path = new List<int>();
        var rng = new Core.Rng(5, 1);
        int start = simulation.Villagers.Store.FromCell[0];

        double totalError = 0;
        double signedError = 0;
        double straight = 0;
        int samples = 0;
        while (samples < 150)
        {
            int target = rng.NextInt(simulation.Grid.CellCount);
            int dx = Math.Abs((target % 512) - (start % 512));
            int dy = Math.Abs((target / 512) - (start / 512));
            if (Math.Max(dx, dy) < 100 || !nav.Reachable(start, target))
            {
                continue;
            }

            Assert.True(finder.FindPath(nav, start, target, path));
            int real = PathCost(nav, path);
            int estimate = simulation.Coarse.Estimate(start, target);
            totalError += Math.Abs(estimate - real) / (double)real;
            signedError += (estimate - real) / (double)real;
            straight += (CoarseGraph.Octile(start % 512, start / 512, target % 512, target / 512) * 10.0) / real;
            samples++;
        }

        double meanError = totalError / samples;
        Assert.True(meanError < 0.15, $"Mean error {meanError:P1}, signed {signedError / samples:P1}, straight/real {straight / samples:P1}");
    }

    [Fact]
    public void EstimatesFollowDetoursAroundObstacles()
    {
        Simulation simulation = Scenario.Flat(128);
        for (int y = 0; y < 128; y++)
        {
            if (y < 115 || y > 118)
            {
                simulation.Grid.Terrain[simulation.Grid.Index(64, y)] = (byte)TerrainType.Water;
            }
        }

        simulation.Navigation.InvalidateRegions();
        var finder = new PathFinder(simulation.Grid.CellCount);
        var path = new List<int>();
        int from = simulation.Grid.Index(10, 10);
        int to = simulation.Grid.Index(120, 10);
        Assert.True(finder.FindPath(simulation.Navigation, from, to, path));

        int real = PathCost(simulation.Navigation, path);
        int estimate = simulation.Coarse.Estimate(from, to);
        int straight = CoarseGraph.Octile(10, 10, 120, 10) * NavMap.BaseCost;
        Assert.True(Math.Abs(estimate - real) < real * 0.15, $"estimate {estimate}, real {real}, straight {straight}");
    }

    [Fact]
    public void UnreachableCellsHaveNoEstimate()
    {
        Simulation simulation = Scenario.Flat();
        for (int y = 0; y < 64; y++)
        {
            simulation.Grid.Terrain[simulation.Grid.Index(40, y)] = (byte)TerrainType.Water;
        }

        simulation.Navigation.InvalidateRegions();
        Assert.Equal(int.MaxValue, simulation.Coarse.Estimate(simulation.Grid.Index(5, 5), simulation.Grid.Index(50, 5)));
        Assert.True(simulation.Coarse.Estimate(simulation.Grid.Index(5, 5), simulation.Grid.Index(35, 50)) < int.MaxValue);
    }

    private static int PathCost(NavMap nav, List<int> path)
    {
        int width = nav.Grid.Width;
        int cost = 0;
        for (int i = 1; i < path.Count; i++)
        {
            bool diagonal = path[i] % width != path[i - 1] % width && path[i] / width != path[i - 1] / width;
            int step = nav.CostAt(path[i]);
            cost += diagonal ? (step * 181) >> 7 : step;
        }

        return cost;
    }
}

public class VillagerDeterminismTests
{
    private static Simulation Busy(ulong seed, bool withStockpile = true)
    {
        Simulation simulation = Simulation.CreateNew(TestWorld.Data, TestWorld.Params(seed, 128));
        int x = simulation.StartX;
        int y = simulation.StartY;
        if (withStockpile)
        {
            (int px, int py) = FindClear(simulation, simulation.Data.Building(GameData.StockpileId));
            simulation.Commands.Enqueue(new PlaceBuildingCommand(GameData.StockpileId, px, py, 6, 6));
        }

        simulation.Commands.Enqueue(new MarkGatherCommand(x - 25, y - 25, x + 25, y + 25));
        simulation.Run(10);
        return simulation;
    }

    [Fact]
    public void SavingMidWorkAndPendingCommandsContinuesIdentically()
    {
        Simulation original = Busy(81);
        original.Run(700); // villagers walking, chopping and carrying
        Assert.Contains(Enumerable.Range(0, 8), slot => original.Villagers.ActivityOf(slot) != Activity.Idle);

        int x = original.StartX;
        int y = original.StartY;
        original.Commands.Enqueue(new MarkGatherCommand(x + 26, y - 30, x + 35, y + 30)); // still pending

        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());

        original.Run(original.Clock.TicksPerYear / 2);
        loaded.Run(loaded.Clock.TicksPerYear / 2);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
    }

    [Fact]
    public void ReplayWithVillagersReproducesTheGame()
    {
        Simulation original = Busy(82);
        original.Run(3000);
        Simulation replayed = Simulation.Replay(TestWorld.Data, original.Params, original.Commands.Log, original.Clock.Tick);
        Assert.Equal(original.ComputeStateHash(), replayed.ComputeStateHash());
    }

    [Fact]
    public void LogsGoToTheCartOnlyUntilThereIsAStockpile()
    {
        Simulation simulation = Busy(83, withStockpile: false);
        int log = simulation.Data.Resource("log").Index;
        simulation.Run(1500);

        // No stockpile yet: the settlers' cart takes what is gathered.
        int inCart = simulation.Buildings.AmountOf(0, log);
        Assert.True(inCart > 0);

        BuildingDef pile = simulation.Data.Building(GameData.StockpileId);
        (int x, int y) = FindClear(simulation, pile);
        simulation.Commands.Enqueue(new PlaceBuildingCommand(GameData.StockpileId, x, y, 6, 6));
        simulation.Run(10);
        int built = simulation.Buildings.BuildingAt(simulation.Grid.Index(x, y));
        for (int i = 0; i < 2000 && !simulation.Buildings.IsComplete(built); i++)
        {
            simulation.Tick();
        }

        simulation.Run(100); // logs already in hand when it was finished may still go to the cart
        inCart = simulation.Buildings.AmountOf(0, log);
        simulation.Run(simulation.Clock.TicksPerYear / 6);

        int stockpile = simulation.Buildings.BuildingAt(simulation.Grid.Index(x, y));
        Assert.True(simulation.Buildings.AmountOf(stockpile, log) > 20);
        Assert.True(simulation.Buildings.AmountOf(0, log) <= inCart, "no new logs go to the cart once there is a stockpile");
    }

    private static (int X, int Y) FindClear(Simulation simulation, BuildingDef def)
    {
        for (int r = 3; r < 40; r++)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    if (simulation.Buildings.CheckPlacement(def, simulation.StartX + dx, simulation.StartY + dy, 6, 6) == PlacementResult.Ok)
                    {
                        return (simulation.StartX + dx, simulation.StartY + dy);
                    }
                }
            }
        }

        throw new InvalidOperationException("No clear spot.");
    }
}

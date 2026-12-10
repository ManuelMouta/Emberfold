using Emberfold.Sim.Buildings;
using Emberfold.Sim.Data;
using Emberfold.Sim.Navigation;
using Emberfold.Sim.Villagers;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Tests;

public class ConstructionTests
{
    private static int Resource(Simulation simulation, string id) => simulation.Data.Resource(id).Index;

    /// <summary>A flat world with a stocked stockpile, a builder and a labourer.</summary>
    private static (Simulation Simulation, int Stockpile) Village(int logs = 100, int stone = 50)
    {
        Simulation simulation = Scenario.Flat();
        int pile = Scenario.Stockpile(simulation, 10, 10);
        simulation.Buildings.Deposit(pile, Resource(simulation, "log"), logs);
        simulation.Buildings.Deposit(pile, Resource(simulation, "stone"), stone);
        Scenario.Villager(simulation, 12, 16);
        Scenario.Villager(simulation, 13, 16);
        simulation.Commands.Enqueue(new SetProfessionCommand(Profession.Builder, 1));
        simulation.Tick();
        return (simulation, pile);
    }

    private static int Place(Simulation simulation, string id, int x, int y, int width, int height, int rotation = 0)
    {
        simulation.Commands.Enqueue(new PlaceBuildingCommand(id, x, y, width, height, rotation));
        simulation.Tick();
        int slot = simulation.Buildings.BuildingAt(simulation.Grid.Index(x, y));
        Assert.True(slot >= 0, $"{id} should have been placed.");
        return slot;
    }

    private static void RunUntil(Simulation simulation, Func<bool> done, int maxTicks)
    {
        for (int i = 0; i < maxTicks && !done(); i++)
        {
            simulation.Tick();
        }

        Assert.True(done(), $"Not done after {maxTicks} ticks.");
    }

    [Fact]
    public void WoodenHouseIsBuiltWithItsExactMaterials()
    {
        (Simulation simulation, int pile) = Village();
        int house = Place(simulation, "wooden_house", 30, 30, 4, 4);
        Assert.Equal(BuildState.Building, simulation.Buildings.StateOf(house));

        RunUntil(simulation, () => simulation.Buildings.IsComplete(house), 20_000);

        Assert.Equal(100 - 16, simulation.Buildings.AmountOf(pile, Resource(simulation, "log")));
        Assert.Equal(50 - 8, simulation.Buildings.AmountOf(pile, Resource(simulation, "stone")));
        Assert.Equal(NavMap.Blocked, simulation.Navigation.CostAt(simulation.Grid.Index(31, 31)));
        Assert.Contains(simulation.Events.Pending.ToArray(), e => e.Type == SimEventType.BuildingCompleted && e.A == house);
    }

    [Fact]
    public void BuildingTakesTheConfiguredLabour()
    {
        (Simulation simulation, _) = Village();
        int house = Place(simulation, "wooden_house", 30, 30, 4, 4);
        RunUntil(simulation, () => simulation.Buildings.AllMaterialsDelivered(house), 20_000);
        long materialsDone = simulation.Clock.Tick;
        RunUntil(simulation, () => simulation.Buildings.IsComplete(house), 20_000);

        // 10 labour units x 30 ticks by one builder, plus the walk to the site.
        long building = simulation.Clock.Tick - materialsDone;
        Assert.InRange(building, 300, 700);
    }

    [Fact]
    public void NothingIsBuiltWithoutBuilders()
    {
        (Simulation simulation, _) = Village();
        simulation.Commands.Enqueue(new SetProfessionCommand(Profession.Builder, 0));
        int house = Place(simulation, "wooden_house", 30, 30, 4, 4);
        simulation.Run(5000);

        Assert.True(simulation.Buildings.AllMaterialsDelivered(house), "Labourers still bring the materials.");
        Assert.Equal(BuildState.Building, simulation.Buildings.StateOf(house));
        Assert.Equal(0, simulation.Buildings.LaborDone(house));
    }

    [Fact]
    public void TheSiteIsClearedBeforeBuilding()
    {
        (Simulation simulation, int pile) = Village();
        for (int i = 0; i < 4; i++)
        {
            Scenario.Tree(simulation, 30 + i, 30 + i);
        }

        int house = Place(simulation, "wooden_house", 30, 30, 4, 4);
        Assert.Equal(BuildState.Clearing, simulation.Buildings.StateOf(house));
        Assert.Equal(4, simulation.Tasks.Slots.Count);

        RunUntil(simulation, () => simulation.Buildings.IsComplete(house), 30_000);
        Assert.Equal(0, simulation.Grid.CountTrees() - CountTreesOutside(simulation, 30, 30, 4, 4));
        Assert.Equal(100 - 16 + 8, simulation.Buildings.AmountOf(pile, Resource(simulation, "log"))); // 4 trees x 2 logs
    }

    [Fact]
    public void PausedSitesWaitAndResume()
    {
        (Simulation simulation, _) = Village();
        int house = Place(simulation, "wooden_house", 30, 30, 4, 4);
        int generation = simulation.Buildings.Slots.IdOf(house).Generation;
        simulation.Commands.Enqueue(new SetPausedCommand(house, generation, true));
        simulation.Run(4000);
        Assert.Equal(0, simulation.Buildings.DeliveredAmount(house, Resource(simulation, "log")));

        simulation.Commands.Enqueue(new SetPausedCommand(house, generation, false));
        RunUntil(simulation, () => simulation.Buildings.IsComplete(house), 20_000);
    }

    [Fact]
    public void CancellingASiteReturnsEverythingDelivered()
    {
        (Simulation simulation, int pile) = Village();
        int house = Place(simulation, "wooden_house", 30, 30, 4, 4);
        RunUntil(simulation, () => simulation.Buildings.DeliveredAmount(house, Resource(simulation, "log")) > 0, 10_000);

        simulation.Commands.Enqueue(new DemolishCommand(house, simulation.Buildings.Slots.IdOf(house).Generation));
        Scenario.RunUntilIdle(simulation, 5000);

        Assert.Equal(100, simulation.Buildings.AmountOf(pile, Resource(simulation, "log")));
        Assert.Equal(50, simulation.Buildings.AmountOf(pile, Resource(simulation, "stone")));
        Assert.False(simulation.Buildings.Slots.IsAlive(house));
    }

    [Fact]
    public void DemolishingAFinishedBuildingReturnsHalf()
    {
        (Simulation simulation, int pile) = Village();
        int house = Place(simulation, "wooden_house", 30, 30, 4, 4);
        RunUntil(simulation, () => simulation.Buildings.IsComplete(house), 20_000);

        simulation.Commands.Enqueue(new DemolishCommand(house, simulation.Buildings.Slots.IdOf(house).Generation));
        simulation.Tick();

        Assert.Equal(100 - 16 + 8, simulation.Buildings.AmountOf(pile, Resource(simulation, "log")));
        Assert.Equal(50 - 8 + 4, simulation.Buildings.AmountOf(pile, Resource(simulation, "stone")));
        Assert.NotEqual(NavMap.Blocked, simulation.Navigation.CostAt(simulation.Grid.Index(31, 31)));
    }

    [Fact]
    public void VillagersAreNotTrappedInsideANewBuilding()
    {
        (Simulation simulation, _) = Village();
        int house = Place(simulation, "wooden_house", 30, 30, 4, 4);
        int bystander = Scenario.Villager(simulation, 31, 31); // standing inside the footprint
        RunUntil(simulation, () => simulation.Buildings.IsComplete(house), 20_000);

        int cell = simulation.Villagers.Store.FromCell[bystander];
        Assert.NotEqual(NavMap.Blocked, simulation.Navigation.CostAt(cell));
    }

    [Fact]
    public void RoadsMakeWalkingFaster()
    {
        Simulation plain = Scenario.Flat();
        Simulation road = Scenario.Flat();
        for (int x = 0; x < 64; x++)
        {
            road.Grid.SetRoad(x, 10, RoadKind.Dirt);
        }

        int Walk(Simulation simulation)
        {
            int villager = Scenario.Villager(simulation, 5, 10);
            simulation.Villagers.Store.Enqueue(villager, ActionType.MoveTo, simulation.Grid.Index(55, 10), 0);
            int ticks = 0;
            while (simulation.Villagers.Store.ActionCount[villager] > 0)
            {
                simulation.Tick();
                ticks++;
            }

            return ticks;
        }

        int onGrass = Walk(plain);
        int onRoad = Walk(road);
        double speedUp = (double)onGrass / onRoad;
        Assert.InRange(speedUp, 1.15, 1.20); // original game: about +17%
    }

    [Fact]
    public void RoadSitesBecomePartOfTheMap()
    {
        (Simulation simulation, _) = Village();
        int site = Place(simulation, "dirt_road", 20, 40, 15, 1);
        RunUntil(simulation, () => !simulation.Buildings.Slots.IsAlive(site), 20_000);

        for (int x = 20; x < 35; x++)
        {
            Assert.Equal(RoadKind.Dirt, (RoadKind)simulation.Grid.Road[simulation.Grid.Index(x, 40)]);
            Assert.Equal(0, simulation.Buildings.Occupancy[simulation.Grid.Index(x, 40)]);
        }
    }

    [Fact]
    public void ABridgeJoinsTheBanks()
    {
        (Simulation simulation, int pile) = Village(logs: 120, stone: 40);
        for (int y = 0; y < 64; y++)
        {
            for (int x = 40; x < 45; x++)
            {
                simulation.Grid.Terrain[simulation.Grid.Index(x, y)] = (byte)TerrainType.Water;
            }
        }

        simulation.Navigation.InvalidateRegions();
        int west = simulation.Grid.Index(30, 20);
        int east = simulation.Grid.Index(55, 20);
        Assert.False(simulation.Navigation.Reachable(west, east));

        BuildingDef bridge = simulation.Data.Building("wooden_bridge");
        Assert.Equal(PlacementResult.NeedsWater, simulation.Buildings.CheckPlacement(bridge, 30, 20, 7, 1));
        Assert.Equal(PlacementResult.NeedsLandAtEnds, simulation.Buildings.CheckPlacement(bridge, 40, 20, 5, 1));
        Assert.Equal(PlacementResult.Ok, simulation.Buildings.CheckPlacement(bridge, 39, 20, 7, 1));

        int site = Place(simulation, "wooden_bridge", 39, 20, 7, 1);
        RunUntil(simulation, () => !simulation.Buildings.Slots.IsAlive(site), 40_000);

        Assert.True(simulation.Navigation.Reachable(west, east));
        Assert.Equal(120 - (7 * 4), simulation.Buildings.AmountOf(pile, Resource(simulation, "log")));
        Assert.Equal(40 - 7, simulation.Buildings.AmountOf(pile, Resource(simulation, "stone")));
    }

    /// <summary>
    /// The coarse graph is not saved: a loaded game rebuilds it from the map.
    /// So after anything is built, a graph built from scratch must give exactly
    /// the same estimates as the live one, or loaded games would diverge.
    /// </summary>
    [Fact]
    public void ARebuiltCoarseGraphMatchesTheLiveOneAfterBuilding()
    {
        (Simulation simulation, _) = Village(logs: 200, stone: 80);
        for (int y = 0; y < 64; y++)
        {
            for (int x = 40; x < 45; x++)
            {
                simulation.Grid.Terrain[simulation.Grid.Index(x, y)] = (byte)TerrainType.Water;
            }
        }

        simulation.Navigation.InvalidateRegions();
        for (int y = 5; y < 60; y += 3)
        {
            for (int x = 20; x < 36; x++)
            {
                Scenario.Tree(simulation, x, y); // obstacles, so estimates go through the coarse search
            }
        }

        int bridge = Place(simulation, "wooden_bridge", 39, 20, 7, 1);
        int road = Place(simulation, "dirt_road", 8, 2, 30, 1);
        int house = Place(simulation, "wooden_house", 50, 30, 4, 4);
        RunUntil(
            simulation,
            () => !simulation.Buildings.Slots.IsAlive(bridge) && !simulation.Buildings.Slots.IsAlive(road) && simulation.Buildings.IsComplete(house),
            80_000);

        var fresh = new CoarseGraph(simulation.Navigation);
        var rng = new Core.Rng(3, 9);
        for (int i = 0; i < 400; i++)
        {
            int a = rng.NextInt(simulation.Grid.CellCount);
            int b = rng.NextInt(simulation.Grid.CellCount);
            Assert.Equal(fresh.Estimate(a, b), simulation.Coarse.Estimate(a, b));
        }
    }

    [Fact]
    public void TreesDoNotGrowOnRoads()
    {
        Simulation simulation = Scenario.Flat();
        for (int y = 0; y < 64; y++)
        {
            for (int x = 0; x < 64; x++)
            {
                if (y != 32 && (x + y) % 2 == 0)
                {
                    Scenario.Tree(simulation, x, y, 200);
                }
            }
        }

        for (int x = 0; x < 64; x++)
        {
            simulation.Grid.SetRoad(x, 32, RoadKind.Dirt);
        }

        simulation.Run(simulation.Clock.TicksPerYear * 5);
        for (int x = 0; x < 64; x++)
        {
            Assert.Equal(FeatureKind.None, simulation.Grid.FeatureAt(x, 32));
        }
    }

    [Fact]
    public void PlacementRulesForLinesAndSlopes()
    {
        Simulation simulation = Scenario.Flat();
        BuildingDef road = simulation.Data.Building("dirt_road");
        BuildingDef house = simulation.Data.Building("wooden_house");

        Assert.Equal(PlacementResult.Ok, simulation.Buildings.CheckPlacement(road, 5, 5, 1, 20));
        Assert.Equal(PlacementResult.BadSize, simulation.Buildings.CheckPlacement(road, 5, 5, 2, 20));

        for (int x = 20; x < 24; x++)
        {
            simulation.Grid.Elevation[simulation.Grid.Index(x, 23)] = 3f;
        }

        Assert.Equal(PlacementResult.TooSteep, simulation.Buildings.CheckPlacement(house, 20, 20, 4, 4));
        Assert.Equal(PlacementResult.Ok, simulation.Buildings.CheckPlacement(house, 30, 30, 4, 4));

        simulation.Grid.SetRoad(31, 31, RoadKind.Dirt);
        Assert.Equal(PlacementResult.Road, simulation.Buildings.CheckPlacement(house, 30, 30, 4, 4));
        Assert.Equal(PlacementResult.Ok, simulation.Buildings.CheckPlacement(road, 31, 25, 1, 10)); // roads may cross roads
    }

    [Fact]
    public void ProfessionsFollowTheTarget()
    {
        Simulation simulation = Scenario.Flat();
        for (int i = 0; i < 6; i++)
        {
            Scenario.Villager(simulation, 10 + i, 10);
        }

        simulation.Commands.Enqueue(new SetProfessionCommand(Profession.Builder, 4));
        simulation.Tick();
        Assert.Equal(4, simulation.Villagers.Store.CountWith(Profession.Builder));

        simulation.Commands.Enqueue(new SetProfessionCommand(Profession.Builder, 10));
        simulation.Tick();
        Assert.Equal(6, simulation.Villagers.Store.CountWith(Profession.Builder));

        simulation.Commands.Enqueue(new SetProfessionCommand(Profession.Builder, 1));
        simulation.Tick();
        Assert.Equal(1, simulation.Villagers.Store.CountWith(Profession.Builder));
        Assert.Equal(Profession.Builder, simulation.Villagers.Store.Profession[0]);
    }

    [Fact]
    public void SavingMidConstructionContinuesIdentically()
    {
        (Simulation original, _) = Village();
        Scenario.Tree(original, 41, 41);
        Place(original, "wooden_house", 30, 30, 4, 4);
        Place(original, "storage_barn", 40, 40, 5, 6);
        original.Run(800);

        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());

        original.Run(6000);
        loaded.Run(6000);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
    }

    [Fact]
    public void SettlersCanBuildFromTheirCart()
    {
        Simulation simulation = Simulation.CreateNew(TestWorld.Data, TestWorld.Params(seed: 91, size: 128) with { DifficultyId = "medium" });
        Assert.Equal(2, simulation.Villagers.Store.CountWith(Profession.Builder));

        BuildingDef house = simulation.Data.Building("wooden_house");
        (int x, int y) = FindSpot(simulation, house);
        int site = Place(simulation, "wooden_house", x, y, 4, 4);

        // Medium starts with 40 logs and 20 stone in the cart.
        RunUntil(simulation, () => simulation.Buildings.IsComplete(site), 40_000);
    }

    private static (int X, int Y) FindSpot(Simulation simulation, BuildingDef def)
    {
        for (int r = 4; r < 40; r++)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    int x = simulation.StartX + dx;
                    int y = simulation.StartY + dy;
                    if (simulation.Buildings.CheckPlacement(def, x, y, def.Width, def.Height) == PlacementResult.Ok)
                    {
                        return (x, y);
                    }
                }
            }
        }

        throw new InvalidOperationException("No spot.");
    }

    private static int CountTreesOutside(Simulation simulation, int x0, int y0, int width, int height)
    {
        int count = 0;
        for (int y = 0; y < simulation.Grid.Height; y++)
        {
            for (int x = 0; x < simulation.Grid.Width; x++)
            {
                bool inside = x >= x0 && x < x0 + width && y >= y0 && y < y0 + height;
                if (!inside && Features.IsTree(simulation.Grid.FeatureAt(x, y)))
                {
                    count++;
                }
            }
        }

        return count;
    }
}

using Banished2.Sim.Buildings;
using Banished2.Sim.Data;
using Banished2.Sim.Navigation;
using Banished2.Sim.Villagers;
using Banished2.Sim.World;

namespace Banished2.Sim.Tests;

/// <summary>Task 9.5: stone roads (faster, upgrade dirt) and tunnels through mountains.</summary>
public class StoneRoadAndTunnelTests
{
    private static int Resource(Simulation simulation, string id) => simulation.Data.Resource(id).Index;

    private static (Simulation Simulation, int Stockpile) Village(int stone)
    {
        Simulation simulation = Scenario.Flat();
        int pile = Scenario.Stockpile(simulation, 10, 10);
        simulation.Buildings.Deposit(pile, Resource(simulation, "stone"), stone);
        Scenario.Villager(simulation, 12, 16);
        Scenario.Villager(simulation, 13, 16);
        simulation.Commands.Enqueue(new SetProfessionCommand(Profession.Builder, 2));
        simulation.Tick();
        return (simulation, pile);
    }

    private static int Place(Simulation simulation, string id, int x, int y, int width, int height)
    {
        simulation.Commands.Enqueue(new PlaceBuildingCommand(id, x, y, width, height, 0));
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
            simulation.Events.Clear();
        }

        Assert.True(done(), $"Not done after {maxTicks} ticks.");
    }

    private static RoadKind RoadAt(Simulation simulation, int x, int y) => (RoadKind)simulation.Grid.Road[simulation.Grid.Index(x, y)];

    [Fact]
    public void AStoneRoadUpgradesADirtRoadAndIsFaster()
    {
        (Simulation simulation, int pile) = Village(stone: 30);
        for (int x = 20; x < 35; x++)
        {
            simulation.Grid.SetRoad(x, 40, RoadKind.Dirt);
        }

        int site = Place(simulation, "stone_road", 25, 40, 10, 1);
        RunUntil(simulation, () => !simulation.Buildings.Slots.IsAlive(site), 30_000);

        Assert.Equal(RoadKind.Dirt, RoadAt(simulation, 24, 40));
        for (int x = 25; x < 35; x++)
        {
            Assert.Equal(RoadKind.Stone, RoadAt(simulation, x, 40));
        }

        Assert.Equal(30 - 10, simulation.Buildings.AmountOf(pile, Resource(simulation, "stone")));
        NavMap nav = simulation.Navigation;
        Assert.True(nav.CostAt(simulation.Grid.Index(30, 40)) < nav.CostAt(simulation.Grid.Index(22, 40)));
        Assert.Equal(NavMap.StoneRoadCost, nav.MinCost);

        // A dirt road laid over it later does not turn the stone back into dirt.
        site = Place(simulation, "dirt_road", 28, 40, 4, 1);
        RunUntil(simulation, () => !simulation.Buildings.Slots.IsAlive(site), 30_000);
        Assert.Equal(RoadKind.Stone, RoadAt(simulation, 29, 40));
    }

    [Fact]
    public void ATunnelOpensAWayThroughTheMountain()
    {
        (Simulation simulation, int pile) = Village(stone: 40);
        for (int y = 0; y < simulation.Grid.Height; y++)
        {
            for (int x = 40; x < 44; x++)
            {
                simulation.Grid.Terrain[simulation.Grid.Index(x, y)] = (byte)TerrainType.Mountain;
            }
        }

        simulation.Navigation.InvalidateRegions();
        int west = simulation.Grid.Index(30, 20);
        int east = simulation.Grid.Index(55, 20);
        Assert.False(simulation.Navigation.Reachable(west, east));

        BuildingDef tunnel = simulation.Data.Building("tunnel");
        Assert.Equal(PlacementResult.NeedsRock, simulation.Buildings.CheckPlacement(tunnel, 30, 20, 6, 1));
        Assert.Equal(PlacementResult.NeedsLandAtEnds, simulation.Buildings.CheckPlacement(tunnel, 40, 20, 4, 1));
        Assert.Equal(PlacementResult.Ok, simulation.Buildings.CheckPlacement(tunnel, 39, 20, 6, 1));

        int site = Place(simulation, "tunnel", 39, 20, 6, 1);
        RunUntil(simulation, () => !simulation.Buildings.Slots.IsAlive(site), 60_000);

        Assert.True(simulation.Navigation.Reachable(west, east));
        Assert.Equal(TerrainType.Mountain, simulation.Grid.TerrainAt(41, 20)); // the rock stays; the road runs through it
        Assert.Equal(RoadKind.Tunnel, RoadAt(simulation, 41, 20));
        Assert.Equal(40 - (6 * 4), simulation.Buildings.AmountOf(pile, Resource(simulation, "stone")));

        // The coarse graph rebuilt from the map (as after loading) agrees with the live one.
        var fresh = new CoarseGraph(simulation.Navigation);
        Assert.Equal(fresh.Estimate(west, east), simulation.Coarse.Estimate(west, east));
    }
}

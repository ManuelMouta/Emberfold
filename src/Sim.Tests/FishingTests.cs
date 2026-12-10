using Emberfold.Sim.Data;
using Emberfold.Sim.Fishing;
using Emberfold.Sim.Villagers;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Tests;

/// <summary>Task 8.3: docks on the shore, a catch that grows with the water, fish that run out and come back.</summary>
public class FishingTests
{
    private const int Size = 64;

    /// <summary>A flat world with a lake of <paramref name="lakeWidth"/> columns along its east side and a pantry.</summary>
    private static Simulation Lake(int lakeWidth)
    {
        var grid = new WorldGrid(Size, Size);
        Array.Fill(grid.Fertility, (byte)50);
        for (int y = 0; y < Size; y++)
        {
            for (int x = Size - lakeWidth; x < Size; x++)
            {
                grid.Terrain[grid.Index(x, y)] = (byte)TerrainType.Water;
            }
        }

        Simulation simulation = Simulation.CreateEmpty(TestWorld.Data, grid);
        BuildingDef cart = simulation.Data.Building(GameData.SettlersCartId);
        int pantry = simulation.Buildings.Add(cart, 1, Size - cart.Height - 1, cart.Width, cart.Height).Slot;
        simulation.Buildings.Deposit(pantry, simulation.Data.Resource("berries").Index, 20_000);
        return simulation;
    }

    private static FishingDef Dock => TestWorld.Data.Building("fishing_dock").Fishing!;

    [Fact]
    public void TheDockMustStandOnTheShore()
    {
        Simulation simulation = Lake(20);
        BuildingDef dock = simulation.Data.Building("fishing_dock");
        int shoreX = Size - 20 - dock.Width;
        Assert.Equal(Buildings.PlacementResult.Ok, simulation.Buildings.CheckPlacement(dock, shoreX, 30, dock.Width, dock.Height));
        Assert.Equal(Buildings.PlacementResult.NeedsShore, simulation.Buildings.CheckPlacement(dock, shoreX - 10, 30, dock.Width, dock.Height));
        Assert.Equal(Buildings.PlacementResult.Water, simulation.Buildings.CheckPlacement(dock, shoreX + 2, 30, dock.Width, dock.Height));
    }

    [Fact]
    public void MoreWaterInTheCircleGivesABiggerCatch()
    {
        int Catch(int lakeWidth)
        {
            Simulation simulation = Lake(lakeWidth);
            return simulation.Fish.Catch(simulation.Grid, Size - lakeWidth - 2, 32, 20, Dock);
        }

        int narrow = Catch(3);
        int wide = Catch(20);
        Assert.True(narrow > 0, "a little water still gives a little fish");
        Assert.True(wide > narrow * 2, $"wide lake {wide}, narrow river {narrow}");
        Assert.Equal(Dock.CatchPerTrip, Catch(30)); // more than the reference water: the full catch
    }

    [Fact]
    public void OverfishingEmptiesTheWaterAndItRecoversOverTime()
    {
        Simulation simulation = Lake(20);
        FishSystem fish = simulation.Fish;
        int first = fish.Catch(simulation.Grid, 40, 32, 20, Dock);

        // Two docks a few cells apart, fishing every day for a year: far more than the water breeds.
        for (int day = 0; day < 360; day++)
        {
            for (int trip = 0; trip < 8; trip++)
            {
                fish.Catch(simulation.Grid, 40, 28, 20, Dock);
                fish.Catch(simulation.Grid, 40, 36, 20, Dock);
            }

            fish.UpdateDay();
        }

        int depleted = fish.Catch(simulation.Grid, 40, 32, 20, Dock);
        Assert.True(depleted < first / 2, $"catch fell from {first} to {depleted}");

        for (int day = 0; day < 5 * 360; day++)
        {
            fish.UpdateDay();
        }

        (_, long left, long full) = fish.Survey(simulation.Grid, 40, 32, 20);
        Assert.True(left > full * 9 / 10, $"after five quiet years {left} of {full}");
    }

    [Fact]
    public void AFisherBringsFishToTheDockAndItIsSaved()
    {
        Simulation simulation = Lake(20);
        BuildingDef dockDef = simulation.Data.Building("fishing_dock");
        int dock = simulation.Buildings.Add(dockDef, Size - 20 - dockDef.Width, 30, dockDef.Width, dockDef.Height).Slot;
        simulation.Buildings.SetWorkerLimit(dock, 1);
        Scenario.Villager(simulation, 30, 30);
        Scenario.NoBuilders(simulation);
        int fishIndex = simulation.Data.Resource("fish").Index;
        simulation.Run(20 * simulation.Data.Config.Time.TicksPerDay);

        Assert.Equal(Profession.Fisher, simulation.Villagers.Store.Profession[0]);
        int caught = simulation.Buildings.TotalStock(fishIndex) + simulation.Buildings.AmountOf(dock, fishIndex)
            + (simulation.Villagers.Store.CarryResource[0] == fishIndex ? simulation.Villagers.Store.CarryAmount[0] : 0);
        Assert.True(caught > 0, "the fisher caught something");

        using var stream = new MemoryStream();
        SaveGame.Save(simulation, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Assert.Equal(simulation.ComputeStateHash(), loaded.ComputeStateHash());
        simulation.Run(3000);
        loaded.Run(3000);
        Assert.Equal(simulation.ComputeStateHash(), loaded.ComputeStateHash());
    }
}

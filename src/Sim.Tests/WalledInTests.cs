using Emberfold.Sim.Buildings;
using Emberfold.Sim.Data;
using Emberfold.Sim.Villagers;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Tests;

/// <summary>Task 30.3 (doc 13, F-031): a building that becomes solid leaves nobody shut in a pocket.</summary>
public class WalledInTests
{
    private static Simulation Open(out WorldGrid grid)
    {
        grid = new WorldGrid(64, 64);
        Array.Fill(grid.Fertility, (byte)50);
        return Simulation.CreateEmpty(TestWorld.Data, grid, "mild");
    }

    private static int Add(Simulation simulation, string id, int x, int y)
    {
        BuildingDef def = simulation.Data.Building(id);
        return simulation.Buildings.Add(def, x, y, def.Width, def.Height).Slot;
    }

    /// <summary>A house site at 20..23 whose north-east corner is the only way into the free cell (24,20).</summary>
    private static int SiteBesideAGap(Simulation simulation, WorldGrid grid)
    {
        Add(simulation, "wooden_house", 21, 15);
        Add(simulation, "wooden_house", 25, 16);
        Add(simulation, "wooden_house", 25, 20);
        grid.SetTerrain(24, 19, TerrainType.Water);
        grid.SetTerrain(24, 21, TerrainType.Water);
        int site = simulation.Buildings.Add(simulation.Data.Building("wooden_house"), 20, 20, 4, 4, 0, complete: false).Slot;
        simulation.Navigation.InvalidateRegions();
        return site;
    }

    private static void Finish(Simulation simulation, int site)
    {
        BuildingStore buildings = simulation.Buildings;
        buildings.SetState(site, BuildState.Building);
        foreach (string item in new[] { "log", "stone" })
        {
            int resource = simulation.Data.Resource(item).Index;
            buildings.Deliver(site, resource, buildings.RequiredAmount(site, resource));
        }

        simulation.Construction.Work(site, buildings.LaborRequiredTicks(site), simulation.Clock.Tick);
        Assert.True(buildings.IsComplete(site));
    }

    [Theory]
    [InlineData(23, 21)] // on the site, next to the gap
    [InlineData(20, 23)] // on the site, on its open side
    [InlineData(24, 20)] // in the gap itself: the finished house shuts the only way out
    public void WhoeverWasByTheSiteCanStillReachTheVillage(int x, int y)
    {
        Simulation simulation = Open(out WorldGrid grid);
        int barn = Add(simulation, "storage_barn", 4, 40);
        int berries = simulation.Data.Resource("berries").Index;
        simulation.Buildings.Deposit(barn, berries, 400);
        int site = SiteBesideAGap(simulation, grid);
        int villager = Scenario.Villager(simulation, x, y);
        VillagerStore store = simulation.Villagers.Store;
        int outside = grid.Index(10, 30);
        Assert.True(simulation.Navigation.Reachable(store.FromCell[villager], outside));

        Finish(simulation, site);

        Assert.True(simulation.Navigation.Reachable(store.FromCell[villager], outside));
        Assert.Equal(store.FromCell[villager], store.ToCell[villager]);

        store.Fullness[villager] = simulation.Data.Config.Needs.StarvingAt - 1;
        simulation.Run(6000);
        Assert.True(store.Slots.IsAlive(villager));
    }

    [Fact]
    public void SomeoneAlreadyShutInElsewhereIsLeftAlone()
    {
        Simulation simulation = Open(out WorldGrid grid);
        int site = SiteBesideAGap(simulation, grid);
        foreach ((int x, int y) in new[] { (49, 50), (51, 50), (50, 49), (50, 51) })
        {
            grid.SetTerrain(x, y, TerrainType.Water);
        }

        simulation.Navigation.InvalidateRegions();
        int villager = Scenario.Villager(simulation, 50, 50);

        Finish(simulation, site);

        Assert.Equal(grid.Index(50, 50), simulation.Villagers.Store.FromCell[villager]);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(54)]
    public void AHouseThatCutsTheMapInTwoMovesNobodyAcross(int x)
    {
        Simulation simulation = Open(out WorldGrid grid);
        for (int y = 0; y < 64; y++)
        {
            for (int water = 32; water < 36; water++)
            {
                if (y is < 28 or > 31)
                {
                    grid.SetTerrain(water, y, TerrainType.Water);
                }
            }
        }

        int site = simulation.Buildings.Add(simulation.Data.Building("wooden_house"), 32, 28, 4, 4, 0, complete: false).Slot;
        simulation.Navigation.InvalidateRegions();
        int villager = Scenario.Villager(simulation, x, 30);

        Finish(simulation, site);

        Assert.False(simulation.Navigation.Reachable(grid.Index(10, 30), grid.Index(54, 30)));
        Assert.Equal(grid.Index(x, 30), simulation.Villagers.Store.FromCell[villager]);
    }
}

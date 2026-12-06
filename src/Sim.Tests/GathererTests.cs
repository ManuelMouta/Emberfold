using Banished2.Sim.Data;
using Banished2.Sim.Villagers;
using Banished2.Sim.World;

namespace Banished2.Sim.Tests;

public class GathererTests
{
    private static int Finished(Simulation simulation, string id, int x, int y)
    {
        BuildingDef def = simulation.Data.Building(id);
        return simulation.Buildings.Add(def, x, y, def.Width, def.Height).Slot;
    }

    private static void Bush(Simulation simulation, int x, int y, byte berries) =>
        simulation.Grid.SetFeature(x, y, FeatureKind.BerryBush, berries);

    [Fact]
    public void GatherersPickBerriesWithinTheirCircleAndStoreThem()
    {
        Simulation simulation = Scenario.Flat();
        int barn = Finished(simulation, "storage_barn", 10, 10);
        int hut = Finished(simulation, "gatherers_hut", 30, 30);
        for (int i = 0; i < 6; i++)
        {
            Bush(simulation, 25 + (i * 2), 40, 100);
        }

        Bush(simulation, 62, 2, 100); // outside the circle (radius 30 around the hut)
        Scenario.Villager(simulation, 20, 20);
        Scenario.Villager(simulation, 21, 20);
        Scenario.NoBuilders(simulation);
        simulation.Run(100);
        Assert.Equal(2, simulation.Villagers.WorkersAt(hut));

        simulation.Run(3000);

        // Berries, and (task 8.6) some roots and mushrooms gathered around the bushes.
        int berries = simulation.Buildings.AmountOf(barn, simulation.Data.Resource("berries").Index);
        int vegetables = simulation.Buildings.AmountOf(barn, simulation.Data.Resource("roots").Index)
            + simulation.Buildings.AmountOf(barn, simulation.Data.Resource("mushrooms").Index);
        Assert.True(berries + vegetables >= 300, $"gathered food in the barn: {berries} berries, {vegetables} roots and mushrooms");
        Assert.True(vegetables > 0 && berries > 0, $"{berries} berries, {vegetables} roots and mushrooms");
        Assert.Equal(100, simulation.Grid.FeatureData[simulation.Grid.Index(62, 2)]);
        for (int i = 0; i < 6; i++)
        {
            // Picked bushes stay on the map.
            Assert.Equal(FeatureKind.BerryBush, simulation.Grid.FeatureAt(25 + (i * 2), 40));
        }
    }

    [Fact]
    public void PickedBushesRegrowWhileItIsWarm()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        Bush(simulation, 20, 20, 0);
        int ticksPerMonth = 100 * 30;
        simulation.Run(ticksPerMonth * 4); // late spring and early summer

        Assert.True(simulation.Grid.FeatureData[simulation.Grid.Index(20, 20)] >= 20);
    }

    [Fact]
    public void ClearingABuildingSiteTakesTheBerriesAndRemovesTheBush()
    {
        Simulation simulation = Scenario.Flat();
        int barn = Finished(simulation, "storage_barn", 10, 10);
        Bush(simulation, 20, 20, 40);
        Scenario.Villager(simulation, 18, 18);
        simulation.Commands.Enqueue(new PlaceBuildingCommand("wooden_house", 19, 19, 4, 4));
        simulation.Run(1500);

        Assert.Equal(FeatureKind.None, simulation.Grid.FeatureAt(20, 20));
        Assert.Equal(40, simulation.Buildings.AmountOf(barn, simulation.Data.Resource("berries").Index));
    }
}

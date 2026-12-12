using Emberfold.Sim.Data;
using Emberfold.Sim.Statistics;
using Emberfold.Sim.Villagers;

namespace Emberfold.Sim.Tests;

/// <summary>Task 22.4: the figures of the village overview.</summary>
public class VillageOverviewTests
{
    [Fact]
    public void CountsAndAveragesComeFromThePeople()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        NeedsConfig needs = simulation.Data.Config.Needs;
        int first = Scenario.Villager(simulation, 10, 10);
        int second = Scenario.Villager(simulation, 12, 10, tool: false);
        VillagerStore store = simulation.Villagers.Store;
        store.Fullness[first] = needs.MaxFullness;
        store.Fullness[second] = 0;
        store.Warmth[first] = needs.MaxWarmth;
        store.Warmth[second] = needs.MaxWarmth / 2;
        store.Health[first] = store.Health[second] = needs.MaxHealth;
        store.Happiness[first] = 90;
        store.Happiness[second] = 10;
        store.Coat[first] = simulation.Data.Resource("hide_coat").Index;
        store.Coat[second] = -1;

        VillageOverview village = VillageOverview.Of(simulation);

        Assert.Equal((2, 50, 1), (village.People, village.Fullness, village.Hungry));
        Assert.Equal((75, 1), (village.Warmth, village.Cold));
        Assert.Equal((100, 0), (village.Health, village.Sick));
        Assert.Equal((50, 1), (village.Happiness, village.Unhappy));
        Assert.Equal((2, 1, 1, 2), (village.Workers, village.WithTool, village.WithCoat, village.Homeless));
    }

    /// <summary>One person at the base appetite eats 100 food a year (doc 01): 100 food is twelve months for one, six for two.</summary>
    [Fact]
    public void FoodIsCountedInMonthsForThePeopleThereAre()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        BuildingDef cart = simulation.Data.Building(GameData.SettlersCartId);
        int slot = simulation.Buildings.Add(cart, 30, 30, cart.Width, cart.Height).Slot;
        simulation.Buildings.Deposit(slot, simulation.Data.Resource("berries").Index, 100);
        Assert.Equal(0, VillageOverview.Of(simulation).FoodMonths);

        Scenario.Villager(simulation, 10, 10);
        Assert.Equal((100, 12), (VillageOverview.Of(simulation).Food, VillageOverview.Of(simulation).FoodMonths));
        Scenario.Villager(simulation, 12, 10);
        Assert.Equal(6, VillageOverview.Of(simulation).FoodMonths);
    }

    [Fact]
    public void ReadingItChangesNothing()
    {
        Simulation simulation = TestWorld.NewSimulation();
        ulong before = simulation.ComputeStateHash();
        VillageOverview.Of(simulation);
        Assert.Equal(before, simulation.ComputeStateHash());
    }

    [Theory]
    [InlineData(0, 0, 100)]
    [InlineData(1, 3, 33)]
    [InlineData(9, 3, 100)]
    public void SharesStayWithinAHundred(int part, int whole, int expected) =>
        Assert.Equal(expected, VillageOverview.Share(part, whole));
}

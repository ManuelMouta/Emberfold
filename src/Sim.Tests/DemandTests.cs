using Banished2.Sim.Data;
using Banished2.Sim.Villagers;

namespace Banished2.Sim.Tests;

/// <summary>Task 21.6: a growing village expects more, and an unhappy mother has fewer children.</summary>
public class DemandTests
{
    private static int Demand(Simulation simulation, string id) =>
        Array.FindIndex(simulation.Data.Config.Demands.List, d => d.Id == id);

    /// <summary>A flat village of <paramref name="people"/> adults, the first with a home.</summary>
    private static Simulation Village(int people, out int villager)
    {
        Simulation simulation = Scenario.Flat();
        villager = -1;
        for (int i = 0; i < people; i++)
        {
            int slot = Scenario.Villager(simulation, 10 + (i % 20), 10 + (i / 20));
            villager = villager < 0 ? slot : villager;
        }

        return simulation;
    }

    [Fact]
    public void ASmallVillageExpectsNothing()
    {
        Simulation simulation = Village(5, out int villager);
        simulation.Villagers.Store.Coat[villager] = -1;

        for (int d = 0; d < simulation.Villagers.DemandCount; d++)
        {
            Assert.False(simulation.Villagers.DemandActive(d));
        }
    }

    [Fact]
    public void FromItsNumberOfPeopleAnExpectationCostsHappinessUntilItIsMet()
    {
        Simulation simulation = Village(40, out int villager);
        int coat = Demand(simulation, "coat");
        Assert.True(simulation.Villagers.DemandActive(coat));
        VillagerStore store = simulation.Villagers.Store;
        store.Coat[villager] = -1;
        Assert.True(simulation.Villagers.DemandMet(villager, coat)); // warm weather: nobody misses a coat
        simulation.Villagers.Tick(simulation.Clock.Tick + 1, false, -10f);

        store.Coat[villager] = -1;
        int without = simulation.Villagers.TargetHappiness(villager, simulation.Clock.Tick);
        Assert.False(simulation.Villagers.DemandMet(villager, coat));

        store.Coat[villager] = simulation.Data.Resource("hide_coat").Index;
        int with = simulation.Villagers.TargetHappiness(villager, simulation.Clock.Tick);

        // The coat's own happiness and the expectation it meets.
        Assert.Equal(simulation.Data.Config.Happiness.Coat + simulation.Data.Config.Demands.Penalty, with - without);
    }

    [Fact]
    public void HerbsInStoreMeetTheVillagesExpectation()
    {
        Simulation simulation = Village(70, out int villager);
        int herbs = Demand(simulation, "herbs");
        Assert.False(simulation.Villagers.DemandMet(villager, herbs));

        BuildingDef barn = simulation.Data.Building("storage_barn");
        int store = simulation.Buildings.Add(barn, 40, 40, barn.Width, barn.Height).Slot;
        simulation.Buildings.Deposit(store, simulation.Data.Resource("herbs").Index, 5);
        simulation.Tick();

        Assert.True(simulation.Villagers.DemandMet(villager, herbs));
    }

    [Fact]
    public void HardExpectsSoonerThanEasy()
    {
        int From(string difficulty)
        {
            Simulation simulation = Simulation.CreateNew(TestWorld.Data, TestWorld.Params(73) with { DifficultyId = difficulty });
            return simulation.Villagers.DemandFrom(Demand(simulation, "chapel"));
        }

        Assert.Equal(63, From("easy"));
        Assert.Equal(45, From("medium"));
        Assert.Equal(36, From("hard"));
    }

    [Fact]
    public void EveryExpectationComesAfterTheBuildingItNeedsUnlocks()
    {
        GameData data = TestWorld.Data;
        foreach ((string demand, string building) in (ReadOnlySpan<(string, string)>)[("well", "well"), ("ale", "tavern"), ("chapel", "chapel"), ("school", "school"), ("hospital", "hospital"), ("herbs", "herbalist")])
        {
            DemandDef def = data.Config.Demands.List.Single(d => d.Id == demand);
            int unlocksAt = data.Building(building).Unlock?.Population ?? 0;
            Assert.True(def.From > unlocksAt, $"{demand} counts from {def.From}, {building} unlocks at {unlocksAt}");
        }
    }

    [Fact]
    public void AnUnhappyMotherIsLessLikelyToConceive()
    {
        Simulation simulation = Village(1, out _);
        VillagerSystem villagers = simulation.Villagers;
        int content = simulation.Data.Config.Happiness.ContentFrom;

        Assert.Equal(100, villagers.BirthPercent(content));
        Assert.Equal(100, villagers.BirthPercent(90));
        Assert.Equal(simulation.Data.Config.Demands.BirthsAtZeroPercent, villagers.BirthPercent(0));
        Assert.InRange(villagers.BirthPercent(content / 2), simulation.Data.Config.Demands.BirthsAtZeroPercent + 1, 99);
    }
}

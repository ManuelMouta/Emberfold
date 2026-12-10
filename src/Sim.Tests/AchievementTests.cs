using Emberfold.Sim.Achievements;
using Emberfold.Sim.Data;

namespace Emberfold.Sim.Tests;

/// <summary>Task 14.3: the original's achievements, as optional goals checked once a month.</summary>
public class AchievementTests
{
    private static int Index(Simulation simulation, string id) => Array.FindIndex(simulation.Data.Config.Achievements, a => a.Id == id);

    private static int Add(Simulation simulation, string id, int x, int y)
    {
        BuildingDef def = simulation.Data.Building(id);
        return simulation.Buildings.Add(def, x, y, def.Width, def.Height).Slot;
    }

    private static int Won(Simulation simulation)
    {
        int won = 0;
        foreach (SimEvent e in simulation.Events.Pending)
        {
            won += e.Type == SimEventType.AchievementWon ? 1 : 0;
        }

        simulation.Events.Clear();
        return won;
    }

    [Fact]
    public void EveryAchievementInTheDataIsUnderstood()
    {
        AchievementDef[] all = TestWorld.Data.Config.Achievements;
        Assert.True(all.Length >= 25);
        Assert.Equal(all.Length, all.Select(a => a.Id).Distinct().Count());
        Assert.All(all, a => Assert.False(string.IsNullOrWhiteSpace(a.Name) || string.IsNullOrWhiteSpace(a.NameEn)
            || string.IsNullOrWhiteSpace(a.Description) || string.IsNullOrWhiteSpace(a.DescriptionEn)));
    }

    /// <summary>F-012: knowing every seed was won at the start on Easy; now everything must be grown at once.</summary>
    [Fact]
    public void AFarmerGrowsEveryCropTreeAndAnimalAtOnce()
    {
        Simulation simulation = Scenario.Flat(256, pantry: false);
        int farmer = Index(simulation, "farmer");
        simulation.Achievements.UpdateMonth(simulation);
        Assert.False(simulation.Achievements.IsWon(farmer)); // the start alone is not enough, on any level

        var slots = new List<int>();
        int place = 0;
        void Grow(string id, int kinds, int animals)
        {
            for (int kind = 0; kind < kinds; kind++, place++)
            {
                int slot = Add(simulation, id, 4 + ((place % 12) * 20), 4 + ((place / 12) * 20));
                simulation.Buildings.ChooseCrop(slot, kind);
                simulation.Buildings.SetLivestock(slot, animals, 0, 0);
                slots.Add(slot);
            }
        }

        SimConfig config = simulation.Data.Config;
        Grow("crop_field", config.Farming.Crops.Length, 0);
        Grow("orchard", config.Orchard.Trees.Length, 0);
        Grow("pasture", config.Livestock.Animals.Length, 4);

        int lastField = slots[config.Farming.Crops.Length - 1];
        simulation.Buildings.SetFallow(lastField, true); // a field left to rest grows nothing
        simulation.Achievements.UpdateMonth(simulation);
        Assert.False(simulation.Achievements.IsWon(farmer));

        int lastPasture = slots[^1];
        simulation.Buildings.SetFallow(lastField, false);
        simulation.Buildings.SetLivestock(lastPasture, 0, 0, 0); // an empty pasture keeps no animal
        simulation.Achievements.UpdateMonth(simulation);
        Assert.False(simulation.Achievements.IsWon(farmer));

        simulation.Buildings.SetLivestock(lastPasture, 4, 0, 0);
        simulation.Achievements.UpdateMonth(simulation);
        Assert.True(simulation.Achievements.IsWon(farmer));
    }

    [Fact]
    public void TwentyWellsMakeAFirefighterOnTheNextMonthNotBefore()
    {
        Simulation simulation = Scenario.Flat(96, pantry: false);
        int firefighter = Index(simulation, "firefighter");
        for (int i = 0; i < 19; i++)
        {
            Add(simulation, "well", 4 + ((i % 10) * 8), 4 + ((i / 10) * 8));
        }

        simulation.Achievements.UpdateMonth(simulation);
        Assert.False(simulation.Achievements.IsWon(firefighter));
        Add(simulation, "well", 4, 40);
        simulation.Achievements.UpdateMonth(simulation);
        Assert.True(simulation.Achievements.IsWon(firefighter));
        Assert.Equal(1, Won(simulation));

        // Won once: a lost well does not take it back, and it is not won again.
        simulation.Achievements.UpdateMonth(simulation);
        Assert.Equal(0, Won(simulation));
        Assert.True(simulation.Achievements.IsWon(firefighter));
    }

    [Fact]
    public void WithoutEverBuildingMeansEverEvenIfItIsGoneNow()
    {
        Simulation simulation = Scenario.Flat(128, pantry: false);
        int isolationist = Index(simulation, "isolationist");
        int settlement = Index(simulation, "settlement");
        int post = Add(simulation, "trading_post", 100, 100);
        simulation.Achievements.UpdateMonth(simulation); // a post stood for a month
        simulation.Buildings.Remove(post);

        for (int i = 0; i < 300; i++)
        {
            Scenario.Villager(simulation, 4 + (i % 60), 4 + (i / 60));
        }

        simulation.Achievements.UpdateMonth(simulation);
        Assert.True(simulation.Achievements.IsWon(settlement));
        Assert.False(simulation.Achievements.IsWon(isolationist));
    }

    [Fact]
    public void TenYearsOfHealthMustBeTenYearsInARow()
    {
        Simulation simulation = Scenario.Flat(128, pantry: false);
        int healthy = Index(simulation, "healthy");
        AchievementDef def = simulation.Data.Config.Achievements[healthy];
        for (int i = 0; i < def.MinPeople; i++)
        {
            Scenario.Villager(simulation, 4 + (i % 50), 4 + (i / 50));
        }

        int month = 0;
        void Month(int health)
        {
            simulation.Statistics.Record(month++, def.MinPeople, 50, health, simulation.Buildings);
            simulation.Achievements.UpdateMonth(simulation);
        }

        for (int m = 0; m < (def.Years * 12) - 1; m++)
        {
            Month(100);
        }

        Month(def.Percent - 1); // one bad month: start again
        Assert.Equal(0, simulation.Achievements.MonthsInARow(healthy));
        for (int m = 0; m < (def.Years * 12) - 1; m++)
        {
            Month(def.Percent);
        }

        Assert.False(simulation.Achievements.IsWon(healthy));
        Month(def.Percent);
        Assert.True(simulation.Achievements.IsWon(healthy));
    }

    [Fact]
    public void TradeAndNomadsAreCountedAndEverythingSavesAndLoads()
    {
        Simulation original = Scenario.Flat(96, pantry: false);
        original.Achievements.AddTraded(60_000);
        original.Achievements.AddNomads(12);
        Add(original, "well", 10, 10);
        for (int m = 0; m < 5; m++)
        {
            original.Statistics.Record(m, 120, 50, 100, original.Buildings);
            original.Achievements.UpdateMonth(original);
        }

        Assert.True(original.Achievements.IsWon(Index(original, "trader")));
        Assert.False(original.Achievements.IsWon(Index(original, "master_trader")));

        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
        Assert.Equal(12, loaded.Achievements.NomadsJoined);
        Assert.Equal(original.Achievements.WonAt(Index(original, "trader")), loaded.Achievements.WonAt(Index(original, "trader")));
        Assert.Equal(original.Achievements.MonthsInARow(Index(original, "healthy")), loaded.Achievements.MonthsInARow(Index(original, "healthy")));
    }

    [Fact]
    public void NomadsTakenInAreCounted()
    {
        Simulation simulation = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new World.MapGenParams(4, 256, 256), "fair", "medium"));
        DevScenarios.AddSchoolAndTownHall(simulation);
        int group = 0;
        for (int i = 0; i < simulation.Clock.TicksPerYear * 3 && group == 0; i++)
        {
            simulation.Tick();
            if (simulation.Nomads.Waiting > 0)
            {
                group = simulation.Nomads.Waiting;
                simulation.Commands.Enqueue(new Villagers.AcceptNomadsCommand());
                simulation.Tick();
            }

            simulation.Events.Clear();
        }

        Assert.True(group > 0, "a group of nomads in three years");
        Assert.Equal(group, simulation.Achievements.NomadsJoined);
    }
}

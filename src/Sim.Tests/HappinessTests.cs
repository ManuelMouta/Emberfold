using Banished2.Sim.Data;
using Banished2.Sim.Villagers;

namespace Banished2.Sim.Tests;

/// <summary>Task 10.1: what makes villagers happy or unhappy, and what unhappiness does.</summary>
public class HappinessTests
{
    private static int Resource(Simulation simulation, string id) => simulation.Data.Resource(id).Index;

    [Fact]
    public void EachPartOfLifeMovesTheTarget()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        BuildingDef def = simulation.Data.Building("wooden_house");
        simulation.Buildings.Add(def, 20, 20, def.Width, def.Height);
        int villager = Scenario.Villager(simulation, 22, 26);
        Scenario.NoBuilders(simulation);
        simulation.Run(110); // gets the house
        VillagerSystem villagers = simulation.Villagers;
        VillagerStore store = villagers.Store;
        HappinessConfig mood = simulation.Data.Config.Happiness;
        long now = simulation.Clock.Tick;
        int Target() => villagers.TargetHappiness(villager, now);

        int content = Target();
        store.Fullness[villager] = simulation.Data.Config.Needs.HungryAt - 1;
        Assert.Equal(content + mood.Hungry, Target());
        store.Fullness[villager] = 0;
        Assert.Equal(content + mood.Starving, Target());
        store.Fullness[villager] = simulation.Data.Config.Needs.MaxFullness;

        store.GriefUntil[villager] = now + 1;
        Assert.Equal(content + mood.Grief, Target());
        store.GriefUntil[villager] = 0;
        store.JoyUntil[villager] = now + 1;
        Assert.Equal(Math.Min(100, content + mood.Joy), Target());
        store.JoyUntil[villager] = 0;

        store.Coat[villager] = Resource(simulation, "hide_coat");
        Assert.Equal(content + mood.Coat, Target());
        store.Coat[villager] = -1;

        BuildingDef quarry = simulation.Data.Building("quarry");
        simulation.Buildings.Add(quarry, 30, 20, quarry.Width, quarry.Height);
        Assert.Equal(content + mood.Eyesore, Target());
    }

    [Fact]
    public void HappinessMovesTowardsItsTargetAFewPointsADay()
    {
        Simulation simulation = Scenario.Flat();
        int villager = Scenario.Villager(simulation, 22, 26);
        Scenario.NoBuilders(simulation);
        VillagerStore store = simulation.Villagers.Store;
        store.Happiness[villager] = 0;
        int day = simulation.Data.Config.Time.TicksPerDay;
        simulation.Run(day);
        Assert.Equal(simulation.Data.Config.Happiness.StepPerDay, store.Happiness[villager]);
    }

    [Fact]
    public void AWeddingCheersAndADeathSaddensTheFamily()
    {
        Simulation simulation = Scenario.Flat();
        BuildingDef def = simulation.Data.Building("wooden_house");
        simulation.Buildings.Add(def, 20, 20, def.Width, def.Height);
        VillagerSystem villagers = simulation.Villagers;
        int man = villagers.SpawnPerson(0, simulation.Grid.Index(10, 40), 0, -1, Sex.Male, 20).Slot;
        int woman = villagers.SpawnPerson(0, simulation.Grid.Index(11, 40), 0, -1, Sex.Female, 20).Slot;
        Scenario.NoBuilders(simulation);
        simulation.Run(110);

        Assert.Equal(woman, villagers.SpouseOf(man));
        Assert.True(villagers.Store.JoyUntil[man] > simulation.Clock.Tick, "the wedding cheers");

        villagers.Store.Health[woman] = 1;
        villagers.Store.Fullness[woman] = 0;
        villagers.Store.Fullness[man] = 3000;
        simulation.Run(5);
        Assert.False(villagers.Store.Slots.IsAlive(woman));
        Assert.True(villagers.Store.GriefUntil[man] > simulation.Clock.Tick, "the widower grieves");
    }

    /// <summary>Firewood made by one wood cutter in some days, held at a given happiness.</summary>
    private static int FirewoodMadeAt(int happiness, out int pauses)
    {
        Simulation simulation = Scenario.Flat();
        int pile = Scenario.Stockpile(simulation, 10, 10);
        BuildingDef def = simulation.Data.Building("wood_cutter");
        int cutter = simulation.Buildings.Add(def, 20, 10, def.Width, def.Height).Slot;
        simulation.Buildings.Deposit(cutter, Resource(simulation, "log"), 60); // work, not hauling, sets the pace
        int villager = Scenario.Villager(simulation, 15, 15);
        Scenario.NoBuilders(simulation);
        pauses = 0;
        bool resting = false;
        for (int i = 0; i < 6000; i++)
        {
            simulation.Villagers.Store.Happiness[villager] = happiness;
            simulation.Tick();
            simulation.Events.Clear();
            bool now = simulation.Villagers.ActivityOf(villager) == Activity.Resting;
            pauses += now && !resting ? 1 : 0;
            resting = now;
        }

        return simulation.Buildings.AmountOf(pile, Resource(simulation, "firewood")) + simulation.Buildings.AmountOf(cutter, Resource(simulation, "firewood"));
    }

    [Fact]
    public void AnUnhappyVillagerWorksSlowerAndStopsMore()
    {
        int content = FirewoodMadeAt(60, out int contentPauses);
        int unhappy = FirewoodMadeAt(0, out int unhappyPauses);
        Assert.Equal(0, contentPauses);
        Assert.True(unhappyPauses > 0, "pauses when unhappy");
        Assert.True(unhappy * 100 < content * 90, $"firewood: content {content}, unhappy {unhappy}");
    }

    [Fact]
    public void HungerStillInterruptsAPause()
    {
        Simulation simulation = Scenario.Flat(pantry: true);
        int villager = Scenario.Villager(simulation, 20, 20);
        Scenario.NoBuilders(simulation);
        VillagerStore store = simulation.Villagers.Store;
        store.ClearPlan(villager);
        store.Enqueue(villager, ActionType.Rest, store.FromCell[villager], 0, 10_000);
        store.Fullness[villager] = simulation.Data.Config.Needs.HungryAt - 10;
        simulation.Run(3);
        Assert.NotEqual(Activity.Resting, simulation.Villagers.ActivityOf(villager));
    }
}

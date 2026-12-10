using Emberfold.Sim.Data;
using Emberfold.Sim.Villagers;

namespace Emberfold.Sim.Tests;

/// <summary>Task 10.4: well, chapel, tavern and cemetery.</summary>
public class ServiceBuildingTests
{
    private static int Resource(Simulation simulation, string id) => simulation.Data.Resource(id).Index;

    private static int Add(Simulation simulation, string id, int x, int y, int width = 0, int height = 0)
    {
        BuildingDef def = simulation.Data.Building(id);
        return simulation.Buildings.Add(def, x, y, width > 0 ? width : def.Width, height > 0 ? height : def.Height).Slot;
    }

    /// <summary>A villager with a house at (20, 20), and their target happiness now.</summary>
    private static (Simulation Simulation, int Villager) Housed()
    {
        Simulation simulation = Scenario.Flat();
        Add(simulation, "wooden_house", 20, 20);
        int villager = Scenario.Villager(simulation, 22, 26);
        Scenario.NoBuilders(simulation);
        simulation.Run(110);
        Assert.True(simulation.Villagers.HomeOf(villager) >= 0);
        return (simulation, villager);
    }

    private static int Target(Simulation simulation, int villager) => simulation.Villagers.TargetHappiness(villager, simulation.Clock.Tick);

    [Fact]
    public void AWellCheersTheHomesAroundItOnce()
    {
        (Simulation simulation, int villager) = Housed();
        int before = Target(simulation, villager);
        Add(simulation, "well", 55, 55); // far away
        Assert.Equal(before, Target(simulation, villager));

        Add(simulation, "well", 26, 20);
        int well = simulation.Data.Building("well").HappinessNearby;
        Assert.Equal(before + well, Target(simulation, villager));
        Add(simulation, "well", 26, 24); // a second one adds nothing more
        Assert.Equal(before + well, Target(simulation, villager));
    }

    [Fact]
    public void AChapelCheersEveryoneOnlyWithItsCleric()
    {
        (Simulation simulation, int villager) = Housed();
        int chapel = Add(simulation, "chapel", 40, 40);
        simulation.Commands.Enqueue(new SetWorkersCommand(chapel, simulation.Buildings.Slots.IdOf(chapel).Generation, 0));
        simulation.Run(simulation.Data.Config.Time.TicksPerDay);
        int without = Target(simulation, villager);
        Assert.Equal(0, simulation.Villagers.ChapelSeats);

        Scenario.Villager(simulation, 30, 30); // the cleric
        simulation.Commands.Enqueue(new SetWorkersCommand(chapel, simulation.Buildings.Slots.IdOf(chapel).Generation, 1));
        simulation.Run(simulation.Data.Config.Time.TicksPerDay);
        Assert.Equal(1, simulation.Villagers.WorkersAt(chapel));
        Assert.Equal(without + simulation.Data.Config.Happiness.Chapel, Target(simulation, villager));
    }

    [Fact]
    public void TheBrewerMakesAleAndVillagersDrinkIt()
    {
        Simulation simulation = Scenario.Flat();
        int barn = Add(simulation, "storage_barn", 10, 10);
        int tavern = Add(simulation, "tavern", 20, 20);
        simulation.Buildings.Deposit(tavern, Resource(simulation, "wheat"), 300);
        int brewer = Scenario.Villager(simulation, 15, 15);
        int drinker = Scenario.Villager(simulation, 16, 15);
        Scenario.NoBuilders(simulation);
        simulation.Commands.Enqueue(new SetWorkersCommand(tavern, simulation.Buildings.Slots.IdOf(tavern).Generation, 1));
        simulation.Run(60 * simulation.Data.Config.Time.TicksPerDay);

        VillagerStore store = simulation.Villagers.Store;
        int ale = Resource(simulation, "ale");
        Assert.True(store.Profession[brewer] == Profession.Brewer || store.Profession[drinker] == Profession.Brewer, $"professions {store.Profession[brewer]} {store.Profession[drinker]}, workers {simulation.Villagers.WorkersAt(tavern)}, limit {simulation.Buildings.WorkerLimit(tavern)}");
        Assert.True(simulation.Buildings.AmountOf(tavern, Resource(simulation, "wheat")) < 300, "wheat brewed");
        int made = simulation.Buildings.AmountOf(barn, ale) + simulation.Buildings.AmountOf(tavern, ale);
        int drunk = (store.AleUntil[brewer] > 0 ? 1 : 0) + (store.AleUntil[drinker] > 0 ? 1 : 0);
        Assert.True(drunk > 0, $"ale drunk (made and left: {made})");
        Assert.True(store.AleUntil[drinker] > simulation.Clock.Tick || store.AleUntil[brewer] > simulation.Clock.Tick);
    }

    [Fact]
    public void TheDeadAreBuriedAndTheirGraveShortensTheGrief()
    {
        long GriefAfterADeath(bool cemetery)
        {
            Simulation simulation = Scenario.Flat();
            if (cemetery)
            {
                Add(simulation, "cemetery", 40, 40, 7, 7);
            }

            int family = simulation.Villagers.NewFamily();
            int dying = simulation.Villagers.Spawn(0, simulation.Grid.Index(20, 20), 0, family).Slot;
            int mourner = simulation.Villagers.Spawn(0, simulation.Grid.Index(21, 20), 0, family).Slot;
            Scenario.NoBuilders(simulation);
            simulation.Villagers.Store.Health[dying] = 1;
            simulation.Villagers.Store.Fullness[dying] = 0;
            simulation.Run(3);
            Assert.False(simulation.Villagers.Store.Slots.IsAlive(dying));
            Assert.Equal(cemetery ? 1 : 0, simulation.Villagers.Graves.Slots.Count);
            return simulation.Villagers.Store.GriefUntil[mourner] - simulation.Clock.Tick;
        }

        long unburied = GriefAfterADeath(cemetery: false);
        long buried = GriefAfterADeath(cemetery: true);
        Assert.InRange(buried * 100 / unburied, 45, 55);
    }

    [Fact]
    public void GravestonesCrumbleAndFreeTheirPlot()
    {
        Simulation simulation = Scenario.Flat();
        int cemetery = Add(simulation, "cemetery", 40, 40, 7, 7);
        GraveStore graves = simulation.Villagers.Graves;
        graves.Add(simulation.Grid.Index(42, 42), simulation.Clock.Tick + 150, simulation.Buildings.Slots.IdOf(cemetery));
        simulation.Run(simulation.Data.Config.Time.TicksPerDay);
        Assert.Equal(1, graves.Slots.Count);
        simulation.Run(simulation.Data.Config.Time.TicksPerDay);
        Assert.Equal(0, graves.Slots.Count);

        HappinessConfig mood = simulation.Data.Config.Happiness;
        Assert.True(mood.GraveYearsMin == 4 && mood.GraveYearsMax == 6);
    }
}

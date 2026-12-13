using Emberfold.Sim.Buildings;
using Emberfold.Sim.Data;
using Emberfold.Sim.Villagers;

namespace Emberfold.Sim.Tests;

/// <summary>Task 24.3 (doc 11): the interface can say why a building stands still.</summary>
public class BuildingStopTests
{
    private static int Resource(Simulation simulation, string id) => simulation.Data.Resource(id).Index;

    private static int Place(Simulation simulation, string id, int x, int y)
    {
        BuildingDef def = simulation.Data.Building(id);
        return simulation.Buildings.Add(def, x, y, def.Width, def.Height).Slot;
    }

    private static BuildingStop Stop(Simulation simulation, int building, bool ordinary = false) =>
        simulation.Villagers.StopOf(building, simulation.Villagers.WorkersAt(building), ordinary);

    /// <summary>A barn, a stockpile with logs, a wood cutter and one person to work it.</summary>
    private static (Simulation Simulation, int Barn, int Pile, int Cutter) Woodshed(int logs = 50)
    {
        Simulation simulation = Scenario.Flat();
        int barn = Place(simulation, "storage_barn", 10, 10);
        int pile = Scenario.Stockpile(simulation, 30, 10);
        simulation.Buildings.Deposit(pile, Resource(simulation, "log"), logs);
        int cutter = Place(simulation, "wood_cutter", 20, 20);
        Scenario.Villager(simulation, 15, 15);
        Scenario.NoBuilders(simulation);
        return (simulation, barn, pile, cutter);
    }

    private static void NextDay(Simulation simulation) => simulation.Run(simulation.Data.Config.Time.TicksPerDay + 1);

    [Fact]
    public void AStaffedWorkplaceWithEverythingItNeedsHasNoReason()
    {
        (Simulation simulation, int barn, int pile, int cutter) = Woodshed();
        NextDay(simulation);
        Assert.Equal(StopReason.None, Stop(simulation, cutter).Reason);
        Assert.Equal(StopReason.None, Stop(simulation, barn).Reason);
        Assert.Equal(StopReason.None, Stop(simulation, pile).Reason);
    }

    [Fact]
    public void NobodyFreeAndTurnedOffAreToldApart()
    {
        (Simulation simulation, _, _, int cutter) = Woodshed();
        NextDay(simulation);
        int second = Place(simulation, "wood_cutter", 26, 20);
        NextDay(simulation);
        Assert.Equal(StopReason.NoWorkers, Stop(simulation, second).Reason);

        simulation.Commands.Enqueue(new SetWorkersCommand(cutter, simulation.Buildings.Slots.IdOf(cutter).Generation, 0));
        simulation.Tick();
        Assert.Equal(StopReason.TurnedOff, Stop(simulation, cutter).Reason);
    }

    [Fact]
    public void MissingInputsNameTheResource()
    {
        (Simulation simulation, _, _, int cutter) = Woodshed(logs: 0);
        NextDay(simulation);
        BuildingStop stop = Stop(simulation, cutter);
        Assert.Equal(StopReason.NoInputs, stop.Reason);
        Assert.Equal(Resource(simulation, "log"), stop.Resource);
        Assert.True(stop.NeedsAttention);
    }

    [Fact]
    public void AtTheProductionLimit()
    {
        (Simulation simulation, int barn, _, int cutter) = Woodshed();
        simulation.Buildings.Deposit(barn, Resource(simulation, "firewood"), 100);
        int group = Array.FindIndex(simulation.Data.Config.Limits, l => l.Id == "firewood");
        simulation.Commands.Enqueue(new SetProductionLimitCommand(group, 100));
        NextDay(simulation);
        Assert.Equal(StopReason.AtLimit, Stop(simulation, cutter).Reason);
    }

    [Fact]
    public void AGatherersHutWithNowhereToTakeTheBerries()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        int hut = Place(simulation, "gatherers_hut", 20, 20);
        Scenario.Villager(simulation, 15, 15);
        Scenario.NoBuilders(simulation);
        NextDay(simulation);
        Assert.Equal(StopReason.NoRoom, Stop(simulation, hut).Reason);
    }

    [Fact]
    public void NoBushesIsAnOrdinaryReasonNotFlaggedOnTheMap()
    {
        Simulation simulation = Scenario.Flat();
        int hut = Place(simulation, "gatherers_hut", 20, 20);
        Scenario.Villager(simulation, 15, 15);
        Scenario.NoBuilders(simulation);
        NextDay(simulation);
        Assert.Equal(StopReason.None, Stop(simulation, hut).Reason);
        BuildingStop stop = Stop(simulation, hut, ordinary: true);
        Assert.Equal(StopReason.NoBerries, stop.Reason);
        Assert.False(stop.NeedsAttention);
    }

    [Fact]
    public void SitesSayWhyTheyWait()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        Scenario.Villager(simulation, 15, 15);
        Scenario.NoBuilders(simulation);
        BuildingDef house = simulation.Data.Building("wooden_house");
        simulation.Commands.Enqueue(new PlaceBuildingCommand(house.Id, 30, 30, house.Width, house.Height));
        simulation.Tick();
        int site = simulation.Buildings.BuildingAt(simulation.Grid.Index(30, 30));
        Assert.True(site >= 0);
        BuildingStop stop = Stop(simulation, site);
        Assert.Equal(StopReason.NoMaterials, stop.Reason);
        Assert.True(stop.Resource >= 0);

        simulation.Commands.Enqueue(new SetPausedCommand(site, simulation.Buildings.Slots.IdOf(site).Generation, true));
        simulation.Tick();
        Assert.Equal(StopReason.Paused, Stop(simulation, site).Reason);
    }

    [Fact]
    public void AskingChangesNothing()
    {
        Simulation asked = Simulation.CreateNew(TestWorld.Data, TestWorld.Params(seed: 7, size: 128));
        Simulation left = Simulation.CreateNew(TestWorld.Data, TestWorld.Params(seed: 7, size: 128));
        var bot = new ReferenceBot();
        var other = new ReferenceBot();
        for (int tick = 0; tick < 2 * 36_000; tick++)
        {
            bot.Update(asked);
            other.Update(left);
            asked.Tick();
            left.Tick();
            if (tick % 500 == 0)
            {
                for (int b = 0; b < asked.Buildings.Slots.HighWater; b++)
                {
                    asked.Villagers.StopOf(b, asked.Buildings.Slots.IsAlive(b) ? asked.Villagers.WorkersAt(b) : 0, ordinary: true);
                }
            }
        }

        Assert.Equal(left.ComputeStateHash(), asked.ComputeStateHash());
    }
}

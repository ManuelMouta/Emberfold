using Emberfold.Sim.Data;
using Emberfold.Sim.Villagers;

namespace Emberfold.Sim.Tests;

/// <summary>Task 12.3: nomads come to a town hall, wait, and join or leave.</summary>
public class NomadTests
{
    private static Simulation Village(bool townHall, int people = 20)
    {
        Simulation simulation = Scenario.Flat();
        if (townHall)
        {
            BuildingDef def = simulation.Data.Building("town_hall");
            simulation.Buildings.Add(def, 30, 20, def.Width, def.Height);
        }

        for (int i = 0; i < people; i++)
        {
            Scenario.Villager(simulation, 10 + (i % 10), 40 + (i / 10));
        }

        Scenario.NoBuilders(simulation);
        return simulation;
    }

    /// <summary>Runs until nomads are waiting (or the time is up); the ticks it took.</summary>
    private static int RunUntilNomads(Simulation simulation, int maxDays)
    {
        int day = simulation.Data.Config.Time.TicksPerDay;
        for (int i = 0; i < maxDays * day; i++)
        {
            simulation.Tick();
            simulation.Events.Clear();
            if (simulation.Nomads.Waiting > 0)
            {
                return i;
            }
        }

        return -1;
    }

    [Fact]
    public void WithoutATownHallNoNomadsCome()
    {
        Simulation simulation = Village(townHall: false);
        Assert.Equal(-1, RunUntilNomads(simulation, simulation.Data.Config.Nomads.FirstDays + 30));
    }

    [Fact]
    public void AGroupComesWaitsAndLeavesWithoutAnAnswer()
    {
        Simulation simulation = Village(townHall: true);
        NomadConfig config = simulation.Data.Config.Nomads;
        int day = simulation.Data.Config.Time.TicksPerDay;
        int took = RunUntilNomads(simulation, config.FirstDays + 5);
        Assert.InRange(took, (config.FirstDays - 2) * day, (config.FirstDays + 2) * day);
        int people = simulation.Villagers.Store.Slots.Count;
        Assert.InRange(simulation.Nomads.Waiting, Math.Max(2, people * config.SizeMinPercent / 100), Math.Max(2, people * config.SizeMaxPercent / 100));

        simulation.Run((config.WaitDays + 1) * day);
        Assert.Equal(0, simulation.Nomads.Waiting);
        Assert.Equal(people, simulation.Villagers.Store.Slots.Count);
    }

    [Fact]
    public void TakenInTheyJoinUnschooledWithLittleSkillAndNoTools()
    {
        Simulation simulation = Village(townHall: true);
        Assert.True(RunUntilNomads(simulation, simulation.Data.Config.Nomads.FirstDays + 5) >= 0);
        int before = simulation.Villagers.Store.Slots.Count;
        int highWater = simulation.Villagers.Store.Slots.HighWater;
        int waiting = simulation.Nomads.Waiting;
        simulation.Commands.Enqueue(new AcceptNomadsCommand());
        simulation.Tick();

        VillagerStore store = simulation.Villagers.Store;
        Assert.Equal(before + waiting, store.Slots.Count);
        Assert.Equal(0, simulation.Nomads.Waiting);
        NomadConfig config = simulation.Data.Config.Nomads;
        for (int v = highWater; v < store.Slots.HighWater; v++)
        {
            Assert.True(store.Slots.IsAlive(v));
            Assert.Equal(config.Skill, simulation.Villagers.SkillOf(v, Profession.Farmer));
            Assert.Equal(0, store.ToolWear[v]);
            Assert.Equal(0, store.SchoolTicks[v]);
            Assert.Equal(-1, store.Coat[v]);
        }
    }

    [Fact]
    public void AfterARefusalTheNextGroupIsSmaller()
    {
        Simulation simulation = Village(townHall: true, people: 40);
        NomadConfig config = simulation.Data.Config.Nomads;
        Assert.True(RunUntilNomads(simulation, config.FirstDays + 5) >= 0);
        simulation.Commands.Enqueue(new RefuseNomadsCommand());
        simulation.Tick();
        Assert.Equal(0, simulation.Nomads.Waiting);

        // The wait is longer for a village that is not content (task 32.4): at most the sad end of the scale.
        Assert.True(RunUntilNomads(simulation, (config.EveryDaysMax * simulation.Data.Config.Emigration.NomadsSadPercent / 100) + 5) >= 0);
        int people = simulation.Villagers.Store.Slots.Count;
        Assert.True(simulation.Nomads.Waiting <= Math.Max(2, people * config.SizeMaxPercent / 100 * config.AfterRefusalPercent / 100));
    }

    [Fact]
    public void NomadCommandsReplayExactly()
    {
        Simulation original = Village(townHall: true);
        Assert.True(RunUntilNomads(original, original.Data.Config.Nomads.FirstDays + 5) >= 0);
        original.Commands.Enqueue(new AcceptNomadsCommand());
        original.Run(10);

        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
        Assert.Contains(loaded.Commands.Log, logged => logged.Command is AcceptNomadsCommand);
        original.Run(original.Data.Config.Time.TicksPerDay * 20);
        loaded.Run(loaded.Data.Config.Time.TicksPerDay * 20);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
    }
}

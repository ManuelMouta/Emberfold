using Emberfold.Sim.Data;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Tests;

/// <summary>Task 13.2: a tornado destroys what is in its path, and nothing else.</summary>
public class TornadoTests
{
    private static int Add(Simulation simulation, string id, int x, int y)
    {
        BuildingDef def = simulation.Data.Building(id);
        return simulation.Buildings.Add(def, x, y, def.Width, def.Height).Slot;
    }

    [Fact]
    public void ATornadoDestroysWhatIsInItsPathAndThenLeaves()
    {
        Simulation simulation = Scenario.Flat(64, pantry: false);
        int hit = Add(simulation, "wooden_house", 20, 29); // spans rows 29-32: on the path (row 30)
        int spared = Add(simulation, "wooden_house", 20, 50);
        int field = Add(simulation, "crop_field", 40, 28);
        Scenario.Tree(simulation, 10, 30);
        Scenario.Tree(simulation, 10, 45);
        int victim = Scenario.Villager(simulation, 55, 30);
        int safe = Scenario.Villager(simulation, 55, 55);
        Scenario.NoBuilders(simulation);

        simulation.Tornado.Start(0, 30, 1, 0, simulation.Clock.Tick, simulation.Events);
        int deaths = 0;
        int ended = 0;
        for (int i = 0; i < 2000 && simulation.Tornado.Active; i++)
        {
            simulation.Tick();
            foreach (SimEvent e in simulation.Events.Pending)
            {
                deaths += e.Type == SimEventType.VillagerDied && e.B == (int)Villagers.DeathCause.Tornado ? 1 : 0;
                ended += e.Type == SimEventType.TornadoEnded ? 1 : 0;
            }

            simulation.Events.Clear();
        }

        Assert.False(simulation.Tornado.Active);
        Assert.Equal(1, ended);
        Assert.False(simulation.Buildings.Slots.IsAlive(hit));
        Assert.True(simulation.Buildings.Slots.IsAlive(spared));
        Assert.True(simulation.Buildings.Slots.IsAlive(field), "fields are left standing");
        Assert.Equal(FeatureKind.None, (FeatureKind)simulation.Grid.Feature[simulation.Grid.Index(10, 30)]);
        Assert.True(Features.IsTree((FeatureKind)simulation.Grid.Feature[simulation.Grid.Index(10, 45)]));
        Assert.Equal(1, deaths);
        Assert.False(simulation.Villagers.Store.Slots.IsAlive(victim));
        Assert.True(simulation.Villagers.Store.Slots.IsAlive(safe));
    }

    [Fact]
    public void TornadoesComeByChanceOnlyWithDisasters()
    {
        foreach (bool disasters in (ReadOnlySpan<bool>)[false, true])
        {
            Simulation simulation = Scenario.Flat(64, pantry: false, disasters: disasters);
            int tornadoes = 0;
            for (int day = 0; day < 20_000 && tornadoes == 0; day++)
            {
                simulation.Tornado.UpdateDay(day * 100L, simulation.Events);
                tornadoes += simulation.Tornado.Active ? 1 : 0;
            }

            Assert.Equal(disasters, tornadoes > 0);
        }
    }

    [Fact]
    public void AGameSavedDuringATornadoLoadsAndRunsTheSame()
    {
        Simulation original = Scenario.Flat(64);
        Add(original, "wooden_house", 30, 20);
        Add(original, "storage_barn", 30, 40);
        for (int i = 0; i < 6; i++)
        {
            Scenario.Villager(original, 10 + (i * 6), 33);
        }

        original.Tornado.Start(63, 0, -1, 1, original.Clock.Tick, original.Events);
        original.Run(300);
        Assert.True(original.Tornado.Active);

        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
        original.Run(1500);
        loaded.Run(1500);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
    }
}

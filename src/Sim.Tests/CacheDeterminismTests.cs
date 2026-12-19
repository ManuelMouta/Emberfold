using Emberfold.Sim.Data;
using Emberfold.Sim.Villagers;

namespace Emberfold.Sim.Tests;

/// <summary>
/// Task 30.2 (doc 13, F-038): answers cached for a tick must not survive into the
/// orders applied after it, or a loaded game, which works them out again, plays differently.
/// </summary>
public class CacheDeterminismTests
{
    private sealed record Village(Simulation Simulation, int School, int Hut, int Teacher);

    /// <summary>A staffed school with three pupils, and a gatherers' hut with nobody wanted yet.</summary>
    private static Village Build()
    {
        Simulation simulation = Scenario.Flat();
        int school = Add(simulation, "school", 20, 20);
        int hut = Add(simulation, "gatherers_hut", 40, 40);
        simulation.Commands.Enqueue(Workers(simulation, hut, 0));
        int teacher = Scenario.Villager(simulation, 18, 18);
        for (int i = 0; i < 3; i++)
        {
            simulation.Villagers.SpawnPerson(0, simulation.Grid.Index(16, 16 + i), simulation.Clock.Tick, -1, Sex.Female, 12);
        }

        Scenario.NoBuilders(simulation);
        simulation.Run(250);
        Assert.True(simulation.Villagers.IsStaffed(school));
        Assert.Equal(3, simulation.Villagers.PupilsAt(school));
        return new Village(simulation, school, hut, teacher);
    }

    private static int Add(Simulation simulation, string id, int x, int y)
    {
        BuildingDef def = simulation.Data.Building(id);
        return simulation.Buildings.Add(def, x, y, def.Width, def.Height).Slot;
    }

    private static SetWorkersCommand Workers(Simulation simulation, int building, int count) =>
        new(building, simulation.Buildings.Slots.IdOf(building).Generation, count);

    private static Simulation SaveAndLoad(Simulation simulation)
    {
        using var stream = new MemoryStream();
        SaveGame.Save(simulation, stream);
        stream.Position = 0;
        return SaveGame.Load(stream, TestWorld.Data);
    }

    [Fact]
    public void ATeacherLostAfterTheTickAskedGivesTheSameGameLoaded()
    {
        Village village = Build();
        Simulation live = village.Simulation;

        // What a death or a reassignment later in the same tick leaves behind.
        live.Villagers.Store.Workplace[village.Teacher] = -1;
        live.Villagers.Store.Profession[village.Teacher] = Profession.Laborer;
        Simulation loaded = SaveAndLoad(live);
        Assert.Equal(live.ComputeStateHash(), loaded.ComputeStateHash());

        foreach (Simulation game in new[] { live, loaded })
        {
            game.Commands.Enqueue(Workers(game, village.Hut, 4));
            game.ApplyCommands();
        }

        Assert.Equal(live.ComputeStateHash(), loaded.ComputeStateHash());
    }

    [Fact]
    public void TwoOrdersGiveTheSameGameTogetherOrApart()
    {
        Village village = Build();
        Simulation together = village.Simulation;
        Simulation apart = SaveAndLoad(together);

        together.Commands.Enqueue(Workers(together, village.School, 0));
        together.Commands.Enqueue(Workers(together, village.Hut, 4));
        together.ApplyCommands();

        apart.Commands.Enqueue(Workers(apart, village.School, 0));
        apart.ApplyCommands();
        apart = SaveAndLoad(apart);
        apart.Commands.Enqueue(Workers(apart, village.Hut, 4));
        apart.ApplyCommands();

        Assert.Equal(together.ComputeStateHash(), apart.ComputeStateHash());
    }
}

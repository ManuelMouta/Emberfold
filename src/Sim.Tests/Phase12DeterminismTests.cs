namespace Banished2.Sim.Tests;

/// <summary>
/// The state added in Phase 12 (schooling, the town hall's history by stage
/// and stock, nomads waiting and taken in) saved and loaded with real values,
/// and the game replayed from its saved log.
/// </summary>
public class Phase12DeterminismTests
{
    [Fact]
    public void AVillageWithASchoolAndNomadsSavesLoadsAndReplaysExactly()
    {
        // A seed whose bot village has pupils and takes in nomads within five years. The seed
        // only sets the scene; it was re-picked when the bot and the diseases changed (doc 05, D35, D36).
        Simulation original = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new World.MapGenParams(4, 256, 256), "fair", "medium"));
        var bot = new ReferenceBot();
        int joined = 0;
        for (int i = 0; i < original.Clock.TicksPerYear * 5; i++)
        {
            bot.Update(original);
            original.Tick();
            foreach (SimEvent e in original.Events.Pending)
            {
                joined += e.Type == SimEventType.NomadsJoined ? e.A : 0;
            }

            original.Events.Clear();
        }

        int pupils = 0;
        int schooled = 0;
        Villagers.VillagerStore people = original.Villagers.Store;
        for (int v = 0; v < people.Slots.HighWater; v++)
        {
            pupils += people.Slots.IsAlive(v) && original.Villagers.IsPupil(v) ? 1 : 0;
            schooled += people.Slots.IsAlive(v) && people.SchoolTicks[v] > 0 ? 1 : 0;
        }

        Assert.True(pupils > 0, "pupils at school");
        Assert.True(schooled > pupils, "schooling kept after school");
        Assert.True(joined > 0, "nomads taken in");
        Assert.True(original.Nomads.NextArrival > original.Clock.Tick, "the next group is due");

        // The saved log replays to the same game.
        Simulation replayed = Simulation.Replay(TestWorld.Data, original.Params, original.Commands.Log, original.Clock.Tick);
        Assert.Equal(original.ComputeStateHash(), replayed.ComputeStateHash());

        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
        Assert.Equal(original.Nomads.NextArrival, loaded.Nomads.NextArrival);

        // Both run on (another group may arrive and wait) and stay in step.
        for (int i = 0; i < original.Clock.TicksPerYear; i++)
        {
            original.Tick();
            loaded.Tick();
        }

        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
    }
}

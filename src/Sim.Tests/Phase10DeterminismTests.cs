namespace Banished2.Sim.Tests;

/// <summary>
/// The state added in Phase 10 (happiness, grief and joy, ale, herbs, graves,
/// illness and immunity, the new history series and random streams) saved and
/// loaded with real values, and the game replayed from its saved log.
/// </summary>
public class Phase10DeterminismTests
{
    [Fact]
    public void AVillageWithItsJoysAndIllsSavesLoadsAndReplaysExactly()
    {
        Simulation original = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new World.MapGenParams(5, 256, 256), "fair", "easy"));
        var bot = new ReferenceBot();
        for (int i = 0; i < original.Clock.TicksPerYear * 4; i++)
        {
            bot.Update(original);
            original.Tick();
            original.Events.Clear();
        }

        Villagers.VillagerStore store = original.Villagers.Store;
        var happiness = new HashSet<int>();
        bool joy = false, ale = false;
        for (int v = 0; v < store.Slots.HighWater; v++)
        {
            if (store.Slots.IsAlive(v))
            {
                happiness.Add(store.Happiness[v]);
                joy |= store.JoyUntil[v] > original.Clock.Tick;
                ale |= store.AleUntil[v] > 0;
            }
        }

        Assert.True(happiness.Count > 3, "happiness varies");
        Assert.True(joy, "a recent wedding or birth");
        Assert.True(ale, "someone has had an ale");
        Assert.True(original.Statistics.Max(Statistics.StatSeries.Happiness) > 0);

        // The saved log replays to the same game.
        Simulation replayed = Simulation.Replay(TestWorld.Data, original.Params, original.Commands.Log, original.Clock.Tick);
        Assert.Equal(original.ComputeStateHash(), replayed.ComputeStateHash());

        // Someone falls ill, and someone has a grave, before saving.
        int patient = -1;
        for (int v = 0; v < store.Slots.HighWater && patient < 0; v++)
        {
            patient = store.Slots.IsAlive(v) ? v : -1;
        }

        original.Villagers.Infect(patient, 4, original.Clock.Tick);
        int cemetery = -1;
        for (int b = 0; b < original.Buildings.Slots.HighWater; b++)
        {
            cemetery = original.Buildings.Slots.IsAlive(b) && original.Buildings.DefOf(b).IsCemetery ? b : cemetery;
        }

        Assert.True(cemetery >= 0, "a cemetery");
        (int x, int y, _, _) = original.Buildings.RectOf(cemetery);
        original.Villagers.Graves.Add(original.Grid.Index(x + 1, y + 1), original.Clock.Tick + original.Clock.TicksPerYear, original.Buildings.Slots.IdOf(cemetery));

        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());

        original.Run(original.Clock.TicksPerYear / 2);
        loaded.Run(loaded.Clock.TicksPerYear / 2);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
    }
}

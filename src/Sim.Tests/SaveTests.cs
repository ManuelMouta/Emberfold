using Emberfold.Sim.World;

namespace Emberfold.Sim.Tests;

public class SaveGameTests
{
    [Fact]
    public void LoadedGameContinuesExactlyLikeTheOriginal()
    {
        Simulation original = TestWorld.NewSimulation(seed: 21);
        original.Run(original.Clock.TicksPerYear / 3);

        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);

        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
        Assert.Equal(original.Clock.Tick, loaded.Clock.Tick);
        Assert.Equal(original.Params, loaded.Params);

        original.Run(original.Clock.TicksPerYear);
        loaded.Run(loaded.Clock.TicksPerYear);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
    }

    [Fact]
    public void SnapshotIsFrozenAtCaptureTime()
    {
        Simulation simulation = TestWorld.NewSimulation(seed: 23);
        simulation.Run(500);
        ulong hashAtCapture = simulation.ComputeStateHash();

        SaveGame.Snapshot snapshot = SaveGame.Capture(simulation);

        // The game keeps running (and changing the map) while the snapshot is written.
        simulation.Commands.Enqueue(new ClearFeaturesCommand(0, 0, 127, 127));
        simulation.Run(2000);
        Assert.NotEqual(hashAtCapture, simulation.ComputeStateHash());

        using var stream = new MemoryStream();
        snapshot.WriteTo(stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);

        Assert.Equal(hashAtCapture, loaded.ComputeStateHash());
    }

    [Fact]
    public void SummaryIsReadableWithoutLoadingTheGame()
    {
        var parameters = TestWorld.Params(seed: 24) with { VillageName = "Vale Escuro", DifficultyId = "easy" };
        Simulation simulation = Simulation.CreateNew(TestWorld.Data, parameters);
        simulation.Run(simulation.Clock.TicksPerYear + (simulation.Clock.TicksPerYear / 12 * 2));

        using var stream = new MemoryStream();
        SaveGame.Save(simulation, stream);
        stream.Position = 0;
        SaveSummary summary = SaveGame.ReadSummary(stream);

        Assert.Equal(new SaveSummary("Vale Escuro", 2, 2, "fair", "easy", 24), summary);
    }

    [Fact]
    public void CorruptedFilesAreRejected()
    {
        Simulation simulation = TestWorld.NewSimulation(seed: 22);
        using var stream = new MemoryStream();
        SaveGame.Save(simulation, stream);
        byte[] bytes = stream.ToArray();

        byte[] badHash = (byte[])bytes.Clone();
        badHash[9] ^= 0xFF; // inside the stored state hash
        Assert.Throws<InvalidDataException>(() => SaveGame.Load(new MemoryStream(badHash), TestWorld.Data));

        byte[] truncated = bytes[..(bytes.Length / 2)];
        Assert.Throws<InvalidDataException>(() => SaveGame.Load(new MemoryStream(truncated), TestWorld.Data));

        byte[] notASave = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16];
        Assert.Throws<InvalidDataException>(() => SaveGame.Load(new MemoryStream(notASave), TestWorld.Data));
        Assert.Throws<InvalidDataException>(() => SaveGame.Load(new MemoryStream([1, 2]), TestWorld.Data));
    }
}

public class CommandLogTests
{
    [Fact]
    public void ReplayingTheLogReproducesTheGame()
    {
        Simulation original = TestWorld.NewSimulation(seed: 51);
        original.Run(300);
        original.Commands.Enqueue(new ClearFeaturesCommand(10, 10, 40, 40));
        original.Commands.Enqueue(new ClearFeaturesCommand(60, 5, 70, 90));
        original.Run(4000);
        original.Commands.Enqueue(new ClearFeaturesCommand(0, 100, 127, 127));
        original.Run(9000);

        Assert.Equal(3, original.Commands.Log.Count);
        Assert.Equal(300, original.Commands.Log[0].Tick);
        Assert.Equal(4300, original.Commands.Log[2].Tick);

        Simulation replayed = Simulation.Replay(TestWorld.Data, original.Params, original.Commands.Log, original.Clock.Tick);
        Assert.Equal(original.ComputeStateHash(), replayed.ComputeStateHash());
    }

    [Fact]
    public void TheLogSurvivesSavingAndStillReplays()
    {
        Simulation original = TestWorld.NewSimulation(seed: 52);
        original.Run(100);
        original.Commands.Enqueue(new ClearFeaturesCommand(5, 5, 50, 50));
        original.Run(2000);

        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);

        Assert.Equal(original.Commands.Log, loaded.Commands.Log);

        Simulation replayed = Simulation.Replay(TestWorld.Data, loaded.Params, loaded.Commands.Log, loaded.Clock.Tick);
        Assert.Equal(loaded.ComputeStateHash(), replayed.ComputeStateHash());
    }

    [Fact]
    public void ReplayReproducesDeathsAndWorkerCommands()
    {
        // Harsh climate, no houses: the settlers freeze in the first winter.
        Simulation original = TestWorld.NewSimulation(seed: 53, climate: "harsh");
        original.Commands.Enqueue(new SetProfessionCommand(Villagers.Profession.WoodCutter, 2));
        original.Commands.Enqueue(new SetWorkersCommand(0, 1, 1));
        original.Run(100);
        original.Commands.Enqueue(new SetProfessionCommand(Villagers.Profession.Builder, 3));

        int deaths = 0;
        for (int i = 0; i < 36_000 && deaths == 0; i++)
        {
            original.Tick();
            foreach (SimEvent e in original.Events.Pending)
            {
                deaths += e.Type == SimEventType.VillagerDied ? 1 : 0;
            }

            original.Events.Clear();
        }

        Assert.True(deaths > 0, "Somebody should have died in the first year.");
        original.Run(500);

        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Simulation replayed = Simulation.Replay(TestWorld.Data, loaded.Params, loaded.Commands.Log, loaded.Clock.Tick);
        Assert.Equal(original.ComputeStateHash(), replayed.ComputeStateHash());
    }
}

public class SaveStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "b2-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }

        GC.SuppressFinalize(this);
    }

    [Fact]
    public void WritesListsAndLoadsSaves()
    {
        var store = new SaveStore(_directory);
        Assert.Empty(store.List());

        Simulation simulation = TestWorld.NewSimulation(seed: 61);
        simulation.Run(200);
        store.Write(SaveGame.Capture(simulation), "Vila/Nova");

        Assert.True(store.Exists("Vila/Nova"));
        Assert.False(File.Exists(store.PathFor("Vila/Nova") + ".tmp"));

        IReadOnlyList<SaveEntry> entries = store.List();
        SaveEntry entry = Assert.Single(entries);
        Assert.Equal("Vila_Nova", entry.Name);
        Assert.NotNull(entry.Summary);

        Simulation loaded = store.Load("Vila/Nova", TestWorld.Data);
        Assert.Equal(simulation.ComputeStateHash(), loaded.ComputeStateHash());
    }

    [Fact]
    public void DamagedFilesAreListedWithAnError()
    {
        var store = new SaveStore(_directory);
        Directory.CreateDirectory(_directory);
        File.WriteAllBytes(store.PathFor("estragado"), [1, 2, 3]);

        SaveEntry entry = Assert.Single(store.List());
        Assert.Null(entry.Summary);
        Assert.NotNull(entry.Error);
    }

    [Theory]
    [InlineData("Vila: \"Nova\" <1>?*|", "Vila_ _Nova_ _1____")]
    [InlineData("a\\b/c.d\te", "a_b_c_d_e")]
    [InlineData("con", "con_")]
    [InlineData("LPT9", "LPT9_")]
    [InlineData("Com", "Com")]
    [InlineData("Constança", "Constança")]
    [InlineData("   ", "jogo")]
    public void NamesSuitWindowsOnEverySystem(string village, string file) =>
        Assert.Equal(file, SaveStore.Sanitize(village));

    [Fact]
    public void AFileNamedByHandStillLoadsAndDeletes()
    {
        var store = new SaveStore(_directory);
        Simulation simulation = TestWorld.NewSimulation(seed: 63);
        store.Write(SaveGame.Capture(simulation), "copia");
        File.Move(store.PathFor("copia"), Path.Combine(_directory, "copia.do.mac" + SaveStore.Extension));

        string listed = Assert.Single(store.List()).Name;
        Assert.Equal(simulation.ComputeStateHash(), store.Load(listed, TestWorld.Data).ComputeStateHash());
        store.Delete(listed);
        Assert.Empty(store.List());
    }

    [Theory]
    [InlineData("Vila: Nova")]
    [InlineData("Vila: Nova-2")]
    public void AGameSavedUnderItsOldNameKeepsThatFile(string oldName)
    {
        if (OperatingSystem.IsWindows())
        {
            return; // such a file name never existed there
        }

        var store = new SaveStore(_directory);
        var parameters = new NewGameParams(new World.MapGenParams(64, 128, 128), "fair", "hard", "Vila: Nova");
        store.Write(SaveGame.Capture(Simulation.CreateNew(TestWorld.Data, parameters)), "x");
        File.Move(store.PathFor("x"), Path.Combine(_directory, oldName + SaveStore.Extension));

        Assert.Equal(oldName, store.NameFor(parameters));
    }

    [Fact]
    public void OverwritingKeepsOnlyTheNewestVersion()
    {
        var store = new SaveStore(_directory);
        Simulation simulation = TestWorld.NewSimulation(seed: 62);
        store.Write(SaveGame.Capture(simulation), SaveStore.AutosaveName);
        simulation.Run(1000);
        store.Write(SaveGame.Capture(simulation), SaveStore.AutosaveName);

        Simulation loaded = store.Load(SaveStore.AutosaveName, TestWorld.Data);
        Assert.Equal(simulation.Clock.Tick, loaded.Clock.Tick);
        Assert.Single(Directory.GetFiles(_directory));
    }
}

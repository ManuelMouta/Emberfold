using Banished2.Sim.World;

namespace Banished2.Sim.Tests;

/// <summary>Task 18.2: the smaller bugs of the test campaign (docs/09-resultados-testes.md).</summary>
public sealed class CampaignBugTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "b2-bugs-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private static byte[] SaveBytes(Simulation simulation)
    {
        using var stream = new MemoryStream();
        SaveGame.Save(simulation, stream);
        return stream.ToArray();
    }

    /// <summary>F-004: a damaged name in the header threw FormatException and the main menu never opened.</summary>
    [Fact]
    public void ADamagedHeaderIsListedWithAnErrorLikeAnyOtherDamage()
    {
        var store = new SaveStore(_directory);
        Directory.CreateDirectory(_directory);
        byte[] bytes = SaveBytes(TestWorld.NewSimulation(seed: 31));
        bytes.AsSpan(16, 6).Fill(0xFF); // the length of the village name
        File.WriteAllBytes(store.PathFor("estragado"), bytes);

        SaveEntry entry = Assert.Single(store.List());

        Assert.Null(entry.Summary);
        Assert.NotNull(entry.Error);
        Assert.Throws<InvalidDataException>(() => store.Load("estragado", TestWorld.Data));
    }

    /// <summary>F-009: wrong bytes anywhere in the file give InvalidDataException or load, never anything else.</summary>
    [Fact]
    public void AWrongByteAnywhereNeverThrowsAnythingElse()
    {
        byte[] bytes = SaveBytes(Simulation.CreateNew(TestWorld.Data, TestWorld.Params(seed: 32, size: 64)));
        for (int i = 0; i < 1500; i++)
        {
            byte[] damaged = (byte[])bytes.Clone();
            int at = (int)((i * 7919L) % bytes.Length);
            damaged[at] ^= (byte)(1 << (i % 8));

            Exception? error = Record.Exception(() => SaveGame.Load(new MemoryStream(damaged), TestWorld.Data));

            Assert.True(error is null or InvalidDataException or IOException, $"byte {at}: {error}");
        }
    }

    /// <summary>F-010: villages whose names make the same file name wrote over each other.</summary>
    [Theory]
    [InlineData("Vila", "vila")]
    [InlineData("a_b", "a/b")]
    public void TwoVillagesNeverShareASaveFile(string first, string second)
    {
        var store = new SaveStore(_directory);
        Simulation simulation = TestWorld.NewSimulation(seed: 33);
        string firstName = store.NameFor(first);
        store.Write(SaveGame.Capture(Named(first)), firstName);

        string secondName = store.NameFor(second);
        store.Write(SaveGame.Capture(Named(second)), secondName);

        Assert.Equal(first, store.Load(firstName, TestWorld.Data).Params.VillageName);
        Assert.Equal(second, store.Load(secondName, TestWorld.Data).Params.VillageName);
        Assert.Equal(firstName, store.NameFor(first)); // the same file every time
        Assert.Equal(secondName, store.NameFor(second));
        store.Delete(firstName);
        Assert.Equal(secondName, store.NameFor(second));

        Simulation Named(string name) =>
            Simulation.CreateNew(TestWorld.Data, simulation.Params with { VillageName = name });
    }

    [Theory]
    [InlineData("autosave")]
    [InlineData("AutoSave")]
    public void NoVillageSavesOverTheAutosave(string village)
    {
        var store = new SaveStore(_directory);

        Assert.NotEqual(SaveStore.AutosaveName, store.NameFor(village), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>F-017: x + width overflowed and the building was placed off the map.</summary>
    [Theory]
    [InlineData(int.MaxValue, int.MaxValue)]
    [InlineData(int.MaxValue - 1, 10)]
    [InlineData(10, int.MaxValue - 1)]
    public void ABuildingFarOffTheMapIsRefused(int x, int y)
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        int before = simulation.Buildings.Slots.Count;

        simulation.Commands.Enqueue(new PlaceBuildingCommand("wooden_house", x, y, 4, 4));
        simulation.Tick();

        Assert.Equal(before, simulation.Buildings.Slots.Count);
    }

    /// <summary>F-018: a barter with lists of different sizes was logged and then broke every save.</summary>
    [Fact]
    public void ABarterWithMismatchedListsCannotBeMade()
    {
        Assert.Throws<ArgumentException>(() => new TradeCommand(0, 0, [1, 2, 3], [1], [], []));
        Assert.Throws<ArgumentException>(() => new TradeCommand(0, 0, [], [], [1], []));
        Assert.Throws<ArgumentException>(() => new TradeCommand(0, 0, new int[300], new int[300], [], []));
    }

    /// <summary>F-019: a marked tree that died of old age left the mark behind for ever.</summary>
    [Fact]
    public void AMarkedTreeThatDiesOfOldAgeTakesItsMarkWithIt()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        Scenario.Tree(simulation, 30, 30, growth: byte.MaxValue);
        simulation.Commands.Enqueue(new MarkGatherCommand(30, 30, 30, 30));
        simulation.Tick();
        Assert.Equal(1, simulation.Tasks.Slots.Count);

        for (int i = 0; i < 2_000_000 && simulation.Grid.FeatureAt(30, 30) != FeatureKind.None; i++)
        {
            simulation.Tick();
            simulation.Events.Clear();
        }

        Assert.Equal(FeatureKind.None, simulation.Grid.FeatureAt(30, 30));
        Assert.Equal(0, simulation.Tasks.Slots.Count);
    }
}

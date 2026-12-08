using Banished2.Sim.Data;
using Banished2.Sim.Villagers;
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

    /// <summary>F-021: an old save has no hash check; a wrong byte in its body loaded a different game.</summary>
    [Theory]
    [InlineData("v12.b2save")]
    [InlineData("v31.b2save")]
    public void AWrongByteInAnOldSaveNeverLoadsADifferentGame(string file)
    {
        byte[] bytes = File.ReadAllBytes(Path.Combine(CompatibilityTests.SavesDirectory(), file));
        ulong expected = SaveGame.Load(new MemoryStream(bytes), TestWorld.Data).ComputeStateHash();
        int body = HeaderLength(bytes);
        int changed = 0;
        for (int i = 0; i < 300; i++)
        {
            byte[] damaged = (byte[])bytes.Clone();
            int at = body + (int)((i * 7919L) % (bytes.Length - body));
            damaged[at] ^= (byte)(1 << (i % 8));
            try
            {
                changed += SaveGame.Load(new MemoryStream(damaged), TestWorld.Data).ComputeStateHash() != expected ? 1 : 0;
            }
            catch (InvalidDataException)
            {
            }
        }

        Assert.Equal(0, changed);
    }

    /// <summary>Where the compressed body starts: after magic, version, hash and the summary.</summary>
    private static int HeaderLength(byte[] bytes)
    {
        using var reader = new BinaryReader(new MemoryStream(bytes));
        reader.ReadBytes(16);
        reader.ReadString();
        reader.ReadInt32();
        reader.ReadInt32();
        reader.ReadString();
        reader.ReadString();
        reader.ReadUInt64();
        return (int)reader.BaseStream.Position;
    }

    private static NewGameParams Game(string village, ulong seed = 33, string difficulty = "hard") =>
        TestWorld.Params(seed) with { VillageName = village, DifficultyId = difficulty };

    /// <summary>F-010: two games whose names make the same file name wrote over each other.</summary>
    [Theory]
    [InlineData("Vila", "vila", 33UL)]
    [InlineData("a_b", "a/b", 33UL)]
    [InlineData("Vila", "Vila", 34UL)] // the very same name on another map
    public void TwoGamesNeverShareASaveFile(string first, string second, ulong secondSeed)
    {
        var store = new SaveStore(_directory);
        NewGameParams one = Game(first);
        NewGameParams two = Game(second, secondSeed);
        string firstName = store.NameFor(one);
        store.Write(SaveGame.Capture(Simulation.CreateNew(TestWorld.Data, one)), firstName);

        string secondName = store.NameFor(two);
        store.Write(SaveGame.Capture(Simulation.CreateNew(TestWorld.Data, two)), secondName);

        Assert.NotEqual(firstName, secondName, StringComparer.OrdinalIgnoreCase);
        Assert.Equal(one.Map.Seed, store.Load(firstName, TestWorld.Data).Params.Map.Seed);
        Assert.Equal(second, store.Load(secondName, TestWorld.Data).Params.VillageName);
        Assert.Equal(firstName, store.NameFor(one)); // the same file every time, which is what quick load reads
        Assert.Equal(secondName, store.NameFor(two));
        store.Delete(firstName);
        Assert.Equal(secondName, store.NameFor(two));
    }

    [Theory]
    [InlineData("autosave")]
    [InlineData("AutoSave")]
    public void NoVillageSavesOverTheAutosave(string village)
    {
        var store = new SaveStore(_directory);

        Assert.NotEqual(SaveStore.AutosaveName, store.NameFor(Game(village)), StringComparer.OrdinalIgnoreCase);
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

    /// <summary>F-026: going for firewood with full hands, what was carried vanished.</summary>
    [Fact]
    public void GoingForFirewoodWithFullHandsLosesNothing()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        int logs = simulation.Data.Resource("log").Index;
        int firewood = simulation.Data.Resource("firewood").Index;
        int stockpile = Scenario.Stockpile(simulation, 45, 5);
        BuildingDef cartDef = simulation.Data.Building(GameData.SettlersCartId);
        int cart = simulation.Buildings.Add(cartDef, 55, 5, cartDef.Width, cartDef.Height).Slot;
        simulation.Buildings.Deposit(cart, firewood, 100);
        BuildingDef houseDef = simulation.Data.Building("wooden_house");
        int house = simulation.Buildings.Add(houseDef, 40, 40, houseDef.Width, houseDef.Height).Slot;
        int villager = Scenario.Villager(simulation, 10, 10);
        VillagerStore store = simulation.Villagers.Store;
        store.Home[villager] = house;
        store.HomeGeneration[villager] = simulation.Buildings.Slots.IdOf(house).Generation;
        store.CarryResource[villager] = logs;
        store.CarryAmount[villager] = 5;
        store.Warmth[villager] = simulation.Data.Config.Needs.ColdAt - 100;

        long start = simulation.Clock.Tick;
        for (int i = 1; i <= 3000 && store.CarryResource[villager] != firewood; i++)
        {
            simulation.Villagers.Tick(start + i, false, 0f);
        }

        Assert.Equal(firewood, store.CarryResource[villager]);
        Assert.Equal(5, simulation.Buildings.AmountOf(stockpile, logs) + simulation.Buildings.AmountOf(cart, logs));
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

namespace Emberfold.Sim.Tests;

/// <summary>
/// Task 7.13: every save format still supported has a reference file in
/// src/Sim.Tests/saves (one per version, "v{N}.b2save"), and each must keep
/// loading and running. Write the file for the current version, before the
/// format changes, with:
/// <c>B2_WRITE_REFERENCE_SAVE=1 dotnet test src/Sim.Tests --filter WriteReferenceSave</c>.
/// </summary>
public class CompatibilityTests
{
    private const ulong ReferenceSeed = 7;
    private const int ReferenceTicks = 9000; // three months of a played start: houses, fields, people

    public static TheoryData<string> ReferenceFiles()
    {
        var files = new TheoryData<string>();
        foreach (string path in Directory.EnumerateFiles(SavesDirectory(), "v*.b2save").Order(StringComparer.Ordinal))
        {
            files.Add(Path.GetFileName(path));
        }

        return files;
    }

    [Theory]
    [MemberData(nameof(ReferenceFiles))]
    public void ReferenceSavesStillLoadAndRun(string file)
    {
        using FileStream stream = File.OpenRead(Path.Combine(SavesDirectory(), file));
        Simulation simulation = SaveGame.Load(stream, TestWorld.Data);

        Assert.Equal("Referência", simulation.Params.VillageName);
        Assert.Equal(ReferenceTicks, simulation.Clock.Tick);
        int people = simulation.Villagers.Store.Slots.Count;
        Assert.True(people > 0);

        simulation.Run(2000);
        Assert.True(simulation.Villagers.Store.Slots.Count >= people - 1);
    }

    [Fact]
    public void TheCurrentVersionHasAReferenceSave()
    {
        Assert.True(
            File.Exists(Path.Combine(SavesDirectory(), $"v{SaveGame.Version}.b2save")),
            $"Write the reference save for version {SaveGame.Version} (see {nameof(CompatibilityTests)}).");
    }

    [Fact]
    public void WriteReferenceSave()
    {
        if (Environment.GetEnvironmentVariable("B2_WRITE_REFERENCE_SAVE") != "1")
        {
            return;
        }

        Simulation simulation = Simulation.CreateNew(
            TestWorld.Data,
            new NewGameParams(new World.MapGenParams(ReferenceSeed, 128, 128), "fair", "hard", "Referência"));
        var bot = new ReferenceBot();
        for (int i = 0; i < ReferenceTicks; i++)
        {
            bot.Update(simulation);
            simulation.Tick();
            simulation.Events.Clear();
        }

        string path = Path.Combine(SavesDirectory(), $"v{SaveGame.Version}.b2save");
        using FileStream stream = File.Create(path);
        SaveGame.Save(simulation, stream);
    }

    /// <summary>The source folder (not the build output), so new reference files land in the repository.</summary>
    internal static string SavesDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, "src", "Sim.Tests", "saves");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("src/Sim.Tests/saves not found.");
    }
}

using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Banished2.Sim.Data;

/// <summary>Where definition files come from (a folder on disk, a game package, a test).</summary>
public interface IDataSource
{
    string ReadText(string fileName);
}

public sealed class DirectoryDataSource(string directory) : IDataSource
{
    public string ReadText(string fileName) => File.ReadAllText(Path.Combine(directory, fileName));
}

/// <summary>
/// Finds the game's data folder on disk for tests and benchmarks. The files
/// live inside the Godot project (src/Game/data) so that they ship with the
/// exported game; the game itself reads them through Godot, not from disk.
/// </summary>
public static class DataLocator
{
    private static readonly string[] Candidates = [Path.Combine("src", "Game", "data"), "data"];

    /// <summary>Walks up from <paramref name="startDirectory"/> until the data folder is found.</summary>
    public static string FindDataDirectory(string? startDirectory = null)
    {
        var directory = new DirectoryInfo(startDirectory ?? AppContext.BaseDirectory);
        while (directory is not null)
        {
            foreach (string relative in Candidates)
            {
                string candidate = Path.Combine(directory.FullName, relative);
                if (File.Exists(Path.Combine(candidate, GameData.ConfigFile)))
                {
                    return candidate;
                }
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException($"Could not find the game's data folder (src/Game/data/{GameData.ConfigFile}).");
    }
}

public sealed class InMemoryDataSource(IReadOnlyDictionary<string, string> files) : IDataSource
{
    public string ReadText(string fileName) =>
        files.TryGetValue(fileName, out string? text)
            ? text
            : throw new FileNotFoundException($"Data file '{fileName}' not provided.", fileName);
}

/// <summary>Thrown when the definition files are missing, malformed or inconsistent.</summary>
public sealed class GameDataException(IReadOnlyList<string> errors)
    : Exception("Invalid game data:\n - " + string.Join("\n - ", errors))
{
    public IReadOnlyList<string> Errors { get; } = errors;
}

/// <summary>
/// All static definitions of the game, loaded once and immutable afterwards.
/// Loading validates every cross reference so that mistakes in the data files
/// fail at startup with a clear message, not in the middle of a game.
/// </summary>
public sealed class GameData
{
    // ".jsonc" (JSON with comments): Godot would try to parse ".json" files as
    // strict JSON resources and reject the comments that document the values.
    public const string ConfigFile = "config.jsonc";
    public const string ResourcesFileName = "resources.jsonc";
    public const string BuildingsFileName = "buildings.jsonc";
    public const string ClimatesFileName = "climates.jsonc";
    public const string DifficultiesFileName = "difficulties.jsonc";

    /// <summary>Every file that makes up the game data, for packaging checks.</summary>
    public static readonly string[] AllFiles = [ConfigFile, ResourcesFileName, BuildingsFileName, ClimatesFileName, DifficultiesFileName];

    private readonly Dictionary<string, ResourceDef> _resourcesById;
    private readonly Dictionary<string, BuildingDef> _buildingsById;
    private readonly Dictionary<string, ClimateDef> _climatesById;
    private readonly Dictionary<string, DifficultyDef> _difficultiesById;

    private GameData(
        SimConfig config,
        ResourceDef[] resources,
        BuildingDef[] buildings,
        ClimateDef[] climates,
        DifficultyDef[] difficulties)
    {
        Config = config;
        Resources = resources;
        Buildings = buildings;
        Climates = climates;
        Difficulties = difficulties;
        _resourcesById = resources.ToDictionary(r => r.Id);
        _buildingsById = buildings.ToDictionary(b => b.Id);
        _climatesById = climates.ToDictionary(c => c.Id);
        _difficultiesById = difficulties.ToDictionary(d => d.Id);
    }

    public SimConfig Config { get; }

    public IReadOnlyList<ResourceDef> Resources { get; }

    public IReadOnlyList<BuildingDef> Buildings { get; }

    public IReadOnlyList<ClimateDef> Climates { get; }

    public IReadOnlyList<DifficultyDef> Difficulties { get; }

    public ResourceDef Resource(string id) => _resourcesById[id];

    public BuildingDef Building(string id) => _buildingsById[id];

    public ClimateDef Climate(string id) => _climatesById[id];

    public DifficultyDef Difficulty(string id) => _difficultiesById[id];

    public bool HasClimate(string id) => _climatesById.ContainsKey(id);

    public bool HasDifficulty(string id) => _difficultiesById.ContainsKey(id);

    public static GameData Load(IDataSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var errors = new List<string>();

        SimConfig? config = Read(source, ConfigFile, DataJsonContext.Default.SimConfig, errors);
        ResourceDef[]? resources = Read(source, ResourcesFileName, DataJsonContext.Default.ResourcesFile, errors)?.Resources;
        BuildingDef[]? buildings = Read(source, BuildingsFileName, DataJsonContext.Default.BuildingsFile, errors)?.Buildings;
        ClimateDef[]? climates = Read(source, ClimatesFileName, DataJsonContext.Default.ClimatesFile, errors)?.Climates;
        DifficultyDef[]? difficulties = Read(source, DifficultiesFileName, DataJsonContext.Default.DifficultiesFile, errors)?.Difficulties;

        if (config is null || resources is null || buildings is null || climates is null || difficulties is null)
        {
            throw new GameDataException(errors);
        }

        Validate(config, resources, buildings, climates, difficulties, errors);
        if (errors.Count > 0)
        {
            throw new GameDataException(errors);
        }

        return new GameData(config, resources, buildings, climates, difficulties);
    }

    /// <summary>Loads the definitions from the repository's /data folder (development and tests).</summary>
    public static GameData LoadFromDirectory(string directory) => Load(new DirectoryDataSource(directory));

    private static T? Read<T>(IDataSource source, string fileName, JsonTypeInfo<T> typeInfo, List<string> errors)
        where T : class
    {
        try
        {
            T? value = JsonSerializer.Deserialize(source.ReadText(fileName), typeInfo);
            if (value is null)
            {
                errors.Add($"{fileName}: file is empty.");
            }

            return value;
        }
        catch (Exception e) when (e is JsonException or IOException)
        {
            errors.Add($"{fileName}: {e.Message}");
            return null;
        }
    }

    private static void Validate(
        SimConfig config,
        ResourceDef[] resources,
        BuildingDef[] buildings,
        ClimateDef[] climates,
        DifficultyDef[] difficulties,
        List<string> errors)
    {
        if (config.Time.TicksPerSecond <= 0 || config.Time.TicksPerDay <= 0 || config.Time.DaysPerMonth <= 0)
        {
            errors.Add($"{ConfigFile}: time values must be positive.");
        }

        if (config.Ecology.CycleTicks <= 0)
        {
            errors.Add($"{ConfigFile}: ecology.cycleTicks must be positive.");
        }

        CheckUniqueIds(resources.Select(r => r.Id), ResourcesFileName, errors);
        CheckUniqueIds(buildings.Select(b => b.Id), BuildingsFileName, errors);
        CheckUniqueIds(climates.Select(c => c.Id), ClimatesFileName, errors);
        CheckUniqueIds(difficulties.Select(d => d.Id), DifficultiesFileName, errors);

        var resourceIndex = new Dictionary<string, int>();
        for (int i = 0; i < resources.Length; i++)
        {
            resources[i].Index = i;
            resourceIndex.TryAdd(resources[i].Id, i);
            if (resources[i].Weight <= 0)
            {
                errors.Add($"{ResourcesFileName}: '{resources[i].Id}' must have a positive weight.");
            }
        }

        var buildingIds = buildings.Select(b => b.Id).ToHashSet();
        foreach (BuildingDef building in buildings)
        {
            var cost = new List<ResourceAmount>();
            foreach ((string resourceId, int amount) in building.Cost.Items)
            {
                if (!resourceIndex.TryGetValue(resourceId, out int index))
                {
                    errors.Add($"{BuildingsFileName}: '{building.Id}' costs unknown resource '{resourceId}'.");
                }
                else if (amount <= 0)
                {
                    errors.Add($"{BuildingsFileName}: '{building.Id}' has a non-positive cost for '{resourceId}'.");
                }
                else
                {
                    cost.Add(new ResourceAmount(index, amount));
                }
            }

            // Sorted so that iteration order never depends on JSON key order.
            cost.Sort((a, b) => a.ResourceIndex.CompareTo(b.ResourceIndex));
            building.ResolvedCost = [.. cost];

            if (building.Resizable)
            {
                if (building.MinSize <= 0 || building.MaxSize < building.MinSize)
                {
                    errors.Add($"{BuildingsFileName}: '{building.Id}' is resizable and needs 0 < minSize <= maxSize.");
                }
            }
            else if (building.Width <= 0 || building.Height <= 0)
            {
                errors.Add($"{BuildingsFileName}: '{building.Id}' must have a positive footprint.");
            }
        }

        foreach (ClimateDef climate in climates)
        {
            if (climate.MonthlyMeanC.Length != Time.SimClock.MonthsPerYear)
            {
                errors.Add($"{ClimatesFileName}: '{climate.Id}' needs exactly {Time.SimClock.MonthsPerYear} monthly temperatures.");
            }
        }

        foreach (DifficultyDef difficulty in difficulties)
        {
            if (difficulty.Families <= 0)
            {
                errors.Add($"{DifficultiesFileName}: '{difficulty.Id}' needs at least one family.");
            }

            foreach (string resourceId in difficulty.Resources.Keys)
            {
                if (!resourceIndex.ContainsKey(resourceId))
                {
                    errors.Add($"{DifficultiesFileName}: '{difficulty.Id}' starts with unknown resource '{resourceId}'.");
                }
            }

            foreach (string buildingId in difficulty.Buildings)
            {
                if (!buildingIds.Contains(buildingId))
                {
                    errors.Add($"{DifficultiesFileName}: '{difficulty.Id}' starts with unknown building '{buildingId}'.");
                }
            }
        }
    }

    private static void CheckUniqueIds(IEnumerable<string> ids, string fileName, List<string> errors)
    {
        var seen = new HashSet<string>();
        foreach (string id in ids)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                errors.Add($"{fileName}: an entry has an empty id.");
            }
            else if (!seen.Add(id))
            {
                errors.Add($"{fileName}: duplicate id '{id}'.");
            }
        }
    }
}

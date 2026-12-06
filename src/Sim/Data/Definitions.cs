using System.Text.Json.Serialization;

namespace Banished2.Sim.Data;

// Game content is data, never code: adding a resource or a building must not
// require touching C#. These records mirror the JSON files in /data.

public enum ResourceCategory
{
    Material,
    Fuel,
    Tool,
    Food,
}

public enum BuildingCategory
{
    Housing,
    Storage,
    Food,
    Production,
    Infrastructure,
}

public sealed record ResourceDef
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required ResourceCategory Category { get; init; }

    /// <summary>Weight of one unit; limits how much a villager carries and a store holds.</summary>
    public int Weight { get; set; } = 1;

    /// <summary>Dense index assigned at load time, for array lookups in hot code.</summary>
    [JsonIgnore]
    public int Index { get; internal set; }
}

public sealed record BuildingCostDef
{
    /// <summary>Units of builder work once all materials are delivered.</summary>
    public int Labor { get; set; }

    /// <summary>Resource id to quantity.</summary>
    public Dictionary<string, int> Items { get; set; } = [];
}

public readonly record struct ResourceAmount(int ResourceIndex, int Amount);

public sealed record BuildingDef
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required BuildingCategory Category { get; init; }

    public int Width { get; set; } = 1;

    public int Height { get; set; } = 1;

    /// <summary>True for areas the player drags to size (fields, stockpiles, roads).</summary>
    public bool Resizable { get; set; }

    public int MinSize { get; set; }

    public int MaxSize { get; set; }

    public BuildingCostDef Cost { get; set; } = new();

    public int Workers { get; set; }

    /// <summary>Diameter of the work area in cells, 0 when the building has none.</summary>
    public float WorkDiameter { get; set; }

    public int HousingCapacity { get; set; }

    public int StorageCapacity { get; set; }

    /// <summary>Material costs resolved to resource indices at load time.</summary>
    [JsonIgnore]
    public ResourceAmount[] ResolvedCost { get; internal set; } = [];
}

public sealed record ClimateDef
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    /// <summary>Mean temperature in Celsius for each of the 12 months; month 0 is early spring.</summary>
    public required float[] MonthlyMeanC { get; init; }

    /// <summary>Standard deviation of the day-to-day anomaly, in Celsius.</summary>
    public float DailyDeviationC { get; set; } = 3f;

    public float HarshWinterChance { get; set; } = 0.25f;

    public float MildWinterChance { get; set; } = 0.25f;

    public float HarshWinterOffsetC { get; set; } = -4f;

    public float MildWinterOffsetC { get; set; } = 3f;

    public float DrySummerChance { get; set; } = 0.2f;

    public float WetSummerChance { get; set; } = 0.2f;
}

public sealed record DifficultyDef
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required int Families { get; init; }

    /// <summary>Starting stock: resource id to quantity.</summary>
    public Dictionary<string, int> Resources { get; set; } = [];

    /// <summary>Ids of buildings that already exist at the start.</summary>
    public string[] Buildings { get; set; } = [];

    /// <summary>Ids of the crops the settlers can plant from day one.</summary>
    public string[] Seeds { get; set; } = [];
}

public sealed record TimeConfig
{
    /// <summary>Simulation steps per real second at 1x speed.</summary>
    public int TicksPerSecond { get; set; } = 10;

    public int TicksPerDay { get; set; } = 100;

    public int DaysPerMonth { get; set; } = 30;

    [JsonIgnore]
    public int TicksPerMonth => TicksPerDay * DaysPerMonth;

    [JsonIgnore]
    public int TicksPerYear => TicksPerMonth * Time.SimClock.MonthsPerYear;
}

public sealed record EcologyConfig
{
    /// <summary>Every chunk of the map is visited once per this many ticks.</summary>
    public int CycleTicks { get; set; } = 256;

    /// <summary>Below this temperature nothing grows.</summary>
    public float GrowthMinTemperatureC { get; set; } = 5f;

    public float TreeGrowthChance { get; set; } = 0.30f;

    public float MatureTreeGrowthChance { get; set; } = 0.06f;

    public float TreeSeedChance { get; set; } = 0.002f;

    public int TreeSeedRadius { get; set; } = 3;

    /// <summary>A sapling only takes root if it has fewer tree neighbours than this.</summary>
    public int MaxNeighbourTrees { get; set; } = 5;

    public float OldTreeDeathChance { get; set; } = 0.01f;

    public float BushRegrowChance { get; set; } = 0.25f;

    public int BushMaxBerries { get; set; } = 100;
}

public sealed record SimConfig
{
    public TimeConfig Time { get; set; } = new();

    public EcologyConfig Ecology { get; set; } = new();
}

// File wrappers ---------------------------------------------------------

public sealed record ResourcesFile
{
    public required ResourceDef[] Resources { get; init; }
}

public sealed record BuildingsFile
{
    public required BuildingDef[] Buildings { get; init; }
}

public sealed record ClimatesFile
{
    public required ClimateDef[] Climates { get; init; }
}

public sealed record DifficultiesFile
{
    public required DifficultyDef[] Difficulties { get; init; }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    UseStringEnumConverter = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(ResourcesFile))]
[JsonSerializable(typeof(BuildingsFile))]
[JsonSerializable(typeof(ClimatesFile))]
[JsonSerializable(typeof(DifficultiesFile))]
[JsonSerializable(typeof(SimConfig))]
internal sealed partial class DataJsonContext : JsonSerializerContext;

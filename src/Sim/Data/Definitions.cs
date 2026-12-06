using System.Text.Json.Serialization;
using Banished2.Sim.World;

namespace Banished2.Sim.Data;

// Game content is data, never code: adding a resource or a building must not
// require touching C#. These records mirror the .jsonc files in src/Game/data.
//
// Only "required" properties use init. Optional ones use set, because the
// System.Text.Json source generator drops the default values of init-only
// properties that are missing from the file.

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

/// <summary>How a building is laid out when placed.</summary>
public enum PlacementShape
{
    /// <summary>A rectangle on dry land (houses, stockpiles, fields).</summary>
    Area,

    /// <summary>A straight line, 1 cell wide, on dry land (roads).</summary>
    Line,

    /// <summary>A straight line over water with dry land at both ends (bridges).</summary>
    Bridge,
}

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

    /// <summary>False for buildings the player cannot place (the settlers' cart).</summary>
    public bool Buildable { get; set; } = true;

    /// <summary>True when villagers can walk over it (stockpiles, fields, roads).</summary>
    public bool Walkable { get; set; }

    public BuildingCostDef Cost { get; set; } = new();

    /// <summary>Extra cost for every covered cell (roads, bridges).</summary>
    public BuildingCostDef CostPerCell { get; set; } = new();

    public PlacementShape Shape { get; set; } = PlacementShape.Area;

    /// <summary>When set, the finished construction turns into this road on the map and the site disappears.</summary>
    public RoadKind BecomesRoad { get; set; } = RoadKind.None;

    /// <summary>True while the building has no function yet (it arrives in a later phase of development).</summary>
    public bool Inactive { get; set; }

    public int Workers { get; set; }

    /// <summary>Diameter of the work area in cells, 0 when the building has none.</summary>
    public float WorkDiameter { get; set; }

    public int HousingCapacity { get; set; }

    /// <summary>Total storage, in weight units.</summary>
    public int StorageCapacity { get; set; }

    /// <summary>Storage per covered cell, in weight units (resizable storage such as stockpiles).</summary>
    public int StorageCapacityPerCell { get; set; }

    /// <summary>Resource categories this building stores.</summary>
    public ResourceCategory[] Accepts { get; set; } = [];

    /// <summary>False for storage that only gives goods out (the settlers' cart): villagers never deliver to it.</summary>
    public bool ReceivesDeliveries { get; set; } = true;

    /// <summary>Material costs resolved to resource indices at load time.</summary>
    [JsonIgnore]
    public ResourceAmount[] ResolvedCost { get; internal set; } = [];

    [JsonIgnore]
    public ResourceAmount[] ResolvedCostPerCell { get; internal set; } = [];

    /// <summary>Materials needed for a building covering <paramref name="cells"/> cells.</summary>
    public int RequiredAmount(int resourceIndex, int cells)
    {
        int total = 0;
        foreach (ResourceAmount item in ResolvedCost)
        {
            total += item.ResourceIndex == resourceIndex ? item.Amount : 0;
        }

        foreach (ResourceAmount item in ResolvedCostPerCell)
        {
            total += item.ResourceIndex == resourceIndex ? item.Amount * cells : 0;
        }

        return total;
    }

    /// <summary>Builder work needed, in labour units.</summary>
    public int RequiredLabor(int cells) => Cost.Labor + (CostPerCell.Labor * cells);

    /// <summary>Dense index assigned at load time.</summary>
    [JsonIgnore]
    public int Index { get; internal set; }

    [JsonIgnore]
    public bool IsStorage => StorageCapacity > 0 || StorageCapacityPerCell > 0;

    public bool AcceptsCategory(ResourceCategory category) => Array.IndexOf(Accepts, category) >= 0;
}

/// <summary>What harvesting a natural feature gives and how long it takes.</summary>
public sealed record FeatureDef
{
    public required FeatureKind Kind { get; init; }

    public required string Resource { get; init; }

    /// <summary>Units per harvest by tree stage (sapling, young, mature, old). Trees only.</summary>
    public int[] YieldByStage { get; set; } = [];

    /// <summary>True when the units left are stored in the feature itself (stone, ore).</summary>
    public bool YieldFromData { get; set; }

    /// <summary>Work needed for one harvest, in ticks.</summary>
    public int WorkTicks { get; set; } = 60;

    [JsonIgnore]
    public int ResourceIndex { get; internal set; }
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

    /// <summary>Ids of buildings that already exist at the start (placed from Phase 3 on).</summary>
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

public sealed record VillagerConfig
{
    /// <summary>Weight a villager carries in one trip.</summary>
    public int CarryCapacity { get; set; } = 100;

    /// <summary>Ticks to walk one cell of open ground (10 ticks = 1 s at 1x).</summary>
    public int TicksPerCell { get; set; } = 10;

    /// <summary>How long an idle villager waits before looking for work again.</summary>
    public int IdleRecheckTicks { get; set; } = 30;

    /// <summary>Maximum A* node expansions per tick for all villagers together.</summary>
    public int PathExpansionBudgetPerTick { get; set; } = 60000;

    /// <summary>Villagers only take general tasks within this many cells...</summary>
    public int TaskSearchRadius { get; set; } = 40;

    /// <summary>...plus this many cells for every day the task has been waiting.</summary>
    public int TaskRadiusGrowthPerDay { get; set; } = 6;

    /// <summary>Closest candidates (straight line) re-ranked by estimated walking distance.</summary>
    public int CandidatesToRank { get; set; } = 4;
}

public sealed record ConstructionConfig
{
    /// <summary>Ticks of builder work per labour unit of the original game's costs.</summary>
    public int LaborTicksPerUnit { get; set; } = 30;

    /// <summary>Largest height difference (metres) allowed under a building that is not walkable.</summary>
    public float MaxSlope { get; set; } = 1.5f;

    /// <summary>Share of the materials given back when a finished building is demolished.</summary>
    public int DemolishRefundPercent { get; set; } = 50;

    /// <summary>A builder works this long before deciding again (to eat, later).</summary>
    public int BuilderSessionTicks { get; set; } = 300;

    /// <summary>Builders assigned at the start of a game.</summary>
    public int StartingBuilders { get; set; } = 2;
}

public sealed record SimConfig
{
    public TimeConfig Time { get; set; } = new();

    public EcologyConfig Ecology { get; set; } = new();

    public VillagerConfig Villagers { get; set; } = new();

    public ConstructionConfig Construction { get; set; } = new();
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

public sealed record FeaturesFile
{
    public required FeatureDef[] Features { get; init; }
}

public sealed record ClimatesFile
{
    public required ClimateDef[] Climates { get; init; }
}

public sealed record DifficultiesFile
{
    public required DifficultyDef[] Difficulties { get; init; }
}

public sealed record NamesFile
{
    public required string[] FirstNames { get; init; }

    public required string[] FamilyNames { get; init; }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    UseStringEnumConverter = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(ResourcesFile))]
[JsonSerializable(typeof(BuildingsFile))]
[JsonSerializable(typeof(FeaturesFile))]
[JsonSerializable(typeof(ClimatesFile))]
[JsonSerializable(typeof(DifficultiesFile))]
[JsonSerializable(typeof(NamesFile))]
[JsonSerializable(typeof(SimConfig))]
internal sealed partial class DataJsonContext : JsonSerializerContext;

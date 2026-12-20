using System.Text.Json.Serialization;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Data;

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
    Clothing,

    /// <summary>Ale (Phase 10): drunk for happiness.</summary>
    Drink,

    /// <summary>Herbs (Phase 10): taken for health.</summary>
    Medicine,
}

public enum BuildingCategory
{
    Housing,
    Storage,
    Food,
    Production,
    Infrastructure,

    /// <summary>Well, chapel, tavern, cemetery, herbalist, hospital (Phase 10).</summary>
    Services,
}

/// <summary>The four food groups of the original (doc 01, section 8.1); a varied diet keeps people healthier.</summary>
public enum FoodGroup
{
    None = 0,
    Grain = 1,
    Vegetable = 2,
    Fruit = 3,
    Protein = 4,
}

public sealed record ResourceDef
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    /// <summary>The name in English (the game is in pt-PT and EN, task 11.0).</summary>
    public required string NameEn { get; init; }

    /// <summary>What a merchant counts one unit as worth (0: not traded). Original values (doc 01, section 3.5).</summary>
    public int TradeValue { get; set; }

    public required ResourceCategory Category { get; init; }

    /// <summary>Weight of one unit; limits how much a villager carries and a store holds.</summary>
    public int Weight { get; set; } = 1;

    /// <summary>For food: which of the four groups it belongs to.</summary>
    public FoodGroup Group { get; set; }

    /// <summary>For fuel: houses burn the lowest order first (firewood 0, coal 1: coal only when firewood runs out).</summary>
    public int BurnOrder { get; set; }

    /// <summary>For tools: how long one lasts, in ticks of work (0: the villagers' default).</summary>
    public int ToolDurabilityTicks { get; set; }

    /// <summary>For coats: the share of the cold a wearer still feels outdoors, in percent.</summary>
    public int CoatColdPercent { get; set; } = 100;

    /// <summary>Food only, with perishable food on (task 14.4): parts per thousand lost a month on a stockpile in warm weather.</summary>
    public int SpoilPerMille { get; set; }

    /// <summary>For coats: ticks out in the cold before the coat is worn out.</summary>
    public int CoatDurabilityTicks { get; set; }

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

/// <summary>A forester's lodge: foresters plant saplings and fell grown trees in its circle.</summary>
public sealed record ForestryDef
{
    /// <summary>Ticks to plant one sapling.</summary>
    public int PlantTicks { get; set; } = 40;

    /// <summary>Most trees the foresters keep in the circle: they stop planting above it.</summary>
    public int TargetTrees { get; set; } = 400;
}

/// <summary>One thing a quarry or mine can dig: what a cycle gives and how much of the deposit it uses.</summary>
public sealed record ExtractionOutputDef
{
    public required string Resource { get; init; }

    public int AmountPerCycle { get; set; } = 1;

    /// <summary>Units of the deposit a cycle uses up.</summary>
    public int ReserveCost { get; set; } = 1;

    [JsonIgnore]
    public int ResourceIndex { get; internal set; }
}

/// <summary>A quarry or mine (task 9.3): digs a finite deposit, with a rare accident.</summary>
public sealed record ExtractionDef
{
    /// <summary>What it can dig (a mine: iron or coal, chosen per mine). The first is the default.</summary>
    public ExtractionOutputDef[] Outputs { get; set; } = [];

    /// <summary>Size of the deposit when built.</summary>
    public int Reserve { get; set; } = 6000;

    /// <summary>Ticks of work per cycle (with a tool).</summary>
    public int WorkTicks { get; set; } = 300;

    /// <summary>Chance in ten thousand, per cycle, of a fatal accident.</summary>
    public int AccidentPer10000 { get; set; } = 5;
}

/// <summary>Fishing from a dock: one trip of work brings a catch that depends on the water and the fish in the circle.</summary>
public sealed record FishingDef
{
    public required string Resource { get; init; }

    /// <summary>Catch of one trip with the reference water in the circle and the fish at full stock.</summary>
    public int CatchPerTrip { get; set; } = 8;

    /// <summary>Ticks of work per trip (with a tool).</summary>
    public int WorkTicks { get; set; } = 600;

    /// <summary>Water cells in the circle that give the full catch; less water gives less.</summary>
    public int ReferenceWater { get; set; } = 300;

    public int ResourceIndex { get; internal set; }
}

/// <summary>
/// Herbs (task 10.2): gathered under grown trees in the work circle; a trip
/// gives less where the forest is thin (fewer than the reference trees).
/// </summary>
public sealed record HerbalismDef
{
    public required string Resource { get; init; }

    public int PerTrip { get; set; } = 8;

    public int WorkTicks { get; set; } = 300;

    /// <summary>Grown trees in the circle for a full trip.</summary>
    public int ReferenceTrees { get; set; } = 200;

    [JsonIgnore]
    public int ResourceIndex { get; internal set; }
}

/// <summary>Hunting from a cabin: what a kill gives and how often the cabin may kill.</summary>
public sealed record HuntDef
{
    public required string Resource { get; init; }

    /// <summary>Units of the resource per kill.</summary>
    public int Amount { get; set; } = 200;

    /// <summary>Ticks after a kill before the cabin's hunters may kill again.</summary>
    public int CooldownTicks { get; set; } = 6000;

    /// <summary>Ticks of stalking and shooting once next to the deer.</summary>
    public int WorkTicks { get; set; } = 60;

    /// <summary>Second good per kill (leather), if any (Phase 9).</summary>
    public string? Hide { get; set; }

    public int HideAmount { get; set; }

    [JsonIgnore]
    public int ResourceIndex { get; internal set; }

    /// <summary>Index of <see cref="Hide"/>, or -1.</summary>
    [JsonIgnore]
    public int HideIndex { get; internal set; } = -1;
}

/// <summary>One production cycle of a workplace: inputs become outputs after some work.</summary>
public sealed record RecipeDef
{
    /// <summary>Resource id to quantity consumed per cycle.</summary>
    public Dictionary<string, int> Inputs { get; set; } = [];

    /// <summary>Resource id to quantity made per cycle.</summary>
    public Dictionary<string, int> Outputs { get; set; } = [];

    /// <summary>Ticks of work per cycle (with a tool).</summary>
    public int WorkTicks { get; set; } = 100;

    [JsonIgnore]
    public ResourceAmount[] ResolvedInputs { get; internal set; } = [];

    [JsonIgnore]
    public ResourceAmount[] ResolvedOutputs { get; internal set; } = [];
}

/// <summary>How a building is laid out when placed.</summary>
public enum PlacementShape
{
    /// <summary>A rectangle on dry land (houses, stockpiles, fields).</summary>
    Area,

    /// <summary>A straight line, 1 cell wide, on dry land (roads).</summary>
    Line,

    /// <summary>A straight line over water with dry land at both ends (bridges).</summary>
    Bridge,

    /// <summary>A straight line through mountain with dry land at both ends (tunnels).</summary>
    Tunnel,
}

public sealed record BuildingDef
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    /// <summary>The name in English (the game is in pt-PT and EN, task 11.0).</summary>
    public required string NameEn { get; init; }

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

    /// <summary>What the village needs before it can build this (task 21.4); none: from the start.</summary>
    public UnlockDef? Unlock { get; set; }

    /// <summary>
    /// How much of its condition the building loses in a year, in percent of a new one (task 32.6). 0:
    /// it does not wear (fields, roads, stockpiles). A building that wears needs a <see cref="Repair"/>.
    /// </summary>
    public int WearPerYear { get; set; }

    /// <summary>What a builder brings to put a worn building right again (task 32.6).</summary>
    public RepairDef? Repair { get; set; }

    /// <summary>Most workers the building takes; it starts with all of them wanted.</summary>
    public int Workers { get; set; }

    /// <summary>Profession of the people who work here (Laborer when the building has no workers).</summary>
    public Villagers.Profession Profession { get; set; } = Villagers.Profession.Laborer;

    /// <summary>What the workers make here, if anything (wood cutter).</summary>
    public RecipeDef? Recipe { get; set; }

    /// <summary>
    /// Several recipes to choose from (blacksmith: iron or steel tools; tailor).
    /// After loading, a single <see cref="Recipe"/> is also listed here. Saves
    /// store the chosen index, so new recipes go at the end.
    /// </summary>
    public RecipeDef[] Recipes { get; set; } = [];

    /// <summary>What the workers hunt, if anything (hunting cabin).</summary>
    public HuntDef? Hunt { get; set; }

    /// <summary>Planting and felling trees in the work circle (forester's lodge).</summary>
    public ForestryDef? Forestry { get; set; }

    /// <summary>Fishing in the water of the work circle (fishing dock).</summary>
    public FishingDef? Fishing { get; set; }

    /// <summary>Must stand on land with water along one side (fishing dock).</summary>
    public bool NeedsShore { get; set; }

    /// <summary>True for orchards (see <see cref="OrchardConfig"/>).</summary>
    public bool IsOrchard { get; set; }

    /// <summary>True for pastures (see <see cref="LivestockConfig"/>).</summary>
    public bool IsPasture { get; set; }

    /// <summary>Digging a deposit (quarry, mine).</summary>
    public ExtractionDef? Extraction { get; set; }

    /// <summary>Must stand on land with mountain along one side (mine).</summary>
    public bool NeedsMountain { get; set; }

    /// <summary>When removed, leaves a pit that can never be used again (quarry, mine).</summary>
    public bool LeavesPit { get; set; }

    /// <summary>
    /// Happiness for homes within <see cref="HappinessRadius"/> cells (well,
    /// tavern, cemetery; Phase 10). A building with workers gives it only while staffed.
    /// </summary>
    public int HappinessNearby { get; set; }

    public int HappinessRadius { get; set; }

    /// <summary>Villagers a staffed chapel serves (Phase 10).</summary>
    public int Seats { get; set; }

    /// <summary>The town hall (task 12.2): the village's records, and where nomads ask to join.</summary>
    public bool IsTownHall { get; set; }

    /// <summary>Chance a fire starts here on a given day, per 100 000 (task 13.1).</summary>
    public int FireChance { get; set; }

    /// <summary>How fast it burns and how easily fire jumps to it, in percent (0: never burns).</summary>
    public int Flammability { get; set; }

    /// <summary>Villagers fetch water here to fight fires (wells).</summary>
    public bool WaterSource { get; set; }

    /// <summary>Pupils a staffed school takes (task 12.1).</summary>
    public int Pupils { get; set; }

    /// <summary>Patients a staffed hospital takes (task 10.3).</summary>
    public int Beds { get; set; }

    /// <summary>The dead are buried here, one per cell (Phase 10).</summary>
    public bool IsCemetery { get; set; }

    /// <summary>Herbalist (task 10.2).</summary>
    public HerbalismDef? Herbalism { get; set; }

    /// <summary>
    /// A market (task 11.1): vendors fill it from the storehouses, villagers
    /// nearby take what they consume from it, and nothing ever goes back.
    /// </summary>
    public bool IsMarket { get; set; }

    /// <summary>Workers wanted when built (0: all of <see cref="Workers"/>).</summary>
    public int StartingWorkers { get; set; }

    /// <summary>
    /// A trading post (task 11.2): on the shore of a big river; traders bring
    /// goods up to the player's targets; merchants call by boat. Not storage:
    /// villagers never take from it or deliver to it.
    /// </summary>
    public bool IsTradingPost { get; set; }

    /// <summary>Along the shore of a big river: water joined to the map's edge, of at least <see cref="TradeConfig.BigRiverCells"/> cells.</summary>
    public bool NeedsBigRiver { get; set; }

    /// <summary>Weight of inputs and outputs a workplace keeps on site. Not general storage.</summary>
    public int WorkStorageCapacity { get; set; }

    /// <summary>Work storage for every covered cell (fields keep their harvest until it is carried off).</summary>
    public int WorkStoragePerCell { get; set; }

    /// <summary>For resizable workplaces (fields): one worker per this many cells, up to <see cref="Workers"/>.</summary>
    public int CellsPerWorker { get; set; }

    /// <summary>True for crop fields (see <see cref="FarmingConfig"/>).</summary>
    public bool IsField { get; set; }

    [JsonIgnore]
    public bool IsWorkplace => Workers > 0;

    /// <summary>Diameter of the work area in cells, 0 when the building has none.</summary>
    public float WorkDiameter { get; set; }

    public int HousingCapacity { get; set; }

    /// <summary>Families a home takes (a boarding house several; a house one).</summary>
    public int Households { get; set; } = 1;

    /// <summary>Firewood a home burns against a wooden house's, in percent (a stone house less).</summary>
    public int FuelUsePercent { get; set; } = 100;

    /// <summary>A home for several families waiting for a house of their own (task 9.2).</summary>
    [JsonIgnore]
    public bool IsBoardingHouse => HousingCapacity > 0 && Households > 1;

    /// <summary>Weight a household keeps at home (food, firewood). Not general storage.</summary>
    public int HomeStorageCapacity { get; set; }

    [JsonIgnore]
    public bool IsHouse => HousingCapacity > 0;

    /// <summary>Total storage, in weight units.</summary>
    public int StorageCapacity { get; set; }

    /// <summary>How fast food spoils here, in percent of the food's own rate (task 14.4): a barn keeps it longer.</summary>
    public int SpoilagePercent { get; set; } = 100;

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

    /// <summary>For features gatherers pick from without removing them: ticks per unit picked (0 = not gatherable).</summary>
    public int GatherTicksPerUnit { get; set; }

    /// <summary>Gatherers sometimes bring these instead (roots, mushrooms beside the berries).</summary>
    public string[] AlsoYields { get; set; } = [];

    /// <summary>Chance in a hundred that a gatherer's trip brings one of <see cref="AlsoYields"/>.</summary>
    public int AlsoYieldPercent { get; set; }

    [JsonIgnore]
    public int[] AlsoYieldIndices { get; internal set; } = [];

    [JsonIgnore]
    public int ResourceIndex { get; internal set; }
}

public sealed record ClimateDef
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    /// <summary>The name in English (the game is in pt-PT and EN, task 11.0).</summary>
    public required string NameEn { get; init; }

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

/// <summary>The material one repair of a building takes (task 32.6): carried to it by a builder.</summary>
public sealed record RepairDef
{
    public required string Resource { get; init; }

    public required int Amount { get; init; }

    [JsonIgnore]
    public int ResourceIndex { get; internal set; } = -1;
}

/// <summary>Wear, repair and collapse of buildings (task 32.6). See config.jsonc.</summary>
public sealed record WearConfig
{
    /// <summary>Below this condition (percent) the effects begin: houses burn more, workplaces produce less.</summary>
    public int PoorBelow { get; set; } = 60;

    /// <summary>Extra fuel a house burns at condition 0, in percent; rises in a straight line from <see cref="PoorBelow"/>.</summary>
    public int FuelExtraAtZero { get; set; } = 60;

    /// <summary>The speed of the work in a workplace at condition 0, in percent of normal; falls in a straight line from <see cref="PoorBelow"/>.</summary>
    public int WorkPercentAtZero { get; set; } = 50;

    /// <summary>Builders go to repair a building below this condition (percent).</summary>
    public int RepairBelow { get; set; } = 70;

    /// <summary>A notice, once, when a building falls below this condition (percent).</summary>
    public int WarnBelow { get; set; } = 40;

    /// <summary>A building at or below this condition (percent) collapses into a ruin.</summary>
    public int CollapseAt { get; set; } = 10;

    /// <summary>Ticks of a builder's work on one repair.</summary>
    public int RepairTicks { get; set; } = 300;

    /// <summary>At most this many repairs are under way at once, so the builders are never all taken from the building sites.</summary>
    public int MaxRepairs { get; set; } = 2;
}

/// <summary>
/// When a building becomes available (task 21.4): enough people in the village, and
/// some buildings finished. Once met, it stays available for the rest of the game.
/// </summary>
public sealed record UnlockDef
{
    /// <summary>People in the village, before the level's <see cref="DifficultyDef.UnlockPercent"/>.</summary>
    public int Population { get; set; }

    /// <summary>Ids of buildings the village must have finished.</summary>
    public string[] Built { get; set; } = [];

    [JsonIgnore]
    public int[] BuiltIndices { get; internal set; } = [];
}

public sealed record DifficultyDef
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    /// <summary>The name in English (the game is in pt-PT and EN, task 11.0).</summary>
    public required string NameEn { get; init; }

    public required int Families { get; init; }

    /// <summary>Starting stock: resource id to quantity.</summary>
    public Dictionary<string, int> Resources { get; set; } = [];

    /// <summary>Ids of buildings that already exist at the start.</summary>
    public string[] Buildings { get; set; } = [];

    /// <summary>Children who arrive with the families (spread over them).</summary>
    public int Children { get; set; }

    /// <summary>Ids of the crops the settlers can plant from day one.</summary>
    public string[] Seeds { get; set; } = [];

    /// <summary>Fruit and nut trees the village can plant from the start.</summary>
    public string[] Saplings { get; set; } = [];

    /// <summary>Kinds of livestock the village has from the start.</summary>
    public string[] Livestock { get; set; } = [];

    /// <summary>What the level is like, in a sentence or two, shown in the new-game screen (task 16.2).</summary>
    public string Description { get; set; } = string.Empty;

    public string DescriptionEn { get; set; } = string.Empty;

    /// <summary>
    /// How much people eat, in percent (task 16.1): the same meals are needed
    /// that much more or less often. Above 100 the food runs out sooner.
    /// </summary>
    public int AppetitePercent { get; set; } = 100;

    /// <summary>How often illness breaks out, in percent of the base chance (task 16.1).</summary>
    public int OutbreakPercent { get; set; } = 100;

    /// <summary>
    /// How often fires, tornadoes, blights and livestock sickness start, in percent of the base
    /// chance (task 18.5). What they do once started, and how they spread, is the same on all levels.
    /// </summary>
    public int DisasterPercent { get; set; } = 100;

    /// <summary>
    /// The people each building needs before it is available, in percent of the number in
    /// the data (task 21.4): fewer on Easy, more on Hard.
    /// </summary>
    public int UnlockPercent { get; set; } = 100;

    /// <summary>
    /// The people from which each expectation counts, in percent of the number in config.jsonc
    /// (task 21.6): later on Easy, sooner on Hard (the other way round from the unlocks).
    /// </summary>
    public int DemandPercent { get; set; } = 100;

    /// <summary>
    /// How often a household that has been unhappy long enough packs up and leaves, in percent of the
    /// base monthly chance (task 32.4): rarer on Easy, likelier on Hard.
    /// </summary>
    public int EmigrationPercent { get; set; } = 100;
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

    /// <summary>A chunk holds at most its starting trees plus this many percent...</summary>
    public int ChunkTreeHeadroomPercent { get; set; } = 20;

    /// <summary>...and at least this many more.</summary>
    public int ChunkTreeHeadroomMin { get; set; } = 16;

    public float OldTreeDeathChance { get; set; } = 0.01f;

    public float BushRegrowChance { get; set; } = 0.25f;

    public int BushMaxBerries { get; set; } = 100;
}

public sealed record VillagerConfig
{
    /// <summary>Weight a villager carries in one trip.</summary>
    public int CarryCapacity { get; set; } = 100;

    /// <summary>Ticks a cleric or physician keeps the building before deciding again (Phase 10).</summary>
    public int ServeTicks { get; set; } = 600;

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

    /// <summary>Ticks of work a tool lasts.</summary>
    public int ToolDurabilityTicks { get; set; } = 25000;

    /// <summary>Without a tool a villager makes progress on only one tick in this many.</summary>
    public int NoToolWorkEvery { get; set; } = 2;

    /// <summary>Walking is this many percent slower in the deepest snow (in proportion below that).</summary>
    public int SnowSlowdownPercent { get; set; } = 20;

    /// <summary>With snow at least this deep (percent), nobody can pick berries.</summary>
    public int SnowStopsForagingPercent { get; set; } = 25;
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

/// <summary>
/// Hunger, cold and health. Times are in ticks; the original's documented
/// numbers are noted in config.jsonc, the rest are estimates.
/// </summary>
public sealed record NeedsConfig
{
    /// <summary>Food units eaten per meal.</summary>
    public int MealSize { get; set; } = 5;

    /// <summary>How long one meal lasts (fullness added).</summary>
    public int MealTicks { get; set; } = 1800;

    /// <summary>Most fullness a villager can store.</summary>
    public int MaxFullness { get; set; } = 3000;

    /// <summary>
    /// Below this a villager drops whatever it is doing and goes to eat. It
    /// also goes earlier, when choosing what to do, if the food is far away.
    /// </summary>
    public int HungryAt { get; set; } = 1200;

    /// <summary>Body warmth when fully warm.</summary>
    public int MaxWarmth { get; set; } = 30000;

    public int ColdAt { get; set; } = 21000;

    public int FreezingAt { get; set; } = 4500;

    /// <summary>Warmth regained per tick outdoors when it is not cold.</summary>
    public int WarmthRecoveryPerTick { get; set; } = 10;

    /// <summary>Below this outdoor temperature (Celsius) villagers lose warmth and houses burn fuel (original: 45 F).</summary>
    public int ColdBelowC { get; set; } = 7;

    /// <summary>Warmth regained per tick beside a fire.</summary>
    public int WarmUpPerTick { get; set; } = 200;

    public int MaxHealth { get; set; } = 1000;

    /// <summary>Health lost per tick with no food at all.</summary>
    public int StarvationDamage { get; set; } = 1;

    /// <summary>Health lost per tick with no warmth left.</summary>
    public int FreezingDamage { get; set; } = 2;

    /// <summary>Health regained every <see cref="RecoveryEveryTicks"/> ticks when fed and warm.</summary>
    public int RecoveryEveryTicks { get; set; } = 5;

    /// <summary>A food group counts as part of the diet if eaten within this many days.</summary>
    public int DietWindowDays { get; set; } = 90;

    /// <summary>Highest health (percent) with none of the groups; each group eaten adds <see cref="DietPercentPerGroup"/>.</summary>
    public int DietBasePercent { get; set; } = 60;

    public int DietPercentPerGroup { get; set; } = 10;

    /// <summary>Below this fullness (and not yet freezing) a villager eats before anything else, the cold included.</summary>
    public int StarvingAt { get; set; } = 300;

    /// <summary>Below this share of full health a villager takes a herb from storage (task 10.2).</summary>
    public int HerbBelowPercent { get; set; } = 75;

    /// <summary>Health a herb gives back (half a heart of five).</summary>
    public int HerbHeal { get; set; } = 100;

    /// <summary>Days between two herbs for the same villager.</summary>
    public int HerbEveryDays { get; set; } = 10;

    /// <summary>Heat of one firewood, in degree-ticks below <see cref="ColdBelowC"/>.</summary>
    public int FirewoodEnergy { get; set; } = 4800;

    /// <summary>A household fetches food when it has less than this per resident...</summary>
    public int HomeFoodLowPerResident { get; set; } = 10;

    /// <summary>...and brings back up to this much per resident (one carry load per trip).</summary>
    public int HomeFoodFetchPerResident { get; set; } = 25;

    public int HomeFirewoodLow { get; set; } = 8;

    public int HomeFirewoodFetch { get; set; } = 20;
}

/// <summary>Deer herds. All values are our estimates: the original's are not documented.</summary>
public sealed record DeerConfig
{
    /// <summary>One herd per this many map cells.</summary>
    public int CellsPerHerd { get; set; } = 4096;

    public int HerdSizeMin { get; set; } = 3;

    public int HerdSizeMax { get; set; } = 6;

    /// <summary>Herds start at least this many cells from the settlers.</summary>
    public int MinDistanceFromStart { get; set; } = 40;

    /// <summary>Trees in the 5x5 cells around a spot for a herd to start there.</summary>
    public int MinTreesForHerd { get; set; } = 8;

    /// <summary>A deer takes one step every this many ticks.</summary>
    public int MoveEveryTicks { get; set; } = 25;

    /// <summary>Deer stay within this many cells of their herd's centre.</summary>
    public int HerdRadius { get; set; } = 6;

    /// <summary>Every this many ticks a herd looks for a better place.</summary>
    public int RelocateEveryTicks { get; set; } = 300;

    public int RelocateSamples { get; set; } = 4;

    public int RelocateDistance { get; set; } = 12;

    /// <summary>Buildings within this many cells make a place unquiet.</summary>
    public int QuietRadius { get; set; } = 10;

    /// <summary>Fawns are born at the start of this month (0 = early spring).</summary>
    public int BirthMonth { get; set; } = 1;

    /// <summary>Chance that a pair in a herd has a fawn.</summary>
    public float BirthChance { get; set; } = 0.6f;

    /// <summary>Chance a deer dies each month of old age, illness or wolves.</summary>
    public float MonthlyDeathChance { get; set; } = 0.012f;

    /// <summary>Chance a deer dies in each month of a harsh winter.</summary>
    public float HarshWinterDeathChance { get; set; } = 0.12f;

    /// <summary>No births once there is one deer per this many map cells.</summary>
    public int CellsPerDeerAtMost { get; set; } = 600;

    /// <summary>A herd larger than this splits in two.</summary>
    public int MaxHerdSize { get; set; } = 8;
}

/// <summary>Fish in the water (docs/01-mecanicas-banished.md, section 6.4; numbers are our estimates).</summary>
public sealed record FishConfig
{
    /// <summary>Fish a water cell holds at full stock.</summary>
    public int FishPerWaterCell { get; set; } = 20;

    /// <summary>Daily growth rate in parts per ten thousand (logistic: fastest at half stock).</summary>
    public int RegrowPer10000PerDay { get; set; } = 28;

    /// <summary>Even an emptied stretch of water recovers, from this share of its capacity (percent).</summary>
    public int RegrowFloorPercent { get; set; } = 5;
}

/// <summary>
/// Crop fields. The original documents the season (plant in spring, harvest
/// from late summer, frost kills what is left) and about 600 food per farmer a
/// year; the rest are our estimates.
/// </summary>
/// <summary>
/// One kind of field crop (task 8.1): what it yields, how much warmth it
/// needs to ripen and how much cold it stands.
/// </summary>
public sealed record CropDef
{
    public required string Id { get; init; }

    /// <summary>Resource the harvest gives.</summary>
    public required string Resource { get; init; }

    /// <summary>Degree-days above <see cref="FarmingConfig.GrowthBaseC"/> until ripe.</summary>
    public int DegreeDaysToRipe { get; set; } = 1400;

    /// <summary>A day at or below this (Celsius) is a frost for this crop.</summary>
    public int FrostC { get; set; } = -1;

    /// <summary>Units per cell at the reference fertility and full health.</summary>
    public int YieldPerCell { get; set; } = 11;

    [JsonIgnore]
    public int ResourceIndex { get; internal set; }
}

/// <summary>One kind of fruit or nut tree for orchards (task 8.2).</summary>
public sealed record FruitTreeDef
{
    public required string Id { get; init; }

    public required string Resource { get; init; }

    /// <summary>Degree-days in the year until the fruit is ripe.</summary>
    public int DegreeDaysToRipe { get; set; } = 1600;

    /// <summary>A day at or below this (Celsius) is a frost for the ripe fruit.</summary>
    public int FrostC { get; set; } = -1;

    /// <summary>Fruit a tree in its prime gives in a year.</summary>
    public int FruitPerTree { get; set; } = 40;

    [JsonIgnore]
    public int ResourceIndex { get; internal set; }
}

/// <summary>One kind of livestock for pastures (task 8.4).</summary>
public sealed record AnimalDef
{
    public required string Id { get; init; }

    /// <summary>Pasture cells each animal needs: the pasture holds its area divided by this.</summary>
    public int CellsPerAnimal { get; set; } = 20;

    /// <summary>Price of one animal at a merchant's (task 11.3).</summary>
    public int TradeValue { get; set; } = 500;

    /// <summary>Chance in ten thousand, per animal and day, of a new animal born.</summary>
    public int BreedPer10000PerDay { get; set; } = 40;

    /// <summary>Meat each slaughtered animal gives...</summary>
    public required string Meat { get; init; }

    public int MeatPerAnimal { get; set; } = 100;

    /// <summary>...and its hide, if any (leather).</summary>
    public string? Hide { get; set; }

    public int HidePerAnimal { get; set; }

    /// <summary>What the living animals give over time (eggs, wool), if anything...</summary>
    public string? Product { get; set; }

    /// <summary>...per animal and month.</summary>
    public int ProductPerAnimalPerMonth { get; set; }

    [JsonIgnore]
    public int MeatIndex { get; internal set; }

    [JsonIgnore]
    public int HideIndex { get; internal set; } = -1;

    [JsonIgnore]
    public int ProductIndex { get; internal set; } = -1;
}

/// <summary>Pastures and livestock (tasks 8.4 and 8.5).</summary>
public sealed record LivestockConfig
{
    /// <summary>The kinds of animal. Saves store the index, so new ones go at the end.</summary>
    public AnimalDef[] Animals { get; set; } = [];

    /// <summary>Animals a pasture starts with once the village has that kind (a breeding pair; never slaughtered).</summary>
    public int BreedingStock { get; set; } = 2;

    public int TendTicks { get; set; } = 60;

    /// <summary>A herder goes to gather eggs or wool once this many units are waiting.</summary>
    public int TendAtUnits { get; set; } = 10;

    public int SlaughterTicks { get; set; } = 80;

    /// <summary>Chance in a hundred that a hunter's kill also brings home a stray animal of a kind the village lacks.</summary>
    public int StrayPercentPerKill { get; set; } = 15;

    /// <summary>Fields within this many cells of a pasture with animals get its manure...</summary>
    public int ManureRadius { get; set; } = 12;

    /// <summary>...and their cells regain this much fertility at the turn of every year (task 8.5).</summary>
    public int ManureRecovery { get; set; } = 10;

    public int AnimalIndexOf(string id)
    {
        for (int i = 0; i < Animals.Length; i++)
        {
            if (Animals[i].Id == id)
            {
                return i;
            }
        }

        return -1;
    }
}

/// <summary>Orchards (task 8.2): trees that take years to bear, then grow old and are replanted.</summary>
public sealed record OrchardConfig
{
    /// <summary>The kinds of tree. Saves store the index, so new ones go at the end.</summary>
    public FruitTreeDef[] Trees { get; set; } = [];

    /// <summary>A tree stands every this many cells across (west to east)...</summary>
    public int SpacingX { get; set; } = 3;

    /// <summary>...and every this many cells down (north to south).</summary>
    public int SpacingY { get; set; } = 2;

    /// <summary>Years from planting until the first fruit.</summary>
    public int YearsToFruit { get; set; } = 4;

    /// <summary>Years from planting until the trees give their full crop.</summary>
    public int YearsToFullYield { get; set; } = 6;

    /// <summary>From this age the crop falls...</summary>
    public int OldAgeYears { get; set; } = 18;

    /// <summary>...and at this age the trees die and must be planted again.</summary>
    public int MaxAgeYears { get; set; } = 25;

    /// <summary>Crop of the oldest trees, in percent of the full crop.</summary>
    public int OldYieldPercent { get; set; } = 40;

    public int PlantTicksPerTree { get; set; } = 60;

    /// <summary>Trees are planted from spring until the end of this month (0-11).</summary>
    public int PlantUntilMonth { get; set; } = 8;

    public int PickTicksPerTree { get; set; } = 40;

    /// <summary>Chance in ten thousand that a gatherer's trip turns up a sapling of a tree the village does not know.</summary>
    public int SaplingFindPer10000 { get; set; } = 80;

    public int TreeIndexOf(string id)
    {
        for (int i = 0; i < Trees.Length; i++)
        {
            if (Trees[i].Id == id)
            {
                return i;
            }
        }

        return -1;
    }
}

public sealed record FarmingConfig
{
    /// <summary>Every crop a field can grow. The first is the default (wheat); saves store the index, so new crops go at the end.</summary>
    public CropDef[] Crops { get; set; } = [];

    /// <summary>Chance in ten thousand that a gatherer's trip turns up seeds of a crop the village does not know.</summary>
    public int SeedFindPer10000 { get; set; } = 100;

    /// <summary>Planting happens from the start of this month...</summary>
    public int PlantFromMonth { get; set; }

    /// <summary>...to the end of this one (0-11).</summary>
    public int PlantUntilMonth { get; set; } = 2;

    /// <summary>No sowing on days colder than this (Celsius).</summary>
    public int PlantMinTemperatureC { get; set; } = 4;

    public int SowTicksPerCell { get; set; } = 15;

    public int ReapTicksPerCell { get; set; } = 15;

    /// <summary>Growth: each day adds the degrees above this (Celsius)...</summary>
    public int GrowthBaseC { get; set; } = 5;

    /// <summary>Crop health (out of 100) lost per frost day while the crop grows (it yields less).</summary>
    public int FrostDamage { get; set; } = 5;

    /// <summary>Crop health lost per frost day once ripe: a few frosts kill a crop left unharvested.</summary>
    public int RipeFrostDamage { get; set; } = 34;

    public int ReferenceFertility { get; set; } = 45;

    public int DrySummerYieldPercent { get; set; } = 70;

    public int WetSummerYieldPercent { get; set; } = 85;

    /// <summary>Fertility a harvest takes from its cell.</summary>
    public int HarvestFertilityCost { get; set; } = 6;

    /// <summary>Fertility a fallow field's cells regain each year.</summary>
    public int FallowRecovery { get; set; } = 20;

    public int MinFertility { get; set; } = 5;

    /// <summary>Average fertility under which a field is worn out or poor (task 18.3).</summary>
    public int TiredFertility { get; set; } = 35;

    /// <summary>Average fertility at which a fallow field has recovered.</summary>
    public int RestedFertility { get; set; } = 50;

    /// <summary>Month (0 = early spring) on whose first day the soil warning comes.</summary>
    public int SoilWarningMonth { get; set; } = 9;

    public int TypicalHarvestPercent { get; set; } = 80;

    public int CropIndexOf(string id)
    {
        for (int i = 0; i < Crops.Length; i++)
        {
            if (Crops[i].Id == id)
            {
                return i;
            }
        }

        return -1;
    }
}

/// <summary>
/// Ages, families and births. The original documents 5 years of age per game
/// year, adulthood at 10, couples forming only when a house is empty, and
/// 8 people per house; the rest are our estimates.
/// </summary>
public sealed record PopulationConfig
{
    public int AgesPerYear { get; set; } = 5;

    public int AdultAge { get; set; } = 10;

    /// <summary>Children help with light work from this age.</summary>
    public int ChildWorkAge { get; set; } = 6;

    public int ElderAge { get; set; } = 60;

    /// <summary>Elders stop working at this age.</summary>
    public int RetireAge { get; set; } = 70;

    /// <summary>From this age each year of age carries a chance of dying of old age...</summary>
    public int OldAgeFrom { get; set; } = 60;

    /// <summary>...which grows by this much per year above it.</summary>
    public float OldAgeDeathChancePerYear { get; set; } = 0.03f;

    /// <summary>Adults marry from this age.</summary>
    public int MarriageAge { get; set; } = 14;

    /// <summary>Women have children up to this age.</summary>
    public int FertileUntilAge { get; set; } = 40;

    /// <summary>Chance each month that a couple with room, food and no baby on the way conceives.</summary>
    public float ConceptionChancePerMonth { get; set; } = 0.22f;

    public int PregnancyMonths { get; set; } = 6;

    /// <summary>No conception while stored food is below this much per villager.</summary>
    public int FoodPerVillagerForBirths { get; set; } = 20;

    /// <summary>Settlers' ages (adults): women and men are drawn between these.</summary>
    public int SettlerMinAge { get; set; } = 18;

    public int SettlerMaxAge { get; set; } = 26;

    public int SettlerChildMaxAge { get; set; } = 8;

    public int ChildCarryPercent { get; set; } = 33;

    /// <summary>Children only take work this close to home (cells).</summary>
    public int ChildRange { get; set; } = 20;

    public int ElderCarryPercent { get; set; } = 60;

    public int ElderSpeedPercent { get; set; } = 80;
}

/// <summary>
/// Skills learnt by practice (our improvement on the original's education):
/// productivity goes from 60% for a beginner to 130% for a master.
/// </summary>
public sealed record SkillConfig
{
    public int MinProductivityPercent { get; set; } = 60;

    public int MaxProductivityPercent { get; set; } = 130;

    /// <summary>Settlers (and villagers made for tests) start here in every profession: exactly 100%.</summary>
    public int StartingSkill { get; set; } = 57;

    /// <summary>Units of work for one skill point.</summary>
    public int WorkUnitsPerPoint { get; set; } = 400;

    /// <summary>A skill not practised loses one point every this many days.</summary>
    public int DecayEveryDays { get; set; } = 30;

    /// <summary>A newborn starts with this share of each parent's skill in the parent's profession.</summary>
    public int InheritedPercent { get; set; } = 20;
}

/// <summary>
/// Happiness (Phase 10): a target from the villager's life, approached a
/// little every day. Values are points out of 100; see config.jsonc.
/// </summary>
public sealed record HappinessConfig
{
    /// <summary>Happiness of a new villager.</summary>
    public int Start { get; set; } = 70;

    /// <summary>Target with nothing good or bad going on (small villages start content).</summary>
    public int Base { get; set; } = 60;

    public int Hungry { get; set; } = -15;

    public int Starving { get; set; } = -30;

    public int Cold { get; set; } = -15;

    public int Homeless { get; set; } = -15;

    /// <summary>After a death in the family, for <see cref="GriefDays"/>.</summary>
    public int Grief { get; set; } = -25;

    public int GriefDays { get; set; } = 360;

    /// <summary>After a wedding or a birth in the family, for <see cref="JoyDays"/>.</summary>
    public int Joy { get; set; } = 15;

    public int JoyDays { get; set; } = 360;

    public int Coat { get; set; } = 5;

    /// <summary>Per food group eaten lately (see the diet window).</summary>
    public int PerDietGroup { get; set; } = 3;

    /// <summary>A quarry or mine within <see cref="EyesoreRadius"/> cells of home.</summary>
    public int Eyesore { get; set; } = -10;

    public int EyesoreRadius { get; set; } = 15;

    /// <summary>For everyone when the staffed chapels have seats for the whole village (a share otherwise).</summary>
    public int Chapel { get; set; } = 15;

    /// <summary>After a drink of ale, for <see cref="AleDays"/>; a villager drinks again when it wears off.</summary>
    public int Ale { get; set; } = 10;

    /// <summary>While ill.</summary>
    public int Sick { get; set; } = -15;

    public int AleDays { get; set; } = 90;

    /// <summary>Grief lasts this share of <see cref="GriefDays"/> when the dead could be buried in a cemetery.</summary>
    public int BuriedGriefPercent { get; set; } = 50;

    /// <summary>Gravestones crumble after this many years (from Min to Max).</summary>
    public int GraveYearsMin { get; set; } = 4;

    public int GraveYearsMax { get; set; } = 6;

    /// <summary>Most points happiness moves towards its target in a day.</summary>
    public int StepPerDay { get; set; } = 4;

    /// <summary>From this happiness up a villager is content: full work and no pauses.</summary>
    public int ContentFrom { get; set; } = 50;

    /// <summary>Work done at happiness 0, in percent of a content villager's.</summary>
    public int ProductivityAtZero { get; set; } = 80;

    /// <summary>Chance, in percent, that a decision to work becomes a pause at happiness 0 (none when content).</summary>
    public int PauseChanceAtZero { get; set; } = 30;

    public int PauseTicks { get; set; } = 120;
}

/// <summary>One illness (task 10.3): the original's list, with our reading of its numbers.</summary>
public sealed record DiseaseDef
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    /// <summary>The name in English (the game is in pt-PT and EN, task 11.0).</summary>
    public required string NameEn { get; init; }

    /// <summary>One patient in this many dies of it (without a hospital).</summary>
    public int DeathOneIn { get; set; } = 20;

    /// <summary>Days between two chances for a patient to pass it on.</summary>
    public int SpreadEveryDays { get; set; } = 8;

    /// <summary>Cells around a patient where others can catch it.</summary>
    public int Radius { get; set; } = 8;

    /// <summary>How often this one is the illness that breaks out (a weight).</summary>
    public int Weight { get; set; } = 50;

    /// <summary>
    /// Spread by dirty water and dirty living (task 32.3): the chance to catch it follows the well
    /// near the home and how full the house is (<see cref="SanitationConfig"/>).
    /// </summary>
    public bool Waterborne { get; set; }
}

/// <summary>
/// How water and crowding change the chance to catch a waterborne illness (task 32.3), in percent of
/// the usual chance. All of it is worked out from where the buildings are when someone is exposed.
/// </summary>
public sealed record SanitationConfig
{
    /// <summary>Home within reach of a well (the well's <c>happinessRadius</c>).</summary>
    public int WellPercent { get; set; } = 70;

    /// <summary>No well within reach, or no home at all.</summary>
    public int NoWellPercent { get; set; } = 170;

    /// <summary>An empty house; the factor rises in a straight line with the residents to the capacity.</summary>
    public int SparePercent { get; set; } = 60;

    /// <summary>A house full to its capacity, or no house at all.</summary>
    public int CrowdedPercent { get; set; } = 140;

    /// <summary>The house panel calls a home crowded from this share of its capacity, in percent.</summary>
    public int CrowdedFrom { get; set; } = 90;
}

/// <summary>Illness (task 10.3). See config.jsonc.</summary>
public sealed record DiseaseConfig
{
    public DiseaseDef[] Diseases { get; set; } = [];

    /// <summary>Chance, per 10 000, of an outbreak at the start of a month in a village in good health.</summary>
    public int OutbreakPer10000 { get; set; } = 250;

    /// <summary>Extra chance per 10 000 when the whole village is in poor health (in proportion).</summary>
    public int PoorHealthExtraPer10000 { get; set; } = 1500;

    /// <summary>"Poor health": below this share of full health.</summary>
    public int PoorHealthBelowPercent { get; set; } = 50;

    public int SickDays { get; set; } = 20;

    /// <summary>Ticks a patient rests at home before deciding again.</summary>
    public int RestTicks { get; set; } = 200;

    /// <summary>A patient outside the hospital loses one point of health every this many ticks.</summary>
    public int DamageEveryTicks { get; set; } = 10;

    /// <summary>Chance, in percent, to catch it from a patient nearby: at full health and at none.</summary>
    public int CatchPercentHealthy { get; set; } = 15;

    public int CatchPercentWeak { get; set; } = 60;

    public int ImmuneDays { get; set; } = 360;

    /// <summary>Patients go to hospital (when there is a bed) below this share of full health.</summary>
    public int HospitalBelowPercent { get; set; } = 70;

    /// <summary>Chance of death in hospital, in percent of the chance at home.</summary>
    public int HospitalDeathPercent { get; set; } = 33;

    /// <summary>With a herb at the end of the illness, in percent again.</summary>
    public int HerbDeathPercent { get; set; } = 50;

    /// <summary>Wells and crowding for the waterborne illnesses (task 32.3).</summary>
    public SanitationConfig Sanitation { get; set; } = new();
}

/// <summary>A kind of merchant (task 11.2): what it sells and what it takes in payment.</summary>
public sealed record MerchantDef
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string NameEn { get; init; }

    /// <summary>How often this kind is the one that calls (a weight).</summary>
    public int Weight { get; set; } = 20;

    /// <summary>Categories of goods it sells.</summary>
    public ResourceCategory[] Sells { get; set; } = [];

    /// <summary>Categories of goods it takes in payment.</summary>
    public ResourceCategory[] Buys { get; set; } = [];

    public bool SellsSeeds { get; set; }

    public bool SellsLivestock { get; set; }
}

/// <summary>Trade (task 11.2). See config.jsonc.</summary>
public sealed record TradeConfig
{
    public MerchantDef[] Merchants { get; set; } = [];

    /// <summary>Water cells a river joined to the map's edge must have to bring boats.</summary>
    public int BigRiverCells { get; set; } = 1500;

    /// <summary>
    /// Half the width (in cells) a channel needs for boats: the river must hold
    /// a square of water this far each way, all the way to the edge (task 14.1).
    /// Narrow tributaries and lakes reached only through them get no boats.
    /// </summary>
    public int BigRiverHalfWidth { get; set; } = 2;

    /// <summary>Days after a post is finished before the first merchant calls.</summary>
    public int FirstVisitDays { get; set; } = 60;

    /// <summary>Days between visits to the same post, from Min to Max.</summary>
    public int VisitEveryDaysMin { get; set; } = 270;

    public int VisitEveryDaysMax { get; set; } = 450;

    /// <summary>Days a merchant stays.</summary>
    public int StayDays { get; set; } = 90;

    /// <summary>Kinds of goods a merchant brings, and the value of each lot (from Min to Max).</summary>
    public int GoodsPerVisit { get; set; } = 8;

    public int LotValueMin { get; set; } = 150;

    public int LotValueMax { get; set; } = 600;

    /// <summary>Value of the seeds of one crop or the saplings of one fruit tree.</summary>
    public int SeedValue { get; set; } = 2500;

    /// <summary>Extra price of goods ordered for the next visit, in percent (truncated per unit).</summary>
    public int OrderMarkupPercent { get; set; } = 25;

    /// <summary>Chance, per 10 000, that a merchant's arrival brings an illness.</summary>
    public int IllnessPer10000 { get; set; } = 500;
}

/// <summary>Rebuilding what a disaster destroyed (task 17.2). See config.jsonc.</summary>
public sealed record RuinsConfig
{
    /// <summary>Ruins kept at most; the rest are forgotten.</summary>
    public int MaxRuins { get; set; } = 48;

    /// <summary>New sites put on ruins in a day.</summary>
    public int PerDay { get; set; } = 2;

    /// <summary>No ruin is rebuilt while this many sites are open.</summary>
    public int MaxSites { get; set; } = 6;

    /// <summary>Days a ruin waits (blocked, or too poor to afford) before it is given up.</summary>
    public int GiveUpDays { get; set; } = 120;
}

/// <summary>What all the disasters share (task 17.1). See config.jsonc.</summary>
public sealed record DisastersConfig
{
    /// <summary>
    /// Years at the start of a village in which no fire, tornado or blight starts on its own:
    /// a first village of a few families does not survive them (fires put out by hand,
    /// forced in tests and in the tour, still work).
    /// </summary>
    public int GraceYears { get; set; } = 3;

    public RuinsConfig Ruins { get; set; } = new();

    /// <summary>The tick from which disasters may start.</summary>
    public long GraceTicks(TimeConfig time) => (long)GraceYears * time.TicksPerYear;
}

/// <summary>Fire (task 13.1). See config.jsonc.</summary>
public sealed record FireConfig
{
    /// <summary>Ticks a fully flammable building takes to burn down.</summary>
    public int BurnTicks { get; set; } = 1500;

    /// <summary>Fire may jump to buildings this many cells from the burning one.</summary>
    public int SpreadRadius { get; set; } = 5;

    public int SpreadEveryTicks { get; set; } = 50;

    /// <summary>Chance of a jump per check, in percent, for a fully flammable neighbour.</summary>
    public int SpreadPercent { get; set; } = 4;

    /// <summary>Chance per check that a burning building sets a tree next to it alight, in percent.</summary>
    public int TreeIgnitePercent { get; set; } = 10;

    /// <summary>Chance per check that a burning tree sets each tree next to it alight, in percent.</summary>
    public int TreeSpreadPercent { get; set; } = 6;

    public int TreeBurnTicks { get; set; } = 300;

    /// <summary>Most trees one fire burns before it dies out.</summary>
    public int MaxTreesPerFire { get; set; } = 300;

    /// <summary>Buckets of water that put a fire out.</summary>
    public int WaterToPutOut { get; set; } = 20;

    /// <summary>Each bucket sets the fire back this many ticks.</summary>
    public int WaterSlowsTicks { get; set; } = 40;

    /// <summary>Villagers within this many cells come to fight a fire.</summary>
    public int FightRadius { get; set; } = 50;

    public int MaxFighters { get; set; } = 50;

    /// <summary>Water is looked for only this near the fire (wells, or the shore).</summary>
    public int WaterRadius { get; set; } = 20;

    public int FetchTicks { get; set; } = 10;

    public int DouseTicks { get; set; } = 10;

    /// <summary>Firefighters' speed, in percent of walking.</summary>
    public int RunPercent { get; set; } = 200;
}

/// <summary>Tornadoes (task 13.2). See config.jsonc.</summary>
public sealed record TornadoConfig
{
    /// <summary>Chance of a tornado on a given day, per 100 000.</summary>
    public int ChancePerDay { get; set; } = 30;

    /// <summary>Cells it moves per 100 ticks.</summary>
    public int CellsPer100Ticks { get; set; } = 8;

    /// <summary>Everything within this many cells of its centre is destroyed.</summary>
    public int Radius { get; set; } = 3;

    /// <summary>It dies away after this many ticks even if still on the map.</summary>
    public int MaxTicks { get; set; } = 12000;
}

/// <summary>Crop blight and livestock sickness (task 13.3). See config.jsonc.</summary>
public sealed record BlightConfig
{
    /// <summary>Chance a standing crop or orchard is infested on a given day, per 100 000.</summary>
    public int ChancePerDay { get; set; } = 15;

    /// <summary>Extra chance for each year in a row a field has grown the same crop, in percent.</summary>
    public int RepeatPercent { get; set; } = 100;

    /// <summary>Health an infested crop loses each day (it dies at 0).</summary>
    public int DamagePerDay { get; set; } = 20;

    /// <summary>Blight and sickness jump to fields or pastures of the same kind this many cells away.</summary>
    public int SpreadRadius { get; set; } = 12;

    /// <summary>Chance per day of jumping to each such neighbour, in percent.</summary>
    public int SpreadPercent { get; set; } = 15;

    /// <summary>Chance a pasture with animals falls sick on a given day, per 100 000.</summary>
    public int SicknessChancePerDay { get; set; } = 15;

    /// <summary>Days a pasture stays sick.</summary>
    public int SickDays { get; set; } = 15;

    /// <summary>Share of the animals a sick pasture loses each day, in percent (at least one).</summary>
    public int SickLossPercent { get; set; } = 6;
}

/// <summary>People who leave a village they are unhappy in (task 32.4). See config.jsonc.</summary>
public sealed record EmigrationConfig
{
    /// <summary>A grown-up whose happiness is below this counts the day as unhappy.</summary>
    public int UnhappyBelow { get; set; } = 30;

    /// <summary>Unhappy days in a row, roughly (see <see cref="RecoverPerDay"/>), before they may decide to go.</summary>
    public int GraceDays { get; set; } = 60;

    /// <summary>A day at or above the threshold takes this many days off the count.</summary>
    public int RecoverPerDay { get; set; } = 2;

    /// <summary>At the start of each month, the chance in percent that a household with someone past the grace leaves (scaled by the level).</summary>
    public int MonthlyChancePercent { get; set; } = 25;

    /// <summary>Emigration alone never takes the village below this many people...</summary>
    public int MinPopulation { get; set; } = 12;

    /// <summary>...nor below this share of the most people it has ever had, in percent.</summary>
    public int MinPeakPercent { get; set; } = 75;

    /// <summary>No more than this share of the village leaves in one month, in percent (the first household may always go).</summary>
    public int MaxMonthlyPercent { get; set; } = 10;

    /// <summary>The contentment from which nomads come most often, and the share of the usual wait then, in percent.</summary>
    public int NomadsHappyAt { get; set; } = 85;

    public int NomadsHappyPercent { get; set; } = 70;

    /// <summary>The contentment at or below which nomads come least often, and the share of the usual wait then.</summary>
    public int NomadsSadAt { get; set; } = 40;

    public int NomadsSadPercent { get; set; } = 150;
}

/// <summary>Nomads (task 12.3). See config.jsonc.</summary>
public sealed record NomadConfig
{
    /// <summary>Days after the town hall is finished before the first group comes.</summary>
    public int FirstDays { get; set; } = 180;

    /// <summary>Days between groups (after one joins, leaves or is turned away), from Min to Max.</summary>
    public int EveryDaysMin { get; set; } = 300;

    public int EveryDaysMax { get; set; } = 600;

    /// <summary>Days a group waits at the town hall for an answer.</summary>
    public int WaitDays { get; set; } = 30;

    /// <summary>Size of a group, in percent of the village (from Min to Max).</summary>
    public int SizeMinPercent { get; set; } = 10;

    public int SizeMaxPercent { get; set; } = 30;

    /// <summary>Each refusal in a row makes the next group this share of the size, in percent.</summary>
    public int AfterRefusalPercent { get; set; } = 50;

    /// <summary>Their skills: little practice of anything.</summary>
    public int Skill { get; set; } = 20;

    public int Happiness { get; set; } = 90;

    /// <summary>Chance, in percent, that a group brings an illness.</summary>
    public int IllnessPercent { get; set; } = 40;
}

/// <summary>Schooling (task 12.1). See config.jsonc.</summary>
public sealed record EducationConfig
{
    /// <summary>Pupils are from the adult age (10) up to this age (exclusive).</summary>
    public int StudyUntilAge { get; set; } = 16;

    /// <summary>Ticks of lessons for full schooling (100%).</summary>
    public int FullSchoolingTicks { get; set; } = 20000;

    /// <summary>Extra learning by practice with full schooling, in percent (in proportion below).</summary>
    public int LearnBonusPercent { get; set; } = 50;

    /// <summary>Every this many ticks of lessons, every skill rises one point.</summary>
    public int SkillPointEveryTicks { get; set; } = 1500;

    /// <summary>Length of one lesson before the pupil decides again.</summary>
    public int LessonTicks { get; set; } = 600;
}

/// <summary>Markets (task 11.1). See config.jsonc.</summary>
public sealed record MarketConfig
{
    /// <summary>Weight a vendor's handcart holds.</summary>
    public int CartCapacity { get; set; } = 500;

    /// <summary>Weight of each good a market tries to keep.</summary>
    public int WeightPerGood { get; set; } = 250;
}

/// <summary>What an achievement asks for (task 14.3). Written by name in the data.</summary>
public enum AchievementKind
{
    /// <summary>At least Count people, from year FromYear, never having built the NeverBuilt buildings.</summary>
    Population = 0,

    /// <summary>Count nomads taken in, in all.</summary>
    NomadsJoined = 1,

    /// <summary>Goods worth Count traded at the trading posts, in all.</summary>
    TradedValue = 2,

    /// <summary>A field of every crop, an orchard of every fruit tree and a pasture of every animal, at once.</summary>
    GrowsEverything = 3,

    /// <summary>Needs: animals by id (cow, sheep, chicken), in the pastures at once.</summary>
    Animals = 4,

    /// <summary>Needs: finished buildings by id, at once.</summary>
    Buildings = 5,

    /// <summary>Count cells of stone road.</summary>
    StoneRoads = 6,

    /// <summary>Needs: stock by resource id, or by category (Food, Clothing, Tool...), at once.</summary>
    Stock = 7,

    /// <summary>Count graves in the cemeteries.</summary>
    Graves = 8,

    /// <summary>Average health of at least Percent for Years, with MinPeople or more.</summary>
    HealthyYears = 9,

    /// <summary>Average happiness of at least Percent for Years, with MinPeople or more.</summary>
    HappyYears = 10,

    /// <summary>Every profession with someone in it for Years, with MinPeople or more.</summary>
    AllProfessionsYears = 11,

    /// <summary>Count adults fully schooled, for Years.</summary>
    EducatedYears = 12,

    /// <summary>Count people wearing a warm coat, for Years.</summary>
    WarmCoatYears = 13,

    /// <summary>Count people or more for Years, on a map of MapSize, Style and Climate.</summary>
    SurviveYears = 14,
}

/// <summary>An amount of something an achievement needs.</summary>
public sealed record AchievementNeed
{
    public required string Id { get; init; }

    public required int Count { get; init; }
}

/// <summary>An optional goal from the original's achievements (task 14.3). No effect on the game.</summary>
public sealed record AchievementDef
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string NameEn { get; init; }

    public required string Description { get; init; }

    public required string DescriptionEn { get; init; }

    public required AchievementKind Kind { get; init; }

    public int Count { get; set; }

    public int Years { get; set; }

    public int MinPeople { get; set; }

    public int Percent { get; set; }

    public int FromYear { get; set; }

    public AchievementNeed[] Needs { get; set; } = [];

    public string[] NeverBuilt { get; set; } = [];

    public string? MapSize { get; set; }

    public string? Style { get; set; }

    public string? Climate { get; set; }
}

/// <summary>Perishable food (task 14.4). See config.jsonc.</summary>
public sealed record SpoilageConfig
{
    /// <summary>Spoilage after a month with a mean temperature below freezing, in percent of the usual.</summary>
    public int ColdPercent { get; set; } = 50;
}

/// <summary>A map size offered when starting a game (task 14.1). Square maps, a multiple of the chunk size.</summary>
public sealed record MapSizeDef
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string NameEn { get; init; }

    /// <summary>Cells along each side.</summary>
    public required int Size { get; init; }
}

/// <summary>A category of goods the player can limit (task 21.1).</summary>
public sealed record LimitDef
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string NameEn { get; init; }

    /// <summary>A resource id, or the name of a resource category.</summary>
    public required string Of { get; init; }

    /// <summary>How much one press of a button changes the limit.</summary>
    public required int Step { get; init; }

    public bool Covers(ResourceDef resource) => resource.Id == Of || resource.Category.ToString() == Of;
}

/// <summary>What a villager can come to expect (task 21.6).</summary>
public enum DemandKind
{
    /// <summary>Food from at least <see cref="DemandDef.Amount"/> groups in the diet window.</summary>
    Diet,

    /// <summary>A coat to wear, while it is cold.</summary>
    Coat,

    /// <summary>A building of <see cref="DemandDef.Building"/> within its happiness radius of home.</summary>
    Near,

    /// <summary>Ale drunk not long ago.</summary>
    Ale,

    /// <summary>A seat in a staffed chapel for everyone.</summary>
    Chapel,

    /// <summary>Every child of school age at school.</summary>
    School,

    /// <summary>A staffed hospital.</summary>
    Hospital,

    /// <summary>Herbs in store.</summary>
    Herbs,
}

/// <summary>One expectation of a growing village (task 21.6): it starts to count from a number of people.</summary>
public sealed record DemandDef
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string NameEn { get; init; }

    public required DemandKind Kind { get; init; }

    /// <summary>People in the village from which it counts, before the level's <see cref="DifficultyDef.UnlockPercent"/>.</summary>
    public required int From { get; init; }

    /// <summary>For <see cref="DemandKind.Diet"/>: how many food groups.</summary>
    public int Amount { get; set; }

    /// <summary>For <see cref="DemandKind.Near"/>: the building id.</summary>
    public string Building { get; set; } = string.Empty;

    [JsonIgnore]
    public int BuildingIndex { get; internal set; } = -1;
}

/// <summary>A growing village expects more (task 21.6); an unhappy one has fewer children.</summary>
public sealed record DemandsConfig
{
    /// <summary>Happiness lost for each expectation not met.</summary>
    public int Penalty { get; set; } = 10;

    /// <summary>Chance of conceiving at happiness 0, in percent of a content mother's; it rises to 100% at content.</summary>
    public int BirthsAtZeroPercent { get; set; } = 100;

    /// <summary>In the order they come.</summary>
    public DemandDef[] List { get; set; } = [];
}

/// <summary>What a skill-tree node improves (task 21.8). The node's amount is the percent.</summary>
public enum SkillEffect
{
    HarvestSpeed,
    FieldYield,
    SoilWear,
    Breeding,
    PastureYield,
    Appetite,
    Spoilage,
    BarnCapacity,
    NoFieldBlight,
    ForageHunt,
    Firewood,
    Tailoring,
    CoatLife,
    WarmCoats,
    Herbs,
    DiseaseDeath,
    TreeGrowth,
    BuildSpeed,
    Digging,
    Deposits,
    Smithing,
    ToolLife,
    WorkSpeed,
    HouseFuel,
    Materials,
    FireSpread,
    Carry,
    Schooling,
    Merchants,
    Prices,
    OrderMarkup,
    Ale,
    Contentment,
    Births,
}

public sealed record SkillNodeDef
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string NameEn { get; init; }

    public required int Level { get; init; }

    public required int Cost { get; init; }

    public required SkillEffect Effect { get; init; }

    public required int Amount { get; init; }

    /// <summary>The skill's title, in both languages.</summary>
    public string Skill { get; set; } = string.Empty;

    public string SkillEn { get; set; } = string.Empty;

    /// <summary>What it does, a sentence for the details.</summary>
    public string Description { get; set; } = string.Empty;

    public string DescriptionEn { get; set; } = string.Empty;

    /// <summary>The drawing of the skill (UI only).</summary>
    public string Icon { get; set; } = string.Empty;

    /// <summary>The id of the node it grows from; empty for a root.</summary>
    public string Parent { get; set; } = string.Empty;

    /// <summary>The name of the path that starts here, when one does.</summary>
    public string Title { get; set; } = string.Empty;

    public string TitleEn { get; set; } = string.Empty;

    [JsonIgnore]
    public int ParentIndex { get; internal set; } = -1;
}

/// <summary>Two skills that pay more together (task 21.9): with both, an extra bonus.</summary>
public sealed record SkillComboDef
{
    public required string First { get; init; }

    public required string Second { get; init; }

    public required SkillEffect Effect { get; init; }

    public required int Amount { get; init; }

    public required string Name { get; init; }

    public required string NameEn { get; init; }

    /// <summary>The extra bonus, in words.</summary>
    public required string Text { get; init; }

    public required string TextEn { get; init; }

    [JsonIgnore]
    public int FirstIndex { get; internal set; } = -1;

    [JsonIgnore]
    public int SecondIndex { get; internal set; } = -1;
}

public sealed record SkillTreeConfig
{
    public SkillComboDef[] Combos { get; set; } = [];

    public int PeoplePerToken { get; set; } = 8;

    public SkillNodeDef[] Nodes { get; set; } = [];
}

/// <summary>The legacy score shown when the village is lost (task 32.1). Our own formula.</summary>
public sealed record LegacyConfig
{
    /// <summary>Points for each person in the village at its biggest.</summary>
    public int PerPerson { get; set; } = 10;

    /// <summary>Points for each full year survived.</summary>
    public int PerYear { get; set; } = 25;

    /// <summary>Points for each achievement won in this village.</summary>
    public int PerAchievement { get; set; } = 150;

    /// <summary>Stock value (the merchants' <c>tradeValue</c>, summed over the finished buildings) that earns one point.</summary>
    public int StockValuePerPoint { get; set; } = 20;
}

public sealed record SimConfig
{
    /// <summary>The legacy score of a lost village (task 32.1).</summary>
    public LegacyConfig Legacy { get; set; } = new();

    /// <summary>Wear and repair of buildings (task 32.6).</summary>
    public WearConfig Wear { get; set; } = new();

    /// <summary>Unhappy households leaving, and nomads drawn by a content village (task 32.4).</summary>
    public EmigrationConfig Emigration { get; set; } = new();

    /// <summary>The village's skill tree (task 21.8).</summary>
    public SkillTreeConfig SkillTree { get; set; } = new();

    /// <summary>A growing village's expectations (task 21.6).</summary>
    public DemandsConfig Demands { get; set; } = new();

    /// <summary>Production limits (task 21.1). Append only: saves keep them by position.</summary>
    public LimitDef[] Limits { get; set; } = [];

    /// <summary>The map sizes of the new-game screen, smallest first.</summary>
    public MapSizeDef[] MapSizes { get; set; } = [];

    /// <summary>Perishable food (task 14.4).</summary>
    public SpoilageConfig Spoilage { get; set; } = new();

    /// <summary>Optional goals (task 14.3). Append only: saves keep them by position.</summary>
    public AchievementDef[] Achievements { get; set; } = [];

    public MarketConfig Market { get; set; } = new();

    public EducationConfig Education { get; set; } = new();

    public NomadConfig Nomads { get; set; } = new();

    public DisastersConfig Disasters { get; set; } = new();

    public FireConfig Fire { get; set; } = new();

    public TornadoConfig Tornado { get; set; } = new();

    public BlightConfig Blight { get; set; } = new();

    public TradeConfig Trade { get; set; } = new();

    public DiseaseConfig Disease { get; set; } = new();

    public NeedsConfig Needs { get; set; } = new();

    public HappinessConfig Happiness { get; set; } = new();

    public SkillConfig Skills { get; set; } = new();

    public PopulationConfig Population { get; set; } = new();

    public FarmingConfig Farming { get; set; } = new();

    public FishConfig Fish { get; set; } = new();

    public OrchardConfig Orchard { get; set; } = new();

    public LivestockConfig Livestock { get; set; } = new();

    public DeerConfig Deer { get; set; } = new();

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
    public required string[] FemaleNames { get; init; }

    public required string[] MaleNames { get; init; }

    public required string[] FamilyNames { get; init; }

    /// <summary>Female then male names: a villager's first name is an index into this.</summary>
    [JsonIgnore]
    public string[] FirstNames { get; internal set; } = [];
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

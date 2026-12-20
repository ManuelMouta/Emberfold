using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Data;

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
    public const string FeaturesFileName = "features.jsonc";
    public const string ClimatesFileName = "climates.jsonc";
    public const string DifficultiesFileName = "difficulties.jsonc";
    public const string NamesFileName = "names.jsonc";

    /// <summary>Id of the storage the settlers arrive with. It must exist and must not be buildable.</summary>
    public const string SettlersCartId = "settlers_cart";

    /// <summary>Id of the player-built storage for raw materials.</summary>
    public const string StockpileId = "stockpile";

    /// <summary>Every file that makes up the game data, for packaging checks.</summary>
    public static readonly string[] AllFiles =
        [ConfigFile, ResourcesFileName, BuildingsFileName, FeaturesFileName, ClimatesFileName, DifficultiesFileName, NamesFileName];

    private readonly Dictionary<string, ResourceDef> _resourcesById;
    private readonly Dictionary<string, BuildingDef> _buildingsById;
    private readonly Dictionary<string, ClimateDef> _climatesById;
    private readonly Dictionary<string, DifficultyDef> _difficultiesById;
    private readonly FeatureDef?[] _featuresByKind;

    private GameData(
        SimConfig config,
        ResourceDef[] resources,
        BuildingDef[] buildings,
        FeatureDef[] features,
        ClimateDef[] climates,
        DifficultyDef[] difficulties,
        NamesFile names)
    {
        Config = config;
        Resources = resources;
        Buildings = buildings;
        Climates = climates;
        Difficulties = difficulties;
        Names = names;
        _resourcesById = resources.ToDictionary(r => r.Id);
        _buildingsById = buildings.ToDictionary(b => b.Id);
        _climatesById = climates.ToDictionary(c => c.Id);
        _difficultiesById = difficulties.ToDictionary(d => d.Id);
        _featuresByKind = new FeatureDef?[Enum.GetValues<FeatureKind>().Length];
        foreach (FeatureDef feature in features)
        {
            _featuresByKind[(int)feature.Kind] = feature;
        }
    }

    public SimConfig Config { get; }

    public IReadOnlyList<ResourceDef> Resources { get; }

    public IReadOnlyList<BuildingDef> Buildings { get; }

    public IReadOnlyList<ClimateDef> Climates { get; }

    public IReadOnlyList<DifficultyDef> Difficulties { get; }

    public NamesFile Names { get; }

    public ResourceDef Resource(string id) => _resourcesById[id];

    public bool HasResource(string id) => _resourcesById.ContainsKey(id);

    public BuildingDef Building(string id) => _buildingsById[id];

    public ClimateDef Climate(string id) => _climatesById[id];

    public DifficultyDef Difficulty(string id) => _difficultiesById[id];

    public bool HasClimate(string id) => _climatesById.ContainsKey(id);

    public bool HasDifficulty(string id) => _difficultiesById.ContainsKey(id);

    /// <summary>What harvesting a feature gives, or null when it cannot be harvested by labourers.</summary>
    public FeatureDef? Feature(FeatureKind kind) => _featuresByKind[(int)kind];

    public static GameData Load(IDataSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var errors = new List<string>();

        SimConfig? config = Read(source, ConfigFile, DataJsonContext.Default.SimConfig, errors);
        ResourceDef[]? resources = Read(source, ResourcesFileName, DataJsonContext.Default.ResourcesFile, errors)?.Resources;
        BuildingDef[]? buildings = Read(source, BuildingsFileName, DataJsonContext.Default.BuildingsFile, errors)?.Buildings;
        FeatureDef[]? features = Read(source, FeaturesFileName, DataJsonContext.Default.FeaturesFile, errors)?.Features;
        ClimateDef[]? climates = Read(source, ClimatesFileName, DataJsonContext.Default.ClimatesFile, errors)?.Climates;
        DifficultyDef[]? difficulties = Read(source, DifficultiesFileName, DataJsonContext.Default.DifficultiesFile, errors)?.Difficulties;
        NamesFile? names = Read(source, NamesFileName, DataJsonContext.Default.NamesFile, errors);

        if (config is null || resources is null || buildings is null || features is null
            || climates is null || difficulties is null || names is null)
        {
            throw new GameDataException(errors);
        }

        Validate(config, resources, buildings, features, climates, difficulties, names, errors);
        if (errors.Count > 0)
        {
            throw new GameDataException(errors);
        }

        return new GameData(config, resources, buildings, features, climates, difficulties, names);
    }

    /// <summary>Loads the definitions from a folder on disk (tests and benchmarks).</summary>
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
        FeatureDef[] features,
        ClimateDef[] climates,
        DifficultyDef[] difficulties,
        NamesFile names,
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

        if (config.MapSizes.Length == 0)
        {
            errors.Add($"{ConfigFile}: mapSizes must list at least one size.");
        }

        foreach (AchievementDef achievement in config.Achievements)
        {
            foreach (string id in achievement.NeverBuilt)
            {
                if (!buildings.Any(b => b.Id == id))
                {
                    errors.Add($"{ConfigFile}: achievement '{achievement.Id}' names '{id}', which is not a building.");
                }
            }

            foreach (AchievementNeed need in achievement.Needs)
            {
                bool known = achievement.Kind switch
                {
                    AchievementKind.Buildings => buildings.Any(b => b.Id == need.Id),
                    AchievementKind.Animals => config.Livestock.Animals.Any(a => a.Id == need.Id),
                    AchievementKind.Stock => resources.Any(r => r.Id == need.Id) || Enum.TryParse<ResourceCategory>(need.Id, out _),
                    _ => false,
                };
                if (!known)
                {
                    errors.Add($"{ConfigFile}: achievement '{achievement.Id}' needs '{need.Id}', which it does not know.");
                }
            }
        }

        foreach (LimitDef limit in config.Limits)
        {
            if (!resources.Any(limit.Covers) || limit.Step <= 0)
            {
                errors.Add($"{ConfigFile}: limit '{limit.Id}' covers no resource or has no step.");
            }
        }

        SkillNodeDef[] nodes = config.SkillTree.Nodes;
        for (int i = 0; i < nodes.Length; i++)
        {
            SkillNodeDef node = nodes[i];
            node.ParentIndex = node.Parent.Length == 0 ? -1 : Array.FindIndex(nodes, other => other.Id == node.Parent);
            bool root = node.Parent.Length == 0;
            if (config.SkillTree.PeoplePerToken <= 0 || node.Cost <= 0 || node.Amount <= 0
                || (root ? node.Level != 1 : node.ParentIndex < 0 || node.ParentIndex >= i || nodes[node.ParentIndex].Level != node.Level - 1))
            {
                errors.Add($"{ConfigFile}: skill node '{node.Id}' is not placed right in the tree.");
            }
        }

        foreach (SkillComboDef combo in config.SkillTree.Combos)
        {
            combo.FirstIndex = Array.FindIndex(nodes, n => n.Id == combo.First);
            combo.SecondIndex = Array.FindIndex(nodes, n => n.Id == combo.Second);
            if (combo.FirstIndex < 0 || combo.SecondIndex < 0 || combo.Amount <= 0 || nodes[combo.FirstIndex].Level == nodes[combo.SecondIndex].Level)
            {
                errors.Add($"{ConfigFile}: skill pair '{combo.First}' + '{combo.Second}' must name two skills of different levels.");
            }
        }

        foreach (DemandDef demand in config.Demands.List)
        {
            if (demand.Kind == DemandKind.Near)
            {
                demand.BuildingIndex = Array.FindIndex(buildings, b => b.Id == demand.Building);
                if (demand.BuildingIndex < 0 || buildings[demand.BuildingIndex].HappinessRadius <= 0)
                {
                    errors.Add($"{ConfigFile}: demand '{demand.Id}' names '{demand.Building}', which is not a building with a radius.");
                }
            }
        }

        foreach (MapSizeDef size in config.MapSizes)
        {
            if (size.Size < World.WorldGrid.ChunkSize * 4 || size.Size % World.WorldGrid.ChunkSize != 0)
            {
                errors.Add($"{ConfigFile}: map size '{size.Id}' must be a multiple of {World.WorldGrid.ChunkSize}, at least {World.WorldGrid.ChunkSize * 4}.");
            }
        }

        VillagerConfig villagers = config.Villagers;
        if (villagers.CarryCapacity <= 0 || villagers.TicksPerCell <= 0 || villagers.IdleRecheckTicks <= 0
            || villagers.PathExpansionBudgetPerTick <= 0 || villagers.CandidatesToRank <= 0 || villagers.TaskSearchRadius <= 0)
        {
            errors.Add($"{ConfigFile}: villager values must be positive.");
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
            else if (resources[i].Weight > villagers.CarryCapacity)
            {
                errors.Add($"{ResourcesFileName}: '{resources[i].Id}' is heavier than a villager can carry.");
            }
        }

        FarmingConfig farming = config.Farming;
        if (farming.Crops.Length == 0 || farming.Crops.Length > 64)
        {
            errors.Add($"{ConfigFile}: farming.crops must list between 1 and 64 crops.");
        }

        foreach (FruitTreeDef tree in config.Orchard.Trees)
        {
            if (!resourceIndex.TryGetValue(tree.Resource, out int treeIndex) || tree.DegreeDaysToRipe <= 0 || tree.FruitPerTree <= 0)
            {
                errors.Add($"{ConfigFile}: orchard tree '{tree.Id}' is invalid (resource '{tree.Resource}').");
            }
            else
            {
                tree.ResourceIndex = treeIndex;
            }
        }

        foreach (AnimalDef animal in config.Livestock.Animals)
        {
            animal.MeatIndex = resourceIndex.TryGetValue(animal.Meat, out int meat) ? meat : -1;
            animal.HideIndex = animal.Hide is { } hide && resourceIndex.TryGetValue(hide, out int hideIndex) ? hideIndex : -1;
            animal.ProductIndex = animal.Product is { } product && resourceIndex.TryGetValue(product, out int productIndex) ? productIndex : -1;
            if (animal.MeatIndex < 0 || (animal.Hide is not null && animal.HideIndex < 0) || (animal.Product is not null && animal.ProductIndex < 0)
                || animal.CellsPerAnimal <= 0 || animal.MeatPerAnimal <= 0)
            {
                errors.Add($"{ConfigFile}: animal '{animal.Id}' is invalid.");
            }
        }

        if (config.Livestock.Animals.Length > 64 || config.Livestock.BreedingStock < 1)
        {
            errors.Add($"{ConfigFile}: livestock values are out of range.");
        }

        OrchardConfig orchard = config.Orchard;
        if (orchard.Trees.Length > 64 || orchard.SpacingX <= 0 || orchard.SpacingY <= 0 || orchard.YearsToFruit <= 0
            || orchard.YearsToFullYield < orchard.YearsToFruit || orchard.OldAgeYears < orchard.YearsToFullYield || orchard.MaxAgeYears <= orchard.OldAgeYears)
        {
            errors.Add($"{ConfigFile}: orchard values are out of range.");
        }

        foreach (CropDef crop in farming.Crops)
        {
            if (!resourceIndex.TryGetValue(crop.Resource, out int cropIndex))
            {
                errors.Add($"{ConfigFile}: crop '{crop.Id}' grows '{crop.Resource}', which is not a resource.");
            }
            else if (crop.DegreeDaysToRipe <= 0 || crop.YieldPerCell <= 0)
            {
                errors.Add($"{ConfigFile}: crop '{crop.Id}' values are out of range.");
            }
            else
            {
                crop.ResourceIndex = cropIndex;
            }
        }

        if ( farming.ReferenceFertility <= 0 || farming.SowTicksPerCell <= 0 || farming.ReapTicksPerCell <= 0
            || farming.PlantFromMonth < 0 || farming.PlantUntilMonth > 11 || farming.PlantFromMonth > farming.PlantUntilMonth)
        {
            errors.Add($"{ConfigFile}: farming values are out of range.");
        }

        var buildingIds = new HashSet<string>();
        for (int i = 0; i < buildings.Length; i++)
        {
            BuildingDef building = buildings[i];
            building.Index = i;
            buildingIds.Add(building.Id);
            building.ResolvedCost = ResolveCost(building, building.Cost, resourceIndex, errors);
            building.ResolvedCostPerCell = ResolveCost(building, building.CostPerCell, resourceIndex, errors);
            if (building.WearPerYear > 0 && building.Repair is null)
            {
                errors.Add($"{BuildingsFileName}: '{building.Id}' wears ('wearPerYear') but has no 'repair'.");
            }

            if (building.Repair is { } repair)
            {
                repair.ResourceIndex = resourceIndex.GetValueOrDefault(repair.Resource, -1);
                if (repair.ResourceIndex < 0 || repair.Amount <= 0)
                {
                    errors.Add($"{BuildingsFileName}: '{building.Id}' repairs with '{repair.Resource}' x{repair.Amount}, which is not a resource and a positive amount.");
                }
            }

            if (building.Unlock is { } unlock)
            {
                var built = new int[unlock.Built.Length];
                for (int b = 0; b < built.Length; b++)
                {
                    built[b] = Array.FindIndex(buildings, other => other.Id == unlock.Built[b]);
                    if (built[b] < 0)
                    {
                        errors.Add($"{BuildingsFileName}: '{building.Id}' is unlocked by '{unlock.Built[b]}', which is not a building.");
                    }
                }

                unlock.BuiltIndices = built;
            }

            if (building.Shape != PlacementShape.Area && !building.Resizable)
            {
                errors.Add($"{BuildingsFileName}: '{building.Id}' is laid out as a line and must be resizable.");
            }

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

            if (building.IsStorage && building.Accepts.Length == 0)
            {
                errors.Add($"{BuildingsFileName}: '{building.Id}' stores goods but accepts no category.");
            }

            if (building.IsWorkplace != (building.Profession != Villagers.Profession.Laborer))
            {
                errors.Add($"{BuildingsFileName}: '{building.Id}' needs both workers and a profession (or neither).");
            }

            if (building.CellsPerWorker > 0 && (!building.Resizable || building.Workers <= 0))
            {
                errors.Add($"{BuildingsFileName}: '{building.Id}' sets workers per cell but is not a resizable workplace.");
            }

            if (building.Extraction is { } extraction)
            {
                foreach (ExtractionOutputDef output in extraction.Outputs)
                {
                    if (!resourceIndex.TryGetValue(output.Resource, out int outputIndex) || output.AmountPerCycle <= 0 || output.ReserveCost <= 0)
                    {
                        errors.Add($"{BuildingsFileName}: '{building.Id}' digs an invalid output ('{output.Resource}').");
                    }
                    else
                    {
                        output.ResourceIndex = outputIndex;
                    }
                }

                if (extraction.Outputs.Length == 0 || extraction.Outputs.Length > 8 || extraction.Reserve <= 0 || extraction.WorkTicks <= 0)
                {
                    errors.Add($"{BuildingsFileName}: '{building.Id}' extraction values are out of range.");
                }
            }

            if (building.Herbalism is { } herbalism)
            {
                if (!resourceIndex.TryGetValue(herbalism.Resource, out int herbIndex) || herbalism.PerTrip <= 0 || herbalism.WorkTicks <= 0 || herbalism.ReferenceTrees <= 0 || building.WorkDiameter <= 0)
                {
                    errors.Add($"{BuildingsFileName}: '{building.Id}' has an invalid herbalism (resource '{herbalism.Resource}').");
                }
                else
                {
                    herbalism.ResourceIndex = herbIndex;
                }
            }

            if (building.Fishing is { } fishing)
            {
                if (!resourceIndex.TryGetValue(fishing.Resource, out int fishIndex) || fishing.CatchPerTrip <= 0 || fishing.WorkTicks <= 0 || fishing.ReferenceWater <= 0 || building.WorkDiameter <= 0)
                {
                    errors.Add($"{BuildingsFileName}: '{building.Id}' has an invalid fishing (resource '{fishing.Resource}').");
                }
                else
                {
                    fishing.ResourceIndex = fishIndex;
                }
            }

            if (building.Hunt is { } hunt)
            {
                if (!resourceIndex.TryGetValue(hunt.Resource, out int huntIndex) || hunt.Amount <= 0 || hunt.CooldownTicks <= 0)
                {
                    errors.Add($"{BuildingsFileName}: '{building.Id}' has an invalid hunt (resource '{hunt.Resource}').");
                }
                else
                {
                    hunt.ResourceIndex = huntIndex;
                }

                if (hunt.Hide is not null)
                {
                    if (!resourceIndex.TryGetValue(hunt.Hide, out int hideIndex) || hunt.HideAmount <= 0)
                    {
                        errors.Add($"{BuildingsFileName}: '{building.Id}' has an invalid hide '{hunt.Hide}'.");
                    }
                    else
                    {
                        hunt.HideIndex = hideIndex;
                    }
                }
            }

            if (building.Recipe is { } single && building.Recipes.Length == 0)
            {
                building.Recipes = [single];
            }

            building.Recipe ??= building.Recipes.Length > 0 ? building.Recipes[0] : null;
            foreach (RecipeDef recipe in building.Recipes)
            {
                recipe.ResolvedInputs = ResolveItems(building, recipe.Inputs, "uses", resourceIndex, errors);
                recipe.ResolvedOutputs = ResolveItems(building, recipe.Outputs, "makes", resourceIndex, errors);
                if (recipe.ResolvedOutputs.Length == 0 || recipe.WorkTicks <= 0 || building.WorkStorageCapacity <= 0)
                {
                    errors.Add($"{BuildingsFileName}: '{building.Id}' has a recipe without outputs, work time or work storage.");
                }
            }

            if (building.Recipes.Length > 8)
            {
                errors.Add($"{BuildingsFileName}: '{building.Id}' has too many recipes.");
            }
        }

        if (!buildingIds.Contains(SettlersCartId))
        {
            errors.Add($"{BuildingsFileName}: the settlers' cart '{SettlersCartId}' is missing.");
        }
        else if (buildings.First(b => b.Id == SettlersCartId) is { } cart && (cart.Buildable || !cart.IsStorage))
        {
            errors.Add($"{BuildingsFileName}: '{SettlersCartId}' must be storage and not buildable.");
        }

        if (!buildingIds.Contains(StockpileId))
        {
            errors.Add($"{BuildingsFileName}: the stockpile '{StockpileId}' is missing.");
        }

        var featureKinds = new HashSet<FeatureKind>();
        foreach (FeatureDef feature in features)
        {
            if (!featureKinds.Add(feature.Kind))
            {
                errors.Add($"{FeaturesFileName}: duplicate entry for '{feature.Kind}'.");
            }

            if (!resourceIndex.TryGetValue(feature.Resource, out int index))
            {
                errors.Add($"{FeaturesFileName}: '{feature.Kind}' yields unknown resource '{feature.Resource}'.");
            }
            else
            {
                feature.ResourceIndex = index;
            }

            var also = new List<int>();
            foreach (string extra in feature.AlsoYields)
            {
                if (resourceIndex.TryGetValue(extra, out int extraIndex))
                {
                    also.Add(extraIndex);
                }
                else
                {
                    errors.Add($"{FeaturesFileName}: '{feature.Kind}' also yields unknown resource '{extra}'.");
                }
            }

            feature.AlsoYieldIndices = [.. also];
            if (feature.AlsoYieldPercent is < 0 or > 100)
            {
                errors.Add($"{FeaturesFileName}: '{feature.Kind}' alsoYieldPercent must be 0-100.");
            }

            if (Features.IsTree(feature.Kind) && feature.YieldByStage.Length != 4)
            {
                errors.Add($"{FeaturesFileName}: tree '{feature.Kind}' needs yieldByStage for the 4 stages.");
            }

            if (!Features.IsTree(feature.Kind) && !feature.YieldFromData)
            {
                errors.Add($"{FeaturesFileName}: '{feature.Kind}' must set yieldFromData.");
            }

            if (feature.WorkTicks <= 0)
            {
                errors.Add($"{FeaturesFileName}: '{feature.Kind}' needs positive workTicks.");
            }
        }

        names.FirstNames = [.. names.FemaleNames, .. names.MaleNames];
        if (names.FemaleNames.Length == 0 || names.MaleNames.Length == 0 || names.FamilyNames.Length == 0)
        {
            errors.Add($"{NamesFileName}: needs at least one first name and one family name.");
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

            if (difficulty.AppetitePercent is < 50 or > 200 || difficulty.OutbreakPercent is < 0 or > 500)
            {
                errors.Add($"{DifficultiesFileName}: '{difficulty.Id}' has an appetite outside 50-200 or an outbreak chance outside 0-500.");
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

            foreach (string animal in difficulty.Livestock)
            {
                if (config.Livestock.AnimalIndexOf(animal) < 0)
                {
                    errors.Add($"{DifficultiesFileName}: '{difficulty.Id}' starts with unknown livestock '{animal}'.");
                }
            }

            foreach (string sapling in difficulty.Saplings)
            {
                if (config.Orchard.TreeIndexOf(sapling) < 0)
                {
                    errors.Add($"{DifficultiesFileName}: '{difficulty.Id}' starts with saplings of unknown tree '{sapling}'.");
                }
            }

            foreach (string seed in difficulty.Seeds)
            {
                if (config.Farming.CropIndexOf(seed) < 0)
                {
                    errors.Add($"{DifficultiesFileName}: '{difficulty.Id}' starts with seeds of unknown crop '{seed}'.");
                }
            }
        }
    }

    private static ResourceAmount[] ResolveCost(BuildingDef building, BuildingCostDef costDef, Dictionary<string, int> resourceIndex, List<string> errors) =>
        ResolveItems(building, costDef.Items, "costs", resourceIndex, errors);

    private static ResourceAmount[] ResolveItems(BuildingDef building, Dictionary<string, int> items, string verb, Dictionary<string, int> resourceIndex, List<string> errors)
    {
        var cost = new List<ResourceAmount>();
        foreach ((string resourceId, int amount) in items)
        {
            if (!resourceIndex.TryGetValue(resourceId, out int index))
            {
                errors.Add($"{BuildingsFileName}: '{building.Id}' {verb} unknown resource '{resourceId}'.");
            }
            else if (amount <= 0)
            {
                errors.Add($"{BuildingsFileName}: '{building.Id}' {verb} a non-positive amount of '{resourceId}'.");
            }
            else
            {
                cost.Add(new ResourceAmount(index, amount));
            }
        }

        // Sorted so that iteration order never depends on JSON key order.
        cost.Sort((a, b) => a.ResourceIndex.CompareTo(b.ResourceIndex));
        return [.. cost];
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

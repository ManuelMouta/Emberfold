using Banished2.Sim.Data;

namespace Banished2.Sim.Tests;

public class GameDataTests
{
    /// <summary>
    /// Every kind of good can be stored somewhere a player can build: in Phase 9
    /// finished coats had nowhere to go and the tailor stopped.
    /// </summary>
    [Fact]
    public void EveryCategoryOfGoodsHasAStorage()
    {
        GameData data = TestWorld.Data;
        foreach (ResourceDef resource in data.Resources)
        {
            Assert.True(
                data.Buildings.Any(b => b.Buildable && b.IsStorage && b.AcceptsCategory(resource.Category)),
                $"nowhere to store {resource.Id} ({resource.Category})");
        }
    }

    [Fact]
    public void RealDataFilesLoadAndAreConsistent()
    {
        GameData data = TestWorld.Data;

        // Saves store resource indices: the resources of earlier versions keep their order, new ones are appended.
        string[] firstEight = ["log", "stone", "iron", "firewood", "tool", "berries", "wheat", "venison"];
        Assert.Equal(firstEight, data.Resources.Take(8).Select(r => r.Id));
        Assert.True(data.Buildings.Count >= 10);
        Assert.Equal(3, data.Climates.Count);
        Assert.Equal(3, data.Difficulties.Count);

        BuildingDef house = data.Building("wooden_house");
        Assert.Equal(10, house.Cost.Labor);
        Assert.Contains(new ResourceAmount(data.Resource("log").Index, 16), house.ResolvedCost);
        Assert.Contains(new ResourceAmount(data.Resource("stone").Index, 8), house.ResolvedCost);
        Assert.Equal(4, data.Difficulty("hard").Families);

        Assert.Equal(11, data.Resource("log").Weight);
        Assert.Equal(2, data.Feature(Banished2.Sim.World.FeatureKind.Conifer)!.YieldByStage[2]);
        Assert.True(data.Feature(Banished2.Sim.World.FeatureKind.BerryBush)!.GatherTicksPerUnit > 0);
        Assert.False(data.Building(GameData.SettlersCartId).Buildable);
        Assert.True(data.Building(GameData.StockpileId).Walkable);
        Assert.True(data.Names.FirstNames.Length > 10);
    }

    [Fact]
    public void OptionalFieldsKeepTheirDefaultsWhenMissing()
    {
        // A crop field declares no cost and no footprint in the JSON file.
        BuildingDef field = TestWorld.Data.Building("crop_field");
        Assert.NotNull(field.Cost);
        Assert.Empty(field.Cost.Items);
        Assert.Equal(1, field.Width);

        // The "fair" climate does not override the winter offsets.
        Assert.Equal(-4f, TestWorld.Data.Climate("fair").HarshWinterOffsetC);
    }

    [Fact]
    public void ResourceIndicesAreDenseAndOrdered()
    {
        IReadOnlyList<ResourceDef> resources = TestWorld.Data.Resources;
        for (int i = 0; i < resources.Count; i++)
        {
            Assert.Equal(i, resources[i].Index);
        }
    }

    [Fact]
    public void UnknownReferencesAreReportedTogether()
    {
        var files = new Dictionary<string, string>
        {
            [GameData.ConfigFile] = "{}",
            [GameData.ResourcesFileName] = """{ "resources": [ { "id": "log", "name": "Toros", "nameEn": "Toros", "category": "Material" } ] }""",
            [GameData.BuildingsFileName] = """
                { "buildings": [
                    { "id": "hut", "name": "Hut", "nameEn": "Hut", "category": "Housing", "cost": { "items": { "gold": 5 } } },
                    { "id": "hut", "name": "Hut again", "nameEn": "Hut again", "category": "Housing" }
                ] }
                """,
            [GameData.ClimatesFileName] = """{ "climates": [ { "id": "c", "name": "C", "nameEn": "C", "monthlyMeanC": [1, 2, 3] } ] }""",
            [GameData.DifficultiesFileName] = """{ "difficulties": [ { "id": "d", "name": "D", "nameEn": "D", "families": 2, "buildings": ["castle"] } ] }""",
            [GameData.FeaturesFileName] = """{ "features": [ { "kind": "Conifer", "resource": "plank", "yieldByStage": [1] } ] }""",
            [GameData.NamesFileName] = """{ "femaleNames": [], "maleNames": ["Rui"], "familyNames": ["Silva"] }""",
        };

        var exception = Assert.Throws<GameDataException>(() => GameData.Load(new InMemoryDataSource(files)));

        Assert.Contains(exception.Errors, e => e.Contains("unknown resource 'plank'"));
        Assert.Contains(exception.Errors, e => e.Contains("yieldByStage for the 4 stages"));
        Assert.Contains(exception.Errors, e => e.Contains("settlers' cart"));
        Assert.Contains(exception.Errors, e => e.Contains("at least one first name"));
        Assert.Contains(exception.Errors, e => e.Contains("unknown resource 'gold'"));
        Assert.Contains(exception.Errors, e => e.Contains("duplicate id 'hut'"));
        Assert.Contains(exception.Errors, e => e.Contains("12 monthly temperatures"));
        Assert.Contains(exception.Errors, e => e.Contains("unknown building 'castle'"));
    }

    [Fact]
    public void MisspelledFieldsAreRejected()
    {
        var files = new Dictionary<string, string>
        {
            [GameData.ConfigFile] = """{ "time": { "tiksPerDay": 50 } }""",
            [GameData.ResourcesFileName] = """{ "resources": [] }""",
            [GameData.BuildingsFileName] = """{ "buildings": [] }""",
            [GameData.ClimatesFileName] = """{ "climates": [] }""",
            [GameData.DifficultiesFileName] = """{ "difficulties": [] }""",
            [GameData.FeaturesFileName] = """{ "features": [] }""",
            [GameData.NamesFileName] = """{ "femaleNames": ["Ana"], "maleNames": ["Rui"], "familyNames": ["Silva"] }""",
        };

        var exception = Assert.Throws<GameDataException>(() => GameData.Load(new InMemoryDataSource(files)));
        Assert.Contains(exception.Errors, e => e.StartsWith(GameData.ConfigFile, StringComparison.Ordinal));
    }
}

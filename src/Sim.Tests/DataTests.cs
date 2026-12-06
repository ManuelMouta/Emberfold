using Banished2.Sim.Data;

namespace Banished2.Sim.Tests;

public class GameDataTests
{
    [Fact]
    public void RealDataFilesLoadAndAreConsistent()
    {
        GameData data = TestWorld.Data;

        Assert.Equal(8, data.Resources.Count);
        Assert.True(data.Buildings.Count >= 10);
        Assert.Equal(3, data.Climates.Count);
        Assert.Equal(3, data.Difficulties.Count);

        BuildingDef house = data.Building("wooden_house");
        Assert.Equal(10, house.Cost.Labor);
        Assert.Contains(new ResourceAmount(data.Resource("log").Index, 16), house.ResolvedCost);
        Assert.Contains(new ResourceAmount(data.Resource("stone").Index, 8), house.ResolvedCost);
        Assert.Equal(4, data.Difficulty("hard").Families);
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
            [GameData.ResourcesFileName] = """{ "resources": [ { "id": "log", "name": "Toros", "category": "Material" } ] }""",
            [GameData.BuildingsFileName] = """
                { "buildings": [
                    { "id": "hut", "name": "Hut", "category": "Housing", "cost": { "items": { "gold": 5 } } },
                    { "id": "hut", "name": "Hut again", "category": "Housing" }
                ] }
                """,
            [GameData.ClimatesFileName] = """{ "climates": [ { "id": "c", "name": "C", "monthlyMeanC": [1, 2, 3] } ] }""",
            [GameData.DifficultiesFileName] = """{ "difficulties": [ { "id": "d", "name": "D", "families": 2, "buildings": ["castle"] } ] }""",
        };

        var exception = Assert.Throws<GameDataException>(() => GameData.Load(new InMemoryDataSource(files)));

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
        };

        var exception = Assert.Throws<GameDataException>(() => GameData.Load(new InMemoryDataSource(files)));
        Assert.Contains(exception.Errors, e => e.StartsWith(GameData.ConfigFile, StringComparison.Ordinal));
    }
}

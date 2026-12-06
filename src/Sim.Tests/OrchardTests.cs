using Banished2.Sim.Buildings;
using Banished2.Sim.Data;
using Banished2.Sim.Farming;
using Banished2.Sim.Villagers;
using Banished2.Sim.World;

namespace Banished2.Sim.Tests;

/// <summary>Task 8.2: orchards are planted by farmers, bear only after years, age, die and are replanted.</summary>
public class OrchardTests
{
    private static OrchardConfig Config => TestWorld.Data.Config.Orchard;

    private static int Year => OrchardSystem.DaysPerYear(TestWorld.Data.Config);

    private static int Orchard(Simulation simulation, int x, int y, int width, int height, string tree = "apple")
    {
        BuildingDef def = simulation.Data.Building("orchard");
        int orchard = simulation.Buildings.Add(def, x, y, width, height).Slot;
        int index = Config.TreeIndexOf(tree);
        simulation.Seeds.LearnTree(index);
        simulation.Buildings.ChooseCrop(orchard, index);
        return orchard;
    }

    [Fact]
    public void FarmersPlantTheTreesInSpring()
    {
        Simulation simulation = Scenario.Flat();
        int orchard = Orchard(simulation, 20, 20, 9, 6);
        Scenario.Villager(simulation, 15, 15);
        Scenario.NoBuilders(simulation);
        simulation.Run(45 * simulation.Data.Config.Time.TicksPerDay); // cold early-spring days stop the planting

        Assert.Equal(Profession.Farmer, simulation.Villagers.Store.Profession[0]);
        Assert.Equal(OrchardSystem.TreeCount(Config, 9, 6), simulation.Buildings.CropPlanted(orchard));
        Assert.True(simulation.Buildings.OrchardAgeDays(orchard) > 0);
    }

    [Fact]
    public void TreesBearOnlyAfterSomeYearsAndLessWhenOld()
    {
        Assert.Equal(0, OrchardSystem.MaturityPercent(TestWorld.Data.Config, ((Config.YearsToFruit - 1) * Year) + 300));
        Assert.True(OrchardSystem.MaturityPercent(TestWorld.Data.Config, Config.YearsToFruit * Year) > 0);
        Assert.Equal(100, OrchardSystem.MaturityPercent(TestWorld.Data.Config, Config.YearsToFullYield * Year));
        Assert.True(OrchardSystem.MaturityPercent(TestWorld.Data.Config, (Config.MaxAgeYears - 1) * Year) < 100);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(7, true)]
    public void AFarmerPicksFruitFromBearingTrees(int ageYears, bool fruit)
    {
        Simulation simulation = Scenario.Flat(climate: "fair");
        BuildingDef barn = simulation.Data.Building("storage_barn");
        int store = simulation.Buildings.Add(barn, 4, 4, barn.Width, barn.Height).Slot;
        int orchard = Orchard(simulation, 20, 20, 9, 6);
        int trees = OrchardSystem.TreeCount(Config, 9, 6);
        simulation.Buildings.SetCrop(orchard, CropStage.Waiting, 0, trees, 0, 100);
        simulation.Buildings.SetOrchardAge(orchard, ageYears * Year);
        Scenario.Villager(simulation, 15, 15);
        Scenario.NoBuilders(simulation);
        simulation.Run(simulation.Clock.TicksPerYear - 100); // spring to late winter

        int apples = simulation.Data.Resource("apple").Index;
        int picked = simulation.Buildings.AmountOf(store, apples) + simulation.Buildings.AmountOf(orchard, apples);
        Assert.Equal(fruit, picked > 0);
    }

    [Fact]
    public void OldTreesDieAndAreReplanted()
    {
        Simulation simulation = Scenario.Flat();
        int orchard = Orchard(simulation, 20, 20, 6, 4);
        int trees = OrchardSystem.TreeCount(Config, 6, 4);
        simulation.Buildings.SetCrop(orchard, CropStage.Waiting, 0, trees, 0, 100);
        simulation.Buildings.SetOrchardAge(orchard, (Config.MaxAgeYears * Year) - 2);
        simulation.Run(3 * simulation.Data.Config.Time.TicksPerDay);
        Assert.Equal(0, simulation.Buildings.CropPlanted(orchard));
        Assert.Equal(0, simulation.Buildings.OrchardAgeDays(orchard));

        Scenario.Villager(simulation, 15, 15);
        Scenario.NoBuilders(simulation);
        simulation.Run(45 * simulation.Data.Config.Time.TicksPerDay);
        Assert.Equal(trees, simulation.Buildings.CropPlanted(orchard));
    }

    [Fact]
    public void ForestersNeverPlantOrFellInsideAnOrchard()
    {
        Simulation simulation = Scenario.Flat(64);
        BuildingDef lodge = simulation.Data.Building("forester_lodge");
        simulation.Buildings.Add(lodge, 30, 30, lodge.Width, lodge.Height);
        int orchard = Orchard(simulation, 20, 20, 9, 8);
        Scenario.Villager(simulation, 15, 15);
        Scenario.Villager(simulation, 16, 15);
        Scenario.NoBuilders(simulation);
        simulation.Run(60 * simulation.Data.Config.Time.TicksPerDay);

        (int x, int y, int width, int height) = simulation.Buildings.RectOf(orchard);
        for (int cy = y; cy < y + height; cy++)
        {
            for (int cx = x; cx < x + width; cx++)
            {
                Assert.Equal(FeatureKind.None, simulation.Grid.FeatureAt(cx, cy));
            }
        }
    }

    [Fact]
    public void AnOrchardGrowsOnlyTreesTheVillageHasSaplingsOf()
    {
        Simulation simulation = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new MapGenParams(4, 128, 128), "fair", "hard"));
        Assert.Equal(0, simulation.Seeds.TreeCount);
        BuildingDef def = simulation.Data.Building("orchard");
        int orchard = simulation.Buildings.Add(def, 4, 4, 6, 4).Slot;
        int generation = simulation.Buildings.Slots.IdOf(orchard).Generation;
        int walnut = Config.TreeIndexOf("walnut");

        simulation.Commands.Enqueue(new ChooseCropCommand(orchard, generation, walnut));
        simulation.Tick();
        Assert.Equal(0, simulation.Buildings.CropOf(orchard));

        simulation.Seeds.LearnTree(walnut);
        simulation.Commands.Enqueue(new ChooseCropCommand(orchard, generation, walnut));
        simulation.Tick();
        Assert.Equal(walnut, simulation.Buildings.CropOf(orchard));
    }
}

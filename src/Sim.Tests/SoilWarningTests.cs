using Banished2.Sim.Data;
using Banished2.Sim.Farming;
using Banished2.Sim.Villagers;

namespace Banished2.Sim.Tests;

/// <summary>Task 18.3 (finding F-002): the player is told when soil should rest, and what a field feeds.</summary>
public class SoilWarningTests
{
    private const int TicksPerMonth = 100 * 30;
    private const int TicksPerYear = TicksPerMonth * 12;

    private static FarmingConfig Farming => TestWorld.Data.Config.Farming;

    private static int Field(Simulation simulation, int x, int fertility, bool fallow = false)
    {
        BuildingDef def = simulation.Data.Building("crop_field");
        int field = simulation.Buildings.Add(def, x, 20, 8, 7).Slot;
        for (int number = 0; number < 8 * 7; number++)
        {
            simulation.Grid.SetFertility(simulation.Buildings.FieldCell(field, number), fertility);
        }

        if (fallow)
        {
            simulation.Commands.Enqueue(new SetFallowCommand(field, simulation.Buildings.Slots.IdOf(field).Generation, true));
        }

        return field;
    }

    /// <summary>The warnings of one year, with the tick each came at.</summary>
    private static List<SimEvent> WarningsInAYear(Simulation simulation)
    {
        var warnings = new List<SimEvent>();
        for (int i = 0; i < TicksPerYear; i++)
        {
            simulation.Tick();
            foreach (SimEvent e in simulation.Events.Pending)
            {
                if (e.Type == SimEventType.SoilWarning)
                {
                    warnings.Add(e);
                }
            }

            simulation.Events.Clear();
        }

        return warnings;
    }

    [Fact]
    public void WornFieldsAreToldOfOnceAYearAfterTheHarvest()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        Field(simulation, 2, Farming.TiredFertility - 1);
        Field(simulation, 12, 20);
        Field(simulation, 22, Farming.TiredFertility);

        SimEvent warning = Assert.Single(WarningsInAYear(simulation));

        Assert.Equal(2, warning.A);
        Assert.Equal(0, warning.B);
        Assert.Equal(Farming.SoilWarningMonth * TicksPerMonth, warning.Tick);
    }

    [Fact]
    public void GoodSoilAndFieldsAlreadyRestingBringNoWarning()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        Field(simulation, 2, 60);
        Field(simulation, 12, 10, fallow: true);

        Assert.Empty(WarningsInAYear(simulation));
    }

    [Fact]
    public void ARestingFieldThatHasRecoveredIsToldOfToo()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        Field(simulation, 2, Farming.RestedFertility, fallow: true);

        SimEvent warning = Assert.Single(WarningsInAYear(simulation));

        Assert.Equal(0, warning.A);
        Assert.Equal(1, warning.B);
    }

    /// <summary>The help says how many people a farmer feeds: it must match what the field really yields.</summary>
    [Fact]
    public void AFarmerYieldsWhatTheHelpSays()
    {
        const int Years = 6;
        int cells = TestWorld.Data.Building("crop_field").CellsPerWorker;
        long harvested = 0;
        foreach (string climate in new[] { "mild", "fair", "harsh" })
        {
            Simulation simulation = Scenario.Flat(pantry: false, climate: climate);
            int field = Field(simulation, 20, Farming.ReferenceFertility);
            BuildingDef barnDef = simulation.Data.Building("storage_barn");
            int barn = simulation.Buildings.Add(barnDef, 32, 20, barnDef.Width, barnDef.Height).Slot;
            int farmer = Scenario.Villager(simulation, 28, 24);
            Scenario.NoBuilders(simulation);
            int wheat = simulation.Data.Resource("wheat").Index;
            for (int year = 0; year < Years; year++)
            {
                for (int number = 0; number < cells; number++)
                {
                    simulation.Grid.SetFertility(simulation.Buildings.FieldCell(field, number), Farming.ReferenceFertility);
                }

                for (int i = 0; i < TicksPerYear; i++)
                {
                    VillagerStore store = simulation.Villagers.Store;
                    store.Fullness[farmer] = simulation.Data.Config.Needs.MaxFullness; // eats nothing, so all of it can be counted
                    store.Warmth[farmer] = simulation.Data.Config.Needs.MaxWarmth;
                    store.Disease[farmer] = 0;
                    simulation.Tick();
                    simulation.Events.Clear();
                }

                foreach (int building in new[] { field, barn })
                {
                    int amount = simulation.Buildings.AmountOf(building, wheat);
                    harvested += amount;
                    simulation.Buildings.Withdraw(building, wheat, amount);
                }
            }
        }

        int yearly = (int)(harvested / (3 * Years));
        int eatenByOne = TicksPerYear / TestWorld.Data.Config.Needs.MealTicks * TestWorld.Data.Config.Needs.MealSize;
        int said = FarmingSystem.PeopleFedPerFarmer(TestWorld.Data.Config, cells, 100);

        Assert.InRange((double)yearly / eatenByOne, said - 1, said + 1);
    }

    [Theory]
    [InlineData("easy")]
    [InlineData("medium")]
    [InlineData("hard")]
    public void AHarderLevelNeverSaysAFarmerFeedsMore(string difficulty)
    {
        int cells = TestWorld.Data.Building("crop_field").CellsPerWorker;
        int easy = FarmingSystem.PeopleFedPerFarmer(TestWorld.Data.Config, cells, TestWorld.Data.Difficulty("easy").AppetitePercent);
        int here = FarmingSystem.PeopleFedPerFarmer(TestWorld.Data.Config, cells, TestWorld.Data.Difficulty(difficulty).AppetitePercent);

        Assert.InRange(here, 1, easy);
    }
}

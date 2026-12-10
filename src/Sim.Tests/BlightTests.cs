using Emberfold.Sim.Buildings;
using Emberfold.Sim.Data;

namespace Emberfold.Sim.Tests;

/// <summary>Task 13.3: blight on crops and orchards, sickness in pastures.</summary>
public class BlightTests
{
    private static int Field(Simulation simulation, int x, int y, int crop)
    {
        BuildingDef def = simulation.Data.Building("crop_field");
        int slot = simulation.Buildings.Add(def, x, y, 6, 6).Slot;
        simulation.Buildings.ChooseCrop(slot, crop);
        simulation.Buildings.SetCrop(slot, CropStage.Growing, 10, 36, 0, 100);
        return slot;
    }

    /// <summary>The tour's scenario failed when the only field was in sowing with nothing planted yet.</summary>
    [Fact]
    public void TheTourScenarioInfestsACropEvenWhenTheOnlyFieldIsNotSownYet()
    {
        Simulation simulation = Scenario.Flat();
        int bare = Field(simulation, 10, 10, 0);
        simulation.Buildings.SetCrop(bare, CropStage.Sowing, 0, 0, 0, 100);

        (int field, _) = DevScenarios.StartBlight(simulation);

        Assert.True(field >= 0 && simulation.Blight.IsBlighted(field));
    }

    [Fact]
    public void TheTourScenarioPlacesAFieldAndAPastureWhenThereAreNone()
    {
        Simulation simulation = Scenario.Flat();

        (int field, int pasture) = DevScenarios.StartBlight(simulation);

        Assert.True(field >= 0 && simulation.Blight.IsBlighted(field));
        Assert.True(pasture >= 0 && simulation.Blight.IsSick(pasture));
    }

    private static int Pasture(Simulation simulation, int x, int y, int animal, int animals)
    {
        BuildingDef def = simulation.Data.Building("pasture");
        int slot = simulation.Buildings.Add(def, x, y, 10, 10).Slot;
        simulation.Buildings.ChooseCrop(slot, animal);
        simulation.Buildings.SetLivestock(slot, animals, 0, 0);
        return slot;
    }

    private static void Days(Simulation simulation, int days, bool startOfYear = false)
    {
        for (int d = 0; d < days; d++)
        {
            simulation.Blight.UpdateDay(d * 100L, startOfYear && d == 0, simulation.Events);
        }
    }

    [Fact]
    public void BlightKillsTheCropAndJumpsToNeighboursWithTheSameCropOnly()
    {
        Simulation simulation = Scenario.Flat(96, pantry: false);
        int infested = Field(simulation, 40, 40, 0);
        int[] same = [Field(simulation, 48, 40, 0), Field(simulation, 32, 40, 0), Field(simulation, 40, 48, 0), Field(simulation, 40, 32, 0)];
        int other = Field(simulation, 48, 48, 1);
        int far = Field(simulation, 80, 80, 0);
        Assert.True(simulation.Blight.Infest(infested, 0, simulation.Events));

        Days(simulation, 100 / simulation.Data.Config.Blight.DamagePerDay);
        Assert.Equal(0, simulation.Buildings.CropHealth(infested));
        Assert.Equal(CropStage.Done, simulation.Buildings.CropStageOf(infested));
        Assert.Contains(same, slot => simulation.Blight.IsBlighted(slot) || simulation.Buildings.CropHealth(slot) < 100);
        Assert.False(simulation.Blight.IsBlighted(other));
        Assert.Equal(100, simulation.Buildings.CropHealth(other));
        Assert.False(simulation.Blight.IsBlighted(far));
    }

    [Fact]
    public void GrowingTheSameCropYearAfterYearIsCounted()
    {
        Simulation simulation = Scenario.Flat(64, pantry: false);
        int field = Field(simulation, 20, 20, 0);
        Days(simulation, 1, startOfYear: true);
        Assert.Equal(0, simulation.Blight.RepeatYears(field));
        Days(simulation, 1, startOfYear: true);
        Days(simulation, 1, startOfYear: true);
        Assert.Equal(2, simulation.Blight.RepeatYears(field));

        simulation.Buildings.ChooseCrop(field, 1);
        simulation.Buildings.StartCropYear(field); // the turn of the year (FarmingSystem)
        Days(simulation, 1, startOfYear: true);
        Assert.Equal(0, simulation.Blight.RepeatYears(field));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BlightAndSicknessComeByChanceOnlyWithDisasters(bool disasters)
    {
        Simulation simulation = Scenario.Flat(128, pantry: false, disasters: disasters);
        var fields = new List<int>();
        for (int i = 0; i < 10; i++)
        {
            fields.Add(Field(simulation, 4 + (i * 12), 4, i % 2));
        }

        var pastures = new List<int>();
        for (int i = 0; i < 6; i++)
        {
            pastures.Add(Pasture(simulation, 4 + (i * 20), 60, i % 3, 20)); // far apart: no spreading
        }

        int blights = 0;
        int sick = 0;
        for (int d = 0; d < 20_000; d++)
        {
            simulation.Blight.UpdateDay(d * 100L, false, simulation.Events);
            foreach (SimEvent e in simulation.Events.Pending)
            {
                blights += e.Type == SimEventType.Blight ? 1 : 0;
                sick += e.Type == SimEventType.LivestockSick ? 1 : 0;
            }

            simulation.Events.Clear();
            foreach (int field in fields)
            {
                simulation.Buildings.SetCrop(field, CropStage.Growing, 10, 36, 0, 100); // always a crop standing
            }

            foreach (int pasture in pastures)
            {
                simulation.Buildings.SetLivestock(pasture, 20, 0, 0);
            }
        }

        Assert.Equal(disasters, blights > 0);
        Assert.Equal(disasters, sick > 0);
    }

    [Fact]
    public void ASickPastureLosesAnimalsUntilTheSicknessPasses()
    {
        Simulation simulation = Scenario.Flat(96, pantry: false);
        int sick = Pasture(simulation, 20, 20, 0, 30);
        int healthy = Pasture(simulation, 60, 60, 0, 30);
        Assert.True(simulation.Blight.Sicken(sick, 0, simulation.Events));
        int days = simulation.Data.Config.Blight.SickDays;
        Days(simulation, days);
        Assert.False(simulation.Blight.IsSick(sick));
        Assert.InRange(simulation.Buildings.AnimalsIn(sick), 1, 30 - days);
        Assert.Equal(30, simulation.Buildings.AnimalsIn(healthy));
    }
}

using Banished2.Sim.Buildings;
using Banished2.Sim.Data;
using Banished2.Sim.Farming;

namespace Banished2.Sim.Tests;

/// <summary>Task 8.1: several crops, each with its own growth and frost hardiness; seeds by difficulty and found by gatherers.</summary>
public class CropTests
{
    private static FarmingConfig Farming => TestWorld.Data.Config.Farming;

    private static int SownField(Simulation simulation, int x, int y, string crop)
    {
        BuildingDef def = simulation.Data.Building("crop_field");
        int field = simulation.Buildings.Add(def, x, y, 4, 4).Slot;
        DevScenarios.PlantCrop(simulation, field, crop);
        simulation.Buildings.SetCrop(field, CropStage.Growing, 0, 16, 0, 100);
        return field;
    }

    [Fact]
    public void EachCropRipensInItsOwnTime()
    {
        Simulation simulation = Scenario.Flat(64, climate: "fair");
        string[] crops = ["beans", "wheat", "pumpkin"];
        int[] fields = new int[crops.Length];
        int[] ripeOnDay = [-1, -1, -1];
        for (int i = 0; i < crops.Length; i++)
        {
            fields[i] = SownField(simulation, 4 + (i * 6), 4, crops[i]);
        }

        int ticksPerDay = simulation.Data.Config.Time.TicksPerDay;
        for (int day = 0; day < 300; day++)
        {
            simulation.Run(ticksPerDay);
            for (int i = 0; i < crops.Length; i++)
            {
                if (ripeOnDay[i] < 0 && simulation.Buildings.CropStageOf(fields[i]) == CropStage.Ripe)
                {
                    ripeOnDay[i] = day;
                }
            }
        }

        Assert.All(ripeOnDay, day => Assert.True(day > 0, "every crop ripens in a fair year"));
        Assert.True(ripeOnDay[0] < ripeOnDay[1], $"beans day {ripeOnDay[0]} before wheat day {ripeOnDay[1]}");
        Assert.True(ripeOnDay[1] < ripeOnDay[2], $"wheat day {ripeOnDay[1]} before pumpkin day {ripeOnDay[2]}");
    }

    [Fact]
    public void SquashStandsAFrostThatHurtsWheat()
    {
        Simulation simulation = Scenario.Flat(64);
        int wheat = SownField(simulation, 4, 4, "wheat");
        int squash = SownField(simulation, 12, 4, "squash");
        foreach (int field in (ReadOnlySpan<int>)[wheat, squash])
        {
            simulation.Buildings.SetCrop(field, CropStage.Ripe, 2000, 16, 0, 100);
        }

        for (int night = 0; night < 3; night++)
        {
            FarmingSystem.UpdateDay(simulation.Buildings, simulation.Grid, Farming, 7, false, -3);
        }

        Assert.Equal(CropStage.Done, simulation.Buildings.CropStageOf(wheat)); // killed in the field
        Assert.Equal(CropStage.Ripe, simulation.Buildings.CropStageOf(squash));
        Assert.Equal(100, simulation.Buildings.CropHealth(squash));
    }

    [Fact]
    public void AFieldGrowsOnlyCropsTheVillageHasSeedsFor()
    {
        Simulation simulation = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new World.MapGenParams(4, 128, 128), "fair", "hard"));
        Assert.Equal(1, simulation.Seeds.Count); // hard: wheat only
        BuildingDef def = simulation.Data.Building("crop_field");
        int field = simulation.Buildings.Add(def, 4, 4, 4, 4).Slot;
        int generation = simulation.Buildings.Slots.IdOf(field).Generation;
        int beans = Farming.CropIndexOf("beans");

        simulation.Commands.Enqueue(new ChooseCropCommand(field, generation, beans));
        simulation.Tick();
        Assert.Equal(0, simulation.Buildings.NextCropOf(field)); // no seeds: refused

        simulation.Seeds.Learn(beans);
        simulation.Commands.Enqueue(new ChooseCropCommand(field, generation, beans));
        simulation.Tick();
        Assert.Equal(beans, simulation.Buildings.CropOf(field)); // nothing sown yet: at once
    }

    [Fact]
    public void ChoosingACropMidSeasonWaitsForNextYear()
    {
        Simulation simulation = Scenario.Flat(64);
        int field = SownField(simulation, 4, 4, "wheat");
        int potato = Farming.CropIndexOf("potato");
        simulation.Seeds.Learn(potato);
        simulation.Commands.Enqueue(new ChooseCropCommand(field, simulation.Buildings.Slots.IdOf(field).Generation, potato));
        simulation.Tick();
        Assert.Equal(0, simulation.Buildings.CropOf(field));
        Assert.Equal(potato, simulation.Buildings.NextCropOf(field));

        simulation.Run(simulation.Clock.TicksPerYear);
        Assert.Equal(potato, simulation.Buildings.CropOf(field));
    }

    [Fact]
    public void DifficultiesStartWithTheirSeeds()
    {
        int Known(string difficulty) =>
            Simulation.CreateNew(TestWorld.Data, new NewGameParams(new World.MapGenParams(4, 128, 128), "fair", difficulty)).Seeds.Count;

        Assert.Equal(Farming.Crops.Length, Known("easy"));
        Assert.Equal(3, Known("medium"));
        Assert.Equal(1, Known("hard"));
    }

    [Fact]
    public void GatherersFindSeedsAndTheChoiceReplays()
    {
        Simulation simulation = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new World.MapGenParams(3, 256, 256), "fair", "hard"));
        var bot = new ReferenceBot();
        int found = 0;
        for (int i = 0; i < 4 * simulation.Clock.TicksPerYear; i++) // four years since the maps with lakes and tributaries (task 14.1)
        {
            bot.Update(simulation);
            simulation.Tick();
            foreach (SimEvent e in simulation.Events.Pending)
            {
                found += e.Type == SimEventType.SeedsFound ? 1 : 0;
            }

            simulation.Events.Clear();
        }

        Assert.True(found > 0, "four years of gathering turn up some seeds");
        Assert.Equal(1 + found, simulation.Seeds.Count);

        Simulation replayed = Simulation.Replay(TestWorld.Data, simulation.Params, simulation.Commands.Log, simulation.Clock.Tick);
        Assert.Equal(simulation.ComputeStateHash(), replayed.ComputeStateHash());
    }
}

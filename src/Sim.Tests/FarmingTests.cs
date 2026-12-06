using Banished2.Sim.Buildings;
using Banished2.Sim.Climate;
using Banished2.Sim.Data;
using Banished2.Sim.Farming;
using Banished2.Sim.Villagers;
using Banished2.Sim.World;
using Xunit.Abstractions;

namespace Banished2.Sim.Tests;

public class FarmingTests(ITestOutputHelper output)
{
    private const int TicksPerYear = 100 * 30 * 12;

    private static int Field(Simulation simulation, int x, int y, int width, int height, int fertility)
    {
        BuildingDef def = simulation.Data.Building("crop_field");
        int field = simulation.Buildings.Add(def, x, y, width, height).Slot;
        for (int number = 0; number < width * height; number++)
        {
            simulation.Grid.SetFertility(simulation.Buildings.FieldCell(field, number), fertility);
        }

        return field;
    }

    private static int Barn(Simulation simulation, int x, int y)
    {
        BuildingDef def = simulation.Data.Building("storage_barn");
        return simulation.Buildings.Add(def, x, y, def.Width, def.Height).Slot;
    }

    private static int Wheat(Simulation simulation)
    {
        int wheat = simulation.Data.Resource("wheat").Index;
        int total = 0;
        for (int b = 0; b < simulation.Buildings.Slots.HighWater; b++)
        {
            total += simulation.Buildings.Slots.IsAlive(b) ? simulation.Buildings.AmountOf(b, wheat) : 0;
        }

        VillagerStore store = simulation.Villagers.Store;
        for (int v = 0; v < store.Slots.HighWater; v++)
        {
            total += store.Slots.IsAlive(v) && store.CarryResource[v] == wheat ? store.CarryAmount[v] : 0;
        }

        // Eaten wheat counts as harvested too.
        return total;
    }

    [Fact]
    public void ReferenceFertilityIsTheMeanOfRealGrass()
    {
        long sum = 0;
        long cells = 0;
        for (ulong seed = 1; seed <= 4; seed++)
        {
            WorldGrid grid = MapGenerator.Generate(new MapGenParams(seed, 256, 256)).Grid;
            for (int i = 0; i < grid.CellCount; i++)
            {
                if (grid.Terrain[i] == (byte)TerrainType.Grass)
                {
                    sum += grid.Fertility[i];
                    cells++;
                }
            }
        }

        int mean = (int)(sum / cells);
        output.WriteLine($"mean grass fertility: {mean}");
        Assert.InRange(TestWorld.Data.Config.Farming.ReferenceFertility, mean - 10, mean + 10);
    }

    [Fact]
    public void FieldsTakeOneFarmerPer56Cells()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        Assert.Equal(1, simulation.Buildings.MaxWorkers(Field(simulation, 2, 2, 4, 4, 60)));
        Assert.Equal(1, simulation.Buildings.MaxWorkers(Field(simulation, 10, 2, 7, 8, 60)));
        Assert.Equal(2, simulation.Buildings.MaxWorkers(Field(simulation, 20, 2, 6, 10, 60)));
        Assert.Equal(4, simulation.Buildings.MaxWorkers(Field(simulation, 30, 20, 15, 15, 60)));
    }

    [Fact]
    public void OneFarmerOn56CellsGrowsAbout600FoodAYear()
    {
        Simulation simulation = Scenario.Flat(climate: "fair");
        Barn(simulation, 10, 30);
        int field = Field(simulation, 20, 30, 8, 7, simulation.Data.Config.Farming.ReferenceFertility);
        Scenario.Villager(simulation, 18, 30);
        Scenario.NoBuilders(simulation);

        // Count what the farmer brings in, not what he eats meanwhile.
        int wheat = simulation.Data.Resource("wheat").Index;
        int eaten = 0;
        int previous = 0;
        for (int i = 0; i < TicksPerYear - 200; i++)
        {
            simulation.Tick();
            int now = Wheat(simulation);
            eaten += Math.Max(0, previous - now);
            previous = now;
        }

        int grown = Wheat(simulation) + eaten;
        output.WriteLine($"grown {grown}, stage {simulation.Buildings.CropStageOf(field)}, health {simulation.Buildings.CropHealth(field)}, summer {simulation.Climate.Summer}");
        Assert.Equal(CropStage.Done, simulation.Buildings.CropStageOf(field));
        Assert.InRange(grown, 380, 700);
        _ = wheat;
    }

    [Fact]
    public void HarvestsWearTheSoilAndFallowRestoresIt()
    {
        Simulation simulation = Scenario.Flat(climate: "mild");
        Barn(simulation, 10, 30);
        int field = Field(simulation, 20, 30, 4, 4, 60);
        Scenario.Villager(simulation, 18, 30);
        Scenario.NoBuilders(simulation);
        FarmingConfig farming = simulation.Data.Config.Farming;
        int cell = simulation.Buildings.FieldCell(field, 0);

        simulation.Run(TicksPerYear - 300);
        Assert.Equal(60 - farming.HarvestFertilityCost, simulation.Grid.Fertility[cell]);

        int generation = simulation.Buildings.Slots.IdOf(field).Generation;
        simulation.Commands.Enqueue(new SetFallowCommand(field, generation, true));
        simulation.Run(600); // into the next year
        Assert.Equal(60 - farming.HarvestFertilityCost + farming.FallowRecovery, simulation.Grid.Fertility[cell]);
        Assert.Equal(CropStage.Done, simulation.Buildings.CropStageOf(field));

        simulation.Run(TicksPerYear / 2);
        Assert.Equal(0, simulation.Buildings.CropPlanted(field)); // resting: nothing sown
    }

    [Fact]
    public void FrostKillsACropLeftInTheField()
    {
        Simulation simulation = Scenario.Flat(pantry: false, climate: "harsh");
        int field = Field(simulation, 20, 30, 4, 4, 60);
        simulation.Run(TicksPerYear * 7 / 12); // into autumn, nobody to harvest
        simulation.Buildings.SetCrop(field, CropStage.Ripe, 2000, 16, 0, 100);
        simulation.Run(TicksPerYear * 4 / 12);

        Assert.Equal(CropStage.Done, simulation.Buildings.CropStageOf(field));
        Assert.Equal(0, simulation.Buildings.CropHealth(field));
    }

    [Fact]
    public void DryAndWetSummersLowerTheYield()
    {
        FarmingConfig farming = TestWorld.Data.Config.Farming;
        CropDef wheat = farming.Crops[0];
        int normal = FarmingSystem.CellYield(farming, wheat, farming.ReferenceFertility, 100, SummerKind.Normal);
        Assert.Equal(wheat.YieldPerCell, normal);
        Assert.True(FarmingSystem.CellYield(farming, wheat, farming.ReferenceFertility, 100, SummerKind.Dry) < normal);
        Assert.True(FarmingSystem.CellYield(farming, wheat, farming.ReferenceFertility, 100, SummerKind.Wet) < normal);
        Assert.True(FarmingSystem.CellYield(farming, wheat, farming.ReferenceFertility / 2, 100, SummerKind.Normal) < normal);
    }

    [Fact]
    public void FallowSurvivesSavingAndReplay()
    {
        Simulation original = TestWorld.NewSimulation(seed: 61);
        original.Commands.Enqueue(new SetFallowCommand(0, 0, true)); // the cart: ignored, but logged
        original.Run(200);

        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Simulation replayed = Simulation.Replay(TestWorld.Data, loaded.Params, loaded.Commands.Log, loaded.Clock.Tick);
        Assert.Equal(original.ComputeStateHash(), replayed.ComputeStateHash());
        Assert.Contains(loaded.Commands.Log, c => c.Command is SetFallowCommand);
    }
}

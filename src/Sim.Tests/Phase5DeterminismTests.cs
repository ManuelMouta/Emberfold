using Banished2.Sim.Buildings;
using Banished2.Sim.Data;
using Banished2.Sim.Villagers;
using Xunit.Abstractions;

namespace Banished2.Sim.Tests;

public class Phase5DeterminismTests(ITestOutputHelper output)
{
    private const int TicksPerYear = 100 * 30 * 12;

    private static void SaveLoadAndCompare(Simulation simulation)
    {
        using var stream = new MemoryStream();
        SaveGame.Save(simulation, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        simulation.Run(2000);
        loaded.Run(2000);
        Assert.Equal(simulation.ComputeStateHash(), loaded.ComputeStateHash());
    }

    private static void RunUntil(Simulation simulation, Func<bool> done, int maxTicks)
    {
        for (int i = 0; i < maxTicks && !done(); i++)
        {
            simulation.Tick();
            simulation.Events.Clear();
        }

        Assert.True(done(), $"Not reached in {maxTicks} ticks.");
    }

    private static (Simulation Simulation, int Field, int Farmer) Farm(string climate)
    {
        Simulation simulation = Scenario.Flat(climate: climate);
        BuildingDef barn = simulation.Data.Building("storage_barn");
        simulation.Buildings.Add(barn, 10, 30, barn.Width, barn.Height);
        BuildingDef fieldDef = simulation.Data.Building("crop_field");
        int field = simulation.Buildings.Add(fieldDef, 20, 30, 8, 7).Slot;
        int farmer = Scenario.Villager(simulation, 18, 30);
        Scenario.NoBuilders(simulation);
        return (simulation, field, farmer);
    }

    [Fact]
    public void SavingMidSowingContinuesExactly()
    {
        (Simulation simulation, _, int farmer) = Farm("mild");
        RunUntil(simulation, () => simulation.Villagers.Store.FrontKind(farmer) == ActionType.Sow, TicksPerYear / 2);
        SaveLoadAndCompare(simulation);
    }

    [Fact]
    public void SavingMidReapingContinuesExactly()
    {
        (Simulation simulation, int field, int farmer) = Farm("mild");
        simulation.Run(200);
        simulation.Buildings.SetCrop(field, CropStage.Ripe, 2000, 56, 0, 100);
        RunUntil(simulation, () => simulation.Villagers.Store.FrontKind(farmer) == ActionType.Reap, 3000);
        SaveLoadAndCompare(simulation);
    }

    [Theory]
    [InlineData(ActionType.Fell)]
    [InlineData(ActionType.Plant)]
    public void SavingMidForestryContinuesExactly(ActionType job)
    {
        Simulation simulation = Scenario.Flat(size: 96, climate: "mild");
        BuildingDef lodge = simulation.Data.Building("forester_lodge");
        simulation.Buildings.Add(lodge, 46, 46, lodge.Width, lodge.Height);
        Scenario.Stockpile(simulation, 40, 40, 4, 4);
        for (int i = 0; i < 20; i++)
        {
            Scenario.Tree(simulation, 30 + (i * 2), 30, 180);
        }

        int forester = Scenario.Villager(simulation, 44, 52);
        Scenario.NoBuilders(simulation);
        VillagerStore store = simulation.Villagers.Store;
        RunUntil(simulation, () => store.FrontKind(forester) == ActionType.Work && store.LastKind(forester) == job, TicksPerYear / 4);
        SaveLoadAndCompare(simulation);
    }

    [Fact]
    public void AFallowFieldReplaysAcrossTheTurnOfTheYear()
    {
        Simulation original = TestWorld.NewSimulation(seed: 62);
        BuildingDef fieldDef = original.Data.Building("crop_field");
        int x = -1;
        int y = -1;
        for (int r = 6; r < 50 && x < 0; r++)
        {
            for (int d = -r; d <= r && x < 0; d++)
            {
                if (original.Buildings.CheckPlacement(fieldDef, original.StartX + d, original.StartY + r, 6, 6) == PlacementResult.Ok)
                {
                    x = original.StartX + d;
                    y = original.StartY + r;
                }
            }
        }

        original.Commands.Enqueue(new PlaceBuildingCommand("crop_field", x, y, 6, 6));
        original.Run(TicksPerYear / 2);
        int field = original.Buildings.BuildingAt(original.Grid.Index(x, y));
        Assert.True(original.Buildings.DefOf(field).IsField);
        original.Commands.Enqueue(new SetFallowCommand(field, original.Buildings.Slots.IdOf(field).Generation, true));
        original.Run((TicksPerYear / 2) + 500);
        Assert.True(original.Buildings.IsFallow(field));

        Simulation replayed = Simulation.Replay(TestWorld.Data, original.Params, original.Commands.Log, original.Clock.Tick);
        Assert.Equal(original.ComputeStateHash(), replayed.ComputeStateHash());
    }

    [Fact]
    public void AHouseBurnsAbout25To30FirewoodInAFairWinter()
    {
        Simulation simulation = Scenario.Flat(climate: "fair");
        int cart = simulation.Buildings.BuildingAt(simulation.Grid.Index(2, 61));
        BuildingDef houseDef = simulation.Data.Building("wooden_house");
        int house = simulation.Buildings.Add(houseDef, 20, 40, houseDef.Width, houseDef.Height).Slot;
        int firewood = simulation.Data.Resource("firewood").Index;
        simulation.Buildings.Deposit(cart, firewood, 300);
        int family = simulation.Villagers.NewFamily();
        simulation.Villagers.Spawn(0, simulation.Grid.Index(15, 40), 0, family);
        simulation.Villagers.Spawn(0, simulation.Grid.Index(16, 40), 0, family);

        // From the end of summer to the end of the year: autumn and winter.
        simulation.Run(TicksPerYear / 2);
        simulation.Events.Clear();
        int before = simulation.Buildings.AmountOf(cart, firewood) + simulation.Buildings.AmountOf(house, firewood);
        simulation.Run(TicksPerYear / 2);
        int burnt = before - simulation.Buildings.AmountOf(cart, firewood) - simulation.Buildings.AmountOf(house, firewood);
        output.WriteLine($"firewood burnt in autumn and winter: {burnt} ({simulation.Climate.Winter} winter)");
        Assert.InRange(burnt, 20, 40);
    }
}

using Banished2.Sim.Data;
using Banished2.Sim.Villagers;

namespace Banished2.Sim.Tests;

/// <summary>Task 21.1: production limits (finding F-015): at the limit the workplaces stop and their workers help elsewhere.</summary>
public class ProductionLimitTests
{
    private static int Resource(Simulation simulation, string id) => simulation.Data.Resource(id).Index;

    private static int Group(Simulation simulation, string id) => Array.FindIndex(simulation.Data.Config.Limits, l => l.Id == id);

    private static void Limit(Simulation simulation, string group, int amount) =>
        simulation.Commands.Enqueue(new SetProductionLimitCommand(Group(simulation, group), amount));

    private static int Place(Simulation simulation, string id, int x, int y)
    {
        BuildingDef def = simulation.Data.Building(id);
        return simulation.Buildings.Add(def, x, y, def.Width, def.Height).Slot;
    }

    private static (Simulation Simulation, int Barn, int Cutter) Woodshed(int firewoodStored)
    {
        Simulation simulation = Scenario.Flat();
        int barn = Place(simulation, "storage_barn", 10, 10);
        simulation.Buildings.Deposit(barn, Resource(simulation, "firewood"), firewoodStored);
        int stockpile = Scenario.Stockpile(simulation, 30, 10);
        simulation.Buildings.Deposit(stockpile, Resource(simulation, "log"), 50);
        int cutter = Place(simulation, "wood_cutter", 20, 20);
        Scenario.Villager(simulation, 15, 15);
        Scenario.NoBuilders(simulation);
        return (simulation, barn, cutter);
    }

    private static int Everywhere(Simulation simulation, string id)
    {
        int resource = Resource(simulation, id);
        int total = 0;
        for (int b = 0; b < simulation.Buildings.Slots.HighWater; b++)
        {
            total += simulation.Buildings.Slots.IsAlive(b) ? simulation.Buildings.AmountOf(b, resource) : 0;
        }

        VillagerStore store = simulation.Villagers.Store;
        for (int v = 0; v < store.Slots.HighWater; v++)
        {
            total += store.Slots.IsAlive(v) && store.CarryResource[v] == resource ? store.CarryAmount[v] : 0;
        }

        return total;
    }

    [Fact]
    public void AtTheLimitTheWoodCutterStopsAndStartsAgainWhenItIsRaised()
    {
        (Simulation simulation, _, int cutter) = Woodshed(firewoodStored: 100);
        Limit(simulation, "firewood", 100);
        simulation.Run(10 * simulation.Data.Config.Time.TicksPerDay);
        Assert.True(simulation.Villagers.StoppedByLimit(cutter));

        Assert.Equal(100, Everywhere(simulation, "firewood"));
        Assert.Equal(50, Everywhere(simulation, "log"));

        Limit(simulation, "firewood", 0);
        simulation.Run(10 * simulation.Data.Config.Time.TicksPerDay);
        Assert.True(Everywhere(simulation, "firewood") > 100, "firewood is made again");
        Assert.False(simulation.Villagers.StoppedByLimit(cutter));
    }

    [Fact]
    public void WhatIsAlreadyMadeIsStillCarriedToStorage()
    {
        (Simulation simulation, _, int cutter) = Woodshed(firewoodStored: 100);
        simulation.Buildings.Deposit(cutter, Resource(simulation, "firewood"), 9);
        Limit(simulation, "firewood", 50);
        simulation.Run(5 * simulation.Data.Config.Time.TicksPerDay);

        Assert.Equal(0, simulation.Buildings.AmountOf(cutter, Resource(simulation, "firewood")));
        Assert.Equal(109, simulation.Limits.StoredOf(Group(simulation, "firewood")));
    }

    [Fact]
    public void WithItsProductNotWantedAWorkerDoesTheMarkedGathering()
    {
        (Simulation simulation, _, _) = Woodshed(firewoodStored: 100);
        Limit(simulation, "firewood", 100);
        Scenario.Tree(simulation, 40, 40);
        simulation.Commands.Enqueue(new MarkGatherCommand(40, 40, 40, 40));
        simulation.Run(5 * simulation.Data.Config.Time.TicksPerDay);

        Assert.Equal(0, simulation.Tasks.Slots.Count);
        Assert.True(Everywhere(simulation, "log") > 50, "the marked tree was felled");
    }

    [Fact]
    public void AForesterAtTheLogLimitFellsNothing()
    {
        Simulation simulation = Scenario.Flat();
        int stockpile = Scenario.Stockpile(simulation, 10, 10);
        simulation.Buildings.Deposit(stockpile, Resource(simulation, "log"), 60);
        Place(simulation, "forester_lodge", 30, 30);
        for (int x = 36; x < 42; x++)
        {
            Scenario.Tree(simulation, x, 31, growth: 200);
        }

        Scenario.Villager(simulation, 25, 25);
        Scenario.NoBuilders(simulation);
        Limit(simulation, "log", 50);
        simulation.Run(10 * simulation.Data.Config.Time.TicksPerDay);

        Assert.Equal(60, Everywhere(simulation, "log"));
    }

    [Fact]
    public void OnlyStoredGoodsCountAndNeverTheTradingPosts()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        int post = Place(simulation, "trading_post", 20, 20);
        int house = Place(simulation, "wooden_house", 40, 40);
        simulation.Buildings.Deposit(post, Resource(simulation, "firewood"), 200);
        simulation.Buildings.Deposit(house, Resource(simulation, "firewood"), 20);
        Limit(simulation, "firewood", 100);
        simulation.Tick();

        Assert.False(simulation.Limits.IsReached(Resource(simulation, "firewood")));
        Assert.Equal(0, simulation.Limits.StoredOf(Group(simulation, "firewood")));

        simulation.Buildings.Deposit(Place(simulation, "storage_barn", 10, 40), Resource(simulation, "firewood"), 100);
        Assert.True(simulation.Limits.IsReached(Resource(simulation, "firewood")));
    }

    [Fact]
    public void OneLimitCoversEveryKindOfFood()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        int barn = Place(simulation, "storage_barn", 20, 20);
        simulation.Buildings.Deposit(barn, Resource(simulation, "wheat"), 30);
        simulation.Buildings.Deposit(barn, Resource(simulation, "fish"), 30);
        Limit(simulation, "food", 60);
        simulation.Tick();

        Assert.True(simulation.Limits.IsReached(Resource(simulation, "berries")));
        Assert.False(simulation.Limits.IsReached(Resource(simulation, "log")));
    }

    [Fact]
    public void LimitsSurviveSavingAndReplay()
    {
        Simulation original = TestWorld.NewSimulation(seed: 62);
        ulong before = original.ComputeStateHash();
        Limit(original, "tool", 40);
        original.Commands.Enqueue(new SetProductionLimitCommand(999, 5)); // no such category: ignored
        original.Run(200);
        Simulation replayed = Simulation.Replay(TestWorld.Data, original.Params, original.Commands.Log, original.Clock.Tick);
        Assert.Equal(original.ComputeStateHash(), replayed.ComputeStateHash());
        Assert.NotEqual(before, original.ComputeStateHash());

        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Assert.Equal(40, loaded.Limits.LimitOf(Group(loaded, "tool")));
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
    }
}

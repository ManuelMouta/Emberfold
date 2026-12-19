using Emberfold.Sim.Buildings;
using Emberfold.Sim.Data;
using Emberfold.Sim.Villagers;

namespace Emberfold.Sim.Tests;

/// <summary>Task 24.1 (doc 11, P1): a load with nowhere to go never stops anyone for good.</summary>
public class StorageRoomTests
{
    private static int Resource(Simulation simulation, string id) => simulation.Data.Resource(id).Index;

    private static int Place(Simulation simulation, string id, int x, int y)
    {
        BuildingDef def = simulation.Data.Building(id);
        return simulation.Buildings.Add(def, x, y, def.Width, def.Height).Slot;
    }

    /// <summary>A settlers' cart with food; filled to the top with stone when <paramref name="full"/>.</summary>
    private static int Cart(Simulation simulation, bool full)
    {
        int cart = Place(simulation, GameData.SettlersCartId, 8, 18);
        simulation.Buildings.Deposit(cart, Resource(simulation, "berries"), 2000);
        if (full)
        {
            simulation.Buildings.Deposit(cart, Resource(simulation, "stone"), 1_000_000);
        }

        return cart;
    }

    private static (Simulation Simulation, int Villager) MarkedTrees(bool? cartFull)
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        if (cartFull is { } full)
        {
            Cart(simulation, full);
        }

        int villager = Scenario.Villager(simulation, 15, 15);
        Scenario.NoBuilders(simulation);
        for (int x = 20; x < 26; x++)
        {
            Scenario.Tree(simulation, x, 15);
        }

        simulation.Commands.Enqueue(new MarkGatherCommand(20, 15, 25, 15));
        return (simulation, villager);
    }

    private static int TreesLeft(Simulation simulation)
    {
        int left = 0;
        for (int x = 20; x < 26; x++)
        {
            left += simulation.Grid.Feature[simulation.Grid.Index(x, 15)] != 0 ? 1 : 0;
        }

        return left;
    }

    private static void RunDays(Simulation simulation, int days) => simulation.Run(days * simulation.Data.Config.Time.TicksPerDay);

    [Theory]
    [InlineData(null)]
    [InlineData(true)]
    public void WithNowhereToStoreThemMarkedTreesAreLeftStanding(bool? cartFull)
    {
        (Simulation simulation, int villager) = MarkedTrees(cartFull);
        RunDays(simulation, 10);
        Assert.Equal(6, TreesLeft(simulation));
        Assert.Equal(0, simulation.Villagers.Store.CarryAmount[villager]);
    }

    [Fact]
    public void GatheringStartsOnceThereIsRoom()
    {
        (Simulation simulation, _) = MarkedTrees(cartFull: true);
        RunDays(simulation, 3);
        Scenario.Stockpile(simulation, 30, 10);
        RunDays(simulation, 30);
        Assert.Equal(0, TreesLeft(simulation));
    }

    [Fact]
    public void ALoadWithNowhereToGoIsSetDown()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        Cart(simulation, full: true);
        int villager = Scenario.Villager(simulation, 15, 15);
        Scenario.NoBuilders(simulation);
        VillagerStore store = simulation.Villagers.Store;
        store.CarryResource[villager] = Resource(simulation, "log");
        store.CarryAmount[villager] = 5;
        RunDays(simulation, 1);
        Assert.Equal(0, store.CarryAmount[villager]);
        Assert.Equal(-1, store.CarryResource[villager]);
    }

    [Fact]
    public void AWorkerSetsTheLoadDownInTheWorkplaceAndGoesBackToWork()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        Cart(simulation, full: true);
        int cutter = Place(simulation, "wood_cutter", 20, 20);
        int villager = Scenario.Villager(simulation, 15, 15);
        Scenario.NoBuilders(simulation);
        RunDays(simulation, 1);
        VillagerStore store = simulation.Villagers.Store;
        Assert.Equal(Profession.WoodCutter, store.Profession[villager]);
        store.ClearPlan(villager);
        store.CarryResource[villager] = Resource(simulation, "log");
        store.CarryAmount[villager] = 5;
        RunDays(simulation, 3);
        Assert.Equal(0, store.CarryAmount[villager]);
        Assert.True(simulation.Buildings.AmountOf(cutter, Resource(simulation, "firewood")) > 0, "the logs were cut");
    }

    [Fact]
    public void ASiteIsStillClearedWithNowhereToStoreTheTrees()
    {
        (Simulation simulation, _) = MarkedTrees(cartFull: true);
        for (int x = 40; x < 44; x++)
        {
            Scenario.Tree(simulation, x, 40);
        }

        int pile = Scenario.Stockpile(simulation, 40, 40);
        RunDays(simulation, 30);
        Assert.Equal(BuildState.Complete, simulation.Buildings.StateOf(pile));
    }

    [Fact]
    public void TheRuleIsTheSameAfterSavingAndLoading()
    {
        (Simulation simulation, _) = MarkedTrees(cartFull: true);
        RunDays(simulation, 2);
        using var stream = new MemoryStream();
        SaveGame.Save(simulation, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Scenario.Stockpile(simulation, 30, 10);
        Scenario.Stockpile(loaded, 30, 10);
        RunDays(simulation, 15);
        RunDays(loaded, 15);
        Assert.Equal(simulation.ComputeStateHash(), loaded.ComputeStateHash());
    }
}

using Emberfold.Sim.Data;
using Emberfold.Sim.Villagers;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Tests;

/// <summary>
/// Task 18.1 (test campaign, finding F-001): a need may only drop a plan when the
/// next decision can do something else about it. Otherwise the same plan was made
/// again every tick and the villager stood still until it died.
/// </summary>
public class NeedsReplanTests
{
    private const float FreezingDayC = -10f;
    private const int Ticks = 100;

    private static NeedsConfig Needs => TestWorld.Data.Config.Needs;

    private static int Resource(Simulation simulation, string id) => simulation.Data.Resource(id).Index;

    private static int House(Simulation simulation, int x, int y, int berries = 0, int firewood = 0)
    {
        BuildingDef def = simulation.Data.Building("wooden_house");
        int house = simulation.Buildings.Add(def, x, y, def.Width, def.Height).Slot;
        simulation.Buildings.Deposit(house, Resource(simulation, "berries"), berries);
        simulation.Buildings.Deposit(house, Resource(simulation, "firewood"), firewood);
        return house;
    }

    private static int Cart(Simulation simulation, int x, int y, int berries = 0, int firewood = 0)
    {
        BuildingDef def = simulation.Data.Building(GameData.SettlersCartId);
        int cart = simulation.Buildings.Add(def, x, y, def.Width, def.Height).Slot;
        simulation.Buildings.Deposit(cart, Resource(simulation, "berries"), berries);
        simulation.Buildings.Deposit(cart, Resource(simulation, "firewood"), firewood);
        return cart;
    }

    /// <summary>Moves a villager into a house, away from the door, with nothing planned.</summary>
    private static void Settle(Simulation simulation, int villager, int house, int x, int y)
    {
        VillagerStore store = simulation.Villagers.Store;
        store.Home[villager] = house;
        store.HomeGeneration[villager] = simulation.Buildings.Slots.IdOf(house).Generation;
        store.FromCell[villager] = store.ToCell[villager] = simulation.Grid.Index(x, y);
        store.Coat[villager] = -1;
    }

    /// <summary>
    /// Runs freezing ticks and counts how often the villager's plan was thrown
    /// away and made again in the same tick (a need dropping it).
    /// </summary>
    private static int Replans(Simulation simulation, int villager, float temperatureC = FreezingDayC)
    {
        VillagerStore store = simulation.Villagers.Store;
        long start = simulation.Clock.Tick;
        int replans = 0;
        for (int i = 1; i <= Ticks; i++)
        {
            simulation.Villagers.Tick(start + i, false, temperatureC);
            replans += store.Slots.IsAlive(villager) && store.ActionCount[villager] > 0 && store.NextDecisionTick[villager] == start + i ? 1 : 0;
        }

        return replans;
    }

    private static void AssertGetsOnWithIt(Simulation simulation, int villager, float temperatureC = FreezingDayC)
    {
        int from = simulation.Villagers.Store.FromCell[villager];
        int replans = Replans(simulation, villager, temperatureC);

        Assert.True(replans <= 3, $"the plan was made again {replans} times in {Ticks} ticks");
        Assert.NotEqual(from, simulation.Villagers.Store.FromCell[villager]);
    }

    [Fact]
    public void FreezingWithNoFirewoodAnywhereAVillagerStillGoesToEat()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        int house = House(simulation, 40, 40, berries: 50);
        int villager = Scenario.Villager(simulation, 10, 10);
        Settle(simulation, villager, house, 10, 10);
        simulation.Villagers.Store.Fullness[villager] = Needs.HungryAt - 1;
        simulation.Villagers.Store.Warmth[villager] = Needs.FreezingAt - 100;

        AssertGetsOnWithIt(simulation, villager);
    }

    [Fact]
    public void FreezingWhileAHousemateAlreadyBringsTheFirewoodAVillagerStillGoesToEat()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        Cart(simulation, 50, 5, firewood: 100);
        int house = House(simulation, 40, 40, berries: 50);
        simulation.Buildings.Reserve(house, Resource(simulation, "firewood"), Needs.HomeFirewoodLow);
        int villager = Scenario.Villager(simulation, 10, 10);
        Settle(simulation, villager, house, 10, 10);
        simulation.Villagers.Store.Fullness[villager] = Needs.HungryAt - 1;
        simulation.Villagers.Store.Warmth[villager] = Needs.FreezingAt - 100;

        AssertGetsOnWithIt(simulation, villager);
    }

    [Fact]
    public void ColdAndHungryAVillagerFinishesTheWalkForFirewood()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        Cart(simulation, 50, 5, berries: 100, firewood: 100);
        int house = House(simulation, 40, 40);
        int villager = Scenario.Villager(simulation, 10, 10);
        Settle(simulation, villager, house, 10, 10);
        simulation.Villagers.Store.Fullness[villager] = Needs.HungryAt - 1;
        simulation.Villagers.Store.Warmth[villager] = Needs.ColdAt - 100;

        AssertGetsOnWithIt(simulation, villager);
    }

    /// <summary>F-013: nearly starved on the way home to warm up, a barn close by was walked past.</summary>
    [Fact]
    public void NearlyStarvedOnTheWayToTheFireAVillagerStopsAtACloserBarn()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        Cart(simulation, 12, 14, berries: 100);
        int house = House(simulation, 55, 55, berries: 50, firewood: 20);
        int villager = Scenario.Villager(simulation, 10, 10);
        Settle(simulation, villager, house, 10, 10);
        VillagerStore store = simulation.Villagers.Store;
        store.Fullness[villager] = Needs.StarvingAt - 1;
        store.Warmth[villager] = Needs.ColdAt - 100;
        store.Enqueue(villager, ActionType.MoveTo, simulation.Grid.Index(54, 55), 0);
        store.Enqueue(villager, ActionType.WarmUp, house, simulation.Buildings.Slots.IdOf(house).Generation);

        int replans = Replans(simulation, villager);

        Assert.True(replans <= 3, $"the plan was made again {replans} times");
        Assert.True(store.Fullness[villager] > Needs.StarvingAt, $"fullness {store.Fullness[villager]}");
    }

    [Fact]
    public void AFreezingSmallChildWhoCannotFetchFirewoodStillGoesToEat()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        Cart(simulation, 50, 5, firewood: 100);
        int house = House(simulation, 40, 40, berries: 50);
        int child = simulation.Villagers.SpawnPerson(0, simulation.Grid.Index(10, 10), 0, -1, Sex.Male, 3).Slot;
        Settle(simulation, child, house, 10, 10);
        simulation.Villagers.Store.Fullness[child] = Needs.HungryAt - 1;
        simulation.Villagers.Store.Warmth[child] = Needs.FreezingAt - 100;

        AssertGetsOnWithIt(simulation, child);
    }

    [Fact]
    public void HungryWithTheOnlyFoodOutOfReachAVillagerGetsOnWithTheWork()
    {
        var grid = new WorldGrid(64, 64);
        Array.Fill(grid.Fertility, (byte)50);
        for (int y = 0; y < grid.Height; y++)
        {
            grid.Terrain[grid.Index(50, y)] = (byte)TerrainType.Water;
        }

        Simulation simulation = Simulation.CreateEmpty(TestWorld.Data, grid);
        Cart(simulation, 55, 30, berries: 500);
        Scenario.Stockpile(simulation, 5, 5);
        Scenario.Tree(simulation, 20, 22);
        int villager = Scenario.Villager(simulation, 10, 12);
        simulation.Commands.Enqueue(new MarkGatherCommand(20, 22, 20, 22));
        Scenario.NoBuilders(simulation);
        simulation.Villagers.Store.Fullness[villager] = Needs.HungryAt - 1;

        AssertGetsOnWithIt(simulation, villager, temperatureC: 20f);
    }

    /// <summary>F-029: a small child on the walk home to the fire was stopped for a nearer meal and sent home again, every tick.</summary>
    [Fact]
    public void NearlyStarvedSmallChildOnTheWayToTheFireStopsAtACloserBarn()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        Cart(simulation, 12, 14, berries: 100);
        int house = House(simulation, 55, 55, berries: 50, firewood: 20);
        int child = simulation.Villagers.SpawnPerson(0, simulation.Grid.Index(10, 10), 0, -1, Sex.Male, 3).Slot;
        Settle(simulation, child, house, 10, 10);
        VillagerStore store = simulation.Villagers.Store;
        store.Fullness[child] = Needs.StarvingAt - 1;
        store.Warmth[child] = Needs.ColdAt - 100;
        store.Enqueue(child, ActionType.MoveTo, simulation.Grid.Index(54, 55), 0);
        store.Enqueue(child, ActionType.WarmUp, house, simulation.Buildings.Slots.IdOf(house).Generation);

        int replans = Replans(simulation, child);

        Assert.True(replans <= 3, $"the plan was made again {replans} times");
        Assert.True(store.Fullness[child] > Needs.StarvingAt, $"fullness {store.Fullness[child]}");
    }

    /// <summary>F-027: with no house of their own, people stood still in the cold until they died, firewood in every store.</summary>
    [Theory]
    [InlineData(28)]
    [InlineData(3)]
    public void WithoutAHouseAVillagerWarmsUpByAnotherFamilysFire(int age)
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        House(simulation, 40, 40, berries: 50, firewood: 20);
        int villager = simulation.Villagers.SpawnPerson(0, simulation.Grid.Index(10, 10), 0, -1, Sex.Male, age).Slot;
        VillagerStore store = simulation.Villagers.Store;
        store.Home[villager] = -1;
        store.Coat[villager] = -1;
        store.Warmth[villager] = Needs.ColdAt - 100;
        int start = store.Warmth[villager];

        int mostWarmth = 0;
        long first = simulation.Clock.Tick;
        for (int i = 1; i <= 3000; i++)
        {
            simulation.Villagers.Tick(first + i, false, FreezingDayC);
            mostWarmth = Math.Max(mostWarmth, store.Warmth[villager]);
        }

        Assert.True(store.Slots.IsAlive(villager));
        Assert.True(mostWarmth > start, $"warmth never rose above {start} (most {mostWarmth})");
    }

    [Fact]
    public void WithoutAHouseAndWithoutAnyFireAVillagerStillDoesNotReplanEveryTick()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        House(simulation, 40, 40, berries: 50);
        int villager = Scenario.Villager(simulation, 10, 10);
        VillagerStore store = simulation.Villagers.Store;
        store.Home[villager] = -1;
        store.Warmth[villager] = Needs.ColdAt - 100;

        Assert.True(Replans(simulation, villager) <= 3);
    }
}

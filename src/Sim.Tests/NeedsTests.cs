using Emberfold.Sim.Data;
using Emberfold.Sim.Villagers;

namespace Emberfold.Sim.Tests;

public class NeedsTests
{
    private const int TicksPerYear = 100 * 30 * 12;

    private static int Resource(Simulation simulation, string id) => simulation.Data.Resource(id).Index;

    private static int House(Simulation simulation, int x, int y, int berries = 0, int firewood = 0)
    {
        BuildingDef def = simulation.Data.Building("wooden_house");
        int house = simulation.Buildings.Add(def, x, y, def.Width, def.Height).Slot;
        simulation.Buildings.Deposit(house, Resource(simulation, "berries"), berries);
        simulation.Buildings.Deposit(house, Resource(simulation, "firewood"), firewood);
        return house;
    }

    private static SimEvent[] Deaths(Simulation simulation) =>
        simulation.Events.Pending.ToArray().Where(e => e.Type == SimEventType.VillagerDied).ToArray();

    /// <summary>Runs, draining events into a list so the buffer never fills.</summary>
    private static List<SimEvent> RunCollecting(Simulation simulation, int ticks)
    {
        var events = new List<SimEvent>();
        for (int i = 0; i < ticks; i++)
        {
            simulation.Tick();
            if ((i & 255) == 0 || i == ticks - 1)
            {
                events.AddRange(simulation.Events.Pending.ToArray());
                simulation.Events.Clear();
            }
        }

        return events;
    }

    [Fact]
    public void AHungryVillagerEatsOneMealFromStorage()
    {
        Simulation simulation = Scenario.Flat();
        int villager = Scenario.Villager(simulation, 10, 50);
        VillagerStore store = simulation.Villagers.Store;
        NeedsConfig needs = simulation.Data.Config.Needs;
        store.Fullness[villager] = needs.HungryAt - 1;
        int cart = simulation.Buildings.BuildingAt(simulation.Grid.Index(2, 61));
        int before = simulation.Buildings.AmountOf(cart, Resource(simulation, "berries"));

        simulation.Run(400);

        Assert.Equal(before - needs.MealSize, simulation.Buildings.AmountOf(cart, Resource(simulation, "berries")));
        Assert.True(store.Fullness[villager] > needs.MealTicks, $"fullness {store.Fullness[villager]}");
    }

    [Fact]
    public void WithNoFoodAVillagerStarvesAndEverythingItHeldIsReleased()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        Scenario.Stockpile(simulation, 10, 10);
        Scenario.Tree(simulation, 30, 30);
        int villager = Scenario.Villager(simulation, 12, 12);
        simulation.Commands.Enqueue(new MarkGatherCommand(30, 30, 30, 30));
        simulation.Run(5);
        Assert.Equal(villager, simulation.Tasks.ReservedBy(0));

        VillagerStore store = simulation.Villagers.Store;
        store.Fullness[villager] = 0;
        store.Health[villager] = 3;
        simulation.Events.Clear();
        simulation.Run(3);

        Assert.False(store.Slots.IsAlive(villager));
        Assert.Equal(-1, simulation.Tasks.ReservedBy(0));
        SimEvent death = Assert.Single(Deaths(simulation));
        Assert.Equal((int)DeathCause.Starvation, death.B);
    }

    [Fact]
    public void ADeathReleasesGoodsPromisedToAHouse()
    {
        Simulation simulation = Scenario.Flat();
        int house = House(simulation, 30, 30);
        int villager = Scenario.Villager(simulation, 20, 40);
        simulation.Run(140); // start of day: moves in, then goes to fetch food for the house
        VillagerStore store = simulation.Villagers.Store;
        Assert.Equal(house, simulation.Villagers.HomeOf(villager));
        Assert.True(simulation.Buildings.ReservedOfCategory(house, ResourceCategory.Food) > 0);

        store.Health[villager] = 1;
        store.Fullness[villager] = 0;
        simulation.Run(1);

        Assert.False(store.Slots.IsAlive(villager));
        Assert.Equal(0, simulation.Buildings.ReservedOfCategory(house, ResourceCategory.Food));
    }

    [Fact]
    public void AFamilyKeepsItsHouseStocked()
    {
        Simulation simulation = Scenario.Flat();
        int cart = simulation.Buildings.BuildingAt(simulation.Grid.Index(2, 61));
        simulation.Buildings.Deposit(cart, Resource(simulation, "firewood"), 100);
        int house = House(simulation, 30, 30);
        int family = simulation.Villagers.NewFamily();
        int a = simulation.Villagers.Spawn(0, simulation.Grid.Index(20, 40), 0, family).Slot;
        int b = simulation.Villagers.Spawn(0, simulation.Grid.Index(21, 40), 0, family).Slot;

        simulation.Run(3000);

        Assert.Equal(house, simulation.Villagers.HomeOf(a));
        Assert.Equal(house, simulation.Villagers.HomeOf(b));
        NeedsConfig needs = simulation.Data.Config.Needs;
        Assert.True(simulation.Buildings.AmountOfCategory(house, ResourceCategory.Food) >= (2 * needs.HomeFoodLowPerResident) - (2 * needs.MealSize));
        Assert.True(simulation.Buildings.AmountOfCategory(house, ResourceCategory.Fuel) >= needs.HomeFirewoodLow - 1);
    }

    [Fact]
    public void TwoFamiliesNeverShareAHouse()
    {
        Simulation simulation = Scenario.Flat();
        int first = House(simulation, 20, 20);

        // Two single men (a man and a woman would marry and share it).
        simulation.Villagers.SpawnPerson(0, simulation.Grid.Index(10, 40), 0, -1, Sex.Male, 20);
        simulation.Villagers.SpawnPerson(0, simulation.Grid.Index(11, 40), 0, -1, Sex.Male, 20);
        simulation.Run(100);

        Assert.Equal(1, simulation.Villagers.ResidentsOf(first));
        int second = House(simulation, 30, 20);
        simulation.Run(100);
        Assert.Equal(1, simulation.Villagers.ResidentsOf(second));
    }

    [Fact]
    public void WithNoHouseAndNoFirewoodVillagersFreezeInWinter()
    {
        Simulation simulation = Scenario.Flat(climate: "harsh");
        Scenario.Villager(simulation, 10, 50);
        Scenario.Villager(simulation, 12, 50);

        List<SimEvent> events = RunCollecting(simulation, TicksPerYear);

        SimEvent[] deaths = events.Where(e => e.Type == SimEventType.VillagerDied).ToArray();
        Assert.Equal(2, deaths.Length);
        Assert.All(deaths, d => Assert.Equal((int)DeathCause.Cold, d.B));
        // Even a harsh early spring takes a month to kill a homeless villager.
        Assert.All(deaths, d => Assert.True(d.Tick > 30 * 100, $"died at {d.Tick}"));
    }

    [Fact]
    public void AHeatedHouseKeepsItsFamilyAliveThroughAHarshWinter()
    {
        Simulation simulation = Scenario.Flat(climate: "harsh");
        int cart = simulation.Buildings.BuildingAt(simulation.Grid.Index(2, 61));
        simulation.Buildings.Deposit(cart, Resource(simulation, "firewood"), 200);
        int house = House(simulation, 20, 50);
        int family = simulation.Villagers.NewFamily();
        simulation.Villagers.Spawn(0, simulation.Grid.Index(10, 50), 0, family);
        simulation.Villagers.Spawn(0, simulation.Grid.Index(11, 50), 0, family);

        List<SimEvent> events = RunCollecting(simulation, TicksPerYear + 100);

        Assert.DoesNotContain(events, e => e.Type == SimEventType.VillagerDied);
        int burnt = 200 - simulation.Buildings.AmountOf(cart, Resource(simulation, "firewood"))
            - simulation.Buildings.AmountOf(house, Resource(simulation, "firewood"));
        Assert.InRange(burnt, 15, 80);
    }

    [Fact]
    public void SavingMidMealAndMidWarmUpContinuesExactly()
    {
        Simulation simulation = Scenario.Flat(climate: "harsh");
        int cart = simulation.Buildings.BuildingAt(simulation.Grid.Index(2, 61));
        simulation.Buildings.Deposit(cart, Resource(simulation, "firewood"), 200);
        House(simulation, 20, 50);
        int family = simulation.Villagers.NewFamily();
        int villager = simulation.Villagers.Spawn(0, simulation.Grid.Index(10, 50), 0, family).Slot;
        simulation.Villagers.Spawn(0, simulation.Grid.Index(11, 50), 0, family);

        bool sawMeal = false;
        bool sawWarmUp = false;
        for (int i = 0; i < TicksPerYear && !(sawMeal && sawWarmUp); i++)
        {
            simulation.Tick();
            simulation.Events.Clear();
            Activity activity = simulation.Villagers.ActivityOf(villager);
            bool meal = activity is Activity.GoingToEat or Activity.Eating;
            bool check = (meal && !sawMeal) || (activity == Activity.WarmingUp && !sawWarmUp);
            if (!check)
            {
                continue;
            }

            sawMeal |= meal;
            sawWarmUp |= activity == Activity.WarmingUp;

            using var stream = new MemoryStream();
            SaveGame.Save(simulation, stream);
            stream.Position = 0;
            Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
            Simulation copy = simulation;
            for (int t = 0; t < 300; t++)
            {
                copy.Tick();
                loaded.Tick();
                copy.Events.Clear();
                loaded.Events.Clear();
            }

            Assert.Equal(copy.ComputeStateHash(), loaded.ComputeStateHash());
        }

        Assert.True(sawMeal && sawWarmUp, $"meal {sawMeal}, warm-up {sawWarmUp}");
    }
}

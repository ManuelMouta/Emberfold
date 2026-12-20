using Emberfold.Sim.Buildings;
using Emberfold.Sim.Data;
using Emberfold.Sim.Villagers;

namespace Emberfold.Sim.Tests;

/// <summary>Task 32.6: buildings wear, builders repair them, neglect costs fuel and work and ends in a ruin.</summary>
public class WearTests
{
    private static int Resource(Simulation simulation, string id) => simulation.Data.Resource(id).Index;

    private static WearConfig Rules => TestWorld.Data.Config.Wear;

    private static int Day(Simulation simulation) => simulation.Data.Config.Time.TicksPerDay;

    /// <summary>The settlers' cart of a flat world, where a pantry stands; logs for repairs go in it.</summary>
    private static int Cart(Simulation simulation)
    {
        for (int b = 0; b < simulation.Buildings.Slots.HighWater; b++)
        {
            if (simulation.Buildings.Slots.IsAlive(b) && simulation.Buildings.DefOf(b).Id == GameData.SettlersCartId)
            {
                return b;
            }
        }

        throw new InvalidOperationException("no cart");
    }

    private static int House(Simulation simulation, int x, int y, string id = "wooden_house")
    {
        BuildingDef def = simulation.Data.Building(id);
        return simulation.Buildings.Add(def, x, y, def.Width, def.Height).Slot;
    }

    private static void Wear(Simulation simulation, int slot, int percent) =>
        simulation.Buildings.SetCondition(slot, percent * (BuildingStore.FullCondition / 100));

    [Fact]
    public void BuildingsWearByTheRateInTheDataAndFieldsAndRoadsDoNot()
    {
        Simulation simulation = Scenario.Flat();
        int house = House(simulation, 20, 20);
        BuildingDef pile = simulation.Data.Building("stockpile");
        int stockpile = simulation.Buildings.Add(pile, 30, 30, 4, 4).Slot;
        Assert.Equal(100, simulation.Buildings.ConditionPercent(house));

        simulation.Run(simulation.Clock.TicksPerYear);
        int wear = simulation.Data.Building("wooden_house").WearPerYear;
        Assert.InRange(simulation.Buildings.ConditionPercent(house), 100 - wear - 1, 100 - wear);
        Assert.Equal(100, simulation.Buildings.ConditionPercent(stockpile));
    }

    [Fact]
    public void EveryBuildingThatWearsCanBeRepairedInOneLoad()
    {
        GameData data = TestWorld.Data;
        int wearing = 0;
        foreach (BuildingDef def in data.Buildings)
        {
            if (def.WearPerYear > 0)
            {
                wearing++;
                Assert.NotNull(def.Repair);
                Assert.True(def.Repair!.ResourceIndex >= 0);
                Assert.True(def.Repair.Amount * data.Resources[def.Repair.ResourceIndex].Weight <= data.Config.Villagers.CarryCapacity, $"{def.Id}: {def.Repair.Amount} {def.Repair.Resource} is more than a builder carries");
                Assert.True(def.Buildable, $"{def.Id} wears but cannot be built");
            }
            else
            {
                Assert.Null(def.Repair);
            }
        }

        Assert.True(wearing >= 15);
    }

    /// <summary>Firewood a family burns in a harsh year in a house that starts at <paramref name="percent"/> condition.</summary>
    private static int Burnt(int percent)
    {
        Simulation simulation = Scenario.Flat(climate: "harsh");
        Scenario.NoBuilders(simulation);
        int cart = Cart(simulation);
        simulation.Buildings.Deposit(cart, Resource(simulation, "firewood"), 400);
        int house = House(simulation, 20, 50);
        Wear(simulation, house, percent);
        int family = simulation.Villagers.NewFamily();
        simulation.Villagers.Spawn(0, simulation.Grid.Index(10, 50), 0, family);
        simulation.Villagers.Spawn(0, simulation.Grid.Index(11, 50), 0, family);
        for (int i = 0; i < simulation.Clock.TicksPerYear; i++)
        {
            simulation.Tick();
            simulation.Events.Clear();
        }

        Assert.True(simulation.Buildings.Slots.IsAlive(house), "the house still stands");
        return 400 - simulation.Buildings.AmountOf(cart, Resource(simulation, "firewood")) - simulation.Buildings.AmountOf(house, Resource(simulation, "firewood"));
    }

    [Fact]
    public void AWornHouseBurnsMoreFirewood()
    {
        int good = Burnt(100);
        int worn = Burnt(30);
        Assert.True(good > 10, $"a good house burnt {good}");
        Assert.True(worn * 100 >= good * 125, $"good {good}, worn {worn}");
    }

    /// <summary>Tools a blacksmith at <paramref name="percent"/> condition makes in 120 days.</summary>
    private static int ToolsMade(int percent)
    {
        Simulation simulation = Scenario.Flat();
        BuildingDef def = simulation.Data.Building("blacksmith");
        int smithy = simulation.Buildings.Add(def, 20, 20, def.Width, def.Height).Slot;
        simulation.Buildings.Deposit(smithy, Resource(simulation, "iron"), 8); // all the workplace's storage takes
        simulation.Buildings.Deposit(smithy, Resource(simulation, "log"), 8);
        Wear(simulation, smithy, percent);
        Scenario.Villager(simulation, 15, 15);
        Scenario.NoBuilders(simulation);
        simulation.Run(120 * Day(simulation));
        return simulation.Buildings.AmountOf(smithy, Resource(simulation, "tool"));
    }

    [Fact]
    public void AWornWorkshopMakesLess()
    {
        int good = ToolsMade(100);
        int worn = ToolsMade(15); // not yet a ruin, which is at 10
        Assert.True(good >= 5, $"a good smithy made {good}");
        Assert.True(worn >= 1, "a worn one still works");

        // Slower work also loses more to the meals that cut a batch short (a batch started and interrupted
        // starts again), so the fall in output is at least as big as the fall in speed.
        Assert.True(worn * 100 <= good * 70, $"good {good}, worn {worn}");
    }

    [Fact]
    public void ABuilderRepairsAWornHouseWithItsMaterial()
    {
        Simulation simulation = Scenario.Flat();
        int cart = Cart(simulation);
        int log = Resource(simulation, "log");
        simulation.Buildings.Deposit(cart, log, 100);
        int house = House(simulation, 20, 20);
        Wear(simulation, house, 50);
        Scenario.Villager(simulation, 10, 10);
        RepairDef repair = simulation.Data.Building("wooden_house").Repair!;
        Assert.Equal("log", repair.Resource);

        int repaired = 0;
        for (int i = 0; i < 6000 && repaired == 0; i++)
        {
            simulation.Tick();
            foreach (SimEvent e in simulation.Events.Pending)
            {
                repaired += e.Type == SimEventType.BuildingRepaired ? 1 : 0;
            }

            simulation.Events.Clear();
        }

        Assert.Equal(1, repaired);
        Assert.True(simulation.Buildings.ConditionPercent(house) >= 99, $"condition {simulation.Buildings.ConditionPercent(house)}");
        Assert.Equal(100 - repair.Amount, simulation.Buildings.AmountOf(cart, log) + Carried(simulation, log));
        Assert.Equal(-1, simulation.Buildings.RepairerOf(house));
        Assert.All(Enumerable.Range(0, simulation.Villagers.Store.Slots.HighWater).Where(s => simulation.Villagers.Store.Slots.IsAlive(s)), s => Assert.Equal(-1, simulation.Villagers.Store.RepairTarget[s]));
    }

    private static int Carried(Simulation simulation, int resource)
    {
        VillagerStore store = simulation.Villagers.Store;
        int total = 0;
        for (int s = 0; s < store.Slots.HighWater; s++)
        {
            total += store.Slots.IsAlive(s) && store.CarryResource[s] == resource ? store.CarryAmount[s] : 0;
        }

        return total;
    }

    [Fact]
    public void NothingIsRepairedWithoutTheMaterialOrAbove70PercentCondition()
    {
        Simulation simulation = Scenario.Flat();
        int house = House(simulation, 20, 20);
        Wear(simulation, house, 50);
        int sound = House(simulation, 30, 20);
        Wear(simulation, sound, 90);
        Scenario.Villager(simulation, 10, 10);
        simulation.Run(2 * Day(simulation)); // there are no logs anywhere

        Assert.True(simulation.Buildings.ConditionPercent(house) < 50);
        simulation.Buildings.Deposit(Cart(simulation), Resource(simulation, "log"), 100);
        simulation.Run(40 * Day(simulation));
        Assert.True(simulation.Buildings.ConditionPercent(house) >= 90, "repaired once there is material");
        Assert.True(simulation.Buildings.ConditionPercent(sound) < 100 && simulation.Buildings.ConditionPercent(sound) >= 80, "the sound one is left alone");
    }

    [Fact]
    public void TwoBuildersNeverGoToTheSameBuildingAndNeverMoreThanTheCapAtOnce()
    {
        Simulation simulation = Scenario.Flat(size: 96);
        int log = Resource(simulation, "log");
        int pile = Scenario.Stockpile(simulation, 30, 30);
        simulation.Buildings.Deposit(pile, log, 500);
        int before = simulation.Buildings.AmountOf(pile, log); // what the pile took
        var houses = new List<int>();
        for (int h = 0; h < 6; h++)
        {
            int house = House(simulation, 20 + (h * 6), 40);
            Wear(simulation, house, 40);
            houses.Add(house);
        }

        for (int v = 0; v < 6; v++)
        {
            Scenario.Villager(simulation, 28 + v, 28);
        }

        simulation.Commands.Enqueue(new SetProfessionCommand(Profession.Builder, 6));
        simulation.Tick();

        int most = 0;
        int repairs = 0;
        for (int i = 0; i < 8000; i++)
        {
            simulation.Tick();
            int underway = houses.Count(h => simulation.Buildings.RepairerOf(h) >= 0);
            most = Math.Max(most, underway);
            foreach (SimEvent e in simulation.Events.Pending)
            {
                repairs += e.Type == SimEventType.BuildingRepaired ? 1 : 0;
            }

            simulation.Events.Clear();
        }

        Assert.True(most >= 1, "repairs happened");
        Assert.True(most <= Rules.MaxRepairs, $"{most} at once, the cap is {Rules.MaxRepairs}");
        Assert.Equal(houses.Count, repairs); // each exactly once
        int used = before - simulation.Buildings.AmountOf(pile, log) - Carried(simulation, log);
        Assert.Equal(houses.Count * simulation.Data.Building("wooden_house").Repair!.Amount, used);
    }

    [Fact]
    public void ANeglectedBuildingFallsIntoARuinAndKeepsItsGoods()
    {
        Simulation simulation = Scenario.Flat();
        Scenario.NoBuilders(simulation);
        int cart = Cart(simulation);
        int firewood = Resource(simulation, "firewood");
        int barn = House(simulation, 20, 20, "storage_barn");
        simulation.Buildings.Deposit(barn, firewood, 50);
        Wear(simulation, barn, Rules.CollapseAt + 1);

        int collapsed = 0;
        int ruinsBefore = simulation.Ruins.Count;
        for (int i = 0; i < 400 * Day(simulation) && collapsed == 0; i++)
        {
            simulation.Tick();
            foreach (SimEvent e in simulation.Events.Pending)
            {
                collapsed += e.Type == SimEventType.BuildingCollapsed ? 1 : 0;
            }

            simulation.Events.Clear();
        }

        Assert.Equal(1, collapsed);
        Assert.False(simulation.Buildings.Slots.IsAlive(barn));
        Assert.Equal(ruinsBefore + 1, simulation.Ruins.Count);
        Assert.Equal(50, simulation.Buildings.AmountOf(cart, firewood)); // what it held was saved
    }

    [Fact]
    public void TheWarningComesOnceOnTheWayDown()
    {
        Simulation simulation = Scenario.Flat();
        Scenario.NoBuilders(simulation);
        int house = House(simulation, 20, 20);
        Wear(simulation, house, Rules.WarnBelow + 1);
        int warnings = 0;
        for (int i = 0; i < 120 * Day(simulation); i++)
        {
            simulation.Tick();
            foreach (SimEvent e in simulation.Events.Pending)
            {
                warnings += e.Type == SimEventType.BuildingWorn ? 1 : 0;
            }

            simulation.Events.Clear();
        }

        Assert.Equal(1, warnings);
        Assert.True(simulation.Buildings.ConditionPercent(house) < Rules.WarnBelow);
    }

    [Fact]
    public void ConditionAndARepairInProgressSaveLoadAndStayInStep()
    {
        Simulation original = Scenario.Flat();
        int log = Resource(original, "log");
        original.Buildings.Deposit(Cart(original), log, 200);
        int a = House(original, 20, 20);
        int b = House(original, 30, 20);
        Wear(original, a, 55);
        Wear(original, b, 38);
        Scenario.Villager(original, 10, 10);
        Scenario.Villager(original, 11, 10);

        // Until a builder is part-way through a repair.
        bool underway = false;
        for (int i = 0; i < 4000 && !underway; i++)
        {
            original.Tick();
            original.Events.Clear();
            underway = original.Buildings.RepairerOf(a) >= 0 || original.Buildings.RepairerOf(b) >= 0;
        }

        Assert.True(underway);
        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
        Assert.Equal(original.Buildings.ConditionOf(a), loaded.Buildings.ConditionOf(a));
        Assert.Equal(original.Buildings.RepairerOf(a), loaded.Buildings.RepairerOf(a));

        for (int i = 0; i < 3000; i++)
        {
            original.Tick();
            loaded.Tick();
        }

        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
        Assert.True(original.Buildings.ConditionPercent(a) >= 90 || original.Buildings.ConditionPercent(b) >= 90, "something got repaired");
    }

    [Fact]
    public void AGameSavedBeforeWearLoadsWithEverythingAsGoodAsNew()
    {
        using FileStream stream = File.OpenRead(Path.Combine(CompatibilityTests.SavesDirectory(), "v39.b2save"));
        Simulation simulation = SaveGame.Load(stream, TestWorld.Data);
        int buildings = 0;
        for (int slot = 0; slot < simulation.Buildings.Slots.HighWater; slot++)
        {
            if (simulation.Buildings.Slots.IsAlive(slot))
            {
                buildings++;
                Assert.Equal(BuildingStore.FullCondition, simulation.Buildings.ConditionOf(slot));
                Assert.Equal(-1, simulation.Buildings.RepairerOf(slot));
            }
        }

        Assert.True(buildings > 0);
        for (int slot = 0; slot < simulation.Villagers.Store.Slots.HighWater; slot++)
        {
            if (simulation.Villagers.Store.Slots.IsAlive(slot))
            {
                Assert.Equal(-1, simulation.Villagers.Store.RepairTarget[slot]);
            }
        }
    }

    [Fact]
    public void AVillageWithBuildersKeepsItsBuildingsInRepairOverTenYears()
    {
        Simulation simulation = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new World.MapGenParams(11, 256, 256), "fair", "easy"));
        var bot = new ReferenceBot();
        int repaired = 0, collapsed = 0;
        for (int i = 0; i < 10 * simulation.Clock.TicksPerYear; i++)
        {
            bot.Update(simulation);
            simulation.Tick();
            foreach (SimEvent e in simulation.Events.Pending)
            {
                repaired += e.Type == SimEventType.BuildingRepaired ? 1 : 0;
                collapsed += e.Type == SimEventType.BuildingCollapsed ? 1 : 0;
            }

            simulation.Events.Clear();
        }

        Assert.True(repaired > 0, "the builders repaired something in ten years");
        Assert.Equal(0, collapsed);
    }
}

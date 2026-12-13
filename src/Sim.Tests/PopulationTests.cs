using Emberfold.Sim.Data;
using Emberfold.Sim.Villagers;
using Xunit.Abstractions;

namespace Emberfold.Sim.Tests;

public class PopulationTests(ITestOutputHelper output)
{
    private const int TicksPerYear = 100 * 30 * 12;

    private static int House(Simulation simulation, int x, int y)
    {
        BuildingDef def = simulation.Data.Building("wooden_house");
        return simulation.Buildings.Add(def, x, y, def.Width, def.Height).Slot;
    }

    /// <summary>A flat world with plenty of food and firewood in the cart.</summary>
    private static Simulation Larder(int size = 64)
    {
        Simulation simulation = Scenario.Flat(size: size, climate: "mild");
        int cart = simulation.Buildings.BuildingAt(simulation.Grid.Index(2, size - 3));
        simulation.Buildings.Deposit(cart, simulation.Data.Resource("firewood").Index, 5000);
        simulation.Buildings.Deposit(cart, simulation.Data.Resource("berries").Index, 30_000);
        return simulation;
    }

    private static int Person(Simulation simulation, int x, int y, Sex sex, int age, int family = -1) =>
        simulation.Villagers.SpawnPerson(0, simulation.Grid.Index(x, y), simulation.Clock.Tick, family, sex, age).Slot;

    private static List<SimEvent> Run(Simulation simulation, int ticks)
    {
        var events = new List<SimEvent>();
        for (int i = 0; i < ticks; i++)
        {
            simulation.Tick();
            events.AddRange(simulation.Events.Pending.ToArray());
            simulation.Events.Clear();
        }

        return events;
    }

    [Fact]
    public void VillagersAgeFiveYearsPerGameYear()
    {
        Simulation simulation = Larder();
        int child = Person(simulation, 10, 10, Sex.Female, 4);
        Assert.Equal(4, simulation.Villagers.AgeOf(child));
        Assert.Equal(LifeStage.Child, simulation.Villagers.StageOf(child));
        Run(simulation, TicksPerYear + 100);
        Assert.Equal(9, simulation.Villagers.AgeOf(child));
        Run(simulation, TicksPerYear / 4);
        Assert.Equal(LifeStage.Adult, simulation.Villagers.StageOf(child));
    }

    [Fact]
    public void TheVeryOldDieOfOldAge()
    {
        Simulation simulation = Larder();
        House(simulation, 20, 20);
        int family = simulation.Villagers.NewFamily();
        for (int i = 0; i < 4; i++)
        {
            Person(simulation, 10 + i, 10, Sex.Male, 72, family);
        }

        List<SimEvent> events = Run(simulation, TicksPerYear * 2);
        SimEvent[] deaths = events.Where(e => e.Type == SimEventType.VillagerDied).ToArray();
        Assert.Equal(4, deaths.Length);
        Assert.All(deaths, d => Assert.Equal((int)DeathCause.OldAge, d.B));
    }

    [Fact]
    public void ACoupleOnlyFormsWhenAHouseIsEmpty()
    {
        Simulation simulation = Larder();
        int woman = Person(simulation, 10, 10, Sex.Female, 20);
        int man = Person(simulation, 12, 10, Sex.Male, 20);
        Run(simulation, 3000);
        Assert.Equal(-1, simulation.Villagers.SpouseOf(woman));

        int house = House(simulation, 20, 20);
        Run(simulation, 200);
        Assert.Equal(man, simulation.Villagers.SpouseOf(woman));
        Assert.Equal(house, simulation.Villagers.HomeOf(woman));
        Assert.Equal(house, simulation.Villagers.HomeOf(man));
    }

    [Fact]
    public void WithoutEmptyHousesNoNewCouplesButCouplesWithRoomHaveChildren()
    {
        Simulation simulation = Larder();
        int house = House(simulation, 20, 20);
        int family = simulation.Villagers.NewFamily();
        int wife = Person(simulation, 10, 10, Sex.Female, 20, family);
        int husband = Person(simulation, 11, 10, Sex.Male, 22, family);
        simulation.Villagers.Marry(wife, husband);
        Run(simulation, 200); // the couple moves in
        Assert.Equal(house, simulation.Villagers.HomeOf(wife));
        int single = Person(simulation, 12, 10, Sex.Female, 20);
        int bachelor = Person(simulation, 13, 10, Sex.Male, 20);

        List<SimEvent> events = Run(simulation, TicksPerYear);
        Assert.Equal(-1, simulation.Villagers.SpouseOf(single));
        Assert.Equal(-1, simulation.Villagers.SpouseOf(bachelor));
        Assert.Contains(events, e => e.Type == SimEventType.VillagerBorn && e.B == wife);
        Assert.True(simulation.Villagers.ResidentsOf(house) >= 3);
    }

    [Fact]
    public void NoChildrenWhenTheVillageIsShortOfFood()
    {
        Simulation simulation = Scenario.Flat(climate: "mild"); // the pantry is the only food
        int cart = simulation.Buildings.BuildingAt(simulation.Grid.Index(2, 61));
        int berries = simulation.Data.Resource("berries").Index;
        simulation.Buildings.Withdraw(cart, berries, simulation.Buildings.AmountOf(cart, berries) - 30);
        House(simulation, 20, 20);
        int family = simulation.Villagers.NewFamily();
        int wife = Person(simulation, 10, 10, Sex.Female, 20, family);
        int husband = Person(simulation, 11, 10, Sex.Male, 22, family);
        simulation.Villagers.Marry(wife, husband);

        List<SimEvent> events = Run(simulation, TicksPerYear / 2);
        Assert.DoesNotContain(events, e => e.Type == SimEventType.VillagerBorn);
        Assert.False(simulation.Villagers.IsExpecting(wife));
    }

    [Fact]
    public void BabiesAndTheRetiredDoNotWorkAndChildrenOnlyNearHome()
    {
        Simulation simulation = Larder();
        int pile = Scenario.Stockpile(simulation, 10, 30);
        Scenario.Tree(simulation, 14, 36);   // near the house
        Scenario.Tree(simulation, 60, 5);    // far from it
        int house = House(simulation, 10, 36);
        int family = simulation.Villagers.NewFamily();
        int baby = Person(simulation, 16, 36, Sex.Male, 2, family);
        int child = Person(simulation, 16, 37, Sex.Female, 7, family);
        int elder = Person(simulation, 16, 38, Sex.Male, 72, family);
        simulation.Commands.Enqueue(new MarkGatherCommand(0, 0, 63, 63));
        Run(simulation, 3000);

        Assert.Equal(house, simulation.Villagers.HomeOf(child));
        Assert.Equal(0, simulation.Grid.Feature[simulation.Grid.Index(14, 36)]); // the child felled it
        Assert.NotEqual(0, simulation.Grid.Feature[simulation.Grid.Index(60, 5)]); // too far for a child
        Assert.True(Scenario.Logs(simulation, pile) > 0);
        Assert.NotEqual(Activity.Working, simulation.Villagers.ActivityOf(baby));
        Assert.NotEqual(Activity.Working, simulation.Villagers.ActivityOf(elder));
    }

    [Fact]
    public void TheRetiredDoNotWorkAndEldersAreSlowerAndCarryLess()
    {
        Simulation simulation = Larder();
        Scenario.Stockpile(simulation, 10, 30);
        Scenario.Tree(simulation, 20, 20);
        int retired = Person(simulation, 16, 20, Sex.Male, 72);
        Scenario.NoBuilders(simulation);
        simulation.Commands.Enqueue(new MarkGatherCommand(20, 20, 20, 20));
        Run(simulation, 2000);
        Assert.NotEqual(0, simulation.Grid.Feature[simulation.Grid.Index(20, 20)]); // left alone
        Assert.False(simulation.Villagers.IsWorkingAdult(retired));

        Assert.True(WalkTicks(62) > WalkTicks(30) * 1.2, "elders walk slower");

        int elderLoad = StoneLoad(62);
        int adultLoad = StoneLoad(30);
        Assert.True(elderLoad < adultLoad, $"elder carries {elderLoad}, adult {adultLoad}");

        static int WalkTicks(int age)
        {
            Simulation simulation = Scenario.Flat(pantry: false, climate: "mild");
            int villager = simulation.Villagers.SpawnPerson(0, simulation.Grid.Index(10, 10), 0, -1, Sex.Male, age).Slot;
            simulation.Villagers.Store.Enqueue(villager, ActionType.MoveTo, simulation.Grid.Index(40, 10), 0);
            int ticks = 0;
            while (simulation.Villagers.Store.ActionCount[villager] > 0 && ticks < 5000)
            {
                simulation.Tick();
                ticks++;
            }

            return ticks;
        }

        static int StoneLoad(int age)
        {
            Simulation simulation = Scenario.Flat(pantry: false, climate: "mild");
            Scenario.Stockpile(simulation, 30, 10); // nobody picks up what nothing would take (task 24.1)
            simulation.Grid.SetFeature(20, 20, World.FeatureKind.Stone, 6);
            int villager = simulation.Villagers.SpawnPerson(0, simulation.Grid.Index(18, 20), 0, -1, Sex.Male, age).Slot;
            simulation.Villagers.Store.ToolWear[villager] = 10_000;
            Scenario.NoBuilders(simulation);
            simulation.Commands.Enqueue(new MarkGatherCommand(20, 20, 20, 20));
            for (int i = 0; i < 2000 && simulation.Villagers.Store.CarryAmount[villager] == 0; i++)
            {
                simulation.Tick();
            }

            return simulation.Villagers.Store.CarryAmount[villager];
        }
    }

    [Fact]
    public void AFullHouseHasNoMoreBabies()
    {
        Simulation simulation = Larder();
        int house = House(simulation, 20, 20);
        int family = simulation.Villagers.NewFamily();
        int wife = Person(simulation, 10, 10, Sex.Female, 20, family);
        int husband = Person(simulation, 11, 10, Sex.Male, 22, family);
        simulation.Villagers.Marry(wife, husband);
        for (int i = 0; i < 6; i++)
        {
            Person(simulation, 12 + i, 10, i % 2 == 0 ? Sex.Male : Sex.Female, 3, family);
        }

        List<SimEvent> events = Run(simulation, TicksPerYear);
        Assert.Equal(8, simulation.Villagers.ResidentsOf(house));
        Assert.DoesNotContain(events, e => e.Type == SimEventType.VillagerBorn);
    }

    [Fact]
    public void SavingAcrossACoupleMovingInAndAnOldAgeDeathContinuesExactly()
    {
        Simulation simulation = Larder();
        int woman = Person(simulation, 10, 10, Sex.Female, 20);
        int man = Person(simulation, 12, 10, Sex.Male, 21);
        Person(simulation, 14, 10, Sex.Male, 78);
        using var stream = new MemoryStream();
        SaveGame.Save(simulation, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        House(simulation, 20, 20);
        House(loaded, 20, 20);

        List<SimEvent> events = Run(simulation, TicksPerYear);
        Run(loaded, TicksPerYear);
        Assert.Equal(man, simulation.Villagers.SpouseOf(woman));
        Assert.Contains(events, e => e.Type == SimEventType.VillagerDied && e.B == (int)DeathCause.OldAge);
        Assert.Equal(simulation.ComputeStateHash(), loaded.ComputeStateHash());
    }

    [Theory]
    [InlineData("hard", 0, 0, 0)]
    [InlineData("medium", 0, 1, 0)]
    [InlineData("easy", 6, 1, 1)]
    public void EachDifficultyStartsWithItsBuildings(string difficulty, int houses, int barns, int stockpiles)
    {
        Simulation simulation = Simulation.CreateNew(TestWorld.Data, TestWorld.Params(seed: 71, size: 128) with { DifficultyId = difficulty });
        Assert.Equal(houses, Count(simulation, "wooden_house"));
        Assert.Equal(barns, Count(simulation, "storage_barn"));
        Assert.Equal(stockpiles, Count(simulation, GameData.StockpileId));

        static int Count(Simulation simulation, string id)
        {
            int count = 0;
            for (int b = 0; b < simulation.Buildings.Slots.HighWater; b++)
            {
                count += simulation.Buildings.Slots.IsAlive(b) && simulation.Buildings.IsComplete(b) && simulation.Buildings.DefOf(b).Id == id ? 1 : 0;
            }

            return count;
        }
    }

    [Fact]
    public void TheHardStartGrowsToAboutFortyInFiveYearsWithFoodAndHouses()
    {
        Simulation simulation = Larder(size: 128);
        for (int i = 0; i < 14; i++)
        {
            House(simulation, 8 + ((i % 7) * 6), 104 + ((i / 7) * 6)); // near the cart and its stores
        }

        // Four couples and five children, as in the original's hard start.
        PopulationConfig population = simulation.Data.Config.Population;
        int[] families = new int[4];
        for (int f = 0; f < 4; f++)
        {
            families[f] = simulation.Villagers.NewFamily();
            int wife = Person(simulation, 30 + f, 100, Sex.Female, simulation.Villagers.RollAge(population.SettlerMinAge, population.SettlerMaxAge), families[f]);
            int husband = Person(simulation, 30 + f, 101, Sex.Male, simulation.Villagers.RollAge(population.SettlerMinAge, population.SettlerMaxAge), families[f]);
            simulation.Villagers.Marry(wife, husband);
        }

        for (int c = 0; c < 5; c++)
        {
            Person(simulation, 40 + c, 100, c % 2 == 0 ? Sex.Male : Sex.Female, simulation.Villagers.RollAge(1, population.SettlerChildMaxAge), families[c % 4]);
        }

        var counts = new int[5];
        var deaths = new int[8];
        for (int year = 0; year < 5; year++)
        {
            foreach (SimEvent e in Run(simulation, TicksPerYear))
            {
                deaths[e.Type == SimEventType.VillagerDied ? e.B : 0]++;
            }

            counts[year] = simulation.Villagers.Store.Slots.Count;
        }

        output.WriteLine($"population by year: 13 -> {string.Join(", ", counts)}; deaths: starvation {deaths[1]}, cold {deaths[2]}, old age {deaths[3]}, illness {deaths[5]}");
        Assert.InRange(counts[4], 28, 48); // from Phase 10 an illness can take a few of the first settlers
    }

    [Fact]
    public void SavingMidPregnancyAndAcrossABirthContinuesExactly()
    {
        Simulation simulation = Larder();
        House(simulation, 20, 20);
        int family = simulation.Villagers.NewFamily();
        int wife = Person(simulation, 10, 10, Sex.Female, 20, family);
        int husband = Person(simulation, 11, 10, Sex.Male, 22, family);
        simulation.Villagers.Marry(wife, husband);
        for (int i = 0; i < TicksPerYear && !simulation.Villagers.IsExpecting(wife); i++)
        {
            simulation.Tick();
            simulation.Events.Clear();
        }

        Assert.True(simulation.Villagers.IsExpecting(wife));
        using var stream = new MemoryStream();
        SaveGame.Save(simulation, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        int before = simulation.Villagers.Store.Slots.Count;
        Run(simulation, TicksPerYear / 2);
        Run(loaded, TicksPerYear / 2);
        Assert.True(simulation.Villagers.Store.Slots.Count > before, "the baby should have been born");
        Assert.Equal(simulation.ComputeStateHash(), loaded.ComputeStateHash());
    }

    [Fact]
    public void ReplayReproducesCouplesBirthsAndAgeing()
    {
        // The easy start has 6 houses: couples have children; nobody gathers food, so some
        // starve in the second year, and the replay must reproduce all of it.
        Simulation original = Simulation.CreateNew(TestWorld.Data, TestWorld.Params(seed: 81, size: 128) with { DifficultyId = "easy" });
        List<SimEvent> events = Run(original, TicksPerYear * 2);
        Simulation replayed = Simulation.Replay(TestWorld.Data, original.Params, original.Commands.Log, original.Clock.Tick);
        Assert.Equal(original.ComputeStateHash(), replayed.ComputeStateHash());
        Assert.Contains(events, e => e.Type == SimEventType.VillagerBorn);
        Assert.Contains(events, e => e.Type == SimEventType.VillagerDied);
    }
}

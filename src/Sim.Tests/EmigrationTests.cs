using Emberfold.Sim.Data;
using Emberfold.Sim.Villagers;

namespace Emberfold.Sim.Tests;

/// <summary>Task 32.4: villagers unhappy for long enough leave (households whole, never below the floor); contentment draws nomads.</summary>
public class EmigrationTests
{
    private static EmigrationConfig Rules => TestWorld.Data.Config.Emigration;

    /// <summary>An easy-level village of <paramref name="families"/> couples with a child each, all well fed (the pantry cart), with no builders.</summary>
    private static (Simulation Simulation, List<int> Heads) Village(int families)
    {
        Simulation simulation = Scenario.Flat(size: 128);
        BuildingDef house = simulation.Data.Building("wooden_house");
        for (int h = 0; h < families; h++)
        {
            simulation.Buildings.Add(house, 10 + (h * 5), 40, house.Width, house.Height);
        }

        Scenario.NoBuilders(simulation);
        for (int b = 0; b < simulation.Buildings.Slots.HighWater; b++)
        {
            if (simulation.Buildings.Slots.IsAlive(b) && simulation.Buildings.DefOf(b).Id == GameData.SettlersCartId)
            {
                simulation.Buildings.Deposit(b, simulation.Data.Resource("firewood").Index, 3000); // a mild winter is still cold
            }
        }

        simulation.Villagers.SetEmigrationPercent(2500); // a certain thing each month, so the rules show in a short test
        var heads = new List<int>();
        for (int f = 0; f < families; f++)
        {
            int family = simulation.Villagers.NewFamily();
            int man = simulation.Villagers.Spawn(0, simulation.Grid.Index(20 + f, 20), simulation.Clock.Tick, family).Slot;
            int woman = simulation.Villagers.Spawn(1, simulation.Grid.Index(20 + f, 21), simulation.Clock.Tick, family).Slot;
            simulation.Villagers.SpawnPerson(2, simulation.Grid.Index(20 + f, 22), simulation.Clock.Tick, family, Sex.Male, 4);
            simulation.Villagers.Marry(woman, man);
            heads.Add(man);
        }

        return (simulation, heads);
    }

    private static int Left(Simulation simulation, int months)
    {
        int left = 0;
        for (int i = 0; i < months * simulation.Data.Config.Time.TicksPerMonth; i++)
        {
            simulation.Tick();
            foreach (SimEvent e in simulation.Events.Pending)
            {
                left += e.Type == SimEventType.VillagerLeft ? e.B : 0;
            }

            simulation.Events.Clear();
        }

        return left;
    }

    private static void Unhappy(Simulation simulation, IEnumerable<int> slots)
    {
        foreach (int slot in slots)
        {
            simulation.Villagers.Store.UnhappyDays[slot] = 100_000; // far beyond any recovery in the test
        }
    }

    [Fact]
    public void ADayBelowTheThresholdCountsAndAContentDayTakesSomeOff()
    {
        (Simulation simulation, List<int> heads) = Village(1);
        VillagerStore store = simulation.Villagers.Store;
        int adult = heads[0];
        store.Happiness[adult] = 0;
        simulation.Run(simulation.Data.Config.Time.TicksPerDay * 3);
        Assert.InRange(simulation.Villagers.UnhappyDaysOf(adult), 2, 3);

        // The child's count stays at zero: only grown-ups decide.
        int child = Enumerable.Range(0, store.Slots.HighWater).First(s => store.Slots.IsAlive(s) && simulation.Villagers.AgeOf(s) < simulation.Data.Config.Population.AdultAge);
        Assert.Equal(0, simulation.Villagers.UnhappyDaysOf(child));

        store.UnhappyDays[adult] = 10;
        store.Happiness[adult] = 100;
        simulation.Run(simulation.Data.Config.Time.TicksPerDay * 2);
        Assert.InRange(simulation.Villagers.UnhappyDaysOf(adult), 10 - (3 * Rules.RecoverPerDay), 10 - Rules.RecoverPerDay); // two to three of the daily steps have run
    }

    [Fact]
    public void AContentVillageLosesNobody()
    {
        (Simulation simulation, _) = Village(8);
        int people = simulation.Villagers.Store.Slots.Count;

        Assert.Equal(0, Left(simulation, 12));
        Assert.True(simulation.Villagers.Store.Slots.Count >= people, "nobody left (some babies came)");
    }

    [Fact]
    public void AnUnhappyHouseholdLeavesTogetherAndTheEventSaysHowMany()
    {
        (Simulation simulation, List<int> heads) = Village(8);
        VillagerStore store = simulation.Villagers.Store;
        int people = store.Slots.Count; // 24
        Unhappy(simulation, heads);
        var names = heads.ToDictionary(h => (store.FirstName[h] << 16) | store.FamilyName[h]);

        int size = 0;
        int named = -1;
        for (int i = 0; i < 24 * simulation.Data.Config.Time.TicksPerMonth && size == 0; i++)
        {
            simulation.Tick();
            foreach (SimEvent e in simulation.Events.Pending)
            {
                if (e.Type == SimEventType.VillagerLeft)
                {
                    size = e.B;
                    named = e.A;
                }
            }

            simulation.Events.Clear();
        }

        Assert.Equal(3, size); // the couple and their child
        Assert.True(names.TryGetValue(named, out int leaver), "the event names one of the household heads");
        Assert.False(store.Slots.IsAlive(leaver));
        Assert.Equal(people - 3, store.Slots.Count);
    }

    [Fact]
    public void NeverBelowTheFloorAndNeverTooManyAtOnce()
    {
        // Twelve people and everyone unhappy: a household can only go when the rest stays at or above the floor,
        // so with a few babies born in the meantime at most the surplus leaves.
        (Simulation small, List<int> smallHeads) = Village(4);
        Assert.Equal(Rules.MinPopulation, small.Villagers.Store.Slots.Count);
        Unhappy(small, smallHeads);
        for (int i = 0; i < 24 * small.Data.Config.Time.TicksPerMonth; i++)
        {
            small.Tick();
            small.Events.Clear();
            Assert.True(small.Villagers.Store.Slots.Count >= Rules.MinPopulation, $"{small.Villagers.Store.Slots.Count} people at tick {i}");
        }

        // Forty-two people all unhappy: it empties down to the floor, and never faster than the monthly cap.
        (Simulation large, List<int> heads) = Village(14);
        int people = large.Villagers.Store.Slots.Count;
        Unhappy(large, heads);
        int cap = Math.Max(1, people * Rules.MaxMonthlyPercent / 100);
        int mostInAMonth = 0;
        for (int month = 0; month < 36; month++)
        {
            int left = Left(large, 1);
            mostInAMonth = Math.Max(mostInAMonth, left);
            Assert.True(left <= Math.Max(cap, 3), $"month {month}: {left} left, the cap is {cap}");
        }

        Assert.True(mostInAMonth > 0, "some households do leave");
        Assert.True(large.Villagers.Store.Slots.Count >= Rules.MinPopulation, $"{large.Villagers.Store.Slots.Count} people left");
        Assert.True(large.Villagers.Store.Slots.Count < people, "the village shrank");
    }

    [Fact]
    public void TheLevelScalesTheChance()
    {
        DifficultyDef[] levels = TestWorld.Data.Difficulties.ToArray();
        int easy = levels.First(l => l.Id == "easy").EmigrationPercent;
        int medium = levels.First(l => l.Id == "medium").EmigrationPercent;
        int hard = levels.First(l => l.Id == "hard").EmigrationPercent;
        Assert.True(easy < medium && medium < hard, $"{easy} {medium} {hard}");
    }

    [Fact]
    public void AContentVillageDrawsNomadsSoonerAndAMiserableOneLater()
    {
        Simulation simulation = Scenario.Flat(size: 64);
        EmigrationConfig c = simulation.Data.Config.Emigration;
        Assert.Equal(c.NomadsHappyPercent, simulation.Nomads.WaitPercent(100));
        Assert.Equal(c.NomadsHappyPercent, simulation.Nomads.WaitPercent(c.NomadsHappyAt));
        Assert.Equal(c.NomadsSadPercent, simulation.Nomads.WaitPercent(0));
        Assert.Equal(c.NomadsSadPercent, simulation.Nomads.WaitPercent(c.NomadsSadAt));
        int middle = (c.NomadsHappyAt + c.NomadsSadAt) / 2;
        Assert.InRange(simulation.Nomads.WaitPercent(middle), c.NomadsHappyPercent + 1, c.NomadsSadPercent - 1);
        Assert.True(simulation.Nomads.WaitPercent(70) > simulation.Nomads.WaitPercent(80));
    }

    [Fact]
    public void TheCountsAndTheDeparturesSaveLoadAndStayInStep()
    {
        Simulation original = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new World.MapGenParams(9, 128, 128), "fair", "hard"));
        var bot = new ReferenceBot();
        for (int i = 0; i < original.Clock.TicksPerYear * 2; i++)
        {
            bot.Update(original);
            original.Tick();
            original.Events.Clear();
        }

        // Real counts in the state: some past the grace, some not.
        VillagerStore store = original.Villagers.Store;
        int marked = 0;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            if (store.Slots.IsAlive(slot) && slot % 3 == 0)
            {
                store.UnhappyDays[slot] = slot % 2 == 0 ? Rules.GraceDays + 5 : Rules.GraceDays / 2;
                marked++;
            }
        }

        Assert.True(marked > 4);
        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            Assert.Equal(store.UnhappyDays[slot], loaded.Villagers.Store.UnhappyDays[slot]);
        }

        // Both run on with nobody giving orders: the same households leave, and the games stay identical.
        int leftOriginal = 0, leftLoaded = 0;
        for (int i = 0; i < original.Clock.TicksPerYear / 2; i++)
        {
            original.Tick();
            loaded.Tick();
            foreach (SimEvent e in original.Events.Pending)
            {
                leftOriginal += e.Type == SimEventType.VillagerLeft ? e.B : 0;
            }

            foreach (SimEvent e in loaded.Events.Pending)
            {
                leftLoaded += e.Type == SimEventType.VillagerLeft ? e.B : 0;
            }

            original.Events.Clear();
            loaded.Events.Clear();
        }

        Assert.Equal(leftOriginal, leftLoaded);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
    }

    [Fact]
    public void AnOldSaveStartsWithNobodyUnhappy()
    {
        using FileStream stream = File.OpenRead(Path.Combine(CompatibilityTests.SavesDirectory(), "v38.b2save"));
        Simulation simulation = SaveGame.Load(stream, TestWorld.Data);
        VillagerStore store = simulation.Villagers.Store;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            Assert.Equal(0, store.UnhappyDays[slot]);
        }
    }
}

using Banished2.Sim.Climate;
using Banished2.Sim.Time;
using Banished2.Sim.World;

namespace Banished2.Sim.Tests;

public class DeterminismTests
{
    [Fact]
    public void TwoRunsWithTheSameSeedStayIdentical()
    {
        Simulation first = TestWorld.NewSimulation(seed: 11);
        Simulation second = TestWorld.NewSimulation(seed: 11);
        int halfYear = first.Clock.TicksPerYear / 2;

        for (int step = 0; step < 4; step++)
        {
            first.Run(halfYear);
            second.Run(halfYear);
            Assert.Equal(first.ComputeStateHash(), second.ComputeStateHash());
        }
    }

    [Fact]
    public void DifferentSeedsDiverge()
    {
        Simulation first = TestWorld.NewSimulation(seed: 11);
        Simulation second = TestWorld.NewSimulation(seed: 12);

        Assert.NotEqual(first.ComputeStateHash(), second.ComputeStateHash());
    }

    [Fact]
    public void CommandsAreAppliedOnTheNextTickAndStayDeterministic()
    {
        Simulation first = TestWorld.NewSimulation(seed: 3);
        Simulation second = TestWorld.NewSimulation(seed: 3);
        int treesBefore = first.Grid.CountTrees();
        Assert.True(treesBefore > 0);

        foreach (Simulation simulation in new[] { first, second })
        {
            simulation.Run(50);
            simulation.Commands.Enqueue(new ClearFeaturesCommand(0, 0, 63, 127));
            Assert.Equal(treesBefore, simulation.Grid.CountTrees());
            simulation.Run(50);
        }

        Assert.True(first.Grid.CountTrees() < treesBefore);
        Assert.Equal(FeatureKind.None, first.Grid.FeatureAt(10, 10));
        Assert.Equal(first.ComputeStateHash(), second.ComputeStateHash());
    }
}

public class SaveGameTests
{
    [Fact]
    public void LoadedGameContinuesExactlyLikeTheOriginal()
    {
        Simulation original = TestWorld.NewSimulation(seed: 21);
        original.Run(original.Clock.TicksPerYear / 3);

        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);

        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
        Assert.Equal(original.Clock.Tick, loaded.Clock.Tick);
        Assert.Equal(original.Params, loaded.Params);

        original.Run(original.Clock.TicksPerYear);
        loaded.Run(loaded.Clock.TicksPerYear);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
    }

    [Fact]
    public void CorruptedFilesAreRejected()
    {
        Simulation simulation = TestWorld.NewSimulation(seed: 22);
        using var stream = new MemoryStream();
        SaveGame.Save(simulation, stream);

        byte[] bytes = stream.ToArray();
        bytes[9] ^= 0xFF; // inside the stored state hash
        Assert.Throws<InvalidDataException>(() => SaveGame.Load(new MemoryStream(bytes), TestWorld.Data));

        byte[] notASave = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16];
        Assert.Throws<InvalidDataException>(() => SaveGame.Load(new MemoryStream(notASave), TestWorld.Data));
    }
}

public class ClimateTests
{
    [Fact]
    public void WintersAreColderThanSummersAndBringSnow()
    {
        Simulation simulation = TestWorld.NewSimulation(seed: 31, size: 32);
        int ticksPerDay = TestWorld.Data.Config.Time.TicksPerDay;
        int days = simulation.Clock.TicksPerYear / ticksPerDay * 3;

        double summerSum = 0;
        double winterSum = 0;
        int summerDays = 0;
        int winterDays = 0;
        float deepestSnow = 0;
        float summerSnow = 0;

        for (int day = 0; day < days; day++)
        {
            simulation.Run(ticksPerDay);
            float temperature = simulation.Climate.TemperatureC;
            Assert.InRange(temperature, -45f, 45f);

            if (simulation.Clock.Season == Season.Summer)
            {
                summerSum += temperature;
                summerDays++;
                summerSnow = MathF.Max(summerSnow, simulation.Climate.SnowDepth);
            }
            else if (simulation.Clock.Season == Season.Winter)
            {
                winterSum += temperature;
                winterDays++;
                deepestSnow = MathF.Max(deepestSnow, simulation.Climate.SnowDepth);
            }
        }

        Assert.True(summerSum / summerDays > 15);
        Assert.True(winterSum / winterDays < 2);
        Assert.True(deepestSnow > 0.2f, "Winter should accumulate snow.");
        Assert.Equal(0f, summerSnow);
    }

    [Fact]
    public void HarshClimateIsColderThanMild()
    {
        static double MeanWinter(string climate)
        {
            Simulation simulation = TestWorld.NewSimulation(seed: 5, size: 32, climate: climate);
            int ticksPerDay = TestWorld.Data.Config.Time.TicksPerDay;
            double sum = 0;
            int count = 0;
            for (int day = 0; day < 360 * 4; day++)
            {
                simulation.Run(ticksPerDay);
                if (simulation.Clock.Season == Season.Winter)
                {
                    sum += simulation.Climate.TemperatureC;
                    count++;
                }
            }

            return sum / count;
        }

        Assert.True(MeanWinter("harsh") < MeanWinter("mild") - 5);
    }

    [Fact]
    public void YearsHaveDifferentPersonalities()
    {
        Simulation simulation = TestWorld.NewSimulation(seed: 77, size: 32);
        var winters = new HashSet<WinterSeverity>();
        for (int year = 0; year < 30; year++)
        {
            winters.Add(simulation.Climate.Winter);
            simulation.Run(simulation.Clock.TicksPerYear);
        }

        Assert.True(winters.Count >= 2);
    }
}

public class EcologyTests
{
    [Fact]
    public void ForestIsStableOverADecade()
    {
        Simulation simulation = TestWorld.NewSimulation(seed: 41);
        int before = simulation.Grid.CountTrees();
        Assert.True(before > 200);

        simulation.Run(simulation.Clock.TicksPerYear * 10);
        int after = simulation.Grid.CountTrees();

        // Alive (it changes) but neither collapsing nor swallowing the map.
        Assert.NotEqual(before, after);
        Assert.InRange(after, before * 0.7, before * 2.2);
    }

    [Fact]
    public void ClearedLandIsRecolonisedFromTheEdges()
    {
        Simulation simulation = TestWorld.NewSimulation(seed: 41);
        simulation.Commands.Enqueue(new ClearFeaturesCommand(0, 0, 63, 127));
        simulation.Run(1);
        int afterClearing = simulation.Grid.CountTrees();

        simulation.Run(simulation.Clock.TicksPerYear * 6);

        Assert.True(simulation.Grid.CountTrees() > afterClearing);
    }

    [Fact]
    public void NothingGrowsInWinter()
    {
        Simulation simulation = TestWorld.NewSimulation(seed: 43, climate: "harsh");
        int ticksPerMonth = TestWorld.Data.Config.Time.TicksPerMonth;

        simulation.Run(ticksPerMonth * 9); // start of winter
        Assert.Equal(Season.Winter, simulation.Clock.Season);

        byte[] growthBefore = [.. simulation.Grid.FeatureData];
        simulation.Run((ticksPerMonth * 3) - 1);
        Assert.Equal(Season.Winter, simulation.Clock.Season);

        Assert.Equal(growthBefore, simulation.Grid.FeatureData);
    }

    [Fact]
    public void EventsAreRaisedForNewMonthsAndYears()
    {
        Simulation simulation = TestWorld.NewSimulation(seed: 1, size: 32);
        simulation.Run(simulation.Clock.TicksPerYear);

        int months = 0;
        int years = 0;
        foreach (SimEvent simEvent in simulation.Events.Pending)
        {
            months += simEvent.Type == SimEventType.MonthStarted ? 1 : 0;
            years += simEvent.Type == SimEventType.YearStarted ? 1 : 0;
        }

        Assert.Equal(12, months);
        Assert.Equal(1, years);
        Assert.Equal(2, simulation.Clock.Year);

        simulation.Events.Clear();
        Assert.True(simulation.Events.Pending.IsEmpty);
    }
}

using Banished2.Sim.Statistics;

namespace Banished2.Sim.Tests;

public class StatisticsTests
{
    [Fact]
    public void ANewGameRecordsWhatTheSettlersBroughtAndThenEveryMonth()
    {
        Simulation simulation = TestWorld.NewSimulation(seed: 31);
        VillageStatistics stats = simulation.Statistics;
        Assert.Equal(1, stats.Count);
        Assert.Equal(simulation.Clock.Year * 12, stats.FirstMonth); // years count from 1
        Assert.Equal(simulation.Villagers.Store.Slots.Count, stats.Value(StatSeries.Population, 0));
        Assert.True(stats.Value(StatSeries.Food, 0) > 0, "the settlers bring food");
        Assert.True(stats.Value(StatSeries.Tools, 0) > 0, "the settlers bring tools");

        simulation.Run(simulation.Clock.TicksPerYear / 4); // three months
        Assert.Equal(4, stats.Count);
        Assert.Equal(simulation.Villagers.Store.Slots.Count, stats.Value(StatSeries.Population, 3));
    }

    [Fact]
    public void HistorySurvivesSavingAndLoadingAndStaysDeterministic()
    {
        Simulation original = TestWorld.NewSimulation(seed: 33);
        original.Run(original.Clock.TicksPerYear / 2);

        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);

        Assert.Equal(original.Statistics.Count, loaded.Statistics.Count);
        for (int i = 0; i < original.Statistics.Count; i++)
        {
            Assert.Equal(original.Statistics.Value(StatSeries.Food, i), loaded.Statistics.Value(StatSeries.Food, i));
        }

        original.Run(original.Clock.TicksPerYear / 3);
        loaded.Run(loaded.Clock.TicksPerYear / 3);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
        Assert.Equal(original.Statistics.Max(StatSeries.Population), loaded.Statistics.Max(StatSeries.Population));
    }

    [Fact]
    public void TheHistoryIsPartOfTheStateHash()
    {
        Simulation a = TestWorld.NewSimulation(seed: 35);
        Simulation b = TestWorld.NewSimulation(seed: 35);
        Assert.Equal(a.ComputeStateHash(), b.ComputeStateHash());

        b.Statistics.Record(99, 1, 60, 80, b.Buildings);
        Assert.NotEqual(a.ComputeStateHash(), b.ComputeStateHash());
    }

    [Fact]
    public void AfterOneHundredYearsTheOldestMonthsAreDropped()
    {
        Simulation simulation = TestWorld.NewSimulation(seed: 37);
        var stats = new VillageStatistics();
        for (int month = 0; month < VillageStatistics.Capacity + 5; month++)
        {
            stats.Record(month, month, 70, 90, simulation.Buildings);
        }

        Assert.Equal(VillageStatistics.Capacity, stats.Count);
        Assert.Equal(5, stats.FirstMonth);
        Assert.Equal(5, stats.Value(StatSeries.Population, 0));
        Assert.Equal(VillageStatistics.Capacity + 4, stats.Value(StatSeries.Population, VillageStatistics.Capacity - 1));
    }
}

/// <summary>Task 12.2: the history keeps the people by stage and the stock of every good.</summary>
public class TownRecordsTests
{
    [Fact]
    public void TheInventoryAndPeopleByStageAreRecordedAndSaved()
    {
        Simulation simulation = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new World.MapGenParams(4, 128, 128), "fair", "medium"));
        simulation.Run(simulation.Clock.TicksPerYear / 6);

        Statistics.VillageStatistics stats = simulation.Statistics;
        Assert.True(stats.Count >= 2);
        int last = stats.Count - 1;
        Assert.Equal(simulation.Data.Resources.Count, stats.StockKinds);
        int log = simulation.Data.Resource("log").Index;
        Assert.True(stats.Stock(log, 0) > 0, "the settlers' logs were counted");
        (int adults, int students, int children) = simulation.Villagers.CountByStage();
        int people = stats.Value(Statistics.StatSeries.Adults, last) + stats.Value(Statistics.StatSeries.Students, last) + stats.Value(Statistics.StatSeries.Children, last);
        Assert.Equal(stats.Value(Statistics.StatSeries.Population, last), people);
        Assert.True(stats.Value(Statistics.StatSeries.Children, last) > 0, "medium starts with children");
        _ = (adults, students, children);

        using var stream = new MemoryStream();
        SaveGame.Save(simulation, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Assert.Equal(stats.Stock(log, last), loaded.Statistics.Stock(log, last));
        Assert.Equal(stats.Value(Statistics.StatSeries.Children, last), loaded.Statistics.Value(Statistics.StatSeries.Children, last));
        Assert.Equal(simulation.ComputeStateHash(), loaded.ComputeStateHash());
    }
}

using Emberfold.Sim.World;
using Xunit.Abstractions;

namespace Emberfold.Sim.Tests;

public class EcosystemTests(ITestOutputHelper output)
{
    private const int TicksPerYear = 100 * 30 * 12;

    [Theory]
    [InlineData("mild")]
    [InlineData("fair")]
    [InlineData("harsh")]
    public void DeerNeitherExplodeNorDieOutInTenYears(string climate)
    {
        Simulation simulation = TestWorld.NewSimulation(seed: 71, size: 256, climate: climate);
        int start = simulation.Deer.Slots.Count;
        int lowest = start;
        int highest = start;
        for (int year = 0; year < 10; year++)
        {
            simulation.Run(TicksPerYear);
            simulation.Events.Clear();
            int count = simulation.Deer.Slots.Count;
            lowest = Math.Min(lowest, count);
            highest = Math.Max(highest, count);
        }

        output.WriteLine($"{climate}: start {start}, lowest {lowest}, highest {highest}, end {simulation.Deer.Slots.Count}, herds {simulation.Deer.HerdCount}");
        Assert.True(lowest >= start / 3, $"lowest {lowest} of {start}");
        Assert.True(highest <= simulation.Grid.CellCount / simulation.Data.Config.Deer.CellsPerDeerAtMost + simulation.Data.Config.Deer.MaxHerdSize * 4);
    }

    [Fact]
    public void ForestsStayInBalanceForTwentyYears()
    {
        Simulation simulation = TestWorld.NewSimulation(seed: 72, size: 256);
        int start = Trees(simulation.Grid);
        int[] counts = new int[20];
        for (int year = 0; year < 20; year++)
        {
            simulation.Run(TicksPerYear);
            simulation.Events.Clear();
            counts[year] = Trees(simulation.Grid);
        }

        output.WriteLine($"trees: {start} -> {string.Join(", ", counts)}");
        Assert.InRange(counts[19], start * 8 / 10, start * 16 / 10);

        // Settled: the last five years move little.
        Assert.InRange(counts[19], counts[14] * 9 / 10, counts[14] * 11 / 10);
    }

    private static int Trees(WorldGrid grid) => grid.CountFeature(FeatureKind.Conifer) + grid.CountFeature(FeatureKind.Broadleaf);
}

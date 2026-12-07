using Banished2.Sim.Data;
using Banished2.Sim.World;

namespace Banished2.Sim.Tests;

/// <summary>Task 18.5: how often disasters start is a rule of the difficulty level.</summary>
public class DisasterFrequencyTests
{
    /// <summary>Fires started in eight years among 256 wooden houses too far apart for a fire to spread.</summary>
    private static int Fires(int percent)
    {
        GameData data = TestWorld.Data;
        var grid = new WorldGrid(256, 256);
        Simulation simulation = Simulation.CreateEmpty(data, grid, disasters: true, frequencyPercent: percent);
        BuildingDef house = data.Building("wooden_house");
        for (int x = 2; x < 250; x += 16)
        {
            for (int y = 2; y < 250; y += 16)
            {
                simulation.Buildings.Add(house, x, y, house.Width, house.Height);
            }
        }

        int fires = 0;
        for (int i = 0; i < simulation.Clock.TicksPerYear * 8; i++)
        {
            simulation.Tick();
            foreach (SimEvent e in simulation.Events.Pending)
            {
                fires += e.Type == SimEventType.FireStarted ? 1 : 0;
            }

            simulation.Events.Clear();
        }

        return fires;
    }

    [Fact]
    public void TheLevelsHaveTheFrequenciesTheUserChose()
    {
        Assert.Equal(
            [25, 50, 75],
            new[] { "easy", "medium", "hard" }.Select(level => TestWorld.Data.Difficulty(level).DisasterPercent));
    }

    [Fact]
    public void ALevelWithFewerDisastersHasFewerAndNoneAtZero()
    {
        int all = Fires(100);
        int half = Fires(50);

        Assert.True(all >= 10, $"fires at 100%: {all}");
        Assert.True(half > 0 && half < all * 3 / 4, $"fires at 50%: {half}, at 100%: {all}");
        Assert.Equal(0, Fires(0));
    }
}

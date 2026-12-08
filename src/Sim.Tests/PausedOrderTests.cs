using Banished2.Sim.Villagers;

namespace Banished2.Sim.Tests;

/// <summary>Task 21.2: orders given while the game is paused take effect at once, and replay the same.</summary>
public class PausedOrderTests
{
    [Fact]
    public void AnOrderGivenWhilePausedTakesEffectWithoutTimePassing()
    {
        Simulation simulation = TestWorld.NewSimulation(seed: 63);
        simulation.Run(100);

        simulation.Commands.Enqueue(new SetProfessionCommand(Profession.Builder, 3));
        simulation.ApplyCommands();

        Assert.Equal(100, simulation.Clock.Tick);
        Assert.Equal(3, simulation.Villagers.ProfessionTarget(Profession.Builder));
    }

    [Fact]
    public void OrdersGivenWhilePausedReplayTheSame()
    {
        Simulation original = TestWorld.NewSimulation(seed: 63);
        original.Run(100);
        original.Commands.Enqueue(new SetProfessionCommand(Profession.Builder, 3));
        original.ApplyCommands();
        original.Commands.Enqueue(new SetProductionLimitCommand(0, 200));
        original.ApplyCommands();
        Simulation atThePause = Simulation.Replay(TestWorld.Data, original.Params, original.Commands.Log, original.Clock.Tick);
        Assert.Equal(original.ComputeStateHash(), atThePause.ComputeStateHash());

        original.Run(500);
        Simulation later = Simulation.Replay(TestWorld.Data, original.Params, original.Commands.Log, original.Clock.Tick);
        Assert.Equal(original.ComputeStateHash(), later.ComputeStateHash());
    }
}

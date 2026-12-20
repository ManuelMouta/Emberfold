using Emberfold.Sim.Villagers;

namespace Emberfold.Sim.Tests;

/// <summary>Task 32.1: a village with nobody left is lost, and its legacy is counted.</summary>
public class VillageEndTests
{
    private static Simulation Lost(string difficulty = "hard", ulong seed = 2)
    {
        Simulation simulation = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new World.MapGenParams(seed, 128, 128), "fair", difficulty));
        for (int i = 0; i < simulation.Clock.TicksPerYear * 4 && !simulation.End.Ended; i++)
        {
            simulation.Tick();
            simulation.Events.Clear();
        }

        return simulation;
    }

    [Fact]
    public void AVillageLeftAloneIsLostAndSaysWhatKilledTheLast()
    {
        Simulation simulation = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new World.MapGenParams(2, 128, 128), "fair", "hard"));
        int ended = 0;
        int endScore = -1;
        int endCause = -1;
        for (int i = 0; i < simulation.Clock.TicksPerYear * 4 && ended == 0; i++)
        {
            simulation.Tick();
            foreach (SimEvent e in simulation.Events.Pending)
            {
                if (e.Type == SimEventType.VillageEnded)
                {
                    ended++;
                    endCause = e.A;
                    endScore = e.B;
                }
            }

            simulation.Events.Clear();
        }

        Assert.Equal(1, ended);
        Assert.True(simulation.End.Ended);
        Assert.Equal(0, simulation.Villagers.Store.Slots.Count);
        Assert.Equal((int)DeathCause.Starvation, endCause); // on Hard, with no food production, hunger comes before cold
        Assert.Equal(simulation.End.Legacy.Total, endScore);
        Assert.True(simulation.End.PeakPopulation >= 10);
        Assert.Equal(simulation.End.EndedAt, simulation.Clock.Tick);

        // The end is announced once and never undone.
        long endedAt = simulation.End.EndedAt;
        for (int i = 0; i < 2000; i++)
        {
            simulation.Tick();
        }

        Assert.Equal(endedAt, simulation.End.EndedAt);
        Assert.DoesNotContain(simulation.Events.Pending.ToArray(), e => e.Type == SimEventType.VillageEnded);
    }

    [Fact]
    public void TheLegacyAddsUpPeopleYearsAchievementsAndStock()
    {
        Simulation simulation = Lost();
        Assert.True(simulation.End.Ended);
        Data.LegacyConfig weights = simulation.Data.Config.Legacy;
        Progress.LegacyBreakdown legacy = simulation.End.Legacy;

        Assert.Equal(simulation.End.PeakPopulation * weights.PerPerson, legacy.Population);
        Assert.Equal((int)(simulation.End.EndedAt / simulation.Clock.TicksPerYear) * weights.PerYear, legacy.Years);
        Assert.Equal(legacy.Population + legacy.Years + legacy.Achievements + legacy.Stock, legacy.Total);

        // The stock is what the finished buildings hold, at the merchants' values.
        long worth = 0;
        for (int slot = 0; slot < simulation.Buildings.Slots.HighWater; slot++)
        {
            if (simulation.Buildings.Slots.IsAlive(slot) && simulation.Buildings.IsComplete(slot))
            {
                for (int r = 0; r < simulation.Data.Resources.Count; r++)
                {
                    worth += (long)simulation.Buildings.AmountOf(slot, r) * simulation.Data.Resources[r].TradeValue;
                }
            }
        }

        // What the village holds a moment later can differ by what the dead left behind: the score is frozen at the end.
        Assert.Equal((int)(worth / weights.StockValuePerPoint), simulation.End.Score(simulation, 0).Stock);
        Assert.True(legacy.Stock > 0, "a village keeps its stock when its people are gone");
    }

    [Fact]
    public void AWorldWithNobodyEverOnItIsNotLost()
    {
        Simulation simulation = Simulation.CreateEmpty(TestWorld.Data, new World.WorldGrid(64, 64));
        simulation.Run(3000);

        Assert.False(simulation.End.Ended);
    }

    [Fact]
    public void ALivingVillageIsNotLost()
    {
        Simulation simulation = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new World.MapGenParams(7, 128, 128), "fair", "easy"));
        var bot = new ReferenceBot();
        for (int i = 0; i < simulation.Clock.TicksPerYear; i++)
        {
            bot.Update(simulation);
            simulation.Tick();
            simulation.Events.Clear();
        }

        Assert.False(simulation.End.Ended);
        Assert.True(simulation.End.PeakPopulation >= simulation.Villagers.Store.Slots.Count);
    }

    [Fact]
    public void TheEndSavesLoadsAndStaysInStepWhenWatchedOn()
    {
        Simulation original = Lost();
        Assert.True(original.End.Ended);

        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);

        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
        Assert.True(loaded.End.Ended);
        Assert.Equal(original.End.EndedAt, loaded.End.EndedAt);
        Assert.Equal(original.End.Legacy, loaded.End.Legacy);
        Assert.Equal(original.End.LastDeathCause, loaded.End.LastDeathCause);

        for (int i = 0; i < original.Clock.TicksPerYear; i++)
        {
            original.Tick();
            loaded.Tick();
        }

        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());

        // Replaying from the start reaches the same end.
        Simulation replayed = Simulation.Replay(TestWorld.Data, original.Params, original.Commands.Log, original.Clock.Tick);
        Assert.Equal(original.ComputeStateHash(), replayed.ComputeStateHash());
    }

    [Fact]
    public void AGameSavedBeforeTheEndTakesItsPeakFromWhoIsThere()
    {
        using FileStream stream = File.OpenRead(Path.Combine(CompatibilityTests.SavesDirectory(), "v37.b2save"));
        Simulation simulation = SaveGame.Load(stream, TestWorld.Data);

        Assert.False(simulation.End.Ended);
        Assert.Equal(simulation.Villagers.Store.Slots.Count, simulation.End.PeakPopulation);
    }
}

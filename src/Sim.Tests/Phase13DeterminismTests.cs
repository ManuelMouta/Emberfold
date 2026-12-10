namespace Emberfold.Sim.Tests;

/// <summary>
/// The state added in Phase 13 (the disasters option, fires being fought,
/// a tornado on its way, blighted fields and sick pastures) saved and loaded
/// with real values, and the game replayed from its saved log.
/// </summary>
public class Phase13DeterminismTests
{
    [Fact]
    public void AVillageInTroubleSavesLoadsAndReplaysExactly()
    {
        Simulation original = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new World.MapGenParams(5, 256, 256), "fair", "medium", "Teste", Disasters: true));
        var bot = new ReferenceBot();
        int fires = 0;
        for (int i = 0; i < original.Clock.TicksPerYear * 5; i++)
        {
            bot.Update(original);
            original.Tick();
            foreach (SimEvent e in original.Events.Pending)
            {
                fires += e.Type == SimEventType.FireStarted ? 1 : 0;
            }

            original.Events.Clear();
        }

        Assert.True(fires > 0, "fires in the years after the grace years");

        // The saved log replays to the same game.
        Simulation replayed = Simulation.Replay(TestWorld.Data, original.Params, original.Commands.Log, original.Clock.Tick);
        Assert.Equal(original.ComputeStateHash(), replayed.ComputeStateHash());

        // Everything at once before saving: a house on fire, a tornado coming, a blighted field, a sick pasture.
        int house = -1;
        int field = -1;
        int pasture = -1;
        for (int b = 0; b < original.Buildings.Slots.HighWater; b++)
        {
            if (!original.Buildings.Slots.IsAlive(b) || !original.Buildings.IsComplete(b))
            {
                continue;
            }

            Data.BuildingDef def = original.Buildings.DefOf(b);
            house = house < 0 && def.FireChance > 0 ? b : house;
            field = field < 0 && def.IsField ? b : field;
            pasture = pasture < 0 && def.IsPasture && original.Buildings.AnimalsIn(b) > 0 ? b : pasture;
        }

        Assert.True(original.Fire.Ignite(house, original.Clock.Tick, original.Events) || original.Fire.IsBurning(house));
        original.Tornado.Start(0, 0, 1, 1, original.Clock.Tick, original.Events);
        original.Blight.Infest(field, original.Clock.Tick, original.Events);
        if (pasture >= 0)
        {
            original.Blight.Sicken(pasture, original.Clock.Tick, original.Events);
        }

        original.Run(100);
        Assert.True(original.Fire.Count > 0 || original.Fire.BurningTrees > 0 || original.Tornado.Active);

        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Assert.True(loaded.Params.Disasters);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());

        for (int i = 0; i < original.Clock.TicksPerYear / 2; i++)
        {
            original.Tick();
            loaded.Tick();
        }

        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
    }
}

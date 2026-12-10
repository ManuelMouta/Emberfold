using Emberfold.Sim.Buildings;

namespace Emberfold.Sim.Tests;

/// <summary>
/// The state added in Phase 8 (crops per field, orchards, herds, fish, diet,
/// seeds and saplings) saved and loaded with real values, and the ChooseCrop
/// command replayed from a saved log.
/// </summary>
public class Phase8DeterminismTests
{
    [Fact]
    public void AFarmingVillageSavesLoadsAndReplaysExactly()
    {
        // Easy: every seed, sapling and kind of livestock from the start.
        Simulation original = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new World.MapGenParams(2, 256, 256), "fair", "easy"));
        var bot = new ReferenceBot();
        for (int i = 0; i < original.Clock.TicksPerYear * 5 / 2; i++)
        {
            bot.Update(original);
            original.Tick();
            original.Events.Clear();
        }

        BuildingStore buildings = original.Buildings;
        bool orchard = false;
        bool herd = false;
        var crops = new HashSet<int>();
        for (int b = 0; b < buildings.Slots.HighWater; b++)
        {
            if (!buildings.Slots.IsAlive(b))
            {
                continue;
            }

            orchard |= buildings.DefOf(b).IsOrchard && buildings.CropPlanted(b) > 0;
            herd |= buildings.DefOf(b).IsPasture && buildings.AnimalsIn(b) > 0;
            if (buildings.DefOf(b).IsField)
            {
                crops.Add(buildings.NextCropOf(b));
            }
        }

        Assert.True(orchard, "an orchard with trees");
        Assert.True(herd, "a pasture with animals");
        Assert.True(crops.Count >= 2, $"fields of {crops.Count} crops");
        Assert.Contains(original.Commands.Log, logged => logged.Command is ChooseCropCommand);

        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());

        // The saved log (ChooseCrop written and read back) replays to the same game.
        Simulation replayed = Simulation.Replay(TestWorld.Data, loaded.Params, loaded.Commands.Log, loaded.Clock.Tick);
        Assert.Equal(original.ComputeStateHash(), replayed.ComputeStateHash());

        original.Run(original.Clock.TicksPerYear);
        loaded.Run(loaded.Clock.TicksPerYear);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
    }

    [Fact]
    public void ADamagedOldSaveIsRejectedOrStillLoadsSafely()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "saves", "v12.b2save");
        byte[] bytes = File.ReadAllBytes(path);
        bytes[bytes.Length / 2] ^= 0x5A; // one byte in the middle of the compressed body

        // Older versions are not hash-checked; zlib's checksum should still catch the damage.
        Assert.ThrowsAny<Exception>(() => SaveGame.Load(new MemoryStream(bytes), TestWorld.Data));
    }
}

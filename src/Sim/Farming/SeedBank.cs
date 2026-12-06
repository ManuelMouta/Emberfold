using Banished2.Sim.Core;
using Banished2.Sim.Data;

namespace Banished2.Sim.Farming;

/// <summary>
/// The crops the village can sow (task 8.1). As in the original, seeds are
/// never used up: knowing a crop is enough. A start brings the seeds of its
/// difficulty; gatherers turn up seeds of the others now and then.
/// </summary>
public sealed class SeedBank
{
    private ulong _crops = 1; // wheat, the first crop, is always known

    public bool Knows(int crop) => (_crops & (1UL << crop)) != 0;

    /// <summary>How many crops the village knows.</summary>
    public int Count => System.Numerics.BitOperations.PopCount(_crops);

    internal void Learn(int crop) => _crops |= 1UL << crop;

    /// <summary>The seeds a difficulty starts with (wheat always).</summary>
    internal void StartWith(FarmingConfig farming, DifficultyDef difficulty)
    {
        _crops = 1;
        foreach (string seed in difficulty.Seeds)
        {
            int crop = farming.CropIndexOf(seed);
            if (crop >= 0)
            {
                Learn(crop);
            }
        }
    }

    /// <summary>
    /// A crop the village does not know yet, chosen with <paramref name="roll"/>
    /// (any number); -1 when every crop is known.
    /// </summary>
    internal int Unknown(int cropCount, uint roll)
    {
        int unknown = cropCount - Count;
        if (unknown <= 0)
        {
            return -1;
        }

        int pick = (int)(roll % (uint)unknown);
        for (int crop = 0; crop < cropCount; crop++)
        {
            if (!Knows(crop) && pick-- == 0)
            {
                return crop;
            }
        }

        return -1;
    }

    internal void Write(BinaryWriter writer) => writer.Write(_crops);

    internal void Read(BinaryReader reader) => _crops = reader.ReadUInt64() | 1;

    internal void AddTo(ref StateHasher hasher) => hasher.Add(_crops);
}

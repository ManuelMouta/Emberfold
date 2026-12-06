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
    private ulong _trees;
    private ulong _animals;

    public bool Knows(int crop) => (_crops & (1UL << crop)) != 0;

    /// <summary>How many crops the village knows.</summary>
    public int Count => System.Numerics.BitOperations.PopCount(_crops);

    internal void Learn(int crop) => _crops |= 1UL << crop;

    /// <summary>Whether the village has saplings of an orchard tree (task 8.2).</summary>
    public bool KnowsTree(int tree) => (_trees & (1UL << tree)) != 0;

    public int TreeCount => System.Numerics.BitOperations.PopCount(_trees);

    internal void LearnTree(int tree) => _trees |= 1UL << tree;

    /// <summary>Whether the village has livestock of a kind (task 8.4).</summary>
    public bool KnowsAnimal(int animal) => (_animals & (1UL << animal)) != 0;

    public int AnimalCount => System.Numerics.BitOperations.PopCount(_animals);

    internal void LearnAnimal(int animal) => _animals |= 1UL << animal;

    /// <summary>A kind of livestock the village lacks, chosen with <paramref name="roll"/>; -1 when it has all.</summary>
    internal int UnknownAnimal(int animalCount, uint roll)
    {
        int unknown = animalCount - AnimalCount;
        if (unknown <= 0)
        {
            return -1;
        }

        int pick = (int)(roll % (uint)unknown);
        for (int animal = 0; animal < animalCount; animal++)
        {
            if (!KnowsAnimal(animal) && pick-- == 0)
            {
                return animal;
            }
        }

        return -1;
    }

    /// <summary>A tree the village has no saplings of, chosen with <paramref name="roll"/>; -1 when it has all.</summary>
    internal int UnknownTree(int treeCount, uint roll)
    {
        int unknown = treeCount - TreeCount;
        if (unknown <= 0)
        {
            return -1;
        }

        int pick = (int)(roll % (uint)unknown);
        for (int tree = 0; tree < treeCount; tree++)
        {
            if (!KnowsTree(tree) && pick-- == 0)
            {
                return tree;
            }
        }

        return -1;
    }

    /// <summary>The seeds a difficulty starts with (wheat always).</summary>
    internal void StartWith(SimConfig config, DifficultyDef difficulty)
    {
        FarmingConfig farming = config.Farming;
        _crops = 1;
        StartTreesWith(config, difficulty);
        StartAnimalsWith(config, difficulty);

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

    /// <summary>The saplings a difficulty starts with (also for saves from before orchards).</summary>
    internal void StartTreesWith(SimConfig config, DifficultyDef difficulty)
    {
        _trees = 0;
        foreach (string sapling in difficulty.Saplings)
        {
            int tree = config.Orchard.TreeIndexOf(sapling);
            if (tree >= 0)
            {
                LearnTree(tree);
            }
        }
    }

    /// <summary>The livestock a difficulty starts with (also for saves from before pastures).</summary>
    internal void StartAnimalsWith(SimConfig config, DifficultyDef difficulty)
    {
        _animals = 0;
        foreach (string id in difficulty.Livestock)
        {
            int animal = config.Livestock.AnimalIndexOf(id);
            if (animal >= 0)
            {
                LearnAnimal(animal);
            }
        }
    }

    internal void Write(BinaryWriter writer)
    {
        writer.Write(_crops);
        writer.Write(_trees);
        writer.Write(_animals);
    }

    internal void Read(BinaryReader reader)
    {
        _crops = reader.ReadUInt64() | 1;
        _trees = SaveFormat.Version >= 12 ? reader.ReadUInt64() : 0;
        _animals = SaveFormat.Version >= 13 ? reader.ReadUInt64() : 0;
    }

    internal void AddTo(ref StateHasher hasher)
    {
        hasher.Add(_crops);
        hasher.Add(_trees);
        hasher.Add(_animals);
    }
}

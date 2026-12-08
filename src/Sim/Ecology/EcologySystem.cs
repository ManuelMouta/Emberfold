using Banished2.Sim.Core;
using Banished2.Sim.Data;
using Banished2.Sim.Tasks;
using Banished2.Sim.Time;
using Banished2.Sim.World;

namespace Banished2.Sim.Ecology;

/// <summary>
/// The living landscape: trees grow, spread seeds and die of old age; berry
/// bushes regrow. It never looks at the whole map in one step. Each tick it
/// updates a few chunks in rotation, so the cost per tick stays constant
/// (about a thousand cells) no matter how large the map is.
/// </summary>
public sealed class EcologySystem
{
    private readonly EcologyConfig _config;
    private Rng _rng;
    private int _cursor;
    private int _accumulator;
    private int[] _chunkCapacity = [];
    private bool _canSeed;

    public EcologySystem(EcologyConfig config, ulong worldSeed)
    {
        _config = config;
        _rng = Rng.ForStream(worldSeed, RngStream.Ecology);
    }

    /// <summary>Building occupancy per cell (non-zero = covered); nothing takes root there.</summary>
    public int[]? Occupancy { get; set; }

    /// <summary>Gather marks, to drop the one on a tree that dies. Set by the simulation.</summary>
    internal TaskBoard? GatherMarks { get; set; }

    /// <summary>
    /// How many trees each chunk can hold: what the map started with plus some
    /// headroom. Seeds only take root below it, so cleared land regrows but the
    /// forest does not slowly cover every meadow. Set once, after generating the map.
    /// </summary>
    public void SetCapacityFromMap(WorldGrid grid)
    {
        _chunkCapacity = new int[grid.ChunkCount];
        for (int chunk = 0; chunk < grid.ChunkCount; chunk++)
        {
            int trees = CountTrees(grid, chunk);
            _chunkCapacity[chunk] = trees + Math.Max(_config.ChunkTreeHeadroomMin, trees * _config.ChunkTreeHeadroomPercent / 100);
        }
    }

    public int ChunkCapacity(int chunk) => _chunkCapacity.Length > chunk ? _chunkCapacity[chunk] : int.MaxValue;

    private static int CountTrees(WorldGrid grid, int chunk)
    {
        int originX = chunk % grid.ChunksX * WorldGrid.ChunkSize;
        int originY = chunk / grid.ChunksX * WorldGrid.ChunkSize;
        int trees = 0;
        for (int cy = 0; cy < WorldGrid.ChunkSize; cy++)
        {
            int row = (originY + cy) * grid.Width;
            for (int cx = 0; cx < WorldGrid.ChunkSize; cx++)
            {
                trees += Features.IsTree((FeatureKind)grid.Feature[row + originX + cx]) ? 1 : 0;
            }
        }

        return trees;
    }

    internal Progress.SkillTree? Tree { get; set; }

    public void Tick(WorldGrid grid, Season season, float temperatureC)
    {
        _accumulator += grid.ChunkCount;
        if (_accumulator < _config.CycleTicks)
        {
            return;
        }

        bool growing = season != Season.Winter && temperatureC >= _config.GrowthMinTemperatureC;
        while (_accumulator >= _config.CycleTicks)
        {
            _accumulator -= _config.CycleTicks;
            UpdateChunk(grid, _cursor, growing);
            _cursor = (_cursor + 1) % grid.ChunkCount;
        }
    }

    private void UpdateChunk(WorldGrid grid, int chunk, bool growing)
    {
        if (!growing)
        {
            return;
        }

        int originX = chunk % grid.ChunksX * WorldGrid.ChunkSize;
        int originY = chunk / grid.ChunksX * WorldGrid.ChunkSize;
        byte[] features = grid.Feature;
        byte[] data = grid.FeatureData;
        bool changed = false;
        _canSeed = CountTrees(grid, chunk) < ChunkCapacity(chunk);

        for (int cy = 0; cy < WorldGrid.ChunkSize; cy++)
        {
            int y = originY + cy;
            int row = y * grid.Width;
            for (int cx = 0; cx < WorldGrid.ChunkSize; cx++)
            {
                int x = originX + cx;
                int index = row + x;
                var kind = (FeatureKind)features[index];
                if (kind == FeatureKind.None)
                {
                    continue;
                }

                if (Features.IsTree(kind))
                {
                    changed |= UpdateTree(grid, x, y, index, kind);
                }
                else if (kind == FeatureKind.BerryBush
                    && data[index] < _config.BushMaxBerries
                    && _rng.Chance(_config.BushRegrowChance))
                {
                    data[index]++;
                }
            }
        }

        if (changed)
        {
            grid.FeatureVersion[chunk]++;
        }
    }

    /// <summary>Returns true when the tree changed in a way the renderer must show.</summary>
    private bool UpdateTree(WorldGrid grid, int x, int y, int index, FeatureKind kind)
    {
        byte[] data = grid.FeatureData;
        byte growth = data[index];
        bool mature = growth >= Features.MatureAt;
        bool changed = false;

        if (growth == byte.MaxValue)
        {
            if (_rng.Chance(_config.OldTreeDeathChance))
            {
                grid.Feature[index] = (byte)FeatureKind.None;
                data[index] = 0;
                GatherMarks?.RemoveAt(index); // nothing left to gather there
                return true;
            }
        }
        else if (_rng.Chance((mature ? _config.MatureTreeGrowthChance : _config.TreeGrowthChance) * (100 + (Tree?.Of(SkillEffect.TreeGrowth) ?? 0)) / 100f))
        {
            byte grown = (byte)(growth + 1);
            data[index] = grown;
            changed = Features.VisualStep(grown) != Features.VisualStep(growth);
        }

        if (mature && _canSeed && _rng.Chance(_config.TreeSeedChance))
        {
            int radius = _config.TreeSeedRadius;
            int targetX = x + _rng.NextInt(-radius, radius + 1);
            int targetY = y + _rng.NextInt(-radius, radius + 1);
            if (CanTakeRoot(grid, targetX, targetY))
            {
                // May land in a neighbouring chunk; SetFeature flags the right one.
                grid.SetFeature(targetX, targetY, kind, 1);
            }
        }

        return changed;
    }

    private bool CanTakeRoot(WorldGrid grid, int x, int y)
    {
        if (!grid.InBounds(x, y))
        {
            return false;
        }

        int index = grid.Index(x, y);
        if (grid.Terrain[index] != (byte)TerrainType.Grass
            || grid.Feature[index] != (byte)FeatureKind.None
            || grid.Road[index] != 0
            || (Occupancy is { } occupancy && occupancy[index] != 0))
        {
            return false;
        }

        int neighbours = 0;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if ((dx != 0 || dy != 0)
                    && grid.InBounds(x + dx, y + dy)
                    && Features.IsTree((FeatureKind)grid.Feature[grid.Index(x + dx, y + dy)]))
                {
                    neighbours++;
                }
            }
        }

        return neighbours < _config.MaxNeighbourTrees;
    }

    internal void Write(BinaryWriter writer)
    {
        _rng.Write(writer);
        writer.Write(_cursor);
        writer.Write(_accumulator);
        writer.Write(_chunkCapacity.Length);
        foreach (int capacity in _chunkCapacity)
        {
            writer.Write(capacity);
        }
    }

    internal void Read(BinaryReader reader)
    {
        _rng = Rng.Read(reader);
        _cursor = reader.ReadInt32();
        _accumulator = reader.ReadInt32();
        int chunks = reader.ReadInt32();
        if (chunks < 0 || chunks > 1 << 20)
        {
            throw new InvalidDataException("Corrupted ecology state.");
        }

        _chunkCapacity = new int[chunks];
        for (int i = 0; i < chunks; i++)
        {
            _chunkCapacity[i] = reader.ReadInt32();
        }
    }

    internal void AddTo(ref StateHasher hasher)
    {
        _rng.AddTo(ref hasher);
        hasher.Add(_cursor);
        hasher.Add(_accumulator);
        hasher.Add<int>(_chunkCapacity);
    }
}

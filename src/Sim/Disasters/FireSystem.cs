using Banished2.Sim.Buildings;
using Banished2.Sim.Core;
using Banished2.Sim.Data;
using Banished2.Sim.Entities;
using Banished2.Sim.Tasks;
using Banished2.Sim.World;

namespace Banished2.Sim.Disasters;

/// <summary>
/// Fires (task 13.1): they start by chance in some buildings, burn them down
/// unless villagers bring enough water, jump to buildings nearby and to the
/// forest, and run from tree to tree until they burn out or hit a limit.
/// </summary>
/// <remarks>
/// <para>
/// Burning buildings and trees are kept in small lists in the order they
/// caught fire, so every pass is deterministic and nothing costs anything
/// while nothing burns. Fighting the fire is the villagers' side
/// (<see cref="Villagers.VillagerSystem"/>): they ask here what burns and
/// where the water is, and bring buckets with <see cref="Douse"/>.
/// </para>
/// </remarks>
public sealed class FireSystem
{
    /// <summary>The difficulty's share of the base chance of starting (task 18.5); nothing here is saved.</summary>
    internal int FrequencyPercent { get; set; } = 100;

    private readonly GameData _data;
    private readonly WorldGrid _grid;
    private readonly BuildingStore _buildings;
    private readonly TaskBoard _tasks;
    private Rng _rng;

    private int _fireCount;
    private int[] _fireSlot = new int[8];
    private int[] _fireGeneration = new int[8];
    private int[] _fireProgress = new int[8];
    private int[] _fireWater = new int[8];

    private int _treeCount;
    private int[] _treeCell = new int[64];
    private int[] _treeLeft = new int[64];

    /// <summary>Trees burnt since the last time nothing was burning (the limit per fire).</summary>
    private int _treesBurnt;

    public FireSystem(GameData data, WorldGrid grid, BuildingStore buildings, TaskBoard tasks, bool enabled, ulong worldSeed)
    {
        _data = data;
        _grid = grid;
        _buildings = buildings;
        _tasks = tasks;
        Enabled = enabled;
        _rng = Rng.ForStream(worldSeed, RngStream.Disasters);
    }

    /// <summary>Destroys a burnt building (set by the simulation: the construction system's cleanup).</summary>
    internal Action<int, long>? Destroy { get; set; }

    /// <summary>Whether disasters are on for this game (chosen at the start).</summary>
    public bool Enabled { get; }

    private FireConfig Config => _data.Config.Fire;

    /// <summary>Buildings on fire now.</summary>
    public int Count => _fireCount;

    /// <summary>Trees on fire now.</summary>
    public int BurningTrees => _treeCount;

    /// <summary>Slot of the n-th burning building (in the order they caught fire).</summary>
    public int SlotAt(int index) => _fireSlot[index];

    /// <summary>The n-th burning tree's cell.</summary>
    public int TreeCellAt(int index) => _treeCell[index];

    /// <summary>How far a burning building has burnt, in percent.</summary>
    public int ProgressPercent(int index) =>
        _fireProgress[index] * 100 / Math.Max(1, BurnTicksOf(_fireSlot[index]));

    /// <summary>Buckets brought to the n-th fire so far.</summary>
    public int WaterAt(int index) => _fireWater[index];

    /// <summary>Index in the fire list of a building, or -1 when it is not burning.</summary>
    public int IndexOf(int slot)
    {
        for (int i = 0; i < _fireCount; i++)
        {
            if (_fireSlot[i] == slot && _buildings.Slots.IsAlive(new EntityId(slot, _fireGeneration[i])))
            {
                return i;
            }
        }

        return -1;
    }

    public bool IsBurning(int slot) => IndexOf(slot) >= 0;

    /// <summary>Daily: fires start by chance in buildings that can catch fire by themselves.</summary>
    internal Progress.SkillTree? Tree { get; set; }

    internal void UpdateDay(long tick, EventBuffer events)
    {
        if (!Enabled || tick < _data.Config.Disasters.GraceTicks(_data.Config.Time))
        {
            return;
        }

        for (int b = 0; b < _buildings.Slots.HighWater; b++)
        {
            if (!_buildings.Slots.IsAlive(b) || !_buildings.IsComplete(b))
            {
                continue;
            }

            int chance = _buildings.DefOf(b).FireChance;
            if (chance > 0 && _rng.NextInt(100_000) * 100L < (long)chance * FrequencyPercent && !IsBurning(b))
            {
                Ignite(b, tick, events);
            }
        }
    }

    /// <summary>Sets a finished, flammable building alight (also used by tests and the tour).</summary>
    internal bool Ignite(int slot, long tick, EventBuffer events)
    {
        if (!_buildings.Slots.IsAlive(slot) || !_buildings.IsComplete(slot) || _buildings.DefOf(slot).Flammability <= 0 || IsBurning(slot))
        {
            return false;
        }

        if (_fireCount == _fireSlot.Length)
        {
            int capacity = _fireCount * 2;
            Array.Resize(ref _fireSlot, capacity);
            Array.Resize(ref _fireGeneration, capacity);
            Array.Resize(ref _fireProgress, capacity);
            Array.Resize(ref _fireWater, capacity);
        }

        _fireSlot[_fireCount] = slot;
        _fireGeneration[_fireCount] = _buildings.Slots.IdOf(slot).Generation;
        _fireProgress[_fireCount] = 0;
        _fireWater[_fireCount] = 0;
        _fireCount++;
        events.Add(new SimEvent(SimEventType.FireStarted, tick, slot, _buildings.DefOf(slot).Index));
        return true;
    }

    /// <summary>Sets a tree alight (also used by tests).</summary>
    internal bool IgniteTree(int cell)
    {
        if (!Features.IsTree((FeatureKind)_grid.Feature[cell]) || _treesBurnt + _treeCount >= Config.MaxTreesPerFire)
        {
            return false;
        }

        for (int i = 0; i < _treeCount; i++)
        {
            if (_treeCell[i] == cell)
            {
                return false;
            }
        }

        if (_treeCount == _treeCell.Length)
        {
            Array.Resize(ref _treeCell, _treeCount * 2);
            Array.Resize(ref _treeLeft, _treeCount * 2);
        }

        _treeCell[_treeCount] = cell;
        _treeLeft[_treeCount] = Config.TreeBurnTicks;
        _treeCount++;
        return true;
    }

    /// <summary>A bucket of water thrown on a burning building.</summary>
    internal void Douse(int slot, long tick, EventBuffer events)
    {
        int index = IndexOf(slot);
        if (index < 0)
        {
            return;
        }

        _fireWater[index]++;
        _fireProgress[index] = Math.Max(0, _fireProgress[index] - Config.WaterSlowsTicks);
        if (_fireWater[index] >= Config.WaterToPutOut)
        {
            events.Add(new SimEvent(SimEventType.FireOut, tick, slot, _buildings.DefOf(slot).Index));
            RemoveFire(index);
        }
    }

    internal void Tick(long tick, EventBuffer events)
    {
        if (_fireCount == 0 && _treeCount == 0)
        {
            _treesBurnt = 0;
            return;
        }

        FireConfig config = Config;
        bool spread = tick % config.SpreadEveryTicks == 0;
        for (int i = 0; i < _fireCount; i++)
        {
            int slot = _fireSlot[i];
            if (!_buildings.Slots.IsAlive(new EntityId(slot, _fireGeneration[i])))
            {
                RemoveFire(i--); // demolished or destroyed meanwhile
                continue;
            }

            if (spread)
            {
                Spread(i, tick, events);
            }

            if (++_fireProgress[i] >= BurnTicksOf(slot))
            {
                int def = _buildings.DefOf(slot).Index;
                RemoveFire(i--);
                Destroy?.Invoke(slot, tick);
                events.Add(new SimEvent(SimEventType.BuildingBurnt, tick, slot, def));
            }
        }

        for (int i = 0; i < _treeCount; i++)
        {
            int cell = _treeCell[i];
            if (spread)
            {
                SpreadFromTree(cell, tick, events);
            }

            if (--_treeLeft[i] <= 0 || !Features.IsTree((FeatureKind)_grid.Feature[cell]))
            {
                if (Features.IsTree((FeatureKind)_grid.Feature[cell]))
                {
                    _grid.ClearFeature(cell % _grid.Width, cell / _grid.Width);
                    _tasks.RemoveAt(cell);
                    _treesBurnt++;
                }

                _treeCount--;
                Array.Copy(_treeCell, i + 1, _treeCell, i, _treeCount - i);
                Array.Copy(_treeLeft, i + 1, _treeLeft, i, _treeCount - i);
                i--;
            }
        }
    }

    /// <summary>Ticks this building takes to burn down: slower the less flammable it is.</summary>
    private int BurnTicksOf(int slot) => Config.BurnTicks * 100 / Math.Max(1, _buildings.DefOf(slot).Flammability);

    /// <summary>The fire may jump to buildings within reach (less with more water) and to trees next to it.</summary>
    private void Spread(int index, long tick, EventBuffer events)
    {
        FireConfig config = Config;
        int slot = _fireSlot[index];
        (int x, int y, int width, int height) = _buildings.RectOf(slot);
        int dry = 100 - Math.Min(100, _fireWater[index] * 100 / Math.Max(1, config.WaterToPutOut));
        for (int b = 0; b < _buildings.Slots.HighWater; b++)
        {
            if (b == slot || !_buildings.Slots.IsAlive(b) || !_buildings.IsComplete(b))
            {
                continue;
            }

            int flammability = _buildings.DefOf(b).Flammability;
            if (flammability <= 0)
            {
                continue;
            }

            (int bx, int by, int bw, int bh) = _buildings.RectOf(b);
            int gapX = Math.Max(0, Math.Max(bx - (x + width), x - (bx + bw)));
            int gapY = Math.Max(0, Math.Max(by - (y + height), y - (by + bh)));
            if (Math.Max(gapX, gapY) > config.SpreadRadius)
            {
                continue;
            }

            // Odds in hundredths of a percent: next door and dry, the full chance;
            // less with each cell of gap (the original: spacing lowers the risk) and with water.
            int gap = Math.Max(gapX, gapY);
            int odds = config.SpreadPercent * flammability * dry * (config.SpreadRadius + 1 - gap) / (100 * (config.SpreadRadius + 1));
            odds = odds * (100 - (Tree?.Of(SkillEffect.FireSpread) ?? 0)) / 100;
            if (_rng.NextInt(10_000) < odds && !IsBurning(b))
            {
                Ignite(b, tick, events);
            }
        }

        // A tree next to the building (one cell of the ring around it, picked at random).
        if (_rng.NextInt(100) < config.TreeIgnitePercent * dry / 100)
        {
            int ring = (2 * (width + height)) + 4;
            int pick = _rng.NextInt(ring);
            int cx;
            int cy;
            if (pick < width + 2)
            {
                cx = x - 1 + pick;
                cy = y - 1;
            }
            else if (pick < 2 * (width + 2))
            {
                cx = x - 1 + (pick - width - 2);
                cy = y + height;
            }
            else
            {
                int side = pick - (2 * (width + 2));
                cx = side % 2 == 0 ? x - 1 : x + width;
                cy = y + (side / 2);
            }

            if (_grid.InBounds(cx, cy))
            {
                IgniteTree(_grid.Index(cx, cy));
            }
        }
    }

    /// <summary>A burning tree may set its neighbours alight: trees, and buildings that burn.</summary>
    private void SpreadFromTree(int cell, long tick, EventBuffer events)
    {
        FireConfig config = Config;
        int x = cell % _grid.Width;
        int y = cell / _grid.Width;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if ((dx == 0 && dy == 0) || !_grid.InBounds(x + dx, y + dy))
                {
                    continue;
                }

                int next = _grid.Index(x + dx, y + dy);
                if (Features.IsTree((FeatureKind)_grid.Feature[next]))
                {
                    if (_rng.NextInt(100) < config.TreeSpreadPercent * (100 - (Tree?.Of(SkillEffect.FireSpread) ?? 0)) / 100)
                    {
                        IgniteTree(next);
                    }

                    continue;
                }

                int building = _buildings.BuildingAt(next);
                if (building >= 0 && _buildings.IsComplete(building) && _buildings.DefOf(building).Flammability > 0
                    && _rng.NextInt(10_000) < config.TreeSpreadPercent * _buildings.DefOf(building).Flammability * (100 - (Tree?.Of(SkillEffect.FireSpread) ?? 0)) / 100)
                {
                    Ignite(building, tick, events);
                }
            }
        }
    }

    /// <summary>
    /// Where to fetch water for a fire: the access cell of the nearest well
    /// within reach of the fire, otherwise the nearest shore cell; -1 when
    /// there is no water near it (then nobody can fight it).
    /// </summary>
    public int WaterFor(int slot, int fromCell)
    {
        int radius = Config.WaterRadius;
        (int x, int y, int width, int height) = _buildings.RectOf(slot);
        int centerX = x + (width / 2);
        int centerY = y + (height / 2);
        int best = -1;
        int bestDistance = int.MaxValue;
        for (int b = 0; b < _buildings.Slots.HighWater; b++)
        {
            if (!_buildings.Slots.IsAlive(b) || !_buildings.IsComplete(b) || !_buildings.DefOf(b).WaterSource)
            {
                continue;
            }

            (int wx, int wy, _, _) = _buildings.RectOf(b);
            int distance = Math.Max(Math.Abs(wx - centerX), Math.Abs(wy - centerY));
            if (distance <= radius && distance < bestDistance)
            {
                int access = _buildings.AccessCell(b, fromCell);
                if (access >= 0)
                {
                    best = access;
                    bestDistance = distance;
                }
            }
        }

        if (best >= 0)
        {
            return best;
        }

        // The shore: walkable land at the water's edge, nearest the fire first.
        for (int r = 0; r <= radius; r++)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r || !_grid.InBounds(centerX + dx, centerY + dy))
                    {
                        continue;
                    }

                    int cell = _grid.Index(centerX + dx, centerY + dy);
                    if (_grid.Terrain[cell] == (byte)TerrainType.Shore && _buildings.Occupancy[cell] == 0)
                    {
                        return cell;
                    }
                }
            }
        }

        return -1;
    }

    private void RemoveFire(int index)
    {
        _fireCount--;
        Array.Copy(_fireSlot, index + 1, _fireSlot, index, _fireCount - index);
        Array.Copy(_fireGeneration, index + 1, _fireGeneration, index, _fireCount - index);
        Array.Copy(_fireProgress, index + 1, _fireProgress, index, _fireCount - index);
        Array.Copy(_fireWater, index + 1, _fireWater, index, _fireCount - index);
    }

    internal void Write(BinaryWriter writer)
    {
        _rng.Write(writer);
        writer.Write(_fireCount);
        for (int i = 0; i < _fireCount; i++)
        {
            writer.Write(_fireSlot[i]);
            writer.Write(_fireGeneration[i]);
            writer.Write(_fireProgress[i]);
            writer.Write(_fireWater[i]);
        }

        writer.Write(_treeCount);
        for (int i = 0; i < _treeCount; i++)
        {
            writer.Write(_treeCell[i]);
            writer.Write(_treeLeft[i]);
        }

        writer.Write(_treesBurnt);
    }

    internal void Read(BinaryReader reader)
    {
        _rng = Rng.Read(reader);
        _fireCount = 0;
        int fires = reader.ReadInt32();
        for (int i = 0; i < fires; i++)
        {
            if (_fireCount == _fireSlot.Length)
            {
                Array.Resize(ref _fireSlot, _fireCount * 2);
                Array.Resize(ref _fireGeneration, _fireCount * 2);
                Array.Resize(ref _fireProgress, _fireCount * 2);
                Array.Resize(ref _fireWater, _fireCount * 2);
            }

            _fireSlot[_fireCount] = reader.ReadInt32();
            _fireGeneration[_fireCount] = reader.ReadInt32();
            _fireProgress[_fireCount] = reader.ReadInt32();
            _fireWater[_fireCount] = reader.ReadInt32();
            _fireCount++;
        }

        _treeCount = 0;
        int trees = reader.ReadInt32();
        for (int i = 0; i < trees; i++)
        {
            if (_treeCount == _treeCell.Length)
            {
                Array.Resize(ref _treeCell, _treeCount * 2);
                Array.Resize(ref _treeLeft, _treeCount * 2);
            }

            _treeCell[_treeCount] = reader.ReadInt32();
            _treeLeft[_treeCount] = reader.ReadInt32();
            _treeCount++;
        }

        _treesBurnt = reader.ReadInt32();
    }

    internal void AddTo(ref StateHasher hasher)
    {
        hasher.Add(Enabled ? 1 : 0);
        _rng.AddTo(ref hasher);
        hasher.Add(_fireCount);
        hasher.Add<int>(_fireSlot.AsSpan(0, _fireCount));
        hasher.Add<int>(_fireGeneration.AsSpan(0, _fireCount));
        hasher.Add<int>(_fireProgress.AsSpan(0, _fireCount));
        hasher.Add<int>(_fireWater.AsSpan(0, _fireCount));
        hasher.Add(_treeCount);
        hasher.Add<int>(_treeCell.AsSpan(0, _treeCount));
        hasher.Add<int>(_treeLeft.AsSpan(0, _treeCount));
        hasher.Add(_treesBurnt);
    }
}

using Emberfold.Sim.Core;
using Emberfold.Sim.Data;
using Emberfold.Sim.Entities;
using Emberfold.Sim.Navigation;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Animals;

/// <summary>
/// Deer: small herds that wander around a herd centre in the forest. Every
/// few days a herd drifts towards quieter, more wooded ground (away from
/// buildings). Hunters kill them; reproduction and winter deaths arrive with
/// the living ecosystem (task 5.8).
/// </summary>
/// <remarks>
/// Deer step one cell at a time, each on its own beat
/// (<see cref="DeerConfig.MoveEveryTicks"/>, staggered by slot), so only a
/// handful move in any tick. Positions are cells; the renderer interpolates.
/// </remarks>
public sealed class DeerSystem
{
    private static readonly int[] StepX = [1, 1, 0, -1, -1, -1, 0, 1];
    private static readonly int[] StepY = [0, 1, 1, 1, 0, -1, -1, -1];

    private readonly DeerConfig _config;
    private Rng _rng;
    private int[] _herdCenter = [];
    private int _herdCount;
    private int[] _herdSize = [];

    public DeerSystem(DeerConfig config, ulong worldSeed)
    {
        _config = config;
        _rng = Rng.ForStream(worldSeed, RngStream.Animals);
        Slots.Grown += Resize;
        Resize(Slots.Capacity);
    }

    public SlotAllocator Slots { get; } = new(256);

    public int[] Cell { get; private set; } = [];

    /// <summary>Cell before the last step, for drawing only (not saved or hashed).</summary>
    public int[] PreviousCell { get; private set; } = [];

    public int[] Herd { get; private set; } = [];

    public int HerdCount => _herdCount;

    public int HerdCenter(int herd) => _herdCenter[herd];

    public int MoveEveryTicks => _config.MoveEveryTicks;

    /// <summary>
    /// Places herds in wooded, reachable places at least
    /// <see cref="DeerConfig.MinDistanceFromStart"/> cells from the settlers.
    /// </summary>
    public void Populate(WorldGrid grid, NavMap nav, int startCell)
    {
        int herds = grid.CellCount / _config.CellsPerHerd;
        int startX = startCell % grid.Width;
        int startY = startCell / grid.Width;
        for (int attempt = 0; attempt < herds * 20 && _herdCount < herds; attempt++)
        {
            int x = _rng.NextInt(grid.Width);
            int y = _rng.NextInt(grid.Height);
            int cell = grid.Index(x, y);
            if (CoarseGraph.Octile(x, y, startX, startY) < _config.MinDistanceFromStart
                || nav.CostAt(cell) == NavMap.Blocked
                || !nav.Reachable(cell, startCell)
                || TreesAround(grid, x, y) < _config.MinTreesForHerd)
            {
                continue;
            }

            int herd = AddHerd(cell);
            int size = _rng.NextInt(_config.HerdSizeMin, _config.HerdSizeMax + 1);
            for (int i = 0; i < size; i++)
            {
                Add(cell, herd);
            }
        }
    }

    public EntityId Add(int cell, int herd)
    {
        EntityId id = Slots.Allocate();
        Cell[id.Slot] = cell;
        PreviousCell[id.Slot] = cell;
        Herd[id.Slot] = herd;
        return id;
    }

    public void Remove(int slot) => Slots.Free(slot);

    public int AddHerd(int center)
    {
        if (_herdCount == _herdCenter.Length)
        {
            Array.Resize(ref _herdCenter, Math.Max(16, _herdCount * 2));
        }

        _herdCenter[_herdCount] = center;
        return _herdCount++;
    }

    public void Tick(long tick, WorldGrid grid, NavMap nav, int[] occupancy)
    {
        for (int herd = 0; herd < _herdCount; herd++)
        {
            if ((tick + (herd * 37)) % _config.RelocateEveryTicks == 0)
            {
                Relocate(herd, grid, nav, occupancy);
            }
        }

        for (int slot = 0; slot < Slots.HighWater; slot++)
        {
            if (Slots.IsAlive(slot) && (tick + slot) % _config.MoveEveryTicks == 0)
            {
                Step(slot, grid, nav, occupancy);
            }
        }
    }

    /// <summary>One step in a random direction, staying near the herd centre, off buildings and water.</summary>
    private void Step(int slot, WorldGrid grid, NavMap nav, int[] occupancy)
    {
        int cell = Cell[slot];
        PreviousCell[slot] = cell;
        int direction = _rng.NextInt(StepX.Length);
        int x = (cell % grid.Width) + StepX[direction];
        int y = (cell / grid.Width) + StepY[direction];
        if (!grid.InBounds(x, y))
        {
            return;
        }

        int next = grid.Index(x, y);
        int center = _herdCenter[Herd[slot]];
        int distance = Math.Max(Math.Abs(x - (center % grid.Width)), Math.Abs(y - (center / grid.Width)));
        int current = Math.Max(Math.Abs((cell % grid.Width) - (center % grid.Width)), Math.Abs((cell / grid.Width) - (center / grid.Width)));
        if (nav.CostAt(next) == NavMap.Blocked || occupancy[next] != 0 || (distance > _config.HerdRadius && distance >= current))
        {
            return;
        }

        Cell[slot] = next;
    }

    /// <summary>Looks at a few nearby spots and moves the herd centre to the quietest, most wooded one.</summary>
    private void Relocate(int herd, WorldGrid grid, NavMap nav, int[] occupancy)
    {
        int center = _herdCenter[herd];
        int bestScore = Score(center % grid.Width, center / grid.Width, grid, occupancy);
        int best = center;
        for (int i = 0; i < _config.RelocateSamples; i++)
        {
            int x = (center % grid.Width) + _rng.NextInt(-_config.RelocateDistance, _config.RelocateDistance + 1);
            int y = (center / grid.Width) + _rng.NextInt(-_config.RelocateDistance, _config.RelocateDistance + 1);
            if (!grid.InBounds(x, y))
            {
                continue;
            }

            int cell = grid.Index(x, y);
            if (nav.CostAt(cell) == NavMap.Blocked || !nav.Reachable(cell, center))
            {
                continue;
            }

            int score = Score(x, y, grid, occupancy);
            if (score > bestScore)
            {
                bestScore = score;
                best = cell;
            }
        }

        _herdCenter[herd] = best;
    }

    /// <summary>Trees nearby, minus a heavy penalty for every building cell close by.</summary>
    private int Score(int x, int y, WorldGrid grid, int[] occupancy)
    {
        int buildings = 0;
        int radius = _config.QuietRadius;
        for (int cy = Math.Max(0, y - radius); cy <= Math.Min(grid.Height - 1, y + radius); cy += 2)
        {
            for (int cx = Math.Max(0, x - radius); cx <= Math.Min(grid.Width - 1, x + radius); cx += 2)
            {
                buildings += occupancy[grid.Index(cx, cy)] != 0 ? 1 : 0;
            }
        }

        return TreesAround(grid, x, y) - (buildings * 10);
    }

    private static int TreesAround(WorldGrid grid, int x, int y)
    {
        int trees = 0;
        for (int cy = Math.Max(0, y - 2); cy <= Math.Min(grid.Height - 1, y + 2); cy++)
        {
            for (int cx = Math.Max(0, x - 2); cx <= Math.Min(grid.Width - 1, x + 2); cx++)
            {
                trees += Features.IsTree((FeatureKind)grid.Feature[grid.Index(cx, cy)]) ? 1 : 0;
            }
        }

        return trees;
    }

    /// <summary>Births, deaths and herd splits; called at the start of every month.</summary>
    public void StartMonth(int month, bool harshWinter, WorldGrid grid)
    {
        bool winter = month >= 9;
        for (int slot = 0; slot < Slots.HighWater; slot++)
        {
            if (!Slots.IsAlive(slot))
            {
                continue;
            }

            bool dies = _rng.Chance(_config.MonthlyDeathChance)
                || (winter && harshWinter && _rng.Chance(_config.HarshWinterDeathChance));
            if (dies)
            {
                Remove(slot);
            }
        }

        CountHerds();
        if (month == _config.BirthMonth)
        {
            int cap = grid.CellCount / _config.CellsPerDeerAtMost;
            for (int herd = 0; herd < _herdCount; herd++)
            {
                int pairs = _herdSize[herd] / 2;
                for (int pair = 0; pair < pairs && Slots.Count < cap; pair++)
                {
                    if (_rng.Chance(_config.BirthChance))
                    {
                        Add(_herdCenter[herd], herd);
                    }
                }
            }

            CountHerds();
        }

        SplitLargeHerds();
    }

    private void CountHerds()
    {
        if (_herdSize.Length < _herdCount)
        {
            _herdSize = new int[Math.Max(_herdCount, _herdSize.Length * 2)];
        }

        Array.Clear(_herdSize);
        for (int slot = 0; slot < Slots.HighWater; slot++)
        {
            if (Slots.IsAlive(slot))
            {
                _herdSize[Herd[slot]]++;
            }
        }
    }

    /// <summary>The second half (by slot) of an oversized herd starts a herd of its own where it stands.</summary>
    private void SplitLargeHerds()
    {
        int herds = _herdCount;
        for (int herd = 0; herd < herds; herd++)
        {
            if (_herdSize[herd] <= _config.MaxHerdSize)
            {
                continue;
            }

            int keep = _herdSize[herd] / 2;
            int newHerd = -1;
            for (int slot = 0; slot < Slots.HighWater; slot++)
            {
                if (!Slots.IsAlive(slot) || Herd[slot] != herd)
                {
                    continue;
                }

                if (keep > 0)
                {
                    keep--;
                    continue;
                }

                if (newHerd < 0)
                {
                    newHerd = AddHerd(Cell[slot]);
                }

                Herd[slot] = newHerd;
            }
        }

        CountHerds();
    }

    private void Resize(int capacity)
    {
        Cell = Grow(Cell, capacity);
        PreviousCell = Grow(PreviousCell, capacity);
        Herd = Grow(Herd, capacity);
    }

    private static int[] Grow(int[] array, int capacity)
    {
        Array.Resize(ref array, capacity);
        return array;
    }

    internal void Write(BinaryWriter writer)
    {
        _rng.Write(writer);
        writer.Write(_herdCount);
        for (int herd = 0; herd < _herdCount; herd++)
        {
            writer.Write(_herdCenter[herd]);
        }

        Slots.Write(writer);
        for (int slot = 0; slot < Slots.HighWater; slot++)
        {
            writer.Write(Cell[slot]);
            writer.Write(Herd[slot]);
        }
    }

    internal void Read(BinaryReader reader)
    {
        _rng = Rng.Read(reader);
        _herdCount = reader.ReadInt32();
        if (_herdCount < 0 || _herdCount > 1 << 16)
        {
            throw new InvalidDataException("Corrupted deer herds.");
        }

        _herdCenter = new int[Math.Max(16, _herdCount)];
        for (int herd = 0; herd < _herdCount; herd++)
        {
            _herdCenter[herd] = reader.ReadInt32();
        }

        Slots.Read(reader);
        for (int slot = 0; slot < Slots.HighWater; slot++)
        {
            Cell[slot] = reader.ReadInt32();
            PreviousCell[slot] = Cell[slot];
            Herd[slot] = reader.ReadInt32();
        }
    }

    internal void AddTo(ref StateHasher hasher)
    {
        _rng.AddTo(ref hasher);
        hasher.Add(_herdCount);
        hasher.Add<int>(_herdCenter.AsSpan(0, _herdCount));
        Slots.AddTo(ref hasher);
        int count = Slots.HighWater;
        hasher.Add<int>(Cell.AsSpan(0, count));
        hasher.Add<int>(Herd.AsSpan(0, count));
    }
}

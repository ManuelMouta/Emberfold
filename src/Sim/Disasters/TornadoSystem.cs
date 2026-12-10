using Emberfold.Sim.Animals;
using Emberfold.Sim.Buildings;
using Emberfold.Sim.Core;
using Emberfold.Sim.Data;
using Emberfold.Sim.Tasks;
using Emberfold.Sim.Villagers;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Disasters;

/// <summary>
/// Tornadoes (task 13.2): now and then one comes in from the edge of the map
/// and crosses it in a straight line, destroying the trees, buildings, people
/// and deer in its path. Fields, orchards, pastures and the cemetery are left
/// standing (our choice: the original only names vegetation, buildings and people).
/// </summary>
/// <remarks>
/// The position is kept in thousandths of a cell, so the path is the same on
/// every machine. Nothing is done while no tornado is on the map.
/// </remarks>
public sealed class TornadoSystem
{
    /// <summary>The difficulty's share of the base chance of starting (task 18.5); nothing here is saved.</summary>
    internal int FrequencyPercent { get; set; } = 100;

    private const int Milli = 1000;

    private readonly GameData _data;
    private readonly WorldGrid _grid;
    private readonly BuildingStore _buildings;
    private readonly TaskBoard _tasks;
    private readonly VillagerSystem _villagers;
    private readonly DeerSystem _deer;
    private Rng _rng;

    private bool _active;
    private int _x;
    private int _y;
    private int _vx;
    private int _vy;
    private int _ticksLeft;
    private int _lastCell = -1;
    private int _destroyed;
    private int _killed;

    public TornadoSystem(GameData data, WorldGrid grid, BuildingStore buildings, TaskBoard tasks, VillagerSystem villagers, DeerSystem deer, bool enabled, ulong worldSeed)
    {
        _data = data;
        _grid = grid;
        _buildings = buildings;
        _tasks = tasks;
        _villagers = villagers;
        _deer = deer;
        Enabled = enabled;
        _rng = Rng.ForStream(worldSeed, RngStream.Tornado);
    }

    /// <summary>Destroys a building in the path (set by the simulation: the construction system's cleanup).</summary>
    internal Action<int, long>? Destroy { get; set; }

    public bool Enabled { get; }

    public bool Active => _active;

    /// <summary>Where the tornado is now, in cells.</summary>
    public (float X, float Y) Position => (_x / (float)Milli, _y / (float)Milli);

    public int Radius => Config.Radius;

    private TornadoConfig Config => _data.Config.Tornado;

    internal void UpdateDay(long tick, EventBuffer events)
    {
        if (!Enabled || _active || tick < _data.Config.Disasters.GraceTicks(_data.Config.Time) || _rng.NextInt(100_000) * 100L >= (long)Config.ChancePerDay * FrequencyPercent)
        {
            return;
        }

        // From a point on the edge towards a point in the middle half of the map.
        int width = _grid.Width;
        int height = _grid.Height;
        int along = _rng.NextInt(2 * (width + height));
        (int fromX, int fromY) = along < width ? (along, 0)
            : along < 2 * width ? (along - width, height - 1)
            : along < (2 * width) + height ? (0, along - (2 * width))
            : (width - 1, along - (2 * width) - height);
        int toX = (width / 4) + _rng.NextInt(width / 2);
        int toY = (height / 4) + _rng.NextInt(height / 2);
        Start(fromX, fromY, toX - fromX, toY - fromY, tick, events);
    }

    /// <summary>Starts a tornado at a cell, heading along (dx, dy) (also used by tests and the tour).</summary>
    internal void Start(int x, int y, int dx, int dy, long tick, EventBuffer events)
    {
        int length = Math.Max(1, ISqrt((dx * dx) + (dy * dy)));
        _active = true;
        _x = (x * Milli) + (Milli / 2);
        _y = (y * Milli) + (Milli / 2);
        _vx = dx * Config.CellsPer100Ticks * (Milli / 100) / length;
        _vy = dy * Config.CellsPer100Ticks * (Milli / 100) / length;
        _ticksLeft = Config.MaxTicks;
        _lastCell = -1;
        _destroyed = 0;
        _killed = 0;
        events.Add(new SimEvent(SimEventType.TornadoStarted, tick, _grid.Index(x, y)));
    }

    internal void Tick(long tick, EventBuffer events)
    {
        if (!_active)
        {
            return;
        }

        _x += _vx;
        _y += _vy;
        int cx = _x / Milli;
        int cy = _y / Milli;
        int radius = Config.Radius;
        if (--_ticksLeft <= 0 || cx < -radius || cy < -radius || cx >= _grid.Width + radius || cy >= _grid.Height + radius)
        {
            _active = false;
            events.Add(new SimEvent(SimEventType.TornadoEnded, tick, _destroyed, _killed));
            return;
        }

        // People and deer move: checked every tick. Trees and buildings when it reaches a new cell.
        int radiusMilli = radius * Milli;
        long radiusSquared = (long)radiusMilli * radiusMilli;
        VillagerStore people = _villagers.Store;
        for (int v = 0; v < people.Slots.HighWater; v++)
        {
            if (people.Slots.IsAlive(v) && Within(people.FromCell[v], radiusSquared))
            {
                _villagers.KillBy(v, tick, DeathCause.Tornado);
                _killed++;
            }
        }

        for (int d = 0; d < _deer.Slots.HighWater; d++)
        {
            if (_deer.Slots.IsAlive(d) && Within(_deer.Cell[d], radiusSquared))
            {
                _deer.Remove(d);
            }
        }

        int cell = cx >= 0 && cy >= 0 && cx < _grid.Width && cy < _grid.Height ? _grid.Index(cx, cy) : -1;
        if (cell == _lastCell)
        {
            return;
        }

        _lastCell = cell;
        for (int y = cy - radius; y <= cy + radius; y++)
        {
            for (int x = cx - radius; x <= cx + radius; x++)
            {
                if (_grid.InBounds(x, y) && Within(_grid.Index(x, y), radiusSquared)
                    && Features.IsTree((FeatureKind)_grid.Feature[_grid.Index(x, y)]))
                {
                    _grid.ClearFeature(x, y);
                    _tasks.RemoveAt(_grid.Index(x, y));
                }
            }
        }

        for (int b = 0; b < _buildings.Slots.HighWater; b++)
        {
            if (!_buildings.Slots.IsAlive(b))
            {
                continue;
            }

            BuildingDef def = _buildings.DefOf(b);
            if (def.IsField || def.IsOrchard || def.IsPasture || def.IsCemetery)
            {
                continue;
            }

            (int bx, int by, int width, int height) = _buildings.RectOf(b);
            int nearX = Math.Clamp(_x, bx * Milli, ((bx + width) * Milli) - 1);
            int nearY = Math.Clamp(_y, by * Milli, ((by + height) * Milli) - 1);
            long ddx = nearX - _x;
            long ddy = nearY - _y;
            if ((ddx * ddx) + (ddy * ddy) <= radiusSquared)
            {
                Destroy?.Invoke(b, tick);
                _destroyed++;
            }
        }
    }

    /// <summary>Whether the centre of a cell is within the tornado's reach.</summary>
    private bool Within(int cell, long radiusSquared)
    {
        long dx = ((cell % _grid.Width) * (long)Milli) + (Milli / 2) - _x;
        long dy = ((cell / _grid.Width) * (long)Milli) + (Milli / 2) - _y;
        return (dx * dx) + (dy * dy) <= radiusSquared;
    }

    private static int ISqrt(int value)
    {
        int root = 0;
        while ((root + 1) * (root + 1) <= value)
        {
            root++;
        }

        return root;
    }

    internal void Write(BinaryWriter writer)
    {
        _rng.Write(writer);
        writer.Write(_active);
        writer.Write(_x);
        writer.Write(_y);
        writer.Write(_vx);
        writer.Write(_vy);
        writer.Write(_ticksLeft);
        writer.Write(_lastCell);
        writer.Write(_destroyed);
        writer.Write(_killed);
    }

    internal void Read(BinaryReader reader)
    {
        _rng = Rng.Read(reader);
        _active = reader.ReadBoolean();
        _x = reader.ReadInt32();
        _y = reader.ReadInt32();
        _vx = reader.ReadInt32();
        _vy = reader.ReadInt32();
        _ticksLeft = reader.ReadInt32();
        _lastCell = reader.ReadInt32();
        _destroyed = reader.ReadInt32();
        _killed = reader.ReadInt32();
    }

    internal void AddTo(ref StateHasher hasher)
    {
        _rng.AddTo(ref hasher);
        hasher.Add(_active ? 1 : 0);
        hasher.Add(_x);
        hasher.Add(_y);
        hasher.Add(_vx);
        hasher.Add(_vy);
        hasher.Add(_ticksLeft);
        hasher.Add(_lastCell);
        hasher.Add(_destroyed);
        hasher.Add(_killed);
    }
}

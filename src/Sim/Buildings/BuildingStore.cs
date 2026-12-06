using Banished2.Sim.Core;
using Banished2.Sim.Data;
using Banished2.Sim.Entities;
using Banished2.Sim.Navigation;
using Banished2.Sim.World;

namespace Banished2.Sim.Buildings;

/// <summary>Why a building cannot be placed. Shown by the interface while the player drags.</summary>
public enum PlacementResult
{
    Ok = 0,
    OutOfMap,
    BadSize,
    NotBuildable,
    Water,
    Mountain,
    Occupied,
    FeatureInTheWay,
}

/// <summary>
/// Every building on the map, as arrays indexed by slot, plus the occupancy
/// layer (which building covers each cell). Storage buildings also keep their
/// inventory here, in weight-limited slots per resource.
/// </summary>
public sealed class BuildingStore
{
    private readonly GameData _data;
    private readonly WorldGrid _grid;
    private readonly NavMap _nav;
    private readonly int _resourceCount;
    private int[] _def = [];
    private int[] _x = [];
    private int[] _y = [];
    private int[] _width = [];
    private int[] _height = [];
    private int[] _capacity = [];
    private int[] _storedWeight = [];
    private int[] _inventory = [];

    public BuildingStore(GameData data, WorldGrid grid, NavMap nav)
    {
        _data = data;
        _grid = grid;
        _nav = nav;
        _resourceCount = data.Resources.Count;
        Occupancy = new int[grid.CellCount];
        Slots = new SlotAllocator(16);
        Slots.Grown += Resize;
        Resize(Slots.Capacity);
    }

    public SlotAllocator Slots { get; }

    /// <summary>Building slot + 1 for every cell, 0 where there is no building.</summary>
    public int[] Occupancy { get; }

    /// <summary>Incremented whenever a building is added or removed (for the renderer).</summary>
    public int Version { get; private set; }

    public BuildingDef DefOf(int slot) => _data.Buildings[_def[slot]];

    public (int X, int Y, int Width, int Height) RectOf(int slot) => (_x[slot], _y[slot], _width[slot], _height[slot]);

    public int StoredWeight(int slot) => _storedWeight[slot];

    public int Capacity(int slot) => _capacity[slot];

    public int FreeWeight(int slot) => _capacity[slot] - _storedWeight[slot];

    public int AmountOf(int slot, int resource) => _inventory[(slot * _resourceCount) + resource];

    /// <summary>Total of a resource in every storage building.</summary>
    public int TotalStock(int resource)
    {
        int total = 0;
        for (int slot = 0; slot < Slots.HighWater; slot++)
        {
            if (Slots.IsAlive(slot))
            {
                total += _inventory[(slot * _resourceCount) + resource];
            }
        }

        return total;
    }

    public int BuildingAt(int cellIndex) => Occupancy[cellIndex] - 1;

    /// <summary>
    /// Checks whether a building fits. Pure function of the map: the interface
    /// calls it for the placement preview, and the command calls it again.
    /// </summary>
    public PlacementResult CheckPlacement(BuildingDef def, int x, int y, int width, int height, bool allowUnbuildable = false)
    {
        if (!def.Buildable && !allowUnbuildable)
        {
            return PlacementResult.NotBuildable;
        }

        if (def.Resizable
            ? width < def.MinSize || height < def.MinSize || width > def.MaxSize || height > def.MaxSize
            : !((width == def.Width && height == def.Height) || (width == def.Height && height == def.Width)))
        {
            return PlacementResult.BadSize;
        }

        if (x < 0 || y < 0 || x + width > _grid.Width || y + height > _grid.Height)
        {
            return PlacementResult.OutOfMap;
        }

        for (int cy = y; cy < y + height; cy++)
        {
            for (int cx = x; cx < x + width; cx++)
            {
                int index = _grid.Index(cx, cy);
                switch ((TerrainType)_grid.Terrain[index])
                {
                    case TerrainType.Water:
                        return PlacementResult.Water;
                    case TerrainType.Mountain:
                        return PlacementResult.Mountain;
                }

                if (Occupancy[index] != 0)
                {
                    return PlacementResult.Occupied;
                }

                // Automatic clearing of the site is task 3.8; until then the site must be clear.
                if (_grid.Feature[index] != (byte)FeatureKind.None)
                {
                    return PlacementResult.FeatureInTheWay;
                }
            }
        }

        return PlacementResult.Ok;
    }

    /// <summary>Adds a building. The caller must have checked the placement.</summary>
    public EntityId Add(BuildingDef def, int x, int y, int width, int height)
    {
        EntityId id = Slots.Allocate();
        int slot = id.Slot;
        _def[slot] = def.Index;
        _x[slot] = x;
        _y[slot] = y;
        _width[slot] = width;
        _height[slot] = height;
        _capacity[slot] = def.StorageCapacity + (def.StorageCapacityPerCell * width * height);
        _storedWeight[slot] = 0;
        Array.Clear(_inventory, slot * _resourceCount, _resourceCount);

        for (int cy = y; cy < y + height; cy++)
        {
            for (int cx = x; cx < x + width; cx++)
            {
                int index = _grid.Index(cx, cy);
                Occupancy[index] = slot + 1;
                if (!def.Walkable)
                {
                    _nav.SetBlockedByBuilding(index, true);
                }
            }
        }

        Version++;
        return id;
    }

    public bool Accepts(int slot, int resource) =>
        DefOf(slot).AcceptsCategory(_data.Resources[resource].Category);

    /// <summary>Stores as many units as fit; returns how many were stored.</summary>
    public int Deposit(int slot, int resource, int amount)
    {
        int weight = _data.Resources[resource].Weight;
        int fits = Math.Min(amount, FreeWeight(slot) / weight);
        if (fits <= 0)
        {
            return 0;
        }

        _inventory[(slot * _resourceCount) + resource] += fits;
        _storedWeight[slot] += fits * weight;
        return fits;
    }

    /// <summary>Takes up to <paramref name="amount"/> units; returns how many were taken.</summary>
    public int Withdraw(int slot, int resource, int amount)
    {
        int index = (slot * _resourceCount) + resource;
        int taken = Math.Min(amount, _inventory[index]);
        _inventory[index] -= taken;
        _storedWeight[slot] -= taken * _data.Resources[resource].Weight;
        return taken;
    }

    /// <summary>
    /// Cell a villager should walk to in order to use the building: the closest
    /// cell inside it when walkable, otherwise the closest passable cell around it.
    /// Returns -1 when there is none.
    /// </summary>
    public int AccessCell(int slot, int fromCell)
    {
        int fromX = fromCell % _grid.Width;
        int fromY = fromCell / _grid.Width;
        int x0 = _x[slot];
        int y0 = _y[slot];
        int x1 = x0 + _width[slot] - 1;
        int y1 = y0 + _height[slot] - 1;

        if (DefOf(slot).Walkable)
        {
            return _grid.Index(Math.Clamp(fromX, x0, x1), Math.Clamp(fromY, y0, y1));
        }

        int best = -1;
        int bestDistance = int.MaxValue;
        for (int y = y0 - 1; y <= y1 + 1; y++)
        {
            for (int x = x0 - 1; x <= x1 + 1; x++)
            {
                bool onRing = x == x0 - 1 || x == x1 + 1 || y == y0 - 1 || y == y1 + 1;
                if (!onRing || !_grid.InBounds(x, y))
                {
                    continue;
                }

                int index = _grid.Index(x, y);
                if (_nav.CostAt(index) == NavMap.Blocked)
                {
                    continue;
                }

                int distance = Math.Max(Math.Abs(x - fromX), Math.Abs(y - fromY));
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = index;
                }
            }
        }

        return best;
    }

    /// <summary>Re-applies building blocking to the navigation map (after loading).</summary>
    internal void RestoreNavigation()
    {
        for (int slot = 0; slot < Slots.HighWater; slot++)
        {
            if (!Slots.IsAlive(slot) || DefOf(slot).Walkable)
            {
                continue;
            }

            for (int y = _y[slot]; y < _y[slot] + _height[slot]; y++)
            {
                for (int x = _x[slot]; x < _x[slot] + _width[slot]; x++)
                {
                    _nav.SetBlockedByBuilding(_grid.Index(x, y), true);
                }
            }
        }
    }

    internal void Write(BinaryWriter writer)
    {
        Slots.Write(writer);
        for (int slot = 0; slot < Slots.HighWater; slot++)
        {
            writer.Write(_def[slot]);
            writer.Write(_x[slot]);
            writer.Write(_y[slot]);
            writer.Write(_width[slot]);
            writer.Write(_height[slot]);
            writer.Write(_capacity[slot]);
            writer.Write(_storedWeight[slot]);
            for (int r = 0; r < _resourceCount; r++)
            {
                writer.Write(_inventory[(slot * _resourceCount) + r]);
            }
        }

        // One block copy instead of 262 144 separate writes.
        writer.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes(Occupancy.AsSpan()));
    }

    internal void Read(BinaryReader reader)
    {
        Slots.Read(reader);
        for (int slot = 0; slot < Slots.HighWater; slot++)
        {
            _def[slot] = reader.ReadInt32();
            if ((uint)_def[slot] >= (uint)_data.Buildings.Count)
            {
                throw new InvalidDataException("The save refers to a building type that no longer exists.");
            }

            _x[slot] = reader.ReadInt32();
            _y[slot] = reader.ReadInt32();
            _width[slot] = reader.ReadInt32();
            _height[slot] = reader.ReadInt32();
            _capacity[slot] = reader.ReadInt32();
            _storedWeight[slot] = reader.ReadInt32();
            for (int r = 0; r < _resourceCount; r++)
            {
                _inventory[(slot * _resourceCount) + r] = reader.ReadInt32();
            }
        }

        reader.BaseStream.ReadExactly(System.Runtime.InteropServices.MemoryMarshal.AsBytes(Occupancy.AsSpan()));

        RestoreNavigation();
        Version++;
    }

    internal void AddTo(ref StateHasher hasher)
    {
        Slots.AddTo(ref hasher);
        int count = Slots.HighWater;
        hasher.Add<int>(_def.AsSpan(0, count));
        hasher.Add<int>(_x.AsSpan(0, count));
        hasher.Add<int>(_y.AsSpan(0, count));
        hasher.Add<int>(_width.AsSpan(0, count));
        hasher.Add<int>(_height.AsSpan(0, count));
        hasher.Add<int>(_capacity.AsSpan(0, count));
        hasher.Add<int>(_storedWeight.AsSpan(0, count));
        hasher.Add<int>(_inventory.AsSpan(0, count * _resourceCount));
        hasher.Add<int>(Occupancy);
    }

    private void Resize(int capacity)
    {
        Array.Resize(ref _def, capacity);
        Array.Resize(ref _x, capacity);
        Array.Resize(ref _y, capacity);
        Array.Resize(ref _width, capacity);
        Array.Resize(ref _height, capacity);
        Array.Resize(ref _capacity, capacity);
        Array.Resize(ref _storedWeight, capacity);
        Array.Resize(ref _inventory, capacity * _resourceCount);
    }
}

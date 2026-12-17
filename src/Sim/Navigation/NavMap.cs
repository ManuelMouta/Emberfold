using System.Runtime.CompilerServices;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Navigation;

/// <summary>
/// Walkability view of the map. Movement costs are derived on the fly from
/// the terrain and feature layers through a tiny lookup table, so there is no
/// second copy of the map to keep in sync.
/// </summary>
/// <remarks>
/// It also keeps a connectivity map: every group of mutually reachable cells
/// shares a region id, which answers "can I get from A to B at all?" in O(1).
/// Most path queries in a city builder are of that kind, and it prevents the
/// worst case of A* (searching the whole map for an unreachable goal).
/// </remarks>
public sealed class NavMap
{
    public const byte Blocked = 0;

    /// <summary>Cost of a cell of open grass. Fine enough that a road can be exactly 17% faster.</summary>
    public const byte BaseCost = 20;

    /// <summary>Dirt roads and wooden bridges: 20 / 17 = +17.6% speed (original game: about +17%).</summary>
    public const byte RoadCost = 17;

    /// <summary>Stone roads: 20 / 15 = +33% speed (our figure; the original only says "faster").</summary>
    public const byte StoneRoadCost = 15;

    private const int FeatureKinds = 8;

    private static readonly byte[] CostTable = BuildCostTable();

    private readonly WorldGrid _grid;
    private readonly int[] _region;
    private readonly int[] _queue;
    private readonly byte[] _blocked;
    private int[] _regionSize = new int[1024];
    private bool _regionsDirty = true;

    public NavMap(WorldGrid grid)
    {
        _grid = grid;
        _region = new int[grid.CellCount];
        _queue = new int[grid.CellCount];
        _blocked = new byte[grid.CellCount];
    }

    public WorldGrid Grid => _grid;

    /// <summary>
    /// Lowest cost of any walkable cell; the A* heuristic depends on it. While
    /// the map has no roads it is the cost of grass, which keeps the estimate
    /// sharp (2.5 times fewer cells searched than assuming roads everywhere).
    /// </summary>
    public int MinCost => _grid.StoneRoadCellCount > 0 ? StoneRoadCost : _grid.RoadCellCount > 0 ? RoadCost : BaseCost;

    public int RegionCount { get; private set; }

    /// <summary>
    /// Incremented whenever a cell changes between passable and impassable.
    /// Derived structures (regions, the coarse graph) rebuild when it changes.
    /// </summary>
    public int TopologyVersion { get; private set; }

    /// <summary>Cost of stepping onto a cell; <see cref="Blocked"/> when impassable.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public byte CostAt(int index) =>
        _blocked[index] != 0 ? Blocked
        : _grid.Road[index] != 0 ? (_grid.Road[index] == (byte)RoadKind.Stone ? StoneRoadCost : RoadCost)
        : CostTable[(_grid.Terrain[index] * FeatureKinds) + _grid.Feature[index]];

    /// <summary>
    /// Cost from the ground and buildings alone, for the coarse graph. It must
    /// change only when passability changes (which bumps
    /// <see cref="TopologyVersion"/> and rebuilds the graph): trees and dirt
    /// roads are ignored, and a bridge or tunnel only makes water or rock passable. Otherwise a
    /// graph rebuilt after loading would differ from the live one.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public byte GroundCostAt(int index) =>
        _blocked[index] != 0 ? Blocked
        : _grid.Road[index] is (byte)RoadKind.WoodenBridge or (byte)RoadKind.Tunnel ? BaseCost
        : CostTable[_grid.Terrain[index] * FeatureKinds];

    /// <summary>Marks a cell as blocked or free because of a building (not walkable).</summary>
    public void SetBlockedByBuilding(int index, bool blocked)
    {
        byte value = blocked ? (byte)1 : (byte)0;
        if (_blocked[index] != value)
        {
            _blocked[index] = value;
            InvalidateRegions();
        }
    }

    /// <summary>Call when a cell changes between passable and impassable.</summary>
    public void InvalidateRegions()
    {
        _regionsDirty = true;
        TopologyVersion++;
    }

    /// <summary>Region id of a cell, or 0 when the cell is impassable.</summary>
    public int RegionOf(int index)
    {
        if (_regionsDirty)
        {
            RebuildRegions();
        }

        return _region[index];
    }

    /// <summary>How many cells a region has; 0 for region 0.</summary>
    public int RegionSize(int region)
    {
        if (_regionsDirty)
        {
            RebuildRegions();
        }

        return region <= 0 ? 0 : _regionSize[region];
    }

    public bool Reachable(int from, int to)
    {
        int region = RegionOf(from);
        return region != 0 && region == _region[to];
    }

    private static byte[] BuildCostTable()
    {
        byte[] table = new byte[5 * FeatureKinds]; // water, mountains and pits stay Blocked (0)
        Fill(TerrainType.Grass, BaseCost);
        Fill(TerrainType.Shore, 24);
        return table;

        void Fill(TerrainType terrain, byte ground)
        {
            int offset = (int)terrain * FeatureKinds;
            table[offset + (int)FeatureKind.None] = ground;
            table[offset + (int)FeatureKind.Conifer] = (byte)(ground + 12);
            table[offset + (int)FeatureKind.Broadleaf] = (byte)(ground + 12);
            table[offset + (int)FeatureKind.BerryBush] = (byte)(ground + 8);
            table[offset + (int)FeatureKind.Stone] = (byte)(ground + 20);
            table[offset + (int)FeatureKind.IronOre] = (byte)(ground + 20);
        }
    }

    /// <summary>
    /// Flood fill over 4-neighbours. Diagonal steps are only allowed when both
    /// adjacent orthogonal cells are passable, so 4-connectivity is exact.
    /// </summary>
    private void RebuildRegions()
    {
        Array.Clear(_region);
        int width = _grid.Width;
        int height = _grid.Height;
        int next = 0;

        for (int start = 0; start < _region.Length; start++)
        {
            if (_region[start] != 0 || CostAt(start) == Blocked)
            {
                continue;
            }

            next++;
            int head = 0;
            int tail = 0;
            _queue[tail++] = start;
            _region[start] = next;

            while (head < tail)
            {
                int index = _queue[head++];
                int x = index % width;
                int y = index / width;

                if (x > 0)
                {
                    Visit(index - 1);
                }

                if (x < width - 1)
                {
                    Visit(index + 1);
                }

                if (y > 0)
                {
                    Visit(index - width);
                }

                if (y < height - 1)
                {
                    Visit(index + width);
                }
            }

            if (next >= _regionSize.Length)
            {
                Array.Resize(ref _regionSize, _regionSize.Length * 2);
            }

            _regionSize[next] = tail;

            void Visit(int neighbour)
            {
                if (_region[neighbour] == 0 && CostAt(neighbour) != Blocked)
                {
                    _region[neighbour] = next;
                    _queue[tail++] = neighbour;
                }
            }
        }

        RegionCount = next;
        _regionsDirty = false;

        // Reachability is shown on screen (marked features out of reach are
        // grey): ask the renderer to refresh every chunk. Render-only, not state.
        for (int chunk = 0; chunk < _grid.ChunkCount; chunk++)
        {
            _grid.FeatureVersion[chunk]++;
        }
    }
}

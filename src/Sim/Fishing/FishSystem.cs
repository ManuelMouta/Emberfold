using Emberfold.Sim.Core;
using Emberfold.Sim.Data;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Fishing;

/// <summary>
/// The fish in the water (task 8.3), one stock per map chunk: full at the
/// start, taken by the docks whose circle covers the chunk, and growing back
/// day by day, fastest at half stock. Docks that share water share its fish,
/// so overlapping circles empty it (as in the original).
/// </summary>
/// <remarks>
/// Capacity comes from the water cells of each chunk (the map never changes
/// its water), so only the stock is game state.
/// </remarks>
public sealed class FishSystem
{
    private readonly FishConfig _config;
    private int[] _stock = [];
    private int[] _water = [];
    private int _chunksX;

    // Scratch lists of the chunks in a circle and their water cells there (no allocation per catch).
    private int[] _circleChunk = [];
    private int[] _circleCells = [];

    public FishSystem(FishConfig config) => _config = config;

    /// <summary>Fish in a chunk now.</summary>
    public int StockOf(int chunk) => _stock[chunk];

    /// <summary>Fish a chunk holds when full.</summary>
    public int CapacityOf(int chunk) => _water[chunk] * _config.FishPerWaterCell;

    /// <summary>
    /// Counts the water of every chunk. Call once the map exists: for a new
    /// game with <paramref name="fill"/> (every stock full), and after loading.
    /// </summary>
    internal void Initialize(WorldGrid grid, bool fill)
    {
        _chunksX = grid.ChunksX;
        _water = new int[grid.ChunkCount];
        _circleChunk = new int[grid.ChunkCount];
        _circleCells = new int[grid.ChunkCount];
        for (int index = 0; index < grid.CellCount; index++)
        {
            if (grid.Terrain[index] == (byte)TerrainType.Water)
            {
                _water[ChunkOf(index, grid.Width)]++;
            }
        }

        if (fill || _stock.Length != _water.Length)
        {
            _stock = new int[_water.Length];
            for (int chunk = 0; chunk < _stock.Length; chunk++)
            {
                _stock[chunk] = CapacityOf(chunk);
            }
        }
    }

    /// <summary>Once a day: every stretch of water breeds back towards its capacity.</summary>
    internal void UpdateDay()
    {
        for (int chunk = 0; chunk < _stock.Length; chunk++)
        {
            int capacity = CapacityOf(chunk);
            int stock = _stock[chunk];
            if (capacity == 0 || stock >= capacity)
            {
                continue;
            }

            // Logistic growth r·s·(1 − s/K), with a floor so emptied water recovers.
            long effective = Math.Max(stock, (long)capacity * _config.RegrowFloorPercent / 100);
            long growth = effective * (capacity - stock) * _config.RegrowPer10000PerDay / ((long)capacity * 10000);
            _stock[chunk] = (int)Math.Min(capacity, stock + Math.Max(1, growth));
        }
    }

    /// <summary>
    /// Water and fish within a circle: the water cells, and the fish in reach
    /// against what that water holds when full.
    /// </summary>
    public (int Water, long Fish, long FullFish) Survey(WorldGrid grid, int centerX, int centerY, int radius)
    {
        int water = 0;
        long fish = 0;
        long full = 0;
        int count = ChunksInCircle(grid, centerX, centerY, radius);
        for (int i = 0; i < count; i++)
        {
            int chunk = _circleChunk[i];
            int cells = _circleCells[i];
            water += cells;
            fish += (long)_stock[chunk] * cells / Math.Max(1, _water[chunk]);
            full += (long)cells * _config.FishPerWaterCell;
        }

        return (water, fish, full);
    }

    /// <summary>
    /// One fishing trip from a dock: the catch grows with the water in the
    /// circle (up to the reference) and with the fish left there; it is taken
    /// from the chunks in proportion to the fish each has in reach.
    /// </summary>
    internal int Catch(WorldGrid grid, int centerX, int centerY, int radius, FishingDef fishing)
    {
        (int water, long fish, long full) = Survey(grid, centerX, centerY, radius);
        if (water == 0 || fish == 0)
        {
            return 0;
        }

        long reach = Math.Min(water, fishing.ReferenceWater);
        int amount = (int)Math.Min(fish, fishing.CatchPerTrip * reach * fish / ((long)fishing.ReferenceWater * full));
        if (amount <= 0)
        {
            return 0;
        }

        int left = amount;
        int count = ChunksInCircle(grid, centerX, centerY, radius); // Survey filled the same list
        for (int i = 0; i < count && left > 0; i++)
        {
            int chunk = _circleChunk[i];
            long inReach = (long)_stock[chunk] * _circleCells[i] / Math.Max(1, _water[chunk]);
            int take = (int)Math.Min(Math.Min(left, _stock[chunk]), ((amount * inReach) + fish - 1) / fish);
            _stock[chunk] -= take;
            left -= take;
        }

        return amount - left;
    }

    internal void Write(BinaryWriter writer)
    {
        writer.Write(_stock.Length);
        foreach (int stock in _stock)
        {
            writer.Write(stock);
        }
    }

    internal void Read(BinaryReader reader)
    {
        int count = reader.ReadInt32();
        if (count < 0 || count > 1 << 16)
        {
            throw new InvalidDataException("Bad fish stock length.");
        }

        _stock = new int[count];
        for (int i = 0; i < count; i++)
        {
            _stock[i] = reader.ReadInt32();
        }
    }

    internal void AddTo(ref StateHasher hasher) => hasher.Add<int>(_stock);

    private int ChunkOf(int index, int width) =>
        ((index / width) >> WorldGrid.ChunkShift) * _chunksX + ((index % width) >> WorldGrid.ChunkShift);

    /// <summary>Lists the chunks with water inside the circle, and their water cells in it, in chunk order. Returns how many.</summary>
    private int ChunksInCircle(WorldGrid grid, int centerX, int centerY, int radius)
    {
        int found = 0;
        int x0 = Math.Max(0, centerX - radius);
        int x1 = Math.Min(grid.Width - 1, centerX + radius);
        int y0 = Math.Max(0, centerY - radius);
        int y1 = Math.Min(grid.Height - 1, centerY + radius);
        int cx0 = x0 >> WorldGrid.ChunkShift;
        int cx1 = x1 >> WorldGrid.ChunkShift;
        int cy0 = y0 >> WorldGrid.ChunkShift;
        int cy1 = y1 >> WorldGrid.ChunkShift;
        for (int cy = cy0; cy <= cy1; cy++)
        {
            for (int cx = cx0; cx <= cx1; cx++)
            {
                int chunk = (cy * _chunksX) + cx;
                if (_water[chunk] == 0)
                {
                    continue;
                }

                int cells = 0;
                int yStart = Math.Max(y0, cy << WorldGrid.ChunkShift);
                int yEnd = Math.Min(y1, ((cy + 1) << WorldGrid.ChunkShift) - 1);
                int xStart = Math.Max(x0, cx << WorldGrid.ChunkShift);
                int xEnd = Math.Min(x1, ((cx + 1) << WorldGrid.ChunkShift) - 1);
                for (int y = yStart; y <= yEnd; y++)
                {
                    int dy = y - centerY;
                    for (int x = xStart; x <= xEnd; x++)
                    {
                        int dx = x - centerX;
                        if ((dx * dx) + (dy * dy) <= radius * radius && grid.Terrain[(y * grid.Width) + x] == (byte)TerrainType.Water)
                        {
                            cells++;
                        }
                    }
                }

                if (cells > 0)
                {
                    _circleChunk[found] = chunk;
                    _circleCells[found] = cells;
                    found++;
                }
            }
        }

        return found;
    }
}

using Banished2.Sim.World;

namespace Banished2.Sim.Tests;

/// <summary>Task 14.1: three map sizes, with lakes and tributaries.</summary>
public class MapSizeTests
{
    public static TheoryData<string, ulong> SizesAndSeeds()
    {
        var data = new TheoryData<string, ulong>();
        foreach (string size in (ReadOnlySpan<string>)["small", "medium", "large"])
        {
            foreach (ulong seed in (ReadOnlySpan<ulong>)[1, 2, 3, 77])
            {
                data.Add(size, seed);
            }
        }

        return data;
    }

    private static int Cells(string size) => Array.Find(TestWorld.Data.Config.MapSizes, s => s.Id == size)!.Size;

    [Theory]
    [MemberData(nameof(SizesAndSeeds))]
    public void EverySizeIsPlayableWithLakesAndTributaries(string size, ulong seed)
    {
        int cells = Cells(size);
        Simulation simulation = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new MapGenParams(seed, cells, cells), "fair", "medium"));
        WorldGrid grid = simulation.Grid;
        Assert.Equal(cells, grid.Width);
        double area = grid.CellCount;
        double scale = area / (512.0 * 512.0);

        Assert.InRange(grid.CountTerrain(TerrainType.Grass) / area, 0.45, 0.95);
        Assert.InRange(grid.CountTerrain(TerrainType.Water) / area, 0.01, 0.30);
        Assert.InRange(grid.CountTrees() / area, 0.05, 0.40);
        Assert.True(grid.CountFeature(FeatureKind.Stone) > 500 * scale);
        Assert.True(grid.CountFeature(FeatureKind.IronOre) > 200 * scale);

        // A lake: a body of water that does not reach the map's edge.
        (int lakes, int narrowRiver, int bigRiver) = Water(simulation);
        Assert.True(lakes > 0, "a lake");
        Assert.True(narrowRiver > 0, "a tributary: river water joined to the edge but too narrow for boats");
        Assert.True(bigRiver > grid.Height * 8, "the main river brings boats along its whole length");

        // The settlers start on grass in a big stretch of land, never in a pocket.
        Assert.Equal(TerrainType.Grass, grid.TerrainAt(simulation.StartX, simulation.StartY));
        Assert.True(LandAround(grid, simulation.StartX, simulation.StartY) >= area * 0.15);
    }

    [Fact]
    public void TheSameSeedAndSizeGiveTheSameMap()
    {
        int cells = Cells("medium");
        WorldGrid a = MapGenerator.Generate(new MapGenParams(5, cells, cells)).Grid;
        WorldGrid b = MapGenerator.Generate(new MapGenParams(5, cells, cells)).Grid;
        Assert.Equal(a.Terrain, b.Terrain);
        Assert.Equal(a.Elevation, b.Elevation);
        Assert.Equal(a.Feature, b.Feature);
    }

    /// <summary>Lakes (water regions away from the edge), river cells too narrow for boats, and cells boats reach.</summary>
    private static (int Lakes, int NarrowRiver, int BigRiver) Water(Simulation simulation)
    {
        WorldGrid grid = simulation.Grid;
        int[] region = new int[grid.CellCount];
        var queue = new Queue<int>();
        int lakes = 0;
        int narrow = 0;
        int big = 0;
        int label = 0;
        for (int start = 0; start < grid.CellCount; start++)
        {
            if (region[start] != 0 || grid.Terrain[start] != (byte)TerrainType.Water)
            {
                continue;
            }

            label++;
            bool edge = false;
            int count = 0;
            int notBig = 0;
            region[start] = label;
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                int cell = queue.Dequeue();
                int x = cell % grid.Width;
                int y = cell / grid.Width;
                count++;
                edge |= x == 0 || y == 0 || x == grid.Width - 1 || y == grid.Height - 1;
                if (simulation.Buildings.IsBigRiver(x, y))
                {
                    big++;
                }
                else
                {
                    notBig++;
                }

                foreach ((int dx, int dy) in (ReadOnlySpan<(int, int)>)[(1, 0), (-1, 0), (0, 1), (0, -1)])
                {
                    if (grid.InBounds(x + dx, y + dy))
                    {
                        int n = grid.Index(x + dx, y + dy);
                        if (region[n] == 0 && grid.Terrain[n] == (byte)TerrainType.Water)
                        {
                            region[n] = label;
                            queue.Enqueue(n);
                        }
                    }
                }
            }

            lakes += !edge && count >= 100 ? 1 : 0;
            narrow += edge ? notBig : 0;
        }

        return (lakes, narrow, big);
    }

    private static int LandAround(WorldGrid grid, int startX, int startY)
    {
        var seen = new bool[grid.CellCount];
        var queue = new Queue<int>();
        int start = grid.Index(startX, startY);
        seen[start] = true;
        queue.Enqueue(start);
        int count = 0;
        while (queue.Count > 0)
        {
            int cell = queue.Dequeue();
            count++;
            int x = cell % grid.Width;
            int y = cell / grid.Width;
            foreach ((int dx, int dy) in (ReadOnlySpan<(int, int)>)[(1, 0), (-1, 0), (0, 1), (0, -1)])
            {
                if (grid.InBounds(x + dx, y + dy))
                {
                    int n = grid.Index(x + dx, y + dy);
                    if (!seen[n] && grid.Terrain[n] is (byte)TerrainType.Grass or (byte)TerrainType.Shore)
                    {
                        seen[n] = true;
                        queue.Enqueue(n);
                    }
                }
            }
        }

        return count;
    }
}

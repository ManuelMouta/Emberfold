using Banished2.Sim.Core;
using Banished2.Sim.Navigation;
using Banished2.Sim.World;

namespace Banished2.Sim.Tests;

public class MapGeneratorTests
{
    private static ulong HashOf(WorldGrid grid)
    {
        StateHasher hasher = StateHasher.Create();
        grid.AddTo(ref hasher);
        return hasher.Value;
    }

    [Fact]
    public void SameSeedGivesTheSameMap()
    {
        GeneratedMap first = MapGenerator.Generate(new MapGenParams(123, 256, 256));
        GeneratedMap second = MapGenerator.Generate(new MapGenParams(123, 256, 256));

        Assert.Equal(HashOf(first.Grid), HashOf(second.Grid));
        Assert.Equal((first.StartX, first.StartY), (second.StartX, second.StartY));
    }

    [Fact]
    public void DifferentSeedsGiveDifferentMaps()
    {
        GeneratedMap first = MapGenerator.Generate(new MapGenParams(1, 128, 128));
        GeneratedMap second = MapGenerator.Generate(new MapGenParams(2, 128, 128));

        Assert.NotEqual(HashOf(first.Grid), HashOf(second.Grid));
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    [InlineData(987654321UL)]
    public void FullSizeMapsArePlayable(ulong seed)
    {
        GeneratedMap map = MapGenerator.Generate(new MapGenParams(seed));
        WorldGrid grid = map.Grid;
        double cells = grid.CellCount;

        // Enough room to build, a river to settle next to, wood and stone to start with.
        Assert.InRange(grid.CountTerrain(TerrainType.Grass) / cells, 0.45, 0.95);
        Assert.InRange(grid.CountTerrain(TerrainType.Water) / cells, 0.01, 0.30);
        Assert.InRange(grid.CountTrees() / cells, 0.05, 0.40);
        Assert.True(grid.CountFeature(FeatureKind.Stone) > 500);
        Assert.True(grid.CountFeature(FeatureKind.IronOre) > 200);
        Assert.True(grid.CountFeature(FeatureKind.BerryBush) > 200);

        // Features only stand on grass.
        for (int i = 0; i < grid.CellCount; i++)
        {
            if (grid.Feature[i] != (byte)FeatureKind.None)
            {
                Assert.Equal((byte)TerrainType.Grass, grid.Terrain[i]);
            }
        }

        Assert.Equal(TerrainType.Grass, grid.TerrainAt(map.StartX, map.StartY));
    }

    [Fact]
    public void MountainStyleHasMoreMountains()
    {
        int valleys = MapGenerator.Generate(new MapGenParams(5, 256, 256, TerrainStyle.Valleys)).Grid.CountTerrain(TerrainType.Mountain);
        int mountains = MapGenerator.Generate(new MapGenParams(5, 256, 256, TerrainStyle.Mountains)).Grid.CountTerrain(TerrainType.Mountain);

        Assert.True(mountains > valleys * 1.5);
    }

    [Fact]
    public void SizeMustBeAMultipleOfTheChunkSize()
    {
        Assert.Throws<ArgumentException>(() => new WorldGrid(100, 128));
    }
}

public class NavigationTests
{
    /// <summary>A flat grass map with a wall of water at x = 8 and a gap at y = 20.</summary>
    private static WorldGrid WalledGrid(bool withGap)
    {
        var grid = new WorldGrid(32, 32);
        for (int y = 0; y < grid.Height; y++)
        {
            if (!withGap || y != 20)
            {
                grid.Terrain[grid.Index(8, y)] = (byte)TerrainType.Water;
            }
        }

        return grid;
    }

    [Fact]
    public void FindsTheWayThroughTheGap()
    {
        WorldGrid grid = WalledGrid(withGap: true);
        var nav = new NavMap(grid);
        var finder = new PathFinder(grid.CellCount);
        var path = new List<int>();

        int start = grid.Index(2, 2);
        int goal = grid.Index(15, 2);
        Assert.True(finder.FindPath(nav, start, goal, path));

        Assert.Equal(start, path[0]);
        Assert.Equal(goal, path[^1]);
        Assert.Contains(grid.Index(8, 20), path);

        for (int i = 1; i < path.Count; i++)
        {
            int dx = Math.Abs((path[i] % grid.Width) - (path[i - 1] % grid.Width));
            int dy = Math.Abs((path[i] / grid.Width) - (path[i - 1] / grid.Width));
            Assert.True(dx <= 1 && dy <= 1 && dx + dy > 0, "Path must move one cell at a time.");
            Assert.NotEqual(NavMap.Blocked, nav.CostAt(path[i]));
        }
    }

    [Fact]
    public void UnreachableGoalsAreRejectedWithoutSearching()
    {
        WorldGrid grid = WalledGrid(withGap: false);
        var nav = new NavMap(grid);
        var finder = new PathFinder(grid.CellCount);
        var path = new List<int>();

        Assert.False(finder.FindPath(nav, grid.Index(2, 2), grid.Index(15, 2), path));
        Assert.Equal(0, finder.LastExpansions);
        Assert.Equal(2, nav.RegionCount);
        Assert.Equal(0, nav.RegionOf(grid.Index(8, 5)));
    }

    [Fact]
    public void DoesNotCutCorners()
    {
        var grid = new WorldGrid(32, 32);
        grid.Terrain[grid.Index(5, 4)] = (byte)TerrainType.Water;
        grid.Terrain[grid.Index(4, 5)] = (byte)TerrainType.Water;
        var nav = new NavMap(grid);
        var finder = new PathFinder(grid.CellCount);
        var path = new List<int>();

        Assert.True(finder.FindPath(nav, grid.Index(4, 4), grid.Index(5, 5), path));
        Assert.True(path.Count > 2, "The diagonal between two blocked cells must not be used.");
    }

    [Fact]
    public void PrefersOpenGroundOverForest()
    {
        var grid = new WorldGrid(32, 32);
        for (int x = 4; x <= 12; x++)
        {
            grid.SetFeature(x, 10, FeatureKind.Conifer, 200);
        }

        var nav = new NavMap(grid);
        var finder = new PathFinder(grid.CellCount);
        var path = new List<int>();

        Assert.True(finder.FindPath(nav, grid.Index(2, 10), grid.Index(14, 10), path));
        Assert.DoesNotContain(grid.Index(8, 10), path);
    }

    [Fact]
    public void RepeatedQueriesGiveIdenticalPaths()
    {
        WorldGrid grid = MapGenerator.Generate(new MapGenParams(9, 128, 128)).Grid;
        var nav = new NavMap(grid);
        var finder = new PathFinder(grid.CellCount);

        int start = -1;
        int goal = -1;
        for (int i = 0; i < grid.CellCount && goal < 0; i++)
        {
            if (nav.RegionOf(i) == 0)
            {
                continue;
            }

            if (start < 0)
            {
                start = i;
            }
            else if (nav.Reachable(start, i) && i > start + (grid.Width * 60))
            {
                goal = i;
            }
        }

        Assert.True(goal > 0, "Test map needs two distant reachable cells.");

        var first = new List<int>();
        var second = new List<int>();
        Assert.True(finder.FindPath(nav, start, goal, first));
        Assert.True(finder.FindPath(nav, goal, start, second));
        Assert.True(finder.FindPath(nav, start, goal, second));
        Assert.Equal(first, second);
    }
}

using Banished2.Sim.Core;

namespace Banished2.Sim.World;

public enum TerrainStyle : byte
{
    Valleys = 0,
    Mountains = 1,
}

/// <summary>Everything needed to regenerate a map exactly. Stored in save files.</summary>
public sealed record MapGenParams(
    ulong Seed,
    int Width = 512,
    int Height = 512,
    TerrainStyle Style = TerrainStyle.Valleys);

/// <summary>A freshly generated map plus the suggested location for the first settlers.</summary>
public sealed record GeneratedMap(WorldGrid Grid, int StartX, int StartY);

/// <summary>
/// Procedural map generation. Deterministic: the same parameters always give
/// the same map, because every random decision is a pure hash of (x, y, seed).
/// </summary>
public static class MapGenerator
{
    private const float RiverBedElevation = -1.8f;
    private const float RiverBankWidth = 10f;
    private const float MountainElevation = 7.5f;
    private const float MountainSlope = 0.75f;
    private const float ShoreElevation = 0.6f;
    private const int MaxWaterDistance = 32;
    private const float TributaryBedElevation = -1.2f;
    private const float TributaryBankWidth = 5f;
    private const float TributaryBankElevation = 0.25f;
    private const float LakeBedElevation = -1.5f;

    /// <summary>The settlers start on a stretch of walkable land with at least this share of the map.</summary>
    private const float MinStartRegion = 0.15f;

    /// <summary>The settlers start with a forest and some stone this close, on their side of any water.</summary>
    private const int StartMaterialsRadius = 32;

    private const int MinStartTrees = 200;

    private const int MinStartStone = 15;

    public static GeneratedMap Generate(MapGenParams parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);

        var grid = new WorldGrid(parameters.Width, parameters.Height);
        uint seed = (uint)Hashing.SplitMix64(parameters.Seed);

        GenerateElevation(grid, seed, parameters.Style);
        ClassifyTerrain(grid);
        byte[] waterDistance = ComputeWaterDistance(grid);
        GenerateFertility(grid, seed, waterDistance);
        PlaceFeatures(grid, seed);
        (int startX, int startY) = FindStart(grid, waterDistance);

        grid.MarkAllChanged();
        return new GeneratedMap(grid, startX, startY);
    }

    private static void GenerateElevation(WorldGrid grid, uint seed, TerrainStyle style)
    {
        var baseNoise = new Noise2D(seed + 1);
        var detailNoise = new Noise2D(seed + 2);
        var maskNoise = new Noise2D(seed + 3);
        var ridgeNoise = new Noise2D(seed + 4);
        var riverNoise = new Noise2D(seed + 5);

        (float maskLow, float maskHigh) = style == TerrainStyle.Mountains ? (-0.18f, 0.22f) : (0.08f, 0.48f);

        int width = grid.Width;
        int height = grid.Height;
        float[] elevation = grid.Elevation;

        // The main river runs roughly north to south: one centre x per row.
        float[] riverCentre = new float[height];
        float[] riverHalfWidth = new float[height];
        for (int y = 0; y < height; y++)
        {
            riverCentre[y] = (width * 0.5f)
                + (width * 0.24f * riverNoise.Fbm(17.3f, y / 170f, 3))
                + (9f * riverNoise.Sample(91.7f, y / 31f));
            riverHalfWidth[y] = 3.2f + (1.4f * riverNoise.Sample(5.5f, y / 55f));
        }

        Tributary[] tributaries = PlanTributaries(width, height, seed, riverCentre);
        Lake[] lakes = PlanLakes(width, height, seed, riverCentre, tributaries);
        var lakeNoise = new Noise2D(seed + 6);

        Parallel.For(0, height, y =>
        {
            float centre = riverCentre[y];
            float halfWidth = riverHalfWidth[y];
            float bankEdge = halfWidth + RiverBankWidth;
            int row = y * width;

            for (int x = 0; x < width; x++)
            {
                float riverDistance = MathF.Abs(x - centre);

                // Distance to the nearest tributary, and how far inside each lake the cell is.
                float tributaryDistance = float.MaxValue;
                float tributaryHalfWidth = 0f;
                foreach (Tributary tributary in tributaries)
                {
                    float c = tributary.CentreY[x];
                    if (!float.IsNaN(c))
                    {
                        float d = MathF.Abs(y - c) * tributary.Across[x];
                        if (d < tributaryDistance)
                        {
                            tributaryDistance = d;
                            tributaryHalfWidth = tributary.HalfWidth[x];
                        }
                    }
                }

                float lakeDepth = float.MaxValue; // < 1 inside a lake, in lake radii
                foreach (Lake lake in lakes)
                {
                    float dx = x - lake.X;
                    float dy = y - lake.Y;
                    float reach = lake.Radius * 2.6f;
                    if ((dx * dx) + (dy * dy) < reach * reach)
                    {
                        float d = (MathF.Sqrt((dx * dx) + (dy * dy)) / lake.Radius) + (0.28f * lakeNoise.Fbm(x / 16f, y / 16f, 2));
                        lakeDepth = MathF.Min(lakeDepth, d);
                    }
                }

                float rolling = baseNoise.Fbm(x / 170f, y / 170f, 5);
                float detail = detailNoise.Fbm(x / 28f, y / 28f, 3) * 0.35f;
                float mask = MathUtil.SmoothStep(maskLow, maskHigh, maskNoise.Fbm(x / 240f, y / 240f, 3))
                    * MathUtil.SmoothStep(14f, 70f, riverDistance)
                    * MathUtil.SmoothStep(8f, 45f, tributaryDistance)
                    * MathUtil.SmoothStep(1.1f, 2.5f, lakeDepth);
                float mountains = mask * (7f + (20f * ridgeNoise.Ridged(x / 75f, y / 75f, 4)));

                float value = 1.6f + (rolling * 2.6f) + detail + mountains;

                if (riverDistance < bankEdge)
                {
                    float t = MathUtil.SmoothStep(halfWidth, bankEdge, riverDistance);
                    value = MathF.Min(value, MathUtil.Lerp(RiverBedElevation, value, t));
                }

                // A tributary's water is exactly its width; its banks slope down to just above the water.
                if (tributaryDistance < tributaryHalfWidth)
                {
                    value = MathF.Min(value, TributaryBedElevation);
                }
                else if (tributaryDistance < tributaryHalfWidth + TributaryBankWidth)
                {
                    float t = MathUtil.SmoothStep(tributaryHalfWidth, tributaryHalfWidth + TributaryBankWidth, tributaryDistance);
                    value = MathF.Min(value, MathUtil.Lerp(TributaryBankElevation, value, t));
                }

                if (lakeDepth < 1.4f)
                {
                    float t = MathUtil.SmoothStep(0.7f, 1.4f, lakeDepth);
                    value = MathF.Min(value, MathUtil.Lerp(LakeBedElevation, value, t));
                }

                elevation[row + x] = value;
            }
        });
    }

    /// <summary>A narrow river from one side of the map to the main river: its centre row per column (NaN where it does not run).</summary>
    private sealed record Tributary(float[] CentreY, float[] Across, float[] HalfWidth);

    private readonly record struct Lake(float X, float Y, float Radius);

    /// <summary>Area of the map in large maps (512 × 512): tributaries and lakes scale with it.</summary>
    private static float AreaRatio(int width, int height) => width * height / (512f * 512f);

    /// <summary>
    /// One tributary on small and medium maps, two on large ones. Each rises at
    /// the west or east edge and wanders into the main river.
    /// </summary>
    private static Tributary[] PlanTributaries(int width, int height, uint seed, float[] riverCentre)
    {
        int count = AreaRatio(width, height) > 0.75f ? 2 : 1;
        var noise = new Noise2D(seed + 7);
        bool firstFromWest = (Hashing.Cell(0, 0, seed + 40) & 1) == 0;
        var tributaries = new Tributary[count];
        for (int i = 0; i < count; i++)
        {
            bool fromWest = firstFromWest == (i % 2 == 0);
            float band = (i + 0.2f + (0.6f * Hashing.Cell01(i, 1, seed + 40))) / count;
            float start = height * band;
            float[] centre = new float[width];
            float[] across = new float[width];
            float[] halfWidth = new float[width];
            float margin = 12f;
            for (int x = 0; x < width; x++)
            {
                centre[x] = Math.Clamp(
                    start + (height * 0.07f * noise.Fbm((x / 130f) + (i * 31.7f), 3.1f, 3)) + (3f * noise.Sample(x / 23f, 11.3f + i)),
                    margin,
                    height - 1 - margin);
                halfWidth[x] = 1.5f + (0.3f * noise.Sample(x / 40f, 57.1f + i));
            }

            for (int x = 0; x < width; x++)
            {
                float slope = (centre[Math.Min(width - 1, x + 1)] - centre[Math.Max(0, x - 1)]) * 0.5f;
                across[x] = 1f / MathF.Sqrt(1f + (slope * slope));
            }

            // It runs from its edge until it reaches the main river.
            for (int x = 0; x < width; x++)
            {
                int row = (int)centre[x];
                bool beyondRiver = fromWest ? x > riverCentre[row] : x < riverCentre[row];
                if (beyondRiver)
                {
                    centre[x] = float.NaN;
                }
            }

            tributaries[i] = new Tributary(centre, across, halfWidth);
        }

        return tributaries;
    }

    /// <summary>
    /// A few lakes, more on bigger maps, away from the edges, the main river,
    /// the tributaries and each other (so a lake never joins the big water).
    /// </summary>
    private static Lake[] PlanLakes(int width, int height, uint seed, float[] riverCentre, Tributary[] tributaries)
    {
        int wanted = (int)((AreaRatio(width, height) * 3f) + 0.5f) + (int)(Hashing.Cell(1, 0, seed + 41) & 1);
        var lakes = new List<Lake>(wanted);
        for (int attempt = 0; attempt < 200 && lakes.Count < wanted; attempt++)
        {
            float radius = 8f + (12f * Hashing.Cell01(attempt, 2, seed + 41));
            float clearance = radius * 1.6f;
            if (width <= 2f * (clearance + 12f) || height <= 2f * (clearance + 12f))
            {
                continue; // a test map too small for this lake
            }

            float x = clearance + 12f + ((width - (2f * (clearance + 12f))) * Hashing.Cell01(attempt, 0, seed + 42));
            float y = clearance + 12f + ((height - (2f * (clearance + 12f))) * Hashing.Cell01(attempt, 1, seed + 42));
            bool clear = MathF.Abs(x - riverCentre[(int)y]) > clearance + 30f;
            foreach (Tributary tributary in tributaries)
            {
                int from = Math.Max(0, (int)(x - clearance - 25f));
                int to = Math.Min(width - 1, (int)(x + clearance + 25f));
                for (int column = from; column <= to && clear; column++)
                {
                    float c = tributary.CentreY[column];
                    clear = float.IsNaN(c) || MathF.Abs(y - c) > clearance + 25f;
                }
            }

            foreach (Lake other in lakes)
            {
                float dx = x - other.X;
                float dy = y - other.Y;
                clear &= MathF.Sqrt((dx * dx) + (dy * dy)) > (radius + other.Radius) * 1.6f + 30f;
            }

            if (clear)
            {
                lakes.Add(new Lake(x, y, radius));
            }
        }

        return [.. lakes];
    }

    private static void ClassifyTerrain(WorldGrid grid)
    {
        int width = grid.Width;
        int height = grid.Height;
        float[] elevation = grid.Elevation;
        byte[] terrain = grid.Terrain;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int index = (y * width) + x;
                float value = elevation[index];

                TerrainType type;
                if (value < WorldGrid.WaterLevel)
                {
                    type = TerrainType.Water;
                }
                else
                {
                    float left = elevation[index - (x > 0 ? 1 : 0)];
                    float right = elevation[index + (x < width - 1 ? 1 : 0)];
                    float up = elevation[index - (y > 0 ? width : 0)];
                    float down = elevation[index + (y < height - 1 ? width : 0)];
                    float slope = MathF.Max(
                        MathF.Max(MathF.Abs(value - left), MathF.Abs(value - right)),
                        MathF.Max(MathF.Abs(value - up), MathF.Abs(value - down)));

                    type = value > MountainElevation || slope > MountainSlope
                        ? TerrainType.Mountain
                        : value < ShoreElevation ? TerrainType.Shore : TerrainType.Grass;
                }

                terrain[index] = (byte)type;
            }
        }
    }

    /// <summary>Breadth-first distance (in cells, capped) from every cell to the nearest water.</summary>
    private static byte[] ComputeWaterDistance(WorldGrid grid)
    {
        int width = grid.Width;
        int height = grid.Height;
        byte[] distance = new byte[grid.CellCount];
        Array.Fill(distance, (byte)MaxWaterDistance);

        int[] queue = new int[grid.CellCount];
        int head = 0;
        int tail = 0;
        for (int i = 0; i < grid.CellCount; i++)
        {
            if (grid.Terrain[i] == (byte)TerrainType.Water)
            {
                distance[i] = 0;
                queue[tail++] = i;
            }
        }

        while (head < tail)
        {
            int index = queue[head++];
            int next = distance[index] + 1;
            if (next >= MaxWaterDistance)
            {
                continue;
            }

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

            void Visit(int neighbour)
            {
                if (distance[neighbour] > next)
                {
                    distance[neighbour] = (byte)next;
                    queue[tail++] = neighbour;
                }
            }
        }

        return distance;
    }

    private static void GenerateFertility(WorldGrid grid, uint seed, byte[] waterDistance)
    {
        var noise = new Noise2D(seed + 10);
        int width = grid.Width;

        for (int index = 0; index < grid.CellCount; index++)
        {
            if (grid.Terrain[index] != (byte)TerrainType.Grass)
            {
                grid.Fertility[index] = 0;
                continue;
            }

            int x = index % width;
            int y = index / width;
            float nearWater = 1f - (MathF.Min(waterDistance[index], 24f) / 24f);
            float value = 42f
                + (26f * noise.Fbm(x / 85f, y / 85f, 3))
                + (26f * nearWater)
                - (2.2f * MathF.Max(grid.Elevation[index] - 2f, 0f));
            grid.Fertility[index] = (byte)Math.Clamp(value, 5f, 100f);
        }
    }

    private static void PlaceFeatures(WorldGrid grid, uint seed)
    {
        var forestNoise = new Noise2D(seed + 20);
        var speciesNoise = new Noise2D(seed + 21);
        var stoneNoise = new Noise2D(seed + 22);
        var ironNoise = new Noise2D(seed + 23);
        int width = grid.Width;

        for (int index = 0; index < grid.CellCount; index++)
        {
            if (grid.Terrain[index] != (byte)TerrainType.Grass)
            {
                continue;
            }

            int x = index % width;
            int y = index / width;

            float density = MathUtil.SmoothStep(-0.12f, 0.30f, forestNoise.Fbm(x / 105f, y / 105f, 4)) * 0.52f;
            if (Hashing.Cell01(x, y, seed + 30) < density)
            {
                float coniferChance = Math.Clamp(
                    0.30f + ((grid.Elevation[index] - 2f) * 0.10f) + (speciesNoise.Sample(x / 50f, y / 50f) * 0.35f),
                    0.05f,
                    0.95f);
                bool conifer = Hashing.Cell01(x, y, seed + 31) < coniferChance;
                grid.Feature[index] = (byte)(conifer ? FeatureKind.Conifer : FeatureKind.Broadleaf);
                grid.FeatureData[index] = (byte)(30f + (Hashing.Cell01(x, y, seed + 32) * 215f));
                continue;
            }

            if (density > 0.10f && Hashing.Cell01(x, y, seed + 33) < 0.03f)
            {
                grid.Feature[index] = (byte)FeatureKind.BerryBush;
                grid.FeatureData[index] = 100;
                continue;
            }

            bool stoneCluster = stoneNoise.Fbm(x / 30f, y / 30f, 2) > 0.36f && Hashing.Cell01(x, y, seed + 34) < 0.30f;
            if (stoneCluster || Hashing.Cell01(x, y, seed + 35) < 0.0025f)
            {
                grid.Feature[index] = (byte)FeatureKind.Stone;
                grid.FeatureData[index] = (byte)(2 + (Hashing.Cell(x, y, seed + 36) % 5));
                continue;
            }

            bool ironCluster = ironNoise.Fbm(x / 26f, y / 26f, 2) > 0.42f && Hashing.Cell01(x, y, seed + 37) < 0.22f;
            if (ironCluster || Hashing.Cell01(x, y, seed + 38) < 0.0010f)
            {
                grid.Feature[index] = (byte)FeatureKind.IronOre;
                grid.FeatureData[index] = (byte)(2 + (Hashing.Cell(x, y, seed + 39) % 4));
            }
        }
    }

    /// <summary>
    /// Picks the settlers' starting cell: a large patch of flat grass, close to
    /// (but not on) the water, preferably near the middle of the map.
    /// </summary>
    private static (int X, int Y) FindStart(WorldGrid grid, byte[] waterDistance)
    {
        const int Radius = 14;
        const int Step = 8;

        int width = grid.Width;
        int height = grid.Height;

        // Summed-area table of grass cells, for O(1) window counts.
        int stride = width + 1;
        int[] sums = new int[stride * (height + 1)];
        for (int y = 0; y < height; y++)
        {
            int rowSum = 0;
            for (int x = 0; x < width; x++)
            {
                rowSum += grid.Terrain[(y * width) + x] == (byte)TerrainType.Grass ? 1 : 0;
                sums[((y + 1) * stride) + x + 1] = sums[(y * stride) + x + 1] + rowSum;
            }
        }

        int[] regionSize = LandRegions(grid, out int[] region);
        int minRegion = (int)(grid.CellCount * MinStartRegion);
        bool anyLargeRegion = false;
        foreach (int size in regionSize)
        {
            anyLargeRegion |= size >= minRegion;
        }

        var candidates = new List<(float Score, int Index)>();
        float windowArea = ((2 * Radius) + 1) * ((2 * Radius) + 1);

        for (int y = Radius; y < height - Radius; y += Step)
        {
            for (int x = Radius; x < width - Radius; x += Step)
            {
                int index = (y * width) + x;
                if (grid.Terrain[index] != (byte)TerrainType.Grass || (anyLargeRegion && regionSize[region[index]] < minRegion))
                {
                    continue; // never in a pocket closed off by rivers and mountains
                }

                int x0 = x - Radius;
                int y0 = y - Radius;
                int x1 = x + Radius + 1;
                int y1 = y + Radius + 1;
                int grass = sums[(y1 * stride) + x1] - sums[(y0 * stride) + x1] - sums[(y1 * stride) + x0] + sums[(y0 * stride) + x0];
                float grassRatio = grass / windowArea;

                int toWater = waterDistance[index];
                float waterScore = toWater is >= 5 and < MaxWaterDistance ? 0.25f : 0f;
                float dx = (x - (width * 0.5f)) / width;
                float dy = (y - (height * 0.5f)) / height;
                float centreScore = -MathF.Sqrt((dx * dx) + (dy * dy)) * 0.6f;

                candidates.Add((grassRatio + waterScore + centreScore, index));
            }
        }

        if (candidates.Count == 0)
        {
            return (width / 2, height / 2);
        }

        // Best first; the first with a forest and some stone within reach on its own
        // side of the water wins (else simply the best).
        candidates.Sort((a, b) => a.Score != b.Score ? b.Score.CompareTo(a.Score) : a.Index.CompareTo(b.Index));
        foreach ((float _, int index) in candidates)
        {
            if (HasMaterialsNearby(grid, region, index))
            {
                return (index % width, index / width);
            }
        }

        return (candidates[0].Index % width, candidates[0].Index / width);
    }

    /// <summary>Trees and stone within <see cref="StartMaterialsRadius"/> cells, on the same stretch of land.</summary>
    private static bool HasMaterialsNearby(WorldGrid grid, int[] region, int index)
    {
        int width = grid.Width;
        int cx = index % width;
        int cy = index / width;
        int label = region[index];
        int trees = 0;
        int stone = 0;
        for (int y = Math.Max(0, cy - StartMaterialsRadius); y <= Math.Min(grid.Height - 1, cy + StartMaterialsRadius); y++)
        {
            for (int x = Math.Max(0, cx - StartMaterialsRadius); x <= Math.Min(width - 1, cx + StartMaterialsRadius); x++)
            {
                int cell = (y * width) + x;
                if (region[cell] != label)
                {
                    continue;
                }

                var feature = (FeatureKind)grid.Feature[cell];
                trees += Features.IsTree(feature) ? 1 : 0;
                stone += feature == FeatureKind.Stone ? 1 : 0;
            }
        }

        return trees >= MinStartTrees && stone >= MinStartStone;
    }

    /// <summary>
    /// Labels the 4-connected stretches of walkable land (grass and shore) and
    /// returns the size of each; label 0 is water and rock.
    /// </summary>
    private static int[] LandRegions(WorldGrid grid, out int[] region)
    {
        int width = grid.Width;
        region = new int[grid.CellCount];
        var sizes = new List<int> { 0 };
        int[] queue = new int[grid.CellCount];
        for (int start = 0; start < grid.CellCount; start++)
        {
            if (region[start] != 0 || !Walkable(grid.Terrain[start]))
            {
                continue;
            }

            int label = sizes.Count;
            int head = 0;
            int tail = 0;
            queue[tail++] = start;
            region[start] = label;
            while (head < tail)
            {
                int cell = queue[head++];
                int x = cell % width;
                if (x > 0)
                {
                    Visit(cell - 1, region);
                }

                if (x < width - 1)
                {
                    Visit(cell + 1, region);
                }

                if (cell >= width)
                {
                    Visit(cell - width, region);
                }

                if (cell + width < grid.CellCount)
                {
                    Visit(cell + width, region);
                }
            }

            sizes.Add(tail);

            void Visit(int neighbour, int[] labels)
            {
                if (labels[neighbour] == 0 && Walkable(grid.Terrain[neighbour]))
                {
                    labels[neighbour] = label;
                    queue[tail++] = neighbour;
                }
            }
        }

        return [.. sizes];

        static bool Walkable(byte terrain) => terrain is (byte)TerrainType.Grass or (byte)TerrainType.Shore;
    }
}

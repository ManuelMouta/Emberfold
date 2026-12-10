using Emberfold.Sim.Core;
using Emberfold.Sim.World;
using Godot;

namespace Emberfold.Game;

/// <summary>
/// Draws the ground: one mesh per 32x32 chunk, so the engine can skip chunks
/// outside the view and only changed chunks ever need rebuilding.
/// </summary>
public partial class TerrainView : Node3D
{
    private static readonly Color DryGrass = new(0.60f, 0.58f, 0.32f);
    private static readonly Color LushGrass = new(0.25f, 0.47f, 0.19f);
    private static readonly Color Sand = new(0.74f, 0.68f, 0.48f);
    private static readonly Color RiverBed = new(0.33f, 0.36f, 0.30f);
    private static readonly Color Snow = new(0.93f, 0.95f, 0.97f);

    private WorldGrid _grid = null!;
    private float[] _cornerHeight = [];
    private Color[] _cornerColor = [];
    private int _cornerStride;

    /// <summary>The material shared by every terrain chunk; seasons, overlays and the cursor drive it.</summary>
    public ShaderMaterial Material { get; private set; } = null!;

    public ShaderMaterial WaterMaterial { get; private set; } = null!;

    public void Build(WorldGrid grid, uint visualSeed, Texture2D mapData)
    {
        _grid = grid;
        _cornerStride = grid.Width + 1;
        ComputeCorners(visualSeed);

        Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/terrain.gdshader") };
        Material.SetShaderParameter("map_data", mapData);
        Material.SetShaderParameter("map_data_smooth", mapData);
        Material.SetShaderParameter("noise_tex", Art.TextureLibrary.Noise);
        Material.SetShaderParameter("albedo_array", Art.TextureLibrary.Albedo);
        Material.SetShaderParameter("map_size", new Vector2(grid.Width, grid.Height));
        ShaderMaterial material = Material;

        for (int chunkY = 0; chunkY < grid.ChunksY; chunkY++)
        {
            for (int chunkX = 0; chunkX < grid.ChunksX; chunkX++)
            {
                AddChild(new MeshInstance3D
                {
                    Name = $"Terrain_{chunkX}_{chunkY}",
                    Mesh = BuildChunkMesh(chunkX, chunkY),
                    MaterialOverride = material,
                    Position = new Vector3(chunkX * WorldGrid.ChunkSize, 0f, chunkY * WorldGrid.ChunkSize),
                    // Only mountains are tall enough to throw a shadow worth drawing.
                    CastShadow = HasMountain(chunkX, chunkY) ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
                });
            }
        }

        AddChild(BuildWater());
    }

    private bool HasMountain(int chunkX, int chunkY)
    {
        for (int y = chunkY * WorldGrid.ChunkSize; y < (chunkY + 1) * WorldGrid.ChunkSize; y++)
        {
            for (int x = chunkX * WorldGrid.ChunkSize; x < (chunkX + 1) * WorldGrid.ChunkSize; x++)
            {
                if (_grid.InBounds(x, y) && _grid.Terrain[_grid.Index(x, y)] == (byte)TerrainType.Mountain)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Ground height at a world position, interpolated between cell corners.</summary>
    public float HeightAt(float worldX, float worldZ)
    {
        float x = Math.Clamp(worldX, 0f, _grid.Width - 0.001f);
        float z = Math.Clamp(worldZ, 0f, _grid.Height - 0.001f);
        int x0 = (int)x;
        int z0 = (int)z;
        float fx = x - x0;
        float fz = z - z0;
        int i = (z0 * _cornerStride) + x0;
        float top = Mathf.Lerp(_cornerHeight[i], _cornerHeight[i + 1], fx);
        float bottom = Mathf.Lerp(_cornerHeight[i + _cornerStride], _cornerHeight[i + _cornerStride + 1], fx);
        return Mathf.Lerp(top, bottom, fz);
    }

    /// <summary>
    /// The simulation stores one value per cell; the mesh needs values at cell
    /// corners. Each corner takes the average of the cells that touch it.
    /// </summary>
    private void ComputeCorners(uint visualSeed)
    {
        int width = _grid.Width;
        int height = _grid.Height;
        _cornerHeight = new float[_cornerStride * (height + 1)];
        _cornerColor = new Color[_cornerStride * (height + 1)];

        for (int cornerY = 0; cornerY <= height; cornerY++)
        {
            for (int cornerX = 0; cornerX <= width; cornerX++)
            {
                float heightSum = 0f;
                float r = 0f;
                float g = 0f;
                float b = 0f;
                int count = 0;
                for (int dy = -1; dy <= 0; dy++)
                {
                    for (int dx = -1; dx <= 0; dx++)
                    {
                        int cellX = cornerX + dx;
                        int cellY = cornerY + dy;
                        if (!_grid.InBounds(cellX, cellY))
                        {
                            continue;
                        }

                        int index = _grid.Index(cellX, cellY);
                        heightSum += _grid.Elevation[index];
                        Color color = CellColor(index, cellX, cellY, visualSeed);
                        r += color.R;
                        g += color.G;
                        b += color.B;
                        count++;
                    }
                }

                int corner = (cornerY * _cornerStride) + cornerX;
                _cornerHeight[corner] = heightSum / count;
                _cornerColor[corner] = new Color(r / count, g / count, b / count);
            }
        }

        AddMountainRelief(visualSeed);
    }

    /// <summary>
    /// The simulation's mountains are smooth domes, which read as flat grey
    /// patches from afar (F-023). Ridges and gullies are added for display only,
    /// growing from nothing at the foot (where mines stand and people walk) to
    /// full height a few cells in. <see cref="HeightAt"/> includes them.
    /// </summary>
    private void AddMountainRelief(uint visualSeed)
    {
        const int Ramp = 6;
        const float Amplitude = 7f;
        int width = _grid.Width;
        int height = _grid.Height;

        // Cells from the nearest cell that is not mountain, up to Ramp (two passes of a chamfer distance).
        var depth = new byte[width * height];
        for (int pass = 0; pass < 2; pass++)
        {
            bool forward = pass == 0;
            for (int k = 0; k < width * height; k++)
            {
                int index = forward ? k : (width * height) - 1 - k;
                int x = index % width;
                int y = index / width;
                if (_grid.Terrain[index] != (byte)TerrainType.Mountain)
                {
                    depth[index] = 0;
                    continue;
                }

                int best = pass == 0 ? Ramp : depth[index];
                int step = forward ? -1 : 1;
                best = Math.Min(best, Neighbour(depth, x + step, y, width, height) + 1);
                best = Math.Min(best, Neighbour(depth, x, y + step, width, height) + 1);
                depth[index] = (byte)Math.Min(best, Ramp);
            }
        }

        for (int cornerY = 1; cornerY < height; cornerY++)
        {
            for (int cornerX = 1; cornerX < width; cornerX++)
            {
                int cell = _grid.Index(cornerX, cornerY);
                int inside = Math.Min(Math.Min(depth[cell], depth[cell - 1]), Math.Min(depth[cell - width], depth[cell - width - 1]));
                if (inside <= 1)
                {
                    continue;
                }

                // Ridged noise: sharp crests where the smooth noise crosses its middle.
                float broad = 1f - MathF.Abs((ValueNoise(cornerX / 11f, cornerY / 11f, visualSeed) * 2f) - 1f);
                float narrow = 1f - MathF.Abs((ValueNoise(cornerX / 4.5f, cornerY / 4.5f, visualSeed + 17u) * 2f) - 1f);
                float grit = ValueNoise(cornerX / 1.7f, cornerY / 1.7f, visualSeed + 31u);
                float relief = (broad * broad * 0.62f) + (narrow * narrow * 0.28f) + (grit * 0.10f);
                float ramp = Mathf.SmoothStep(1f, Ramp, inside);
                _cornerHeight[(cornerY * _cornerStride) + cornerX] += (relief - 0.25f) * Amplitude * ramp;
            }
        }
    }

    private static int Neighbour(byte[] depth, int x, int y, int width, int height) =>
        x < 0 || y < 0 || x >= width || y >= height ? 0 : depth[(y * width) + x];

    private static float ValueNoise(float x, float y, uint seed)
    {
        int x0 = (int)MathF.Floor(x);
        int y0 = (int)MathF.Floor(y);
        float fx = x - x0;
        float fy = y - y0;
        fx = fx * fx * (3f - (2f * fx));
        fy = fy * fy * (3f - (2f * fy));
        float top = Mathf.Lerp(Hashing.Cell01(x0, y0, seed), Hashing.Cell01(x0 + 1, y0, seed), fx);
        float bottom = Mathf.Lerp(Hashing.Cell01(x0, y0 + 1, seed), Hashing.Cell01(x0 + 1, y0 + 1, seed), fx);
        return Mathf.Lerp(top, bottom, fy);
    }

    private Color CellColor(int index, int x, int y, uint visualSeed)
    {
        float elevation = _grid.Elevation[index];
        float variation = (Hashing.Cell01(x, y, visualSeed) - 0.5f) * 0.05f;

        switch ((TerrainType)_grid.Terrain[index])
        {
            case TerrainType.Water:
                return RiverBed.Darkened(Math.Clamp(-elevation * 0.25f, 0f, 0.5f));
            case TerrainType.Shore:
                return Sand.Lightened(variation);
            case TerrainType.Pit:
                return new Color(0.24f, 0.20f, 0.16f).Lightened(variation);
            case TerrainType.Mountain:
                float grey = Mathf.Lerp(0.34f, 0.48f, Math.Clamp((elevation - 5f) / 18f, 0f, 1f)) + variation;
                var rock = new Color(grey, grey * 0.97f, grey * 0.92f);
                return rock.Lerp(Snow, Mathf.SmoothStep(20f, 26f, elevation));
            default:
                Color grass = DryGrass.Lerp(LushGrass, _grid.Fertility[index] / 100f);
                return new Color(grass.R + variation, grass.G + variation, grass.B + (variation * 0.5f));
        }
    }

    private ArrayMesh BuildChunkMesh(int chunkX, int chunkY)
    {
        const int Size = WorldGrid.ChunkSize;
        const int Side = Size + 1;

        var vertices = new Vector3[Side * Side];
        var normals = new Vector3[Side * Side];
        var colors = new Color[Side * Side];
        int originX = chunkX * Size;
        int originY = chunkY * Size;

        for (int localY = 0; localY < Side; localY++)
        {
            for (int localX = 0; localX < Side; localX++)
            {
                int cornerX = originX + localX;
                int cornerY = originY + localY;
                int i = (localY * Side) + localX;
                vertices[i] = new Vector3(localX, CornerHeight(cornerX, cornerY), localY);
                colors[i] = _cornerColor[(cornerY * _cornerStride) + cornerX];

                // Central differences over the whole map, so chunk borders have no seams.
                float left = CornerHeight(cornerX - 1, cornerY);
                float right = CornerHeight(cornerX + 1, cornerY);
                float up = CornerHeight(cornerX, cornerY - 1);
                float down = CornerHeight(cornerX, cornerY + 1);
                normals[i] = new Vector3(left - right, 2f, up - down).Normalized();
            }
        }

        var indices = new int[Size * Size * 6];
        int n = 0;
        for (int localY = 0; localY < Size; localY++)
        {
            for (int localX = 0; localX < Size; localX++)
            {
                int topLeft = (localY * Side) + localX;
                int topRight = topLeft + 1;
                int bottomLeft = topLeft + Side;
                int bottomRight = bottomLeft + 1;

                // Clockwise seen from above, which is the front face in Godot.
                indices[n++] = topLeft;
                indices[n++] = topRight;
                indices[n++] = bottomLeft;
                indices[n++] = topRight;
                indices[n++] = bottomRight;
                indices[n++] = bottomLeft;
            }
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.Index] = indices;

        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    private float CornerHeight(int cornerX, int cornerY)
    {
        cornerX = Math.Clamp(cornerX, 0, _grid.Width);
        cornerY = Math.Clamp(cornerY, 0, _grid.Height);
        return _cornerHeight[(cornerY * _cornerStride) + cornerX];
    }

    private MeshInstance3D BuildWater()
    {
        WaterMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/water.gdshader") };

        return new MeshInstance3D
        {
            Name = "Water",
            Mesh = new PlaneMesh { Size = new Vector2(_grid.Width, _grid.Height) },
            MaterialOverride = WaterMaterial,
            Position = new Vector3(_grid.Width * 0.5f, WorldGrid.WaterLevel - 0.12f, _grid.Height * 0.5f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }
}

using Banished2.Sim.Navigation;
using Banished2.Sim.World;
using Godot;

namespace Banished2.Game;

/// <summary>
/// A texture with one texel per map cell, read by the terrain shader for
/// overlays (and later roads and fields). Kept in sync with the simulation
/// through the chunk versions; uploaded at most a few times per second.
/// </summary>
/// <remarks>
/// Channel layout (RGBA8). Reserve new channels here before using them:
/// <list type="bullet">
/// <item>R: soil fertility, 0..255 (0 = not farmable).</item>
/// <item>G: walkability, 0 = blocked, otherwise 255 for the cheapest ground and lower for slower ground.</item>
/// <item>B: road kind × 100 (100 dirt road, 200 wooden bridge).</item>
/// <item>A: worn ground, 255 under buildings and yards (the shader blends it into packed earth), 128 on crop fields (tilled soil).</item>
/// </list>
/// </remarks>
public sealed class MapDataTexture
{
    private const double MinUploadInterval = 0.25;
    private const byte FieldGround = 128;

    /// <summary>
    /// Blue channel per road kind, read by the terrain shader: up to 0.6 is
    /// paved ground (dirt 100, stone 150 and a tunnel's land ends), above it nothing is painted (bridge 200).
    /// </summary>
    private static readonly byte[] RoadByte = [0, 100, 200, 150, 150, 0, 0, 0];

    private readonly WorldGrid _grid;
    private readonly NavMap _nav;
    private readonly Sim.Buildings.BuildingStore _buildings;
    private int _buildingsVersion = -1;
    private readonly byte[] _pixels;
    private readonly uint[] _seenVersion;
    private readonly Image _image;
    private double _sinceUpload = MinUploadInterval;
    private bool _dirty;

    public MapDataTexture(WorldGrid grid, NavMap nav, Sim.Buildings.BuildingStore buildings)
    {
        _grid = grid;
        _nav = nav;
        _buildings = buildings;
        _buildingsVersion = buildings.Version;
        _pixels = new byte[grid.CellCount * 4];
        _seenVersion = new uint[grid.ChunkCount];

        for (int chunk = 0; chunk < grid.ChunkCount; chunk++)
        {
            WriteChunk(chunk);
        }

        _image = Image.CreateFromData(grid.Width, grid.Height, false, Image.Format.Rgba8, _pixels);
        Texture = ImageTexture.CreateFromImage(_image);
    }

    public ImageTexture Texture { get; }

    /// <summary>Uploads to the GPU only when something changed, and not more often than every 0.25 s.</summary>
    public void Update(double delta)
    {
        _sinceUpload += delta;
        bool buildingsChanged = _buildingsVersion != _buildings.Version;
        _buildingsVersion = _buildings.Version;
        for (int chunk = 0; chunk < _grid.ChunkCount; chunk++)
        {
            uint version = _grid.FeatureVersion[chunk] + _grid.TerrainVersion[chunk];
            if (_seenVersion[chunk] != version || buildingsChanged)
            {
                WriteChunk(chunk);
                _dirty = true;
            }
        }

        if (_dirty && _sinceUpload >= MinUploadInterval)
        {
            _image.SetData(_grid.Width, _grid.Height, false, Image.Format.Rgba8, _pixels);
            Texture.Update(_image);
            _dirty = false;
            _sinceUpload = 0;
        }
    }

    private void WriteChunk(int chunk)
    {
        const int Size = WorldGrid.ChunkSize;
        int originX = chunk % _grid.ChunksX * Size;
        int originY = chunk / _grid.ChunksX * Size;
        for (int cy = 0; cy < Size; cy++)
        {
            int row = (originY + cy) * _grid.Width;
            for (int cx = 0; cx < Size; cx++)
            {
                int index = row + originX + cx;
                int cost = _nav.CostAt(index);
                int p = index * 4;
                _pixels[p] = (byte)(_grid.Fertility[index] * 255 / 100);
                _pixels[p + 1] = cost == NavMap.Blocked ? (byte)0 : (byte)Math.Clamp(255 - ((cost - NavMap.BaseCost) * 10), 40, 255);
                // Inside the rock a tunnel leaves no mark (its smoothed edge would draw a dirt line).
                _pixels[p + 2] = _grid.Road[index] == (byte)RoadKind.Tunnel && _grid.Terrain[index] == (byte)TerrainType.Mountain
                    ? (byte)0
                    : RoadByte[_grid.Road[index]];
                int building = _buildings.BuildingAt(index);
                byte ground = 0;
                if (building >= 0 && _buildings.DefOf(building).BecomesRoad == RoadKind.None)
                {
                    Sim.Data.BuildingDef def = _buildings.DefOf(building);
                    ground = def.IsField ? FieldGround : def.IsOrchard || def.IsPasture || def.IsCemetery ? (byte)0 : (byte)255; // orchards and pastures keep their grass
                }

                _pixels[p + 3] = ground;
            }
        }

        _seenVersion[chunk] = _grid.FeatureVersion[chunk] + _grid.TerrainVersion[chunk];
    }
}

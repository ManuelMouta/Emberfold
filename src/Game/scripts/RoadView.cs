using Banished2.Sim.World;
using Godot;

namespace Banished2.Game;

/// <summary>
/// Draws wooden bridges and tunnel mouths (dirt and stone roads are painted by
/// the terrain shader). They change rarely, so the whole set is rebuilt when
/// any chunk's ground changes.
/// </summary>
public partial class RoadView : Node3D
{
    /// <summary>Height of a bridge deck above the water surface, in metres.</summary>
    public const float DeckHeight = 0.45f;

    private WorldGrid _grid = null!;
    private MultiMeshInstance3D _decks = null!;
    private MultiMeshInstance3D _portals = null!;
    private TerrainPicker _picker = null!;
    private long _seenVersion = -1;

    public void Setup(WorldGrid grid, TerrainPicker picker)
    {
        _grid = grid;
        _picker = picker;
        _portals = new MultiMeshInstance3D
        {
            Name = "TunnelMouths",
            Multimesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = Art.BuildingModels.TunnelMouth(),
            },
            MaterialOverride = Art.ArtMaterials.Model,
        };
        AddChild(_portals);
        _decks = new MultiMeshInstance3D
        {
            Name = "BridgeDecks",
            Multimesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = Art.BuildingModels.BridgeDeck(),
            },
            MaterialOverride = Art.ArtMaterials.Model,
        };
        AddChild(_decks);
    }

    public override void _Process(double delta)
    {
        long version = 0;
        foreach (uint chunkVersion in _grid.TerrainVersion)
        {
            version += chunkVersion;
        }

        if (version == _seenVersion)
        {
            return;
        }

        _seenVersion = version;
        Rebuild();
    }

    private void Rebuild()
    {
        var transforms = new List<Transform3D>();
        var portals = new List<Transform3D>();
        for (int y = 0; y < _grid.Height; y++)
        {
            for (int x = 0; x < _grid.Width; x++)
            {
                int index = _grid.Index(x, y);
                if (_grid.Road[index] == (byte)RoadKind.Tunnel && _grid.Terrain[index] != (byte)TerrainType.Mountain)
                {
                    AddMouth(portals, x, y);
                }

                if (_grid.Road[index] != (byte)RoadKind.WoodenBridge)
                {
                    continue;
                }

                // The deck runs along the bridge: east-west if a neighbour that way is also road.
                bool alongX = IsRoad(x - 1, y) || IsRoad(x + 1, y);
                var basis = alongX ? Basis.Identity : new Basis(Vector3.Up, Mathf.Pi / 2f);
                transforms.Add(new Transform3D(basis, new Vector3(x + 0.5f, WorldGrid.WaterLevel + DeckHeight, y + 0.5f)));
            }
        }

        Fill(_decks.Multimesh, transforms);
        Fill(_portals.Multimesh, portals);
    }

    private static void Fill(MultiMesh multimesh, List<Transform3D> transforms)
    {
        multimesh.InstanceCount = transforms.Count;
        for (int i = 0; i < transforms.Count; i++)
        {
            multimesh.SetInstanceTransform(i, transforms[i]);
        }
    }

    /// <summary>A mouth on the land end of a tunnel, facing the rock it goes into.</summary>
    private void AddMouth(List<Transform3D> portals, int x, int y)
    {
        foreach ((int dx, int dy) in (ReadOnlySpan<(int, int)>)[(1, 0), (-1, 0), (0, 1), (0, -1)])
        {
            int nx = x + dx;
            int ny = y + dy;
            if (!_grid.InBounds(nx, ny) || _grid.Road[_grid.Index(nx, ny)] != (byte)RoadKind.Tunnel
                || _grid.Terrain[_grid.Index(nx, ny)] != (byte)TerrainType.Mountain)
            {
                continue;
            }

            // The model faces +X; turn it toward the rock.
            float yaw = -Mathf.Atan2(dy, dx);
            float ground = _picker.HeightAt(x + 0.5f, y + 0.5f);
            portals.Add(new Transform3D(new Basis(Vector3.Up, yaw), new Vector3(x + 0.5f, ground, y + 0.5f)));
        }
    }

    private bool IsRoad(int x, int y) => _grid.InBounds(x, y) && _grid.Road[_grid.Index(x, y)] != 0;
}

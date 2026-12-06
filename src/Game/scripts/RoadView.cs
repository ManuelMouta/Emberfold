using Banished2.Sim.World;
using Godot;

namespace Banished2.Game;

/// <summary>
/// Draws wooden bridges (dirt roads are painted by the terrain shader). Bridges
/// change rarely, so the whole set is rebuilt when any chunk's ground changes.
/// </summary>
public partial class RoadView : Node3D
{
    /// <summary>Height of a bridge deck above the water surface, in metres.</summary>
    public const float DeckHeight = 0.45f;

    private WorldGrid _grid = null!;
    private MultiMeshInstance3D _decks = null!;
    private long _seenVersion = -1;

    public void Setup(WorldGrid grid)
    {
        _grid = grid;
        _decks = new MultiMeshInstance3D
        {
            Name = "BridgeDecks",
            Multimesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = MeshLibrary.BridgeDeck(),
            },
            MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.9f },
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
        for (int y = 0; y < _grid.Height; y++)
        {
            for (int x = 0; x < _grid.Width; x++)
            {
                if (_grid.Road[_grid.Index(x, y)] != (byte)RoadKind.WoodenBridge)
                {
                    continue;
                }

                // The deck runs along the bridge: east-west if a neighbour that way is also road.
                bool alongX = IsRoad(x - 1, y) || IsRoad(x + 1, y);
                var basis = alongX ? Basis.Identity : new Basis(Vector3.Up, Mathf.Pi / 2f);
                transforms.Add(new Transform3D(basis, new Vector3(x + 0.5f, WorldGrid.WaterLevel + DeckHeight, y + 0.5f)));
            }
        }

        MultiMesh multimesh = _decks.Multimesh;
        multimesh.InstanceCount = transforms.Count;
        for (int i = 0; i < transforms.Count; i++)
        {
            multimesh.SetInstanceTransform(i, transforms[i]);
        }
    }

    private bool IsRoad(int x, int y) => _grid.InBounds(x, y) && _grid.Road[_grid.Index(x, y)] != 0;
}

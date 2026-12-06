using Banished2.Sim;
using Banished2.Sim.Buildings;
using Banished2.Sim.Villagers;
using Godot;

namespace Banished2.Game;

/// <summary>
/// The nomads waiting at the town hall's door (task 12.4): a small group of
/// figures standing in front of the hall while a group waits, one for each
/// nomad up to a dozen. Checked twice a second.
/// </summary>
public partial class NomadsView : Node3D
{
    private const double CheckSeconds = 0.5;
    private const int MaxFigures = 12;
    private const int Columns = 4;

    private Simulation _simulation = null!;
    private TerrainPicker _picker = null!;
    private MultiMeshInstance3D _men = null!;
    private MultiMeshInstance3D _women = null!;
    private double _since = CheckSeconds;
    private readonly List<Transform3D> _menTransforms = [];
    private readonly List<Transform3D> _womenTransforms = [];

    public void Setup(Simulation simulation, TerrainPicker picker)
    {
        _simulation = simulation;
        _picker = picker;
        _men = CreateFigures("NomadMen", Art.PeopleModels.Man(0));
        _women = CreateFigures("NomadWomen", Art.PeopleModels.Woman(0));
    }

    public override void _Process(double delta)
    {
        _since += delta;
        if (_since < CheckSeconds)
        {
            return;
        }

        _since = 0;
        _menTransforms.Clear();
        _womenTransforms.Clear();
        NomadSystem nomads = _simulation.Nomads;
        int hall = nomads.TownHall();
        int waiting = Math.Min(MaxFigures, nomads.Waiting);
        if (hall >= 0 && waiting > 0)
        {
            // Stood in the cells in front of the hall's south side, the side the nomads come to.
            BuildingStore buildings = _simulation.Buildings;
            (int x, int y, int w, int h) = buildings.RectOf(hall);
            float cx = x + (w * 0.5f);
            float front = y + h + 2.2f;
            for (int i = 0; i < waiting; i++)
            {
                int column = i % Columns;
                int row = i / Columns;
                float jitter = (((i * 37) % 11) / 11f - 0.5f) * 0.25f;
                float px = cx - 1.5f + (column * 1.0f) + jitter;
                float pz = front + (row * 0.9f) + (jitter * 0.5f);
                var position = new Vector3(px, _picker.HeightAt(px, pz), pz);
                var transform = new Transform3D(new Basis(Vector3.Up, Mathf.Pi), position);
                (i % 2 == 0 ? _menTransforms : _womenTransforms).Add(transform);
            }
        }

        Upload(_men, _menTransforms);
        Upload(_women, _womenTransforms);
    }

    private static void Upload(MultiMeshInstance3D node, List<Transform3D> transforms)
    {
        MultiMesh multimesh = node.Multimesh;
        multimesh.InstanceCount = transforms.Count;
        for (int i = 0; i < transforms.Count; i++)
        {
            multimesh.SetInstanceTransform(i, transforms[i]);
        }
    }

    private MultiMeshInstance3D CreateFigures(string name, Mesh mesh)
    {
        var node = new MultiMeshInstance3D
        {
            Name = name,
            Multimesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = mesh,
                CustomAabb = new Aabb(Vector3.Zero, new Vector3(_simulation.Grid.Width, 10f, _simulation.Grid.Height)),
            },
            MaterialOverride = Art.ArtMaterials.Model,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        };
        AddChild(node);
        return node;
    }
}

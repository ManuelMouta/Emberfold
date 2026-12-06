using Banished2.Sim;
using Banished2.Sim.Villagers;
using Godot;

namespace Banished2.Game;

/// <summary>
/// Draws a gravestone on every grave (task 10.4). Graves change only when
/// someone is buried or a stone crumbles, so the set is rebuilt then.
/// </summary>
public partial class GraveView : Node3D
{
    private Simulation _simulation = null!;
    private TerrainPicker _picker = null!;
    private MultiMeshInstance3D _stones = null!;
    private int _seenVersion = -1;

    public void Setup(Simulation simulation, TerrainPicker picker)
    {
        _simulation = simulation;
        _picker = picker;
        _stones = new MultiMeshInstance3D
        {
            Name = "Gravestones",
            Multimesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = Art.BuildingModels.Gravestone(),
                CustomAabb = new Aabb(Vector3.Zero, new Vector3(simulation.Grid.Width, 60f, simulation.Grid.Height)),
            },
            MaterialOverride = Art.ArtMaterials.Model,
        };
        AddChild(_stones);
    }

    public override void _Process(double delta)
    {
        GraveStore graves = _simulation.Villagers.Graves;
        if (graves.Version == _seenVersion)
        {
            return;
        }

        _seenVersion = graves.Version;
        int width = _simulation.Grid.Width;
        MultiMesh multimesh = _stones.Multimesh;
        multimesh.InstanceCount = graves.Slots.Count;
        int i = 0;
        for (int grave = 0; grave < graves.Slots.HighWater; grave++)
        {
            if (!graves.Slots.IsAlive(grave))
            {
                continue;
            }

            int cell = graves.CellOf(grave);
            float x = (cell % width) + 0.5f;
            float z = (cell / width) + 0.5f;

            // A slight lean and turn per grave, so the rows do not look stamped.
            float yaw = (((cell * 2654435761u) >> 24) / 255f - 0.5f) * 0.25f;
            var basis = new Basis(Vector3.Up, yaw);
            multimesh.SetInstanceTransform(i++, new Transform3D(basis, new Vector3(x, _picker.HeightAt(x, z), z)));
        }
    }
}

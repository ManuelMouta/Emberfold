using Emberfold.Sim;
using Emberfold.Sim.Buildings;
using Emberfold.Sim.World;
using Godot;

namespace Emberfold.Game;

/// <summary>
/// The merchants' boats (task 11.2): one moored off each trading post while a
/// merchant is there, alongside the pier. Checked twice a second.
/// </summary>
public partial class MerchantView : Node3D
{
    private const double CheckSeconds = 0.5;
    private Simulation _simulation = null!;
    private MultiMeshInstance3D _boats = null!;
    private double _since = CheckSeconds;
    private readonly List<Transform3D> _transforms = [];

    public void Setup(Simulation simulation)
    {
        _simulation = simulation;
        _boats = new MultiMeshInstance3D
        {
            Name = "MerchantBoats",
            Multimesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = Art.BuildingModels.MerchantBoat(),
                CustomAabb = new Aabb(Vector3.Zero, new Vector3(simulation.Grid.Width, 60f, simulation.Grid.Height)),
            },
            MaterialOverride = Art.ArtMaterials.Model,
        };
        AddChild(_boats);
    }

    public override void _Process(double delta)
    {
        _since += delta;
        if (_since < CheckSeconds)
        {
            return;
        }

        _since = 0;
        _transforms.Clear();
        BuildingStore buildings = _simulation.Buildings;
        for (int post = 0; post < buildings.Slots.HighWater; post++)
        {
            if (!buildings.Slots.IsAlive(post) || !buildings.DefOf(post).IsTradingPost || _simulation.Trade.MerchantAt(post) < 0)
            {
                continue;
            }

            (int x, int y, int w, int h) = buildings.RectOf(post);
            int side = BuildingView.SideFacing(_simulation.Grid, x, y, w, h, TerrainType.Water);

            // Out from the middle of the water side, beside the pier's end, lying along the shore.
            (float dx, float dz) = side switch { 0 => (0f, 1f), 1 => (-1f, 0f), 2 => (0f, -1f), _ => (1f, 0f) };
            float cx = x + (w * 0.5f);
            float cz = y + (h * 0.5f);
            float reach = ((side is 0 or 2 ? h : w) * 0.5f) + 3.2f;
            var position = new Vector3(cx + (dx * reach) + (dz * 2.0f), WorldGrid.WaterLevel, cz + (dz * reach) - (dx * 2.0f));
            float yaw = dx != 0 ? Mathf.Pi / 2f : 0f;
            _transforms.Add(new Transform3D(new Basis(Vector3.Up, yaw), position));
        }

        MultiMesh multimesh = _boats.Multimesh;
        multimesh.InstanceCount = _transforms.Count;
        for (int i = 0; i < _transforms.Count; i++)
        {
            multimesh.SetInstanceTransform(i, _transforms[i]);
        }
    }
}

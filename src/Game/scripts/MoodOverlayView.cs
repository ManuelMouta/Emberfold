using Banished2.Sim;
using Banished2.Sim.Buildings;
using Banished2.Sim.Villagers;
using Godot;

namespace Banished2.Game;

/// <summary>
/// The happiness overlay (task 10.5): a disc under every lived-in house,
/// red for unhappy households through yellow to green for content ones, and
/// a purple ring where someone is ill. Rebuilt twice a second while shown.
/// </summary>
public partial class MoodOverlayView : Node3D
{
    private const double RebuildSeconds = 0.5;
    private Simulation _simulation = null!;
    private TerrainPicker _picker = null!;
    private MultiMeshInstance3D _discs = null!;
    private MultiMeshInstance3D _rings = null!;
    private double _since = RebuildSeconds;
    private int[] _sum = [];
    private int[] _count = [];
    private bool[] _ill = [];

    public void Setup(Simulation simulation, TerrainPicker picker)
    {
        _simulation = simulation;
        _picker = picker;
        var bounds = new Aabb(Vector3.Zero, new Vector3(simulation.Grid.Width, 60f, simulation.Grid.Height));
        var material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            NoDepthTest = false,
        };
        _discs = Make("MoodDiscs", new CylinderMesh { TopRadius = 3.1f, BottomRadius = 3.1f, Height = 0.08f, RadialSegments = 24, Rings = 1 }, material, bounds);
        _rings = Make("IllnessRings", new TorusMesh { InnerRadius = 3.2f, OuterRadius = 3.7f, Rings = 24, RingSegments = 6 }, material, bounds);
        Visible = false;
    }

    private MultiMeshInstance3D Make(string name, Mesh mesh, Material material, Aabb bounds)
    {
        var instance = new MultiMeshInstance3D
        {
            Name = name,
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh, CustomAabb = bounds },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(instance);
        return instance;
    }

    public override void _Process(double delta)
    {
        if (!Visible)
        {
            _since = RebuildSeconds;
            return;
        }

        _since += delta;
        if (_since < RebuildSeconds)
        {
            return;
        }

        _since = 0;
        Rebuild();
    }

    private void Rebuild()
    {
        BuildingStore buildings = _simulation.Buildings;
        VillagerSystem villagers = _simulation.Villagers;
        VillagerStore store = villagers.Store;
        int high = buildings.Slots.HighWater;
        if (_sum.Length < high)
        {
            _sum = new int[high * 2];
            _count = new int[high * 2];
            _ill = new bool[high * 2];
        }

        Array.Clear(_sum, 0, high);
        Array.Clear(_count, 0, high);
        Array.Clear(_ill, 0, high);
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            int home = store.Slots.IsAlive(slot) ? villagers.HomeOf(slot) : -1;
            if (home >= 0 && home < high)
            {
                _sum[home] += store.Happiness[slot];
                _count[home]++;
                _ill[home] |= store.Disease[slot] != 0;
            }
        }

        int discs = 0;
        int rings = 0;
        for (int b = 0; b < high; b++)
        {
            discs += _count[b] > 0 ? 1 : 0;
            rings += _ill[b] ? 1 : 0;
        }

        MultiMesh discMesh = _discs.Multimesh;
        MultiMesh ringMesh = _rings.Multimesh;
        discMesh.InstanceCount = discs;
        ringMesh.InstanceCount = rings;
        int d = 0;
        int r = 0;
        for (int b = 0; b < high; b++)
        {
            if (_count[b] == 0)
            {
                continue;
            }

            (int x, int y, int w, int h) = buildings.RectOf(b);
            float cx = x + (w * 0.5f);
            float cz = y + (h * 0.5f);
            var at = new Transform3D(Basis.Identity, new Vector3(cx, _picker.HeightAt(cx, cz) + 0.12f, cz));
            discMesh.SetInstanceTransform(d, at);
            discMesh.SetInstanceColor(d++, MoodColour(_sum[b] / _count[b]));
            if (_ill[b])
            {
                ringMesh.SetInstanceTransform(r, at);
                ringMesh.SetInstanceColor(r++, new Color(0.62f, 0.25f, 0.85f, 0.95f));
            }
        }
    }

    /// <summary>Red at 0, yellow at 50 (the line of content), green at 100.</summary>
    private static Color MoodColour(int happiness)
    {
        float t = happiness / 100f;
        Color colour = t < 0.5f
            ? new Color(0.85f, 0.15f, 0.1f).Lerp(new Color(0.95f, 0.85f, 0.2f), t * 2f)
            : new Color(0.95f, 0.85f, 0.2f).Lerp(new Color(0.2f, 0.8f, 0.25f), (t - 0.5f) * 2f);
        colour.A = 0.9f;
        return colour;
    }
}

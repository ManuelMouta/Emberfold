using Emberfold.Sim;
using Emberfold.Sim.Buildings;
using Emberfold.Sim.Data;
using Emberfold.Sim.Farming;
using Godot;

namespace Emberfold.Game;

/// <summary>
/// Draws the orchards (task 8.2): a young-to-full-grown fruit tree on every
/// planted spot, with the seasons of the forest trees (same material), and
/// the fruit on the trees once it is ripe and until it is picked.
/// Orchards change slowly: the buffers are rebuilt twice a second.
/// </summary>
public partial class OrchardView : Node3D
{
    private const int TreeFloats = 20; // 3x4 transform + colour + custom (the features shader's layout)
    private const int FruitFloats = 16; // 3x4 transform + colour
    private const double RebuildSeconds = 0.5;

    /// <summary>Colour of each kind of fruit or nut; kinds without one look like apples.</summary>
    private static readonly Dictionary<string, Color> FruitColours = new()
    {
        ["apple"] = new Color(0.78f, 0.14f, 0.10f),
        ["cherry"] = new Color(0.55f, 0.04f, 0.08f),
        ["pear"] = new Color(0.78f, 0.80f, 0.30f),
        ["plum"] = new Color(0.36f, 0.16f, 0.42f),
        ["peach"] = new Color(0.95f, 0.58f, 0.30f),
        ["chestnut"] = new Color(0.42f, 0.26f, 0.12f),
        ["pecan"] = new Color(0.50f, 0.34f, 0.18f),
        ["walnut"] = new Color(0.52f, 0.58f, 0.30f),
    };

    private Simulation _simulation = null!;
    private TerrainPicker _picker = null!;
    private MultiMeshInstance3D _trees = null!;
    private MultiMeshInstance3D _fruit = null!;
    private float[] _treeBuffer = [];
    private float[] _fruitBuffer = [];
    private Color[] _colours = [];
    private double _sinceRebuild = RebuildSeconds;

    public void Setup(Simulation simulation, TerrainPicker picker, ShaderMaterial treeMaterial)
    {
        _simulation = simulation;
        _picker = picker;
        var bounds = new Aabb(Vector3.Zero, new Vector3(simulation.Grid.Width, 60f, simulation.Grid.Height));
        _trees = new MultiMeshInstance3D
        {
            Name = "OrchardTrees",
            Multimesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                UseCustomData = true,
                Mesh = Art.NatureModels.Broadleaf(far: true),
                CustomAabb = bounds,
            },
            MaterialOverride = treeMaterial,
        };
        _fruit = new MultiMeshInstance3D
        {
            Name = "OrchardFruit",
            Multimesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                Mesh = Art.NatureModels.FruitCluster(),
                CustomAabb = bounds,
            },
            MaterialOverride = Art.ArtMaterials.Model,
        };
        AddChild(_trees);
        AddChild(_fruit);

        FruitTreeDef[] kinds = simulation.Data.Config.Orchard.Trees;
        _colours = new Color[kinds.Length];
        for (int i = 0; i < kinds.Length; i++)
        {
            _colours[i] = FruitColours.TryGetValue(kinds[i].Id, out Color colour) ? colour : FruitColours["apple"];
        }
    }

    public override void _Process(double delta)
    {
        _sinceRebuild += delta;
        if (_sinceRebuild < RebuildSeconds)
        {
            return;
        }

        _sinceRebuild = 0;
        Rebuild();
    }

    private void Rebuild()
    {
        BuildingStore buildings = _simulation.Buildings;
        OrchardConfig config = _simulation.Data.Config.Orchard;
        int trees = 0;
        int fruit = 0;
        for (int slot = 0; slot < buildings.Slots.HighWater; slot++)
        {
            if (!buildings.Slots.IsAlive(slot) || !buildings.IsComplete(slot) || !buildings.DefOf(slot).IsOrchard || config.Trees.Length == 0)
            {
                continue;
            }

            int planted = buildings.CropPlanted(slot);
            int age = buildings.OrchardAgeDays(slot);
            float grown = Math.Clamp((float)age / (config.YearsToFullYield * OrchardSystem.DaysPerYear(_simulation.Data.Config)), 0f, 1f);
            float size = 0.22f + (0.38f * grown);
            bool ripe = buildings.CropStageOf(slot) == CropStage.Ripe && OrchardSystem.MaturityPercent(_simulation.Data.Config, age) > 0;
            int harvested = buildings.CropHarvested(slot);
            Color colour = _colours[buildings.CropOf(slot)];
            bool blighted = _simulation.Blight.IsBlighted(slot); // a blighted orchard drops its fruit and its leaves yellow (task 13.4)
            EnsureCapacity(ref _treeBuffer, _trees.Multimesh, TreeFloats, trees + planted);
            EnsureCapacity(ref _fruitBuffer, _fruit.Multimesh, FruitFloats, fruit + planted);
            for (int number = 0; number < planted; number++)
            {
                int cell = OrchardSystem.TreeCell(buildings, config, slot, number);
                float x = (cell % _simulation.Grid.Width) + 0.5f;
                float z = (cell / _simulation.Grid.Width) + 0.5f;
                float y = _picker.HeightAt(x, z) - 0.05f;
                float yaw = ((cell * 2654435761u) >> 8) / 16777216f * Mathf.Tau;
                float cos = Mathf.Cos(yaw) * size;
                float sin = Mathf.Sin(yaw) * size;
                int o = trees++ * TreeFloats;
                WriteTransform(_treeBuffer, o, cos, sin, size, x, y, z);
                _treeBuffer[o + 12] = blighted ? 0.78f : 1f;
                _treeBuffer[o + 13] = blighted ? 0.66f : 1f;
                _treeBuffer[o + 14] = blighted ? 0.34f : 0.95f;
                _treeBuffer[o + 15] = 1f;
                _treeBuffer[o + 16] = 0f; // never marked for gathering
                _treeBuffer[o + 17] = 0f;
                _treeBuffer[o + 18] = 0f;
                _treeBuffer[o + 19] = 0f;
                if (ripe && !blighted && number >= harvested)
                {
                    int f = fruit++ * FruitFloats;
                    WriteTransform(_fruitBuffer, f, cos, sin, size, x, y, z);
                    _fruitBuffer[f + 12] = colour.R;
                    _fruitBuffer[f + 13] = colour.G;
                    _fruitBuffer[f + 14] = colour.B;
                    _fruitBuffer[f + 15] = 1f;
                }
            }
        }

        Upload(_trees.Multimesh, _treeBuffer, trees, TreeFloats);
        Upload(_fruit.Multimesh, _fruitBuffer, fruit, FruitFloats);
    }

    private static void WriteTransform(float[] buffer, int o, float cos, float sin, float size, float x, float y, float z)
    {
        buffer[o + 0] = cos;
        buffer[o + 1] = 0f;
        buffer[o + 2] = sin;
        buffer[o + 3] = x;
        buffer[o + 4] = 0f;
        buffer[o + 5] = size;
        buffer[o + 6] = 0f;
        buffer[o + 7] = y;
        buffer[o + 8] = -sin;
        buffer[o + 9] = 0f;
        buffer[o + 10] = cos;
        buffer[o + 11] = z;
    }

    private static void Upload(MultiMesh multimesh, float[] buffer, int count, int floats)
    {
        multimesh.VisibleInstanceCount = count;
        if (count > 0)
        {
            RenderingServer.MultimeshSetBuffer(multimesh.GetRid(), new ReadOnlySpan<float>(buffer, 0, multimesh.InstanceCount * floats));
        }
    }

    private static void EnsureCapacity(ref float[] buffer, MultiMesh multimesh, int floats, int capacity)
    {
        if (multimesh.InstanceCount >= capacity)
        {
            return;
        }

        int size = Math.Max(capacity, Math.Max(128, multimesh.InstanceCount * 2));
        float[] grown = new float[size * floats];
        Array.Copy(buffer, grown, Math.Min(buffer.Length, grown.Length));
        buffer = grown;
        multimesh.InstanceCount = size;
    }
}

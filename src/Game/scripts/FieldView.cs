using Banished2.Sim;
using Banished2.Sim.Buildings;
using Banished2.Sim.Data;
using Godot;

namespace Banished2.Game;

/// <summary>
/// Draws the crops on every field (the tilled soil is the terrain shader's):
/// one clump per sown cell, shaped by the kind of crop (cereal stalks, leafy
/// rosettes, sprawling gourds), growing as the crop gathers degree-days, from
/// green to its ripe colour, brown when frost killed it, and short stubble once
/// reaped. Fields change slowly, so the buffers are rebuilt a few times a second.
/// </summary>
public partial class FieldView : Node3D
{
    private const int Floats = 16; // 3x4 transform + colour
    private const double RebuildSeconds = 0.3;

    private const int CerealMesh = 0;
    private const int LeafyMesh = 1;
    private const int SquashMesh = 2;
    private const int PumpkinMesh = 3;
    private const int PepperMesh = 4;
    private const int MeshCount = 5;

    private static readonly Color Dead = new(0.42f, 0.32f, 0.20f);
    private static readonly Color Stubble = new(0.74f, 0.64f, 0.40f);
    private static readonly Color Blighted = new(0.30f, 0.18f, 0.06f); // dark rust, unlike any ripe crop (task 13.4)

    /// <summary>How each crop looks: mesh, colour while growing, colour when ripe, full height.</summary>
    private static readonly Dictionary<string, (int Mesh, Color Young, Color Ripe, float Height)> Looks = new()
    {
        ["wheat"] = (CerealMesh, new Color(0.36f, 0.62f, 0.22f), new Color(0.86f, 0.70f, 0.30f), 0.85f),
        ["corn"] = (CerealMesh, new Color(0.30f, 0.58f, 0.20f), new Color(0.78f, 0.72f, 0.40f), 1.6f),
        ["beans"] = (LeafyMesh, new Color(0.30f, 0.56f, 0.20f), new Color(0.50f, 0.60f, 0.26f), 1.6f),
        ["cabbage"] = (LeafyMesh, new Color(0.42f, 0.66f, 0.38f), new Color(0.62f, 0.82f, 0.56f), 1.1f),
        ["potato"] = (LeafyMesh, new Color(0.30f, 0.52f, 0.22f), new Color(0.50f, 0.56f, 0.28f), 1.2f),
        ["peppers"] = (PepperMesh, new Color(0.85f, 1f, 0.85f), new Color(1f, 1f, 1f), 1.5f),
        ["squash"] = (SquashMesh, new Color(0.85f, 1f, 0.85f), new Color(1f, 1f, 1f), 1.0f),
        ["pumpkin"] = (PumpkinMesh, new Color(0.85f, 1f, 0.85f), new Color(1f, 1f, 1f), 1.05f),
    };

    private Simulation _simulation = null!;
    private TerrainPicker _picker = null!;
    private readonly MultiMeshInstance3D[] _nodes = new MultiMeshInstance3D[MeshCount];
    private readonly float[][] _buffers = new float[MeshCount][];
    private readonly int[] _counts = new int[MeshCount];
    private (int Mesh, Color Young, Color Ripe, float Height)[] _cropLooks = [];
    private double _sinceRebuild = RebuildSeconds;

    public void Setup(Simulation simulation, TerrainPicker picker)
    {
        _simulation = simulation;
        _picker = picker;
        Mesh[] meshes =
        [
            Art.CropModels.Cereal(),
            Art.CropModels.Leafy(),
            Art.CropModels.Fruiting(new Color(0.92f, 0.78f, 0.30f), new Vector3(0.09f, 0.07f, 0.13f), 2, 0.2f),
            Art.CropModels.Fruiting(new Color(0.88f, 0.48f, 0.12f), new Vector3(0.14f, 0.11f, 0.14f), 2, 0.2f),
            Art.CropModels.Fruiting(new Color(0.78f, 0.16f, 0.10f), new Vector3(0.035f, 0.06f, 0.035f), 4, 0.12f),
        ];
        for (int mesh = 0; mesh < MeshCount; mesh++)
        {
            _buffers[mesh] = [];
            _nodes[mesh] = new MultiMeshInstance3D
            {
                Name = $"Crops{mesh}",
                Multimesh = new MultiMesh
                {
                    TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                    UseColors = true,
                    Mesh = meshes[mesh],
                    CustomAabb = new Aabb(Vector3.Zero, new Vector3(simulation.Grid.Width, 60f, simulation.Grid.Height)),
                },
                MaterialOverride = Art.ArtMaterials.Model,
            };
            AddChild(_nodes[mesh]);
        }

        // Crops without a look of their own grow as wheat.
        CropDef[] crops = simulation.Data.Config.Farming.Crops;
        _cropLooks = new (int, Color, Color, float)[crops.Length];
        for (int i = 0; i < crops.Length; i++)
        {
            _cropLooks[i] = Looks.TryGetValue(crops[i].Id, out var look) ? look : Looks["wheat"];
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
        FarmingConfig farming = _simulation.Data.Config.Farming;
        Array.Clear(_counts);
        for (int field = 0; field < buildings.Slots.HighWater; field++)
        {
            if (!buildings.Slots.IsAlive(field) || !buildings.IsComplete(field) || !buildings.DefOf(field).IsField)
            {
                continue;
            }

            int crop = buildings.CropOf(field);
            (int mesh, Color young, Color ripe, float fullHeight) = _cropLooks[crop];
            int planted = buildings.CropPlanted(field);
            int harvested = buildings.CropHarvested(field);
            CropStage stage = buildings.CropStageOf(field);
            float growth = Math.Clamp((float)buildings.CropGrowth(field) / farming.Crops[crop].DegreeDaysToRipe, 0f, 1f);
            bool dead = stage == CropStage.Done && harvested < planted;
            Color colour = dead ? Dead : young.Lerp(ripe, Mathf.SmoothStep(0.6f, 1f, growth));
            float health = buildings.CropHealth(field) / 100f;
            colour = colour.Lerp(Dead, (1f - health) * 0.6f);
            if (_simulation.Blight.IsBlighted(field))
            {
                colour = colour.Lerp(Blighted, 0.8f);
            }

            EnsureCapacity(mesh, _counts[mesh] + planted);
            for (int number = 0; number < planted; number++)
            {
                bool reaped = number < harvested;
                if (reaped && mesh != CerealMesh)
                {
                    continue; // only cereals leave stubble
                }

                float height = reaped ? 0.10f : dead ? 0.28f : (0.12f + (0.88f * growth)) * fullHeight;
                int cell = buildings.FieldCell(field, number);
                float x = (cell % _simulation.Grid.Width) + 0.5f;
                float z = (cell / _simulation.Grid.Width) + 0.5f;
                WriteTo(_buffers[mesh], _counts[mesh]++, x, _picker.HeightAt(x, z) + 0.03f, z, height, reaped ? Stubble : colour);
            }
        }

        for (int mesh = 0; mesh < MeshCount; mesh++)
        {
            Upload(_nodes[mesh].Multimesh, _buffers[mesh], _counts[mesh]);
        }
    }

    private static void Upload(MultiMesh multimesh, float[] buffer, int count)
    {
        multimesh.VisibleInstanceCount = count;
        if (count > 0)
        {
            RenderingServer.MultimeshSetBuffer(multimesh.GetRid(), new ReadOnlySpan<float>(buffer, 0, multimesh.InstanceCount * Floats));
        }
    }

    private static void WriteTo(float[] buffer, int i, float x, float y, float z, float height, Color color)
    {
        int o = i * Floats;
        buffer[o + 0] = 1f;
        buffer[o + 1] = 0f;
        buffer[o + 2] = 0f;
        buffer[o + 3] = x;
        buffer[o + 4] = 0f;
        buffer[o + 5] = height;
        buffer[o + 6] = 0f;
        buffer[o + 7] = y;
        buffer[o + 8] = 0f;
        buffer[o + 9] = 0f;
        buffer[o + 10] = 1f;
        buffer[o + 11] = z;
        buffer[o + 12] = color.R;
        buffer[o + 13] = color.G;
        buffer[o + 14] = color.B;
        buffer[o + 15] = 1f;
    }

    private void EnsureCapacity(int mesh, int capacity)
    {
        MultiMesh multimesh = _nodes[mesh].Multimesh;
        if (multimesh.InstanceCount >= capacity)
        {
            return;
        }

        int size = Math.Max(capacity, Math.Max(256, multimesh.InstanceCount * 2));
        float[] buffer = new float[size * Floats];
        Array.Copy(_buffers[mesh], buffer, Math.Min(_buffers[mesh].Length, buffer.Length));
        _buffers[mesh] = buffer;
        multimesh.InstanceCount = size;
    }
}

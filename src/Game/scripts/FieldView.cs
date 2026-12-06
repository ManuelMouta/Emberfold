using Banished2.Sim;
using Banished2.Sim.Buildings;
using Banished2.Sim.Data;
using Godot;

namespace Banished2.Game;

/// <summary>
/// Draws the crops on every field: one tuft per sown cell, growing taller as
/// the crop gathers degree-days, green while it grows and golden when ripe,
/// brown when frost killed it, and short stubble once reaped. Fields change
/// slowly, so the whole MultiMesh is rebuilt a few times a second.
/// </summary>
public partial class FieldView : Node3D
{
    private const int Floats = 16; // 3x4 transform + colour
    private const double RebuildSeconds = 0.3;

    private static readonly Color Young = new(0.36f, 0.62f, 0.22f);
    private static readonly Color Ripe = new(0.86f, 0.70f, 0.30f);
    private static readonly Color Dead = new(0.42f, 0.32f, 0.20f);
    private static readonly Color Stubble = new(0.74f, 0.64f, 0.40f);

    private Simulation _simulation = null!;
    private TerrainPicker _picker = null!;
    private static readonly Color Soil = new(0.45f, 0.33f, 0.22f);

    private MultiMeshInstance3D _node = null!;
    private MultiMeshInstance3D _soil = null!;
    private float[] _buffer = [];
    private float[] _soilBuffer = [];
    private double _sinceRebuild = RebuildSeconds;

    public void Setup(Simulation simulation, TerrainPicker picker)
    {
        _simulation = simulation;
        _picker = picker;
        _node = new MultiMeshInstance3D
        {
            Name = "Crops",
            Multimesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                Mesh = MeshLibrary.CropTuft(),
                CustomAabb = new Aabb(Vector3.Zero, new Vector3(simulation.Grid.Width, 60f, simulation.Grid.Height)),
            },
            MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.95f },
        };
        AddChild(_node);

        // Ploughed ground, one tile per cell so it follows the slope of the land.
        _soil = new MultiMeshInstance3D
        {
            Name = "Soil",
            Multimesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                Mesh = new BoxMesh { Size = new Vector3(1f, 0.06f, 1f) },
                CustomAabb = new Aabb(Vector3.Zero, new Vector3(simulation.Grid.Width, 60f, simulation.Grid.Height)),
            },
            MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 1f },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_soil);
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
        int count = 0;
        int tiles = 0;
        for (int field = 0; field < buildings.Slots.HighWater; field++)
        {
            if (!buildings.Slots.IsAlive(field) || !buildings.IsComplete(field) || !buildings.DefOf(field).IsField)
            {
                continue;
            }

            int planted = buildings.CropPlanted(field);
            int harvested = buildings.CropHarvested(field);
            CropStage stage = buildings.CropStageOf(field);
            float growth = Math.Clamp((float)buildings.CropGrowth(field) / farming.DegreeDaysToRipe, 0f, 1f);
            bool dead = stage == CropStage.Done && harvested < planted;
            Color crop = dead ? Dead : Young.Lerp(Ripe, Mathf.SmoothStep(0.6f, 1f, growth));
            float health = buildings.CropHealth(field) / 100f;
            crop = crop.Lerp(Dead, (1f - health) * 0.6f);
            int area = buildings.Area(field);
            EnsureCapacity(count + planted);
            EnsureSoilCapacity(tiles + area);
            for (int number = 0; number < area; number++)
            {
                int tile = buildings.FieldCell(field, number);
                float tx = (tile % _simulation.Grid.Width) + 0.5f;
                float tz = (tile / _simulation.Grid.Width) + 0.5f;
                WriteTo(_soilBuffer, tiles++, tx, _picker.HeightAt(tx, tz) + 0.01f, tz, 1f, Soil);
            }

            for (int number = 0; number < planted; number++)
            {
                bool reaped = number < harvested;
                float height = reaped ? 0.08f : dead ? 0.25f : 0.08f + (0.62f * growth);
                int cell = buildings.FieldCell(field, number);
                float x = (cell % _simulation.Grid.Width) + 0.5f;
                float z = (cell / _simulation.Grid.Width) + 0.5f;
                WriteTo(_buffer, count++, x, _picker.HeightAt(x, z) + 0.03f, z, height, reaped ? Stubble : crop);
            }
        }

        Upload(_node.Multimesh, _buffer, count);
        Upload(_soil.Multimesh, _soilBuffer, tiles);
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

    private void EnsureSoilCapacity(int capacity)
    {
        if (_soil.Multimesh.InstanceCount >= capacity)
        {
            return;
        }

        int size = Math.Max(capacity, Math.Max(256, _soil.Multimesh.InstanceCount * 2));
        float[] buffer = new float[size * Floats];
        Array.Copy(_soilBuffer, buffer, Math.Min(_soilBuffer.Length, buffer.Length));
        _soilBuffer = buffer;
        _soil.Multimesh.InstanceCount = size;
    }

    private void EnsureCapacity(int capacity)
    {
        if (_node.Multimesh.InstanceCount >= capacity)
        {
            return;
        }

        int size = Math.Max(capacity, Math.Max(256, _node.Multimesh.InstanceCount * 2));
        float[] buffer = new float[size * Floats];
        Array.Copy(_buffer, buffer, Math.Min(_buffer.Length, buffer.Length));
        _buffer = buffer;
        _node.Multimesh.InstanceCount = size;
    }
}

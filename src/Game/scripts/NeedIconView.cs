using Banished2.Sim;
using Banished2.Sim.Buildings;
using Banished2.Sim.Data;
using Banished2.Sim.Villagers;
using Godot;

namespace Banished2.Game;

/// <summary>
/// Hunger and cold icons over villagers at risk and over lived-in houses
/// that have run out of food or firewood, as in the original. Rebuilt a few
/// times a second (needs change slowly); villager icons follow the drawn
/// positions every frame.
/// </summary>
public partial class NeedIconView : Node3D
{
    private const int Floats = 16; // 3x4 transform + custom data
    private const int AtlasCell = 64;
    private const float Hunger = 0f;
    private const float Cold = 1f;
    private const float VillagerHeadroom = 1.7f;
    private const float HouseHeadroom = 4.2f;
    private const double RescanSeconds = 0.25;

    private static readonly StringName AtlasParam = "atlas";

    private Simulation _simulation = null!;
    private VillagerView _villagers = null!;
    private TerrainPicker _picker = null!;
    private MultiMeshInstance3D _node = null!;
    private float[] _buffer = [];
    private int[] _iconSlot = [];      // villager slot (or -1 for a house) of each icon
    private float[] _iconKind = [];
    private Vector3[] _iconFixed = []; // house icon positions
    private int _count;
    private double _sinceScan = RescanSeconds;

    public void Setup(Simulation simulation, VillagerView villagers, TerrainPicker picker)
    {
        _simulation = simulation;
        _villagers = villagers;
        _picker = picker;
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/icon.gdshader") };
        material.SetShaderParameter(AtlasParam, BuildAtlas());
        _node = new MultiMeshInstance3D
        {
            Name = "NeedIcons",
            Multimesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseCustomData = true,
                Mesh = new QuadMesh { Size = Vector2.One },
                CustomAabb = new Aabb(Vector3.Zero, new Vector3(simulation.Grid.Width, 80f, simulation.Grid.Height)),
            },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_node);
        EnsureCapacity(64);
    }

    public override void _Process(double delta)
    {
        _sinceScan += delta;
        if (_sinceScan >= RescanSeconds)
        {
            _sinceScan = 0;
            Scan();
        }

        for (int i = 0; i < _count; i++)
        {
            Vector3 position = _iconSlot[i] >= 0
                ? _villagers.PositionOf(_iconSlot[i]) + new Vector3(0f, VillagerHeadroom, 0f)
                : _iconFixed[i];
            int o = i * Floats;
            _buffer[o + 0] = 1f;
            _buffer[o + 3] = position.X;
            _buffer[o + 5] = 1f;
            _buffer[o + 7] = position.Y;
            _buffer[o + 10] = 1f;
            _buffer[o + 11] = position.Z;
            _buffer[o + 12] = _iconKind[i];
        }

        MultiMesh multimesh = _node.Multimesh;
        multimesh.VisibleInstanceCount = _count;
        if (_count > 0)
        {
            RenderingServer.MultimeshSetBuffer(multimesh.GetRid(), new ReadOnlySpan<float>(_buffer, 0, multimesh.InstanceCount * Floats));
        }
    }

    /// <summary>Finds who and what needs an icon now.</summary>
    private void Scan()
    {
        _count = 0;
        NeedsConfig needs = _simulation.Data.Config.Needs;
        bool cold = _simulation.Villagers.ColdDegrees > 0;
        VillagerStore store = _simulation.Villagers.Store;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            if (!store.Slots.IsAlive(slot))
            {
                continue;
            }

            if (store.Fullness[slot] < needs.HungryAt / 2)
            {
                Add(slot, Hunger, Vector3.Zero);
            }
            else if (cold && store.Warmth[slot] < needs.FreezingAt * 2)
            {
                Add(slot, Cold, Vector3.Zero);
            }
        }

        BuildingStore buildings = _simulation.Buildings;
        for (int house = 0; house < buildings.Slots.HighWater; house++)
        {
            if (!buildings.Slots.IsAlive(house) || !buildings.IsHouse(house) || _simulation.Villagers.ResidentsOf(house) == 0)
            {
                continue;
            }

            (int x, int y, int width, int height) = buildings.RectOf(house);
            float cx = x + (width * 0.5f);
            float cz = y + (height * 0.5f);
            var top = new Vector3(cx, _picker.HeightAt(cx, cz) + HouseHeadroom, cz);
            if (buildings.AmountOfCategory(house, ResourceCategory.Food) == 0)
            {
                Add(-1, Hunger, top);
            }

            if (cold && buildings.HeatOf(house) == 0 && buildings.AmountOfCategory(house, ResourceCategory.Fuel) == 0)
            {
                Add(-1, Cold, top + new Vector3(0f, 1.2f, 0f));
            }
        }
    }

    private void Add(int slot, float kind, Vector3 position)
    {
        EnsureCapacity(_count + 1);
        _iconSlot[_count] = slot;
        _iconKind[_count] = kind;
        _iconFixed[_count] = position;
        _count++;
    }

    private void EnsureCapacity(int capacity)
    {
        if (_iconSlot.Length >= capacity)
        {
            return;
        }

        int size = Math.Max(capacity, _iconSlot.Length * 2);
        Array.Resize(ref _iconSlot, size);
        Array.Resize(ref _iconKind, size);
        Array.Resize(ref _iconFixed, size);
        _buffer = new float[size * Floats];
        _node.Multimesh.InstanceCount = size;
    }

    /// <summary>Draws the two icons into a small texture: a bowl on orange, a snowflake on blue.</summary>
    private static ImageTexture BuildAtlas()
    {
        Image image = Image.CreateEmpty(AtlasCell * 2, AtlasCell, false, Image.Format.Rgba8);
        Disc(image, 0, new Color(0.86f, 0.52f, 0.16f));
        Disc(image, 1, new Color(0.30f, 0.55f, 0.85f));
        var white = new Color(1f, 1f, 1f);

        // Hunger: fork and knife.
        Line(image, 0, 24, 16, 24, 48, white, 3);
        Line(image, 0, 19, 16, 19, 28, white, 2);
        Line(image, 0, 29, 16, 29, 28, white, 2);
        Line(image, 0, 19, 28, 29, 28, white, 2);
        Line(image, 0, 40, 16, 40, 48, white, 3);
        Line(image, 0, 40, 16, 44, 30, white, 3);

        // Cold: snowflake.
        for (int arm = 0; arm < 6; arm++)
        {
            float angle = arm * Mathf.Pi / 3f;
            int ex = 32 + (int)(Mathf.Cos(angle) * 18f);
            int ey = 32 + (int)(Mathf.Sin(angle) * 18f);
            Line(image, 1, 32, 32, ex, ey, white, 3);
        }

        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private static void Disc(Image image, int cell, Color color)
    {
        int ox = cell * AtlasCell;
        float r = (AtlasCell / 2f) - 2f;
        for (int y = 0; y < AtlasCell; y++)
        {
            for (int x = 0; x < AtlasCell; x++)
            {
                float dx = x + 0.5f - (AtlasCell / 2f);
                float dy = y + 0.5f - (AtlasCell / 2f);
                float d = Mathf.Sqrt((dx * dx) + (dy * dy));
                if (d <= r)
                {
                    image.SetPixel(ox + x, y, d > r - 3f ? new Color(0.1f, 0.08f, 0.06f) : color);
                }
            }
        }
    }

    private static void Line(Image image, int cell, int x0, int y0, int x1, int y1, Color color, int thickness)
    {
        int steps = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
        for (int i = 0; i <= steps; i++)
        {
            float t = steps == 0 ? 0f : (float)i / steps;
            int x = (int)Mathf.Round(x0 + ((x1 - x0) * t));
            int y = (int)Mathf.Round(y0 + ((y1 - y0) * t));
            for (int dy = -thickness / 2; dy <= thickness / 2; dy++)
            {
                for (int dx = -thickness / 2; dx <= thickness / 2; dx++)
                {
                    int px = Math.Clamp(x + dx, 0, AtlasCell - 1) + (cell * AtlasCell);
                    int py = Math.Clamp(y + dy, 0, AtlasCell - 1);
                    image.SetPixel(px, py, color);
                }
            }
        }
    }
}

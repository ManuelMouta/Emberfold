using Emberfold.Sim;
using Emberfold.Sim.Buildings;
using Emberfold.Sim.Data;
using Emberfold.Sim.Villagers;
using Godot;

namespace Emberfold.Game;

/// <summary>
/// Status icons over whatever needs the player's eye, as in the original:
/// villagers who are hungry, cold, sick or working without a tool; lived-in
/// houses out of food or firewood; sites and workplaces standing still (task
/// 24.2). Rebuilt a few times a second (these change slowly); villager icons
/// follow the drawn positions every frame. The options screen sizes or hides
/// them (task 24.5).
/// </summary>
public partial class NeedIconView : Node3D
{
    private const int Floats = 16; // 3x4 transform + custom data
    private const float VillagerHeadroom = 1.7f;
    private const float HouseHeadroom = 4.2f;
    private const float SiteHeadroom = 3.0f;
    private const float OpenGroundHeadroom = 2.5f; // fields, orchards and pastures
    private const double RescanSeconds = 0.25;

    private static readonly StringName AtlasParam = "atlas";
    private static readonly StringName CountParam = "icon_count";
    private static readonly StringName ScaleParam = "icon_scale";

    private Simulation _simulation = null!;
    private VillagerView _villagers = null!;
    private TerrainPicker _picker = null!;
    private MultiMeshInstance3D _node = null!;
    private ShaderMaterial _material = null!;
    private IconSize? _size;
    private float[] _buffer = [];
    private int[] _iconSlot = [];      // villager slot (or -1 for a building) of each icon
    private float[] _iconKind = [];
    private Vector3[] _iconFixed = []; // building icon positions
    private int[] _workers = [];       // people assigned per building slot, counted each scan
    private int _count;
    private double _sinceScan = RescanSeconds;

    /// <summary>How many icons show now (for the interface tour).</summary>
    public int Shown => Visible ? _count : 0;

    public void Setup(Simulation simulation, VillagerView villagers, TerrainPicker picker)
    {
        _simulation = simulation;
        _villagers = villagers;
        _picker = picker;
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/icon.gdshader") };
        _material.SetShaderParameter(AtlasParam, StatusIconAtlas.Build());
        _material.SetShaderParameter(CountParam, (float)StatusIconAtlas.Count);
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
            MaterialOverride = _material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_node);
        EnsureCapacity(64);
    }

    public override void _Process(double delta)
    {
        IconSize size = GameSettings.Current.Icons;
        if (size != _size)
        {
            _size = size;
            Visible = size != IconSize.Hidden;
            _material.SetShaderParameter(ScaleParam, GameSettings.ScaleOf(size));
        }

        if (!Visible)
        {
            _sinceScan = RescanSeconds; // look again as soon as they are shown
            return;
        }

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
        ScanVillagers();
        ScanBuildings();
    }

    /// <summary>One icon per person: the most urgent of hunger, cold, sickness and a missing tool.</summary>
    private void ScanVillagers()
    {
        NeedsConfig needs = _simulation.Data.Config.Needs;
        bool cold = _simulation.Villagers.ColdDegrees > 0;

        // Without a tool only counts when there is none to fetch: otherwise they are on their way to one.
        bool toolless = true;
        for (int r = 0; r < _simulation.Data.Resources.Count; r++) // by index: foreach would allocate on every scan
        {
            ResourceDef resource = _simulation.Data.Resources[r];
            if (resource.Category == ResourceCategory.Tool && _simulation.Buildings.TotalStock(resource.Index) > 0)
            {
                toolless = false;
            }
        }

        VillagerStore store = _simulation.Villagers.Store;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            if (!store.Slots.IsAlive(slot))
            {
                continue;
            }

            if (store.Fullness[slot] < needs.HungryAt / 2)
            {
                Add(slot, StatusIcon.Hunger, Vector3.Zero);
            }
            else if (cold && store.Warmth[slot] < needs.FreezingAt * 2)
            {
                Add(slot, StatusIcon.Cold, Vector3.Zero);
            }
            else if (_simulation.Villagers.DiseaseOf(slot) >= 0)
            {
                Add(slot, StatusIcon.Sick, Vector3.Zero);
            }
            else if (toolless && store.ToolWear[slot] == 0 && _simulation.Villagers.IsWorkingAdult(slot))
            {
                Add(slot, StatusIcon.NoTool, Vector3.Zero);
            }
        }
    }

    private void ScanBuildings()
    {
        BuildingStore buildings = _simulation.Buildings;
        VillagerSystem villagers = _simulation.Villagers;
        bool cold = villagers.ColdDegrees > 0;
        int warnBelow = _simulation.Data.Config.Wear.WarnBelow;
        if (_workers.Length < buildings.Slots.HighWater)
        {
            _workers = new int[Math.Max(buildings.Slots.HighWater, _workers.Length * 2)];
        }

        villagers.CountWorkers(_workers);
        for (int slot = 0; slot < buildings.Slots.HighWater; slot++)
        {
            if (!buildings.Slots.IsAlive(slot))
            {
                continue;
            }

            // Task 32.6: a building worn below the warning condition says so, above any other icon it has.
            BuildingDef worn = buildings.DefOf(slot);
            if (worn.WearPerYear > 0 && buildings.IsComplete(slot) && buildings.ConditionPercent(slot) < warnBelow)
            {
                Add(-1, StatusIcon.NeedsRepair, Above(slot, HouseHeadroom + 2.6f));
            }

            if (buildings.IsHouse(slot))
            {
                if (villagers.ResidentsOf(slot) == 0)
                {
                    continue;
                }

                Vector3 roof = Above(slot, HouseHeadroom);
                if (buildings.AmountOfCategory(slot, ResourceCategory.Food) == 0)
                {
                    Add(-1, StatusIcon.Hunger, roof);
                }

                if (cold && buildings.HeatOf(slot) == 0 && buildings.AmountOfCategory(slot, ResourceCategory.Fuel) == 0)
                {
                    Add(-1, StatusIcon.Cold, roof + new Vector3(0f, 1.2f, 0f));
                }

                continue;
            }

            BuildingStop stop = villagers.StopOf(slot, _workers[slot]);
            if (stop.NeedsAttention)
            {
                BuildingDef def = buildings.DefOf(slot);
                float height = !buildings.IsComplete(slot) ? SiteHeadroom
                    : def.IsField || def.IsOrchard || def.IsPasture ? OpenGroundHeadroom
                    : HouseHeadroom;
                Add(-1, IconOf(stop.Reason), Above(slot, height));
            }
        }
    }

    private static StatusIcon IconOf(StopReason reason) => reason switch
    {
        StopReason.Paused => StatusIcon.Paused,
        StopReason.TurnedOff => StatusIcon.TurnedOff,
        StopReason.AtLimit => StatusIcon.AtLimit,
        StopReason.NoMaterials or StopReason.NoInputs => StatusIcon.MissingGoods,
        StopReason.NoRoom => StatusIcon.NoRoom,
        StopReason.DepositSpent => StatusIcon.DepositSpent,
        _ => StatusIcon.Nobody, // no workers, or a site with no builders
    };

    private Vector3 Above(int building, float headroom)
    {
        (int x, int y, int width, int height) = _simulation.Buildings.RectOf(building);
        float cx = x + (width * 0.5f);
        float cz = y + (height * 0.5f);
        return new Vector3(cx, _picker.HeightAt(cx, cz) + headroom, cz);
    }

    private void Add(int slot, StatusIcon kind, Vector3 position)
    {
        EnsureCapacity(_count + 1);
        _iconSlot[_count] = slot;
        _iconKind[_count] = (float)kind;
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
}

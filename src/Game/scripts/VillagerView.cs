using Emberfold.Sim;
using Emberfold.Sim.Data;
using Emberfold.Sim.Villagers;
using Godot;

namespace Emberfold.Game;

/// <summary>
/// Draws every villager with one MultiMesh per body (and what they carry, and
/// the tools they work with, with more), updated each frame from the simulation. Positions are interpolated
/// between the last two ticks with <see cref="SimRunner.Alpha"/>, so motion is
/// smooth at any frame rate and game speed. No allocation per frame.
/// </summary>
public partial class VillagerView : Node3D
{
    private const int VillagerFloats = 16; // 3x4 transform + custom data
    private const int CarryFloats = 12;    // 3x4 transform
    private const float SelectRadiusPixels = 28f;

    /// <summary>Missing a body by this many pixels still counts as pointing at it.</summary>
    private const float BodySlipPixels = 8f;
    private const float BodyHeight = 1f;
    private const float BodyRadius = 0.22f;
    private const float ChildSize = 0.62f;
    private const float ElderSize = 0.94f;

    private static readonly Color Faded = new(0.62f, 0.6f, 0.56f);

    private static readonly Color[] Clothing =
    [
        new(0.55f, 0.27f, 0.20f), new(0.30f, 0.40f, 0.55f), new(0.45f, 0.50f, 0.30f), new(0.62f, 0.52f, 0.33f),
        new(0.40f, 0.30f, 0.45f), new(0.25f, 0.45f, 0.42f), new(0.65f, 0.40f, 0.22f), new(0.50f, 0.48f, 0.45f),
    ];

    private Simulation _simulation = null!;
    private SimRunner _runner = null!;
    private TerrainPicker _picker = null!;
    // Body shapes: 0 women, 1 men (children and elders are scaled and tinted).
    private const int Bodies = 2 * Art.PeopleModels.Variants;

    private readonly MultiMeshInstance3D[] _bodies = new MultiMeshInstance3D[Bodies];
    private readonly float[][] _bodyBuffers = new float[Bodies][];
    private readonly int[] _bodyCounts = new int[Bodies];

    // Carried goods: 0 logs, 1 stone, 2 iron, 3 a sack (everything else), 4 a bucket (firefighters, task 13.4).
    private const int BucketKind = 4;
    private readonly MultiMeshInstance3D[] _carried = new MultiMeshInstance3D[5];
    private readonly float[][] _carryBuffers = new float[5][];
    private readonly int[] _carryCounts = new int[5];
    // Tools in the hands or beside the worker (task 25.2), one MultiMesh each, indexed by HeldTool.
    private readonly MultiMeshInstance3D[] _tools = new MultiMeshInstance3D[Art.ToolModels.Count];
    private readonly float[][] _toolBuffers = new float[Art.ToolModels.Count][];
    private readonly int[] _toolCounts = new int[Art.ToolModels.Count];
    // Chips, grit and sparks off the blows: one instance per worker, shown only just after a blow.
    private MultiMeshInstance3D _chips = null!;
    private float[] _chipBuffer = [];
    private int _chipCount;
    private float[] _yaw = [];
    private int _showcaseNext;
    private Vector3[] _positions = [];
    private int _logIndex;
    private int _stoneIndex;
    private int _ironIndex;

    /// <summary>Material of the villagers; SeasonController may drive it later.</summary>
    public ShaderMaterial Material { get; private set; } = null!;

    public void Setup(Simulation simulation, SimRunner runner, TerrainPicker picker)
    {
        _simulation = simulation;
        _runner = runner;
        _picker = picker;
        GameData data = simulation.Data;
        _logIndex = data.Resource("log").Index;
        _stoneIndex = data.Resource("stone").Index;
        _ironIndex = data.Resource("iron").Index;

        Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/villager.gdshader") };
        var bounds = new Aabb(Vector3.Zero, new Vector3(simulation.Grid.Width, 60f, simulation.Grid.Height));

        // Body index: sex (0 women, 1 men) + 2 x look.
        for (int variant = 0; variant < Art.PeopleModels.Variants; variant++)
        {
            _bodies[variant * 2] = CreateMultiMesh($"Women{variant}", Art.PeopleModels.Woman(variant), useCustomData: true, bounds);
            _bodies[(variant * 2) + 1] = CreateMultiMesh($"Men{variant}", Art.PeopleModels.Man(variant), useCustomData: true, bounds);
        }

        foreach (MultiMeshInstance3D node in _bodies)
        {
            node.MaterialOverride = Material;
        }

        _carried[0] = CreateMultiMesh("CarriedLogs", Art.PeopleModels.CarriedLogs(), useCustomData: false, bounds);
        _carried[1] = CreateMultiMesh("CarriedStone", Art.PeopleModels.CarriedRock(new Color(0.6f, 0.59f, 0.56f)), useCustomData: false, bounds);
        _carried[2] = CreateMultiMesh("CarriedIron", Art.PeopleModels.CarriedRock(new Color(0.52f, 0.31f, 0.22f)), useCustomData: false, bounds);
        _carried[3] = CreateMultiMesh("CarriedSack", Art.PeopleModels.CarriedSack(), useCustomData: false, bounds);
        _carried[BucketKind] = CreateMultiMesh("CarriedBucket", Art.PeopleModels.CarriedBucket(), useCustomData: false, bounds);
        foreach (MultiMeshInstance3D node in _carried)
        {
            node.MaterialOverride = Art.ArtMaterials.Model;
        }

        // The tools use the people's shader and instance data, so the work pose moves them with the arm.
        for (int tool = 1; tool < Art.ToolModels.Count; tool++)
        {
            _tools[tool] = CreateMultiMesh($"Tool{(HeldTool)tool}", Art.ToolModels.Build((HeldTool)tool), useCustomData: true, bounds, shadow: false);
            _tools[tool].MaterialOverride = Material;
        }

        _chips = CreateMultiMesh("Chips", Art.ToolModels.Chips(), useCustomData: true, bounds, shadow: false);
        _chips.MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/chips.gdshader") };

        EnsureCapacity(simulation.Villagers.Store.Slots.Capacity);
    }

    /// <summary>Drawn position of a villager (feet), as of the last frame.</summary>
    /// <summary>
    /// Animation state for the shader (INSTANCE_CUSTOM.a): a walk phase, -1 to
    /// stand, or the work motion and stroke phase, on the same clock as the work sounds.
    /// </summary>
    private float Pose(int slot, bool moving, float now, out HeldTool tool)
    {
        tool = HeldTool.None;
        if (ShowcaseWork && !moving)
        {
            var shown = (WorkMotion)((_showcaseNext++ % (WorkMotions.MotionCount - 1)) + 1);
            tool = WorkMotions.ShowcaseTool(shown);
            return ShowcasePhase >= 0f ? -2f - (int)shown - (ShowcasePhase * 0.999f) : Working(shown, slot, now);
        }

        if (moving)
        {
            // A hunter going after a deer carries the bow.
            if (_simulation.Villagers.ActivityOf(slot) == Sim.Villagers.Activity.Hunting)
            {
                tool = HeldTool.Bow;
            }

            // Paused, walkers stand (their walk runs on the shader's clock); workers hold their pose.
            return _runner.Paused ? -1f : (slot % 7) / 7f;
        }

        (WorkMotion motion, tool) = WorkMotions.Read(_simulation, slot);
        if (motion == WorkMotion.None)
        {
            tool = HeldTool.None;
            return -1f;
        }

        if (WorkMotions.NeedsIron(tool) && _simulation.Villagers.Store.ToolWear[slot] == 0)
        {
            tool = HeldTool.None; // works bare-handed
        }

        return Working(motion, slot, now);
    }

    /// <summary>Which way a hunter stalking a deer must face to look at it; NaN when there is none.</summary>
    private float FacingDeer(int slot, float x, float z)
    {
        VillagerStore store = _simulation.Villagers.Store;
        if (store.FrontKind(slot) != ActionType.Hunt)
        {
            return float.NaN;
        }

        int front = (slot * VillagerStore.MaxActions) + store.ActionHead[slot];
        int deer = store.ActionTarget[front];
        Sim.Animals.DeerSystem herd = _simulation.Deer;
        if (deer < 0 || !herd.Slots.IsAlive(deer))
        {
            return float.NaN;
        }

        int cell = herd.Cell[deer];
        float dx = (cell % _simulation.Grid.Width) + 0.5f - x;
        float dz = (cell / _simulation.Grid.Width) + 0.5f - z;
        return (dx * dx) + (dz * dz) < 1e-4f ? float.NaN : Mathf.Atan2(dx, dz);
    }

    private static float Working(WorkMotion motion, int slot, float now)
    {
        float period = Audio.WorkRhythm.Period(motion);
        float phase = ((now + Audio.WorkRhythm.Offset(slot)) / period) % 1f;
        return -2f - (int)motion - (phase * 0.999f);
    }

    /// <summary>Photographs only (bench "arte-trabalho"): every standing villager shows a work pose, one kind each.</summary>
    public static bool ShowcaseWork { get; set; }

    /// <summary>Photographs only (bench "arte-golpe"): every showcase pose stopped at this point of its stroke; -1 to let them move.</summary>
    public static float ShowcasePhase { get; set; } = -1f;

    public Vector3 PositionOf(int slot) => slot < _positions.Length ? _positions[slot] : Vector3.Zero;

    /// <summary>
    /// The villager a ray passes closest to, or -1: how far along it they are, and by how
    /// much it misses their body (0 for a hit). The reach grows with the distance, so people
    /// can still be clicked from far away, where they are a few pixels tall.
    /// </summary>
    /// <param name="metresPerPixel">Size of a screen pixel one metre away from the camera.</param>
    public (int Slot, float Distance, bool OnBody) PickVillager(Vector3 origin, Vector3 direction, float metresPerPixel)
    {
        VillagerStore store = _simulation.Villagers.Store;
        int best = -1;
        float bestDistance = float.PositiveInfinity;
        float bestMiss = SelectRadiusPixels;
        for (int slot = 0; slot < store.Slots.HighWater && slot < _positions.Length; slot++)
        {
            if (!store.Slots.IsAlive(slot))
            {
                continue;
            }

            // The nearest points of the ray and of the upright line from feet to head.
            Vector3 toFeet = _positions[slot] - origin;
            float down = direction.Y;
            float flat = 1f - (down * down);
            float along = toFeet.Dot(direction);
            float height = flat < 1e-4f ? 0f : Math.Clamp(((along * down) - toFeet.Y) / flat, 0f, BodyHeight);
            Vector3 onBody = toFeet + new Vector3(0f, height, 0f);
            float distance = onBody.Dot(direction);
            if (distance <= 0f)
            {
                continue;
            }

            float gap = MathF.Max(0f, (onBody - (direction * distance)).Length() - BodyRadius);
            float miss = gap / (distance * metresPerPixel);
            if (miss < bestMiss || (miss == 0f && bestMiss == 0f && distance < bestDistance))
            {
                (best, bestDistance, bestMiss) = (slot, distance, miss);
            }
        }

        return (best, bestDistance, bestMiss <= BodySlipPixels);
    }

    public override void _Process(double delta)
    {
        VillagerStore store = _simulation.Villagers.Store;
        EnsureCapacity(store.Slots.Capacity);
        float alpha = _runner.Alpha;
        if (!_runner.Paused)
        {
            Audio.WorkRhythm.Now += (float)delta;
        }

        float now = Audio.WorkRhythm.Now;
        Array.Clear(_carryCounts);
        Array.Clear(_bodyCounts);
        Array.Clear(_toolCounts);
        _chipCount = 0;
        _showcaseNext = 0;

        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            if (!store.Slots.IsAlive(slot))
            {
                continue;
            }

            (float x, float z) = _simulation.Villagers.Position(slot);
            float px = store.PreviousX[slot];
            float pz = store.PreviousY[slot];
            float dx = x - px;
            float dz = z - pz;
            bool moving = (dx * dx) + (dz * dz) > 1e-6f;
            if (moving)
            {
                _yaw[slot] = Mathf.Atan2(dx, dz);
            }

            float wx = px + (dx * alpha);
            float wz = pz + (dz * alpha);
            float wy = _picker.HeightAt(wx, wz);
            int cellX = Math.Clamp((int)wx, 0, _simulation.Grid.Width - 1);
            int cellZ = Math.Clamp((int)wz, 0, _simulation.Grid.Height - 1);
            int cellIndex = _simulation.Grid.Index(cellX, cellZ);
            if (_simulation.Grid.Road[cellIndex] == (byte)Sim.World.RoadKind.WoodenBridge)
            {
                wy = Math.Max(wy, Sim.World.WorldGrid.WaterLevel + RoadView.DeckHeight);
            }
            else if (_simulation.Grid.Road[cellIndex] == (byte)Sim.World.RoadKind.Tunnel
                && _simulation.Grid.Terrain[cellIndex] == (byte)Sim.World.TerrainType.Mountain)
            {
                wy -= 40f; // inside the tunnel: out of sight under the rock
            }

            var position = new Vector3(wx, wy, wz);
            _positions[slot] = position;

            // Children are smaller; elders a little shorter, in faded clothes.
            Sim.Villagers.LifeStage stage = _simulation.Villagers.StageOf(slot);
            float size = stage switch
            {
                Sim.Villagers.LifeStage.Child => ChildSize,
                Sim.Villagers.LifeStage.Elder => ElderSize,
                _ => 1f,
            };
            float pose = Pose(slot, moving, now, out HeldTool tool);
            if (tool == HeldTool.Bow && !moving)
            {
                float facing = FacingDeer(slot, wx, wz);
                if (!float.IsNaN(facing))
                {
                    _yaw[slot] = facing;
                }
            }

            float cos = Mathf.Cos(_yaw[slot]) * size;
            float sin = Mathf.Sin(_yaw[slot]) * size;
            // The look is fixed per person; children never wear the hat and beard.
            int look = stage == Sim.Villagers.LifeStage.Child ? 0 : (int)(((uint)slot * 2654435761u) >> 31);
            int body = (store.Sex[slot] == Sim.Villagers.Sex.Female ? 0 : 1) + (look * 2);
            float[] bodyBuffer = _bodyBuffers[body];
            int o = _bodyCounts[body]++ * VillagerFloats;
            WriteTransform(bodyBuffer, o, cos, sin, position, size);
            Color clothes = Clothing[store.FamilyName[slot] % Clothing.Length];
            if (stage == Sim.Villagers.LifeStage.Elder)
            {
                clothes = clothes.Lerp(Faded, 0.55f);
            }
            bodyBuffer[o + 12] = clothes.R;
            bodyBuffer[o + 13] = clothes.G;
            bodyBuffer[o + 14] = clothes.B;
            bodyBuffer[o + 15] = pose;

            if (tool != HeldTool.None)
            {
                // The women's hands sit a little nearer the middle: move the tool sideways with them.
                int hand = Art.ToolModels.HandOf(tool);
                float shift = store.Sex[slot] == Sim.Villagers.Sex.Female ? -hand * Art.ToolModels.WomenHandShift : 0f;
                Vector3 held = position + new Vector3(cos * shift, 0f, -sin * shift);
                float[] toolBuffer = _toolBuffers[(int)tool];
                int t = _toolCounts[(int)tool]++ * VillagerFloats;
                WriteTransform(toolBuffer, t, cos, sin, held, size);
                toolBuffer[t + 12] = clothes.R;
                toolBuffer[t + 13] = clothes.G;
                toolBuffer[t + 14] = clothes.B;
                toolBuffer[t + 15] = pose;

                Color chips = WorkMotions.ChipsOf((WorkMotion)(int)(-pose - 2f), tool);
                if (pose <= -2f && chips.A > 0f)
                {
                    int c = _chipCount++ * VillagerFloats;
                    WriteTransform(_chipBuffer, c, cos, sin, held, size);
                    _chipBuffer[c + 12] = chips.R;
                    _chipBuffer[c + 13] = chips.G;
                    _chipBuffer[c + 14] = chips.B;
                    _chipBuffer[c + 15] = pose;
                }
            }

            if (store.CarryAmount[slot] > 0)
            {
                int resource = store.CarryResource[slot];
                int kind = resource == _logIndex ? 0 : resource == _stoneIndex ? 1 : resource == _ironIndex ? 2 : 3;
                {
                    WriteTransform(_carryBuffers[kind], _carryCounts[kind] * CarryFloats, cos, sin, position, size);
                    _carryCounts[kind]++;
                }
            }
            else if (_simulation.Villagers.ActivityOf(slot) == Sim.Villagers.Activity.FightingFire)
            {
                WriteTransform(_carryBuffers[BucketKind], _carryCounts[BucketKind] * CarryFloats, cos, sin, position, size);
                _carryCounts[BucketKind]++;
            }
        }

        for (int body = 0; body < _bodies.Length; body++)
        {
            Upload(_bodies[body], _bodyBuffers[body], _bodyCounts[body], VillagerFloats);
        }

        for (int kind = 0; kind < _carried.Length; kind++)
        {
            Upload(_carried[kind], _carryBuffers[kind], _carryCounts[kind], CarryFloats);
        }

        for (int tool = 1; tool < _tools.Length; tool++)
        {
            Upload(_tools[tool], _toolBuffers[tool], _toolCounts[tool], VillagerFloats);
        }

        Upload(_chips, _chipBuffer, _chipCount, VillagerFloats);
    }

    /// <summary>A yaw rotation (cos and sin already scaled) and a uniform size.</summary>
    private static void WriteTransform(float[] buffer, int o, float cos, float sin, Vector3 position, float size)
    {
        buffer[o + 0] = cos;
        buffer[o + 1] = 0f;
        buffer[o + 2] = sin;
        buffer[o + 3] = position.X;
        buffer[o + 4] = 0f;
        buffer[o + 5] = size;
        buffer[o + 6] = 0f;
        buffer[o + 7] = position.Y;
        buffer[o + 8] = -sin;
        buffer[o + 9] = 0f;
        buffer[o + 10] = cos;
        buffer[o + 11] = position.Z;
    }

    private static void Upload(MultiMeshInstance3D node, float[] buffer, int count, int floatsPerInstance)
    {
        MultiMesh multimesh = node.Multimesh;
        multimesh.VisibleInstanceCount = count;
        if (count > 0)
        {
            // The whole buffer must be sent (its size matches InstanceCount); unused
            // instances are hidden by VisibleInstanceCount.
            RenderingServer.MultimeshSetBuffer(multimesh.GetRid(), new ReadOnlySpan<float>(buffer, 0, multimesh.InstanceCount * floatsPerInstance));
        }
    }

    private void EnsureCapacity(int capacity)
    {
        if (_yaw.Length >= capacity)
        {
            return;
        }

        Array.Resize(ref _yaw, capacity);
        Array.Resize(ref _positions, capacity);
        for (int body = 0; body < _bodies.Length; body++)
        {
            _bodyBuffers[body] = new float[capacity * VillagerFloats];
            _bodies[body].Multimesh.InstanceCount = capacity;
        }

        for (int kind = 0; kind < _carried.Length; kind++)
        {
            _carryBuffers[kind] = new float[capacity * CarryFloats];
            _carried[kind].Multimesh.InstanceCount = capacity;
        }

        for (int tool = 1; tool < _tools.Length; tool++)
        {
            _toolBuffers[tool] = new float[capacity * VillagerFloats];
            _tools[tool].Multimesh.InstanceCount = capacity;
        }

        _chipBuffer = new float[capacity * VillagerFloats];
        _chips.Multimesh.InstanceCount = capacity;
    }

    private MultiMeshInstance3D CreateMultiMesh(string name, Mesh mesh, bool useCustomData, Aabb bounds, bool shadow = true)
    {
        var node = new MultiMeshInstance3D
        {
            Name = name,
            Multimesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseCustomData = useCustomData,
                Mesh = mesh,
                CustomAabb = bounds,
            },
            CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(node);
        return node;
    }
}

using Emberfold.Game.Art;
using Emberfold.Game.Audio;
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
/// <para>
/// How a person moves (task 28.3): the view picks a movement (<see cref="PoseClip"/>)
/// and how far through it they are, and fades from the one before it; the
/// joints are worked out in <c>person.gdshader</c>. A walk advances with the
/// ground covered, so the feet keep pace at any speed.
/// </para>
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

    /// <summary>Ground an adult covers in one cycle of the walk, two steps.</summary>
    public const float Stride = 0.95f;

    /// <summary>Above this the legs stop keeping up (fast game speeds): the feet slide instead of blurring.</summary>
    private const float MaxStepCycles = 3.2f;

    /// <summary>Seconds of the idle cycle.</summary>
    public const float IdlePeriod = 8f;

    /// <summary>Seconds to fade from one movement into the next.</summary>
    private const float FadeSeconds = 0.25f;

    /// <summary>Further than this in one frame is another person in the slot, or a jump of the camera's time.</summary>
    private const float JumpDistance = 1f;

    private const float TurnRate = 12f;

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

    // Animation state of each slot: the movement and phase now and before, the fade between them,
    // the walk cycles covered and where the slot was drawn last.
    private PoseClip[] _clip = [];
    private PoseClip[] _previousClip = [];
    private float[] _phase = [];
    private float[] _previousPhase = [];
    private float[] _fade = [];
    private float[] _walked = [];
    private Vector2[] _drawn = [];
    private bool[] _seen = [];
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

        Material = Art.PersonLook.Material();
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
        var chips = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/chips.gdshader") };
        chips.SetShaderParameter("pick_clip", (float)PoseClip.Pick);
        chips.SetShaderParameter("anvil_clip", (float)PoseClip.Anvil);
        chips.SetShaderParameter("axe_strike", Art.ToolModels.StrikeOf(HeldTool.Axe, PoseClip.Chop));
        chips.SetShaderParameter("pick_strike", Art.ToolModels.StrikeOf(HeldTool.Pick, PoseClip.Pick));
        chips.SetShaderParameter("anvil_strike", Art.ToolModels.StrikeOf(HeldTool.Hammer, PoseClip.Anvil));
        _chips.MaterialOverride = chips;

        EnsureCapacity(simulation.Villagers.Store.Slots.Capacity);
    }

    /// <summary>
    /// The movement a villager is making and how far through it (0..1), with
    /// the tool that goes with it. Work runs on the same clock as the work sounds.
    /// </summary>
    private (PoseClip Clip, float Phase) Movement(int slot, bool moving, Load load, float now, out HeldTool tool)
    {
        tool = HeldTool.None;
        if (ShowcaseWork && !moving)
        {
            var shown = (WorkMotion)((_showcaseNext++ % (WorkMotions.MotionCount - 1)) + 1);
            tool = WorkMotions.ShowcaseTool(shown);
            PoseClip posed = PoseLibrary.ClipOf(shown, tool);
            return (posed, ShowcasePhase >= 0f ? ShowcasePhase : WorkRhythm.Phase(shown, slot, now));
        }

        if (moving)
        {
            // A hunter going after a deer carries the bow.
            if (_simulation.Villagers.ActivityOf(slot) == Sim.Villagers.Activity.Hunting)
            {
                tool = HeldTool.Bow;
            }

            // Each starts the walk on their own foot, so a crowd does not march.
            float cycle = _walked[slot] + (slot * 0.618034f);
            return (PoseLibrary.Walking(load), cycle - MathF.Floor(cycle));
        }

        (WorkMotion motion, tool) = WorkMotions.Read(_simulation, slot);
        if (motion == WorkMotion.None)
        {
            tool = HeldTool.None;
            float breath = (now + (slot * 0.618034f * IdlePeriod)) / IdlePeriod;
            return (PoseLibrary.Standing(load), breath - MathF.Floor(breath));
        }

        PoseClip clip = PoseLibrary.ClipOf(motion, tool);
        if (WorkMotions.NeedsIron(tool) && _simulation.Villagers.Store.ToolWear[slot] == 0)
        {
            tool = HeldTool.None; // works bare-handed
        }

        return (clip, WorkRhythm.Phase(motion, slot, now));
    }

    private Load LoadOf(int slot, out int carried)
    {
        VillagerStore store = _simulation.Villagers.Store;
        carried = -1;
        if (store.CarryAmount[slot] > 0)
        {
            int resource = store.CarryResource[slot];
            carried = resource == _logIndex ? 0 : resource == _stoneIndex ? 1 : resource == _ironIndex ? 2 : 3;
            return carried is 1 or 2 ? Load.Chest : Load.Shoulder;
        }

        if (_simulation.Villagers.ActivityOf(slot) == Sim.Villagers.Activity.FightingFire)
        {
            carried = BucketKind;
            return Load.Bucket;
        }

        return Load.None;
    }

    /// <summary>Photographs only (bench "arte-trabalho"): every standing villager shows a work pose, one kind each.</summary>
    public static bool ShowcaseWork { get; set; }

    /// <summary>Photographs only (bench "arte-golpe"): every showcase pose stopped at this point of its stroke; -1 to let them move.</summary>
    public static float ShowcasePhase { get; set; } = -1f;

    /// <summary>Drawn position of a villager (feet), as of the last frame.</summary>
    public Vector3 PositionOf(int slot) => slot < _positions.Length ? _positions[slot] : Vector3.Zero;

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
                _seen[slot] = false;
                continue;
            }

            (float x, float z) = _simulation.Villagers.Position(slot);
            float px = store.PreviousX[slot];
            float pz = store.PreviousY[slot];
            float dx = x - px;
            float dz = z - pz;
            bool moving = (dx * dx) + (dz * dz) > 1e-6f;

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

            // Children are smaller; elders a little shorter, in faded clothes, stooping.
            Sim.Villagers.LifeStage stage = _simulation.Villagers.StageOf(slot);
            float size = stage switch
            {
                Sim.Villagers.LifeStage.Child => ChildSize,
                Sim.Villagers.LifeStage.Elder => ElderSize,
                _ => 1f,
            };
            bool elder = stage == Sim.Villagers.LifeStage.Elder;

            // The walk advances with the ground covered on screen.
            var at = new Vector2(wx, wz);
            float covered = _seen[slot] ? at.DistanceTo(_drawn[slot]) : 0f;
            bool arrived = !_seen[slot] || covered > JumpDistance;
            _seen[slot] = true;
            _drawn[slot] = at;
            if (!arrived)
            {
                _walked[slot] = (_walked[slot] + Math.Min(covered / (Stride * size), MaxStepCycles * (float)delta)) % 1f;
            }

            Load load = LoadOf(slot, out int carried);
            (PoseClip clip, float phase) = Movement(slot, moving, load, now, out HeldTool tool);

            // Turn towards where they go, or towards the deer they stalk, rather than snapping there.
            float facing = moving ? Mathf.Atan2(dx, dz) : tool == HeldTool.Bow ? FacingDeer(slot, wx, wz) : float.NaN;
            if (!float.IsNaN(facing))
            {
                _yaw[slot] = arrived ? facing : Mathf.LerpAngle(_yaw[slot], facing, 1f - Mathf.Exp(-TurnRate * (float)delta));
            }

            if (arrived || ShowcaseWork)
            {
                (_clip[slot], _previousClip[slot], _fade[slot]) = (clip, clip, 1f);
                _previousPhase[slot] = phase;
            }
            else if (clip != _clip[slot])
            {
                // A new movement: fade from where the old one stood.
                (_previousClip[slot], _previousPhase[slot], _fade[slot]) = (_clip[slot], _phase[slot], 0f);
                _clip[slot] = clip;
            }

            _phase[slot] = phase;
            _fade[slot] = Math.Min(1f, _fade[slot] + ((float)delta / FadeSeconds));
            float fade = _fade[slot] * _fade[slot] * (3f - (2f * _fade[slot]));
            var custom = new Color(
                (store.FamilyName[slot] % PersonLook.Clothing.Length) + (elder ? PersonLook.Elder : 0),
                PersonLook.Pack(clip, phase),
                PersonLook.Pack(_previousClip[slot], _previousPhase[slot]),
                fade);

            float cos = Mathf.Cos(_yaw[slot]) * size;
            float sin = Mathf.Sin(_yaw[slot]) * size;
            // The look is fixed per person; children never wear the hat and beard.
            int look = stage == Sim.Villagers.LifeStage.Child ? 0 : (int)(((uint)slot * 2654435761u) >> 31);
            bool female = store.Sex[slot] == Sim.Villagers.Sex.Female;
            int body = (female ? 0 : 1) + (look * 2);
            float[] bodyBuffer = _bodyBuffers[body];
            int o = _bodyCounts[body]++ * VillagerFloats;
            WriteTransform(bodyBuffer, o, cos, sin, position, size);
            WriteCustom(bodyBuffer, o, custom);

            if (tool != HeldTool.None)
            {
                // The women's hands sit a little nearer the middle: move the tool sideways with them.
                int hand = Art.ToolModels.HandOf(tool);
                float shift = female ? -hand * Art.ToolModels.WomenHandShift : 0f;
                Vector3 held = position + new Vector3(cos * shift, 0f, -sin * shift);
                float[] toolBuffer = _toolBuffers[(int)tool];
                int t = _toolCounts[(int)tool]++ * VillagerFloats;
                WriteTransform(toolBuffer, t, cos, sin, held, size);
                WriteCustom(toolBuffer, t, custom);

                WorkMotion motion = ShowcaseWork ? WorkMotion.None : moving ? WorkMotion.None : WorkMotions.Of(_simulation, slot);
                Color chips = WorkMotions.ChipsOf(motion, tool);
                if (chips.A > 0f && fade >= 1f)
                {
                    int c = _chipCount++ * VillagerFloats;
                    WriteTransform(_chipBuffer, c, cos, sin, held, size);
                    WriteCustom(_chipBuffer, c, new Color(chips.R, chips.G, chips.B, custom.G));
                }
            }

            if (carried >= 0)
            {
                // What is carried rides on the trunk, or hangs from the hand, as the body moves.
                Pose pose = PoseLibrary.Sample(clip, phase);
                if (fade < 1f)
                {
                    pose = PoseLibrary.Blend(PoseLibrary.Sample(_previousClip[slot], _previousPhase[slot]), pose, fade);
                }

                float stoop = elder ? PersonRig.StoopLean : 0f;
                Transform3D ride = carried == BucketKind ? PersonRig.HandOf(pose, right: true, stoop) : PersonRig.Torso(pose, stoop);
                if (carried == BucketKind && female)
                {
                    ride.Origin += new Vector3(-Art.ToolModels.WomenHandShift, 0f, 0f);
                }

                var standing = new Transform3D(new Vector3(cos, 0f, -sin), new Vector3(0f, size, 0f), new Vector3(sin, 0f, cos), position);
                WriteTransform(_carryBuffers[carried], _carryCounts[carried]++ * CarryFloats, standing * ride);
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

    private static void WriteCustom(float[] buffer, int o, Color custom)
    {
        buffer[o + 12] = custom.R;
        buffer[o + 13] = custom.G;
        buffer[o + 14] = custom.B;
        buffer[o + 15] = custom.A;
    }

    private static void WriteTransform(float[] buffer, int o, Transform3D transform)
    {
        Basis basis = transform.Basis;
        buffer[o + 0] = basis.Row0.X;
        buffer[o + 1] = basis.Row0.Y;
        buffer[o + 2] = basis.Row0.Z;
        buffer[o + 3] = transform.Origin.X;
        buffer[o + 4] = basis.Row1.X;
        buffer[o + 5] = basis.Row1.Y;
        buffer[o + 6] = basis.Row1.Z;
        buffer[o + 7] = transform.Origin.Y;
        buffer[o + 8] = basis.Row2.X;
        buffer[o + 9] = basis.Row2.Y;
        buffer[o + 10] = basis.Row2.Z;
        buffer[o + 11] = transform.Origin.Z;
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
        Array.Resize(ref _clip, capacity);
        Array.Resize(ref _previousClip, capacity);
        Array.Resize(ref _phase, capacity);
        Array.Resize(ref _previousPhase, capacity);
        Array.Resize(ref _fade, capacity);
        Array.Resize(ref _walked, capacity);
        Array.Resize(ref _drawn, capacity);
        Array.Resize(ref _seen, capacity);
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

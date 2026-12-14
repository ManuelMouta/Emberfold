using Emberfold.Game.Art;
using Emberfold.Game.Audio;
using Godot;

namespace Emberfold.Game;

/// <summary>
/// A bare stage to judge how people move (task 28.1), started with
/// <c>--stage=sheet</c> or <c>--stage=film</c> by <c>tools/anim-shots.sh</c>;
/// no game is loaded. The sheet shows one movement per row, frozen at eight
/// points of its cycle from left to right. The film plays them all, the
/// walkers crossing the stage at the game's own walking speed, and one figure
/// that keeps changing its mind, to show the fades. It draws with the game's
/// own material and movements, so what it shows is what the game shows.
/// </summary>
public partial class AnimationStage : Node3D
{
    private const int Phases = 8;
    private const float ColumnWidth = 1.35f;
    private const float RowHeight = 1.55f;

    /// <summary>Cells per second at 1x (config.jsonc: ticksPerSecond / ticksPerCell).</summary>
    private const float WalkSpeed = 2f;

    /// <summary>Frames before a sheet is photographed; the first also waits for the shaders.</summary>
    private const int SheetSettleFrames = 20;
    private const int FirstSettleFrames = 120;

    /// <summary>What one figure on the stage is doing.</summary>
    private readonly record struct Act(bool Walking, WorkMotion Motion, HeldTool Tool, int Carry, bool Female = false, float Size = 1f, bool Changing = false);

    // Carried loads: none, logs, stone, sack, bucket.
    private const int NoLoad = -1;

    private static readonly Act[] Movements =
    [
        new(true, WorkMotion.None, HeldTool.None, NoLoad),
        new(true, WorkMotion.None, HeldTool.None, NoLoad, Female: true),
        new(true, WorkMotion.None, HeldTool.None, 0),
        new(true, WorkMotion.None, HeldTool.None, 1),
        new(true, WorkMotion.None, HeldTool.None, 2, Female: true),
        new(true, WorkMotion.None, HeldTool.None, 3),
        new(true, WorkMotion.None, HeldTool.None, NoLoad, Size: 0.62f),
        new(false, WorkMotion.None, HeldTool.None, NoLoad),
        new(false, WorkMotion.Chop, HeldTool.Axe, NoLoad),
        new(false, WorkMotion.Pick, HeldTool.Pick, NoLoad),
        new(false, WorkMotion.Hammer, HeldTool.Hammer, NoLoad),
        new(false, WorkMotion.Anvil, HeldTool.Hammer, NoLoad),
        new(false, WorkMotion.Gather, HeldTool.Basket, NoLoad, Female: true),
        new(false, WorkMotion.Gather, HeldTool.SeedBag, NoLoad),
        new(false, WorkMotion.Gather, HeldTool.Pail, NoLoad, Female: true),
        new(false, WorkMotion.Reap, HeldTool.Scythe, NoLoad),
        new(false, WorkMotion.Cast, HeldTool.Rod, NoLoad),
        new(false, WorkMotion.Aim, HeldTool.Bow, NoLoad),
        new(false, WorkMotion.Handwork, HeldTool.None, NoLoad, Female: true),
    ];

    private const float FadeSeconds = 0.25f;

    private sealed class Figure
    {
        public Act Act;
        public MultiMeshInstance3D Body = null!;
        public MultiMeshInstance3D? Tool;
        public MultiMeshInstance3D? Load;
        public Vector3 Home;
        public float Phase;
        public PoseClip Clip;
        public PoseClip Previous;
        public float PreviousPhase;
        public float LastPhase;
        public float Fade = 1f;
    }

    private readonly List<Figure> _figures = [];
    private ShaderMaterial _material = null!;
    private bool _film;
    private string _output = string.Empty;
    private int _page;
    private int _frames;
    private float _time;

    public void Start(IReadOnlyDictionary<string, string> options)
    {
        _film = options.GetValueOrDefault("stage") == "film";
        _output = options.GetValueOrDefault("out", ProjectSettings.GlobalizePath("user://stage"));
        DirAccess.MakeDirRecursiveAbsolute(_output);

        // The project opens maximised: a fixed size gives the same pictures on every screen.
        Vector2I size = _film ? new Vector2I(1600, 760) : new Vector2I(2400, 1240);
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
        DisplayServer.WindowSetSize(size);
        _material = PersonLook.Material();
        BuildSurroundings();
        if (_film)
        {
            BuildFilm();
        }
        else
        {
            BuildSheet(0);
        }
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        _frames++;
        foreach (Figure figure in _figures)
        {
            Move(figure, (float)delta);
        }

        if (!_film && _frames == (_page == 0 ? FirstSettleFrames : SheetSettleFrames))
        {
            GetViewport().GetTexture().GetImage().SavePng($"{_output}/sheet-{_page + 1}.png");
            _page++;
            if (_page * RowsPerPage >= Movements.Length)
            {
                GetTree().Quit();
                return;
            }

            BuildSheet(_page);
        }
    }

    private const int RowsPerPage = 4;

    private void BuildSheet(int page)
    {
        Clear();
        _frames = 0;
        for (int row = 0; row < RowsPerPage; row++)
        {
            int movement = (page * RowsPerPage) + row;
            if (movement >= Movements.Length)
            {
                break;
            }

            for (int column = 0; column < Phases; column++)
            {
                var home = new Vector3((column - ((Phases - 1) * 0.5f)) * ColumnWidth, ((RowsPerPage - 1) - row) * RowHeight, 0f);
                Add(Movements[movement], home, column / (float)Phases);
            }

            AddGround(((RowsPerPage - 1) - row) * RowHeight, Phases * ColumnWidth);
        }

        AddCamera(Phases * ColumnWidth, RowsPerPage * RowHeight);
    }

    private void BuildFilm()
    {
        const int Columns = 7;
        const float Wide = 1.7f;
        Act[] acts = [.. Movements, new Act(true, WorkMotion.Chop, HeldTool.Axe, NoLoad, Changing: true)];
        int rows = (acts.Length + Columns - 1) / Columns;
        for (int i = 0; i < acts.Length; i++)
        {
            int column = i % Columns;
            int row = i / Columns;
            var home = new Vector3((column - ((Columns - 1) * 0.5f)) * Wide, ((rows - 1) - row) * RowHeight, 0f);
            Add(acts[i], home, 0f);
        }

        for (int row = 0; row < rows; row++)
        {
            AddGround(row * RowHeight, Columns * Wide);
        }

        AddCamera(Columns * Wide, rows * RowHeight);
    }

    private void Add(Act act, Vector3 home, float phase)
    {
        var figure = new Figure
        {
            Act = act,
            Home = home,
            Phase = phase,
            Body = Single(act.Female ? PeopleModels.Woman(0) : PeopleModels.Man(0), _material, true),
        };
        if (act.Tool != HeldTool.None)
        {
            figure.Tool = Single(ToolModels.Build(act.Tool), _material, true);
        }

        if (act.Carry != NoLoad)
        {
            ArrayMesh load = act.Carry switch
            {
                0 => PeopleModels.CarriedLogs(),
                1 => PeopleModels.CarriedRock(new Color(0.6f, 0.59f, 0.56f)),
                2 => PeopleModels.CarriedSack(),
                _ => PeopleModels.CarriedBucket(),
            };
            figure.Load = Single(load, ArtMaterials.Model, false);
        }

        _figures.Add(figure);
    }

    private static Load LoadOf(int carry) => carry switch
    {
        NoLoad => Load.None,
        1 or 2 => carry == 2 ? Load.Shoulder : Load.Chest,
        3 => Load.Bucket,
        _ => Load.Shoulder,
    };

    private void Move(Figure figure, float delta)
    {
        Act act = figure.Act;
        Vector3 position = figure.Home;
        Load load = LoadOf(act.Carry);

        // Profile, turned a little towards the camera.
        float yaw = Mathf.DegToRad(65f);
        bool walking = act.Walking;
        WorkMotion motion = act.Motion;
        HeldTool tool = act.Tool;
        if (act.Changing)
        {
            // Walks, stops to chop, stands about: every change should be a smooth one.
            int turn = (int)(_time / 1.2f) % 3;
            walking = turn == 0;
            motion = turn == 1 ? act.Motion : WorkMotion.None;
            tool = turn == 1 ? act.Tool : HeldTool.None;
        }

        PoseClip clip;
        float phase;
        if (walking)
        {
            clip = PoseLibrary.Walking(load);
            float cycle = figure.Phase;
            if (_film)
            {
                cycle = _time * WalkSpeed / (VillagerView.Stride * act.Size);
                if (!act.Changing)
                {
                    position.X += Mathf.PosMod((_time * WalkSpeed) + 0.8f, 1.6f) - 0.8f;
                }
            }

            phase = cycle - MathF.Floor(cycle);
        }
        else if (motion != WorkMotion.None)
        {
            clip = PoseLibrary.ClipOf(motion, tool);
            phase = _film ? WorkRhythm.Phase(motion, 0, _time) : figure.Phase;
        }
        else
        {
            clip = PoseLibrary.Standing(load);
            float breath = _film ? _time / VillagerView.IdlePeriod : figure.Phase;
            phase = breath - MathF.Floor(breath);
        }

        if (!_film)
        {
            (figure.Clip, figure.Previous, figure.Fade, figure.PreviousPhase) = (clip, clip, 1f, phase);
        }
        else if (_frames == 1)
        {
            (figure.Clip, figure.Previous, figure.Fade) = (clip, clip, 1f);
        }
        else if (clip != figure.Clip)
        {
            (figure.Previous, figure.PreviousPhase, figure.Fade, figure.Clip) = (figure.Clip, figure.LastPhase, 0f, clip);
        }

        figure.LastPhase = phase;
        figure.Fade = Math.Min(1f, figure.Fade + (delta / FadeSeconds));
        float fade = figure.Fade * figure.Fade * (3f - (2f * figure.Fade));

        float cos = Mathf.Cos(yaw) * act.Size;
        float sin = Mathf.Sin(yaw) * act.Size;
        var transform = new Transform3D(new Vector3(cos, 0f, -sin), new Vector3(0f, act.Size, 0f), new Vector3(sin, 0f, cos), position);
        var custom = new Color(0f, PersonLook.Pack(clip, phase), PersonLook.Pack(figure.Previous, figure.PreviousPhase), fade);
        Place(figure.Body, transform, custom);
        if (figure.Tool is not null)
        {
            Place(figure.Tool, transform, custom);
            figure.Tool.Visible = tool != HeldTool.None;
        }

        if (figure.Load is not null)
        {
            Pose pose = PoseLibrary.Sample(clip, phase);
            if (fade < 1f)
            {
                pose = PoseLibrary.Blend(PoseLibrary.Sample(figure.Previous, figure.PreviousPhase), pose, fade);
            }

            Transform3D ride = act.Carry == 3 ? PersonRig.HandOf(pose, right: true) : PersonRig.Torso(pose);
            figure.Load.Multimesh.SetInstanceTransform(0, transform * ride);
        }
    }

    private static void Place(MultiMeshInstance3D node, Transform3D transform, Color custom)
    {
        node.Multimesh.SetInstanceTransform(0, transform);
        node.Multimesh.SetInstanceCustomData(0, custom);
    }

    private MultiMeshInstance3D Single(Mesh mesh, Material material, bool custom)
    {
        var multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = custom,
            Mesh = mesh,
            CustomAabb = new Aabb(new Vector3(-20f, -5f, -5f), new Vector3(40f, 25f, 10f)),
        };
        multimesh.InstanceCount = 1;
        var node = new MultiMeshInstance3D { Multimesh = multimesh, MaterialOverride = material };
        AddChild(node);
        return node;
    }

    private void Clear()
    {
        _figures.Clear();
        foreach (Node child in GetChildren())
        {
            if (child is MultiMeshInstance3D or MeshInstance3D or Camera3D)
            {
                RemoveChild(child);
                child.QueueFree();
            }
        }
    }

    private void AddGround(float height, float width)
    {
        var slab = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(width, 0.04f, 1.1f) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.46f, 0.26f), Roughness = 1f },
            Position = new Vector3(0f, height - 0.02f, 0f),
        };
        AddChild(slab);
    }

    private void AddCamera(float width, float height)
    {
        Vector2 screen = GetViewport().GetVisibleRect().Size;
        float size = Math.Max(height + 0.2f, (width + 0.2f) * screen.Y / screen.X);
        var camera = new Camera3D
        {
            Projection = Camera3D.ProjectionType.Orthogonal,
            Size = size,
            Current = true,
        };
        AddChild(camera);

        // Looking slightly down, so the feet and the ground read.
        float pitch = Mathf.DegToRad(9f);
        var target = new Vector3(0f, (height - RowHeight) * 0.5f + 0.6f, 0f);
        camera.Position = target + new Vector3(0f, Mathf.Sin(pitch) * 30f, Mathf.Cos(pitch) * 30f);
        camera.LookAt(target, Vector3.Up);
    }

    private void BuildSurroundings()
    {
        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color(0.72f, 0.80f, 0.86f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.62f, 0.70f, 0.85f),
            AmbientLightEnergy = 0.55f,
        };
        AddChild(new WorldEnvironment { Environment = environment });
        AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-42f, 28f, 0f),
            LightEnergy = 1.35f,
            LightColor = new Color(1f, 0.95f, 0.87f),
            ShadowEnabled = true,
        });
    }
}

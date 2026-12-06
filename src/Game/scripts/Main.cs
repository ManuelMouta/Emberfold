using System.Globalization;
using Banished2.Sim;
using Banished2.Sim.Data;
using Banished2.Sim.World;
using Godot;

namespace Banished2.Game;

/// <summary>
/// Entry point of the game. It creates the simulation and the nodes that show
/// it. Scenes are built in code on purpose: everything stays in text files
/// that are easy to review, diff and generate.
/// </summary>
/// <remarks>
/// Command line options (after <c>--</c>):
/// <c>--seed=N</c>, <c>--climate=mild|fair|harsh</c>, <c>--style=valleys|mountains</c>,
/// <c>--bench</c> (run the rendering benchmark and quit), <c>--out=DIR</c> (benchmark screenshots),
/// <c>--size=WIDTHxHEIGHT</c> (benchmark window size in pixels).
/// </remarks>
public partial class Main : Node3D
{
    /// <summary>Camera distance beyond which trees use their simplified models.</summary>
    private const float FarDetailDistance = 120f;

    private Simulation _simulation = null!;
    private SimRunner _runner = null!;
    private FeatureView _features = null!;
    private CameraRig _camera = null!;
    private DirectionalLight3D _sun = null!;

    public override void _Ready()
    {
        Dictionary<string, string> options = ParseOptions(OS.GetCmdlineUserArgs());

        ulong seed = options.TryGetValue("seed", out string? seedText)
            ? ulong.Parse(seedText, CultureInfo.InvariantCulture)
            : 12345;
        string climate = options.GetValueOrDefault("climate", "fair");
        TerrainStyle style = options.GetValueOrDefault("style", "valleys") == "mountains"
            ? TerrainStyle.Mountains
            : TerrainStyle.Valleys;

        // Development layout: the data folder lives at the repository root.
        GameData data = GameData.LoadFromDirectory(DataLocator.FindDataDirectory(ProjectSettings.GlobalizePath("res://")));
        _simulation = Simulation.CreateNew(data, new NewGameParams(new MapGenParams(seed, Style: style), climate, "medium"));
        _runner = new SimRunner(_simulation);

        WorldGrid grid = _simulation.Grid;
        uint visualSeed = (uint)seed;

        AddChild(CreateEnvironment());
        _sun = CreateSun();
        AddChild(_sun);

        var terrain = new TerrainView { Name = "Terrain" };
        AddChild(terrain);
        terrain.Build(grid, visualSeed);

        var features = new FeatureView { Name = "Features" };
        AddChild(features);
        features.Build(grid, visualSeed);
        _features = features;

        var camera = new CameraRig { Name = "CameraRig" };
        AddChild(camera);
        camera.Setup(new Vector2(grid.Width, grid.Height), terrain.HeightAt);
        camera.JumpTo(_simulation.StartX, _simulation.StartY, 60f, 20f);

        var hud = new Hud { Name = "Hud" };
        AddChild(hud);
        hud.Setup(_simulation, _runner, features);

        _camera = camera;

        if (options.ContainsKey("bench"))
        {
            string[] size = options.GetValueOrDefault("size", "2560x1440").Split('x');
            var windowSize = new Vector2I(
                int.Parse(size[0], CultureInfo.InvariantCulture),
                int.Parse(size[1], CultureInfo.InvariantCulture));

            var benchmark = new BenchmarkRunner { Name = "Benchmark" };
            AddChild(benchmark);
            benchmark.Setup(camera, _runner, _simulation, options.GetValueOrDefault("out"), windowSize);
        }
    }

    public override void _Process(double delta)
    {
        _runner.Advance(delta);

        // Shadows only need to reach as far as the camera can see. A short
        // range close up means sharper shadows and far fewer trees to draw.
        _sun.DirectionalShadowMaxDistance = Math.Clamp((_camera.Distance * 2.2f) + 30f, 60f, 420f);

        // Two thresholds (hysteresis) so the models do not flicker at the boundary.
        if (_camera.Distance > FarDetailDistance)
        {
            _features.SetFarDetail(true);
        }
        else if (_camera.Distance < FarDetailDistance * 0.85f)
        {
            _features.SetFarDetail(false);
        }

        // Nothing consumes events yet; later the interface will read them here.
        _simulation.Events.Clear();
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }

        switch (key.PhysicalKeycode)
        {
            case Key.Space:
                _runner.TogglePause();
                break;
            case Key.Key1:
                _runner.SetSpeedIndex(1);
                break;
            case Key.Key2:
                _runner.SetSpeedIndex(2);
                break;
            case Key.Key3:
                _runner.SetSpeedIndex(3);
                break;
            case Key.Key4:
                _runner.SetSpeedIndex(4);
                break;
        }
    }

    private static Dictionary<string, string> ParseOptions(string[] arguments)
    {
        var options = new Dictionary<string, string>();
        foreach (string argument in arguments)
        {
            if (!argument.StartsWith("--", StringComparison.Ordinal))
            {
                continue;
            }

            string[] parts = argument[2..].Split('=', 2);
            options[parts[0]] = parts.Length > 1 ? parts[1] : string.Empty;
        }

        return options;
    }

    private static WorldEnvironment CreateEnvironment() => new()
    {
        Name = "Environment",
        Environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color(0.55f, 0.68f, 0.78f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.72f, 0.80f, 0.90f),
            AmbientLightEnergy = 0.55f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
        },
    };

    private static DirectionalLight3D CreateSun() => new()
    {
        Name = "Sun",
        RotationDegrees = new Vector3(-52f, -38f, 0f),
        LightColor = new Color(1.0f, 0.96f, 0.88f),
        LightEnergy = 1.25f,
        ShadowEnabled = true,
        DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits,
        DirectionalShadowMaxDistance = 320f,
        ShadowBias = 0.06f,
    };
}

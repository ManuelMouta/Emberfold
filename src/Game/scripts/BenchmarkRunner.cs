using System.Diagnostics;
using System.Globalization;
using Banished2.Sim;
using Godot;

namespace Banished2.Game;

/// <summary>
/// Automated rendering benchmark, started with <c>tools/bench-render.sh</c>.
/// It parks the camera at a few fixed views, measures frame times with
/// vertical sync off, prints one line per view and quits. Running it after
/// rendering changes shows immediately whether performance regressed.
/// </summary>
public partial class BenchmarkRunner : Node
{
    private const int SettleFrames = 40;
    private const int MeasureFrames = 240;

    private readonly List<View> _views = [];
    private readonly List<double> _frameMs = [];

    private CameraRig _camera = null!;
    private SimRunner _runner = null!;
    private Simulation _simulation = null!;
    private string? _outputDirectory;
    private int _viewIndex = -1;
    private int _frame;
    private long _lastTimestamp;
    private double _simMsTotal;
    private int _simTicksTotal;
    private double _renderCpuMs;
    private Rid _viewport;

    public void Setup(CameraRig camera, SimRunner runner, Simulation simulation, string? outputDirectory, Vector2I windowSize)
    {
        // The display caps the frame rate (vertical sync), so frames per second
        // alone cannot show headroom. The CPU render time and the triangle
        // count can. (Metal does not report GPU time through this API.)
        _viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(_viewport, true);
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
        DisplayServer.WindowSetSize(windowSize);

        _camera = camera;
        _runner = runner;
        _simulation = simulation;
        _outputDirectory = outputDirectory;

        float startX = simulation.StartX;
        float startZ = simulation.StartY;
        float centreX = simulation.Grid.Width * 0.5f;
        float centreZ = simulation.Grid.Height * 0.5f;

        _views.Add(new View("perto", startX, startZ, 25f, 20f, 1));
        _views.Add(new View("medio", startX, startZ, 80f, 20f, 1));
        _views.Add(new View("longe", centreX, centreZ, 160f, 35f, 1));
        _views.Add(new View("maximo", centreX, centreZ, CameraRig.MaxDistance, 35f, 1));
        _views.Add(new View("maximo-10x", centreX, centreZ, CameraRig.MaxDistance, 35f, 4));

        camera.InputEnabled = false;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;

        GD.Print($"BENCH|info|driver={RenderingServer.GetCurrentRenderingDriverName()}|adapter={RenderingServer.GetVideoAdapterName()}|pixels={windowSize.X}x{windowSize.Y}|screen_scale={DisplayServer.ScreenGetScale()}");
        NextView();
    }

    public override void _Process(double delta)
    {
        if (_viewIndex < 0 || _viewIndex >= _views.Count)
        {
            return;
        }

        long now = Stopwatch.GetTimestamp();
        _frame++;
        if (_frame > SettleFrames)
        {
            _frameMs.Add(Stopwatch.GetElapsedTime(_lastTimestamp, now).TotalMilliseconds);
            _simMsTotal += _runner.LastFrameSimMs;
            _simTicksTotal += _runner.LastFrameTicks;
            _renderCpuMs += RenderingServer.ViewportGetMeasuredRenderTimeCpu(_viewport) + RenderingServer.GetFrameSetupTimeCpu();
        }

        _lastTimestamp = now;

        if (_frame == SettleFrames + MeasureFrames)
        {
            Report();
            NextView();
        }
    }

    private void NextView()
    {
        _viewIndex++;
        if (_viewIndex >= _views.Count)
        {
            GD.Print("BENCH|done");
            GetTree().Quit();
            return;
        }

        View view = _views[_viewIndex];
        _camera.JumpTo(view.X, view.Z, view.Distance, view.Yaw);
        _runner.SetSpeedIndex(view.SpeedIndex);
        _frame = 0;
        _frameMs.Clear();
        _simMsTotal = 0;
        _simTicksTotal = 0;
        _renderCpuMs = 0;
        _lastTimestamp = Stopwatch.GetTimestamp();
    }

    private void Report()
    {
        View view = _views[_viewIndex];
        _frameMs.Sort();
        double average = _frameMs.Average();
        double worst1Percent = _frameMs[(int)(_frameMs.Count * 0.99)];
        ulong drawCalls = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame);
        ulong primitives = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame);
        double simPerTickUs = _simTicksTotal > 0 ? _simMsTotal * 1000 / _simTicksTotal : 0;

        GD.Print(string.Create(
            CultureInfo.InvariantCulture,
            $"BENCH|{view.Name}|fps={1000 / average:F0}|frame_ms={average:F2}|p99_ms={worst1Percent:F2}|render_cpu_ms={_renderCpuMs / _frameMs.Count:F2}|draws={drawCalls}|tris={primitives}|speed={SimRunner.Speeds[view.SpeedIndex]}x|sim_us_per_tick={simPerTickUs:F1}"));

        if (_outputDirectory is not null)
        {
            DirAccess.MakeDirRecursiveAbsolute(_outputDirectory);
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_outputDirectory, $"bench-{view.Name}.png"));
        }
    }

    private sealed record View(string Name, float X, float Z, float Distance, float Yaw, int SpeedIndex);
}

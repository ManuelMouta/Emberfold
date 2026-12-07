using System.Diagnostics;
using System.Globalization;
using Banished2.Game.UI;
using Godot;

namespace Banished2.Game;

/// <summary>
/// Automated rendering benchmark, started with <c>tools/bench-render.sh</c>.
/// </summary>
/// <remarks>
/// <para>
/// It parks the camera at fixed views, measures frame times with vertical
/// sync off, prints one line per view and saves a screenshot of each. Then it
/// fast-forwards the game to autumn and winter and photographs them, and
/// photographs both overlays: the only way to check seasonal visuals headless.
/// </para>
/// <para>
/// The display caps frames per second at its refresh rate, which hides
/// regressions. <c>--render-scale=2</c> renders the 3D view at twice the
/// resolution to push the GPU off the cap.
/// </para>
/// </remarks>
public partial class BenchmarkRunner : Node
{
    private const int SettleFrames = 40;
    private const int MeasureFrames = 240;
    private const int PhotoSettleFrames = 30;

    private readonly List<Step> _steps = [];
    private readonly List<double> _frameMs = [];

    private GameSession _session = null!;
    private string? _outputDirectory;
    private int _stepIndex = -1;
    private int _frame;
    private long _lastTimestamp;
    private double _simMsTotal;
    private int _simTicksTotal;
    private double _renderCpuMs;
    private Rid _viewport;
    private long _allocatedAtStart;
    private long _rebuildsAtStart;
    private long _measureStart;

    public void Setup(GameSession session, IReadOnlyDictionary<string, string> options)
    {
        _session = session;
        _outputDirectory = options.GetValueOrDefault("out");
        string[] size = options.GetValueOrDefault("size", "2560x1440").Split('x');
        var windowSize = new Vector2I(int.Parse(size[0], CultureInfo.InvariantCulture), int.Parse(size[1], CultureInfo.InvariantCulture));
        float renderScale = float.Parse(options.GetValueOrDefault("render-scale", "1"), CultureInfo.InvariantCulture);

        _viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(_viewport, true);
        GetViewport().Scaling3DScale = renderScale;
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
        DisplayServer.WindowSetSize(windowSize);
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        session.Camera.InputEnabled = false;

        // Switches for finding out what a visual effect costs.
        if (options.ContainsKey("no-ssao"))
        {
            session.GetNode<WorldEnvironment>("Environment").Environment.SsaoEnabled = false;
        }

        if (options.ContainsKey("no-msaa"))
        {
            GetViewport().Msaa3D = Viewport.Msaa.Disabled;
        }

        if (options.ContainsKey("no-fog"))
        {
            session.GetNode<WorldEnvironment>("Environment").Environment.FogEnabled = false;
        }

        // --crowd: 300 labourers working on a large marked area, to measure
        // drawing and simulation under the MVP's target load.
        if (options.ContainsKey("crowd"))
        {
            int piles = Sim.DevScenarios.AddCrowd(session.Simulation);
            session.Simulation.Run(600);

            // Same work back to back inside the game process: separates the cost
            // of the code itself from the cost of running one tick between frames.
            long warmStart = Stopwatch.GetTimestamp();
            session.Simulation.Run(2000);
            double warmUs = Stopwatch.GetElapsedTime(warmStart).TotalMicroseconds / 2000;
            session.Simulation.Events.Clear();
            GD.Print(string.Create(
                CultureInfo.InvariantCulture,
                $"BENCH|crowd|villagers={session.Simulation.Villagers.Store.Slots.Count}|stockpiles={piles}|tasks={session.Simulation.Tasks.Slots.Count}|back_to_back_us_per_tick={warmUs:F1}"));
        }

        float startX = session.Simulation.StartX;
        float startZ = session.Simulation.StartY;
        float centreX = session.Simulation.Grid.Width * 0.5f;
        float centreZ = session.Simulation.Grid.Height * 0.5f;

        int month = session.Simulation.Clock.TicksPerYear / 12;
        if (options.ContainsKey("art"))
        {
            // --art: a quick set of close photographs without the interface, to
            // judge models and materials (a village of every building, people, forest).
            session.SetHudVisible(false);
            (int artX, int artZ) = Sim.DevScenarios.AddArtVillage(session.Simulation);
            _steps.Add(Step.Photo("arte-pessoas", artX, artZ - 1, CameraRig.MinDistance, toMonth: 0, OverlayMode.None));
            _steps.Add(Step.Photo("arte-trabalho", artX, artZ - 1, CameraRig.MinDistance, toMonth: 0, OverlayMode.None));
            _steps.Add(Step.Photo("arte-culturas", artX + 8, artZ + 13, 17f, toMonth: 0, OverlayMode.None));
            _steps.Add(Step.Photo("arte-pasto", artX - 16, artZ - 12, 15f, toMonth: 0, OverlayMode.None));
            _steps.Add(Step.Photo("arte-obra", artX + 14, artZ - 2, 17f, toMonth: 0, OverlayMode.None));
            _steps.Add(Step.Photo("arte-campo", artX - 8, artZ + 11, 13f, toMonth: 0, OverlayMode.None));
            _steps.Add(Step.Photo("arte-veados", artX - 18.5f, artZ + 4, CameraRig.MinDistance, toMonth: 0, OverlayMode.None));
            _steps.Add(Step.Photo("arte-aldeia", artX, artZ, 42f, toMonth: 4.5f * month, OverlayMode.None));
            _steps.Add(Step.Photo("arte-casas", artX - 6, artZ - 4, 16f, toMonth: 4.5f * month, OverlayMode.None));
            _steps.Add(Step.Photo("arte-pomar", artX - 19, artZ + 12, 15f, toMonth: 4.5f * month, OverlayMode.None));
            _steps.Add(Step.Photo("arte-celeiro", artX - 8, artZ + 5, 18f, toMonth: 4.5f * month, OverlayMode.None));
            _steps.Add(Step.Photo("arte-oficinas", artX + 5, artZ + 5, 18f, toMonth: 4.5f * month, OverlayMode.None));
            _steps.Add(Step.Photo("arte-cabanas", artX + 7, artZ - 4, 16f, toMonth: 4.5f * month, OverlayMode.None));

            // Blight in the growing season (task 13.4): a field with a standing crop, then a sick pasture.
            int blightField = -1;
            int blightPasture = -1;
            _steps.Add(Step.Photo("arte-praga-verao", artX - 8, artZ + 11, 16f, toMonth: 4.5f * month, OverlayMode.None, () =>
            {
                (blightField, blightPasture) = Sim.DevScenarios.StartBlight(session.Simulation);
                FocusOn(session, blightField, 16f);
            }));
            _steps.Add(Step.Photo("arte-doenca-verao", artX - 16, artZ - 12, 15f, toMonth: 4.5f * month, OverlayMode.None, () => FocusOn(session, blightPasture, 15f)));
            (int mineX, int mineZ) = Sim.DevScenarios.AddMine(session.Simulation);
            if (mineX >= 0)
            {
                _steps.Add(Step.Photo("arte-mina", mineX, mineZ, 16f, toMonth: 4.5f * month, OverlayMode.None));
            }

            (int tunnelX, int tunnelZ) = Sim.DevScenarios.AddTunnel(session.Simulation);
            if (tunnelX >= 0)
            {
                _steps.Add(Step.Photo("arte-tunel", tunnelX + 1, tunnelZ, 14f, toMonth: 4.5f * month, OverlayMode.None));
            }

            _steps.Add(Step.Photo("arte-pedreira", artX + 21, artZ - 12, 16f, toMonth: 4.5f * month, OverlayMode.None));
            _steps.Add(Step.Photo("arte-alfaiate", artX + 20, artZ - 6, 12f, toMonth: 4.5f * month, OverlayMode.None));
            _steps.Add(Step.Photo("arte-ervanario", artX - 20, artZ + 4, 14f, toMonth: 4.5f * month, OverlayMode.None));
            _steps.Add(Step.Photo("arte-felicidade", artX, artZ + 4, 46f, toMonth: 4.5f * month, OverlayMode.Happiness));
            _steps.Add(Step.Photo("arte-mercado", artX + 27, artZ + 20, 16f, toMonth: 4.5f * month, OverlayMode.None));
            _steps.Add(Step.Photo("arte-hospital", artX - 2, artZ + 22, 18f, toMonth: 4.5f * month, OverlayMode.None));
            _steps.Add(Step.Photo("arte-servicos", artX - 11, artZ + 21, 24f, toMonth: 4.5f * month, OverlayMode.None));
            _steps.Add(Step.Photo("arte-casas-pedra", artX + 18, artZ + 6, 20f, toMonth: 4.5f * month, OverlayMode.None));
            (int postX, int postZ) = Sim.DevScenarios.AddTradingPost(session.Simulation);
            if (postX >= 0)
            {
                _steps.Add(Step.Photo("arte-posto", postX, postZ, 18f, toMonth: 4.5f * month, OverlayMode.None));
            }

            (int dockX, int dockZ) = Sim.DevScenarios.AddFishingDock(session.Simulation);
            if (dockX >= 0)
            {
                _steps.Add(Step.Photo("arte-cais", dockX, dockZ, 16f, toMonth: 4.5f * month, OverlayMode.None));
            }

            _steps.Add(Step.Photo("arte-floresta", startX + 30, startZ - 30, 30f, toMonth: 4.5f * month, OverlayMode.None));
            _steps.Add(Step.Photo("arte-outono", artX, artZ, 42f, toMonth: 8.2f * month, OverlayMode.None));
            _steps.Add(Step.Photo("arte-inverno", artX, artZ, 42f, toMonth: 10.8f * month, OverlayMode.None));

            // Disasters (task 13.4), last: they burn and break the village, so the photographs above come first.
            Sim.Simulation sim = session.Simulation;
            _steps.Add(Step.Photo("arte-fogo", artX - 8, artZ - 9, 18f, toMonth: 0, OverlayMode.None, () =>
            {
                Sim.DevScenarios.StartFire(sim);
                sim.Run(150); // a few seconds: the village puts it out after a while
            }));
            _steps.Add(Step.Photo("arte-tornado", artX - 22, artZ - 62, 42f, toMonth: 0, OverlayMode.None, () =>
            {
                Sim.DevScenarios.StartTornado(sim);
                sim.Run(60);
            }));
            _steps.Add(Step.Photo("arte-praga", artX - 8, artZ + 11, 16f, toMonth: 0, OverlayMode.None, () => Sim.DevScenarios.StartBlight(sim)));
            NextStep();
            return;
        }

        // --disasters=on: a fire, a tornado and blight at once, measured like the rest (the cost of the effects).
        if (options.GetValueOrDefault("disasters") == "on")
        {
            Sim.Simulation sim = session.Simulation;
            _steps.Add(Step.Measure("desastres-medir", startX, startZ, 80f, 1, () =>
            {
                Sim.DevScenarios.StartFire(sim);
                Sim.DevScenarios.StartTornado(sim);
                Sim.DevScenarios.StartBlight(sim);
            }));
        }

        _steps.Add(Step.Measure("perto", startX, startZ, 25f, 1));
        _steps.Add(Step.Measure("medio", startX, startZ, 80f, 1));
        _steps.Add(Step.Measure("longe", centreX, centreZ, 160f, 1));
        _steps.Add(Step.Measure("maximo", centreX, centreZ, CameraRig.MaxDistance, 1));
        _steps.Add(Step.Measure("maximo-10x", centreX, centreZ, CameraRig.MaxDistance, 4));

        int ticksPerMonth = session.Simulation.Clock.TicksPerYear / 12;
        _steps.Add(Step.Photo("estacao-verao", startX, startZ, 70f, toMonth: 4.5f * ticksPerMonth, OverlayMode.None));
        _steps.Add(Step.Photo("estacao-outono", startX, startZ, 70f, toMonth: 8.2f * ticksPerMonth, OverlayMode.None));
        _steps.Add(Step.Photo("estacao-inverno", startX, startZ, 70f, toMonth: 10.8f * ticksPerMonth, OverlayMode.None));
        _steps.Add(Step.Photo("estacao-inverno-longe", centreX, centreZ, 180f, toMonth: 10.8f * ticksPerMonth, OverlayMode.None));
        _steps.Add(Step.Photo("estacao-primavera", startX, startZ, 70f, toMonth: 12.6f * ticksPerMonth, OverlayMode.None));
        if (!options.ContainsKey("crowd"))
        {
            (int showX, int showZ) = Sim.DevScenarios.AddShowcase(session.Simulation);
            _steps.Add(Step.Photo("edificios", showX, showZ, 45f, toMonth: 12.6f * ticksPerMonth, OverlayMode.None));
        }

        _steps.Add(Step.Photo("sobreposicao-fertilidade", startX, startZ, 120f, toMonth: 0, OverlayMode.Fertility));
        _steps.Add(Step.Photo("sobreposicao-passagem", startX, startZ, 120f, toMonth: 0, OverlayMode.Walkability));

        GD.Print(string.Create(
            CultureInfo.InvariantCulture,
            $"BENCH|info|driver={RenderingServer.GetCurrentRenderingDriverName()}|adapter={RenderingServer.GetVideoAdapterName()}|pixels={windowSize.X}x{windowSize.Y}|render_scale={renderScale}"));
        (double terrain, double features, double data) = session.BuildTimes;
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"BENCH|build|terrain_ms={terrain:F0}|features_ms={features:F0}|map_data_ms={data:F0}"));
        NextStep();
    }

    public override void _Process(double delta)
    {
        if (_stepIndex < 0 || _stepIndex >= _steps.Count)
        {
            return;
        }

        Step step = _steps[_stepIndex];
        long now = Stopwatch.GetTimestamp();
        _frame++;

        if (step.IsPhoto)
        {
            if (_frame >= PhotoSettleFrames)
            {
                Screenshot(step.Name);
                GD.Print($"BENCH|photo|{step.Name}");
                NextStep();
            }

            return;
        }

        if (_frame == SettleFrames)
        {
            _allocatedAtStart = GC.GetTotalAllocatedBytes();
            _rebuildsAtStart = _session.Features.RebuildCount;
            _measureStart = now;
        }

        if (_frame > SettleFrames)
        {
            _frameMs.Add(Stopwatch.GetElapsedTime(_lastTimestamp, now).TotalMilliseconds);
            _simMsTotal += _session.Runner.LastFrameSimMs;
            _simTicksTotal += _session.Runner.LastFrameTicks;
            _renderCpuMs += RenderingServer.ViewportGetMeasuredRenderTimeCpu(_viewport) + RenderingServer.GetFrameSetupTimeCpu();
        }

        _lastTimestamp = now;
        if (_frame == SettleFrames + MeasureFrames)
        {
            Report(step);
            Screenshot(step.Name);
            NextStep();
        }
    }

    private void NextStep()
    {
        _stepIndex++;
        if (_stepIndex >= _steps.Count)
        {
            GD.Print("BENCH|done");
            GetTree().Quit();
            return;
        }

        Step step = _steps[_stepIndex];
        if (step.IsPhoto)
        {
            _session.Runner.SetSpeedIndex(0);
            long target = (long)step.TargetTick;
            if (_session.Simulation.Clock.Tick < target)
            {
                _session.Simulation.Run((int)(target - _session.Simulation.Clock.Tick));
                _session.Simulation.Events.Clear();
            }

            _session.Seasons.Snap();
            _session.SetOverlay(step.Overlay);
            VillagerView.ShowcaseWork = step.Name == "arte-trabalho";
        }
        else
        {
            _session.Runner.SetSpeedIndex(step.SpeedIndex);
        }

        // Last, so a setup can aim the camera at what it changed (the camera set here is only the default).
        _session.Camera.JumpTo(step.X, step.Z, step.Distance, 20f);
        step.Setup?.Invoke();
        _frame = 0;
        _frameMs.Clear();
        _simMsTotal = 0;
        _simTicksTotal = 0;
        _renderCpuMs = 0;
        _lastTimestamp = Stopwatch.GetTimestamp();
    }

    /// <summary>Points the camera at a building's centre (nothing when the slot is -1).</summary>
    private void FocusOn(GameSession session, int slot, float distance)
    {
        if (slot < 0)
        {
            return;
        }

        (int x, int y, int width, int height) = session.Simulation.Buildings.RectOf(slot);
        session.Camera.JumpTo(x + (width * 0.5f), y + (height * 0.5f), distance, 20f);
    }

    private void Report(Step step)
    {
        _frameMs.Sort();
        double average = _frameMs.Average();
        double worst1Percent = _frameMs[(int)(_frameMs.Count * 0.99)];
        ulong drawCalls = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame);
        ulong primitives = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame);
        double simPerTickUs = _simTicksTotal > 0 ? _simMsTotal * 1000 / _simTicksTotal : 0;
        double seconds = Stopwatch.GetElapsedTime(_measureStart).TotalSeconds;
        double allocKbPerSecond = (GC.GetTotalAllocatedBytes() - _allocatedAtStart) / 1024.0 / seconds;

        GD.Print(string.Create(
            CultureInfo.InvariantCulture,
            $"BENCH|{step.Name}|fps={1000 / average:F0}|frame_ms={average:F2}|p99_ms={worst1Percent:F2}|render_cpu_ms={_renderCpuMs / _frameMs.Count:F2}|draws={drawCalls}|tris={primitives}|speed={SimRunner.Speeds[step.SpeedIndex]}x|sim_us_per_tick={simPerTickUs:F1}|alloc_kb_s={allocKbPerSecond:F0}|rebuilds_s={(_session.Features.RebuildCount - _rebuildsAtStart) / seconds:F0}"));
    }

    private void Screenshot(string name)
    {
        if (_outputDirectory is null)
        {
            return;
        }

        DirAccess.MakeDirRecursiveAbsolute(_outputDirectory);
        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_outputDirectory, $"bench-{name}.png"));
    }

    /// <summary>One view to measure or photograph. <c>Setup</c> (optional) changes the village just before it.</summary>
    private sealed record Step(string Name, float X, float Z, float Distance, int SpeedIndex, bool IsPhoto, float TargetTick, OverlayMode Overlay, Action? Setup)
    {
        public static Step Measure(string name, float x, float z, float distance, int speedIndex, Action? setup = null) =>
            new(name, x, z, distance, speedIndex, false, 0, OverlayMode.None, setup);

        public static Step Photo(string name, float x, float z, float distance, float toMonth, OverlayMode overlay, Action? setup = null) =>
            new(name, x, z, distance, 0, true, toMonth, overlay, setup);
    }
}

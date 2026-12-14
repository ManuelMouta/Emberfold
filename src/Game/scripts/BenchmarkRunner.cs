using System.Diagnostics;
using System.Globalization;
using Emberfold.Game.UI;
using Emberfold.Sim.World;
using Godot;

namespace Emberfold.Game;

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

    /// <summary>Frames before a fire is photographed: the smoke plume is five seconds long and takes that long to fill.</summary>
    private const int FireSettleFrames = 900;

    /// <summary>Frames for the flames to take a new stage of the same fire (the smoke is already up).</summary>
    private const int FireStageFrames = 240;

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

    private int _schoolForPhoto = -1;

    /// <summary>--film: the villager the camera stays with; -1 for the ordinary benchmark.</summary>
    private int _followed = -1;

    public void Setup(GameSession session, IReadOnlyDictionary<string, string> options)
    {
        _session = session;
        _outputDirectory = options.GetValueOrDefault("out");
        string[] size = options.GetValueOrDefault("window", "2560x1440").Split('x');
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

        if (options.ContainsKey("no-shadows"))
        {
            session.GetNode<DirectionalLight3D>("Sun").ShadowEnabled = false;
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

        // --film[=slot]: the camera stays close to one villager while the game runs at 1x, for
        // --write-movie (tools/anim-shots.sh): how people move in the game itself.
        if (options.TryGetValue("film", out string? followed))
        {
            _followed = followed.Length > 0 ? int.Parse(followed, CultureInfo.InvariantCulture) : FirstAtWork(session.Simulation);
            session.SetHudVisible(false);
            GameSettings.Current.Icons = IconSize.Hidden;
            session.Runner.SetSpeedIndex(1);
            return;
        }

        float startX = session.Simulation.StartX;
        float startZ = session.Simulation.StartY;
        float centreX = session.Simulation.Grid.Width * 0.5f;
        float centreZ = session.Simulation.Grid.Height * 0.5f;

        int month = session.Simulation.Clock.TicksPerYear / 12;
        // --lakes: the whole map from afar and a closer look at its middle, to judge water, shores and tributaries
        // (use with --size=small|medium|large; the map size is chosen in Main).
        if (options.ContainsKey("lakes"))
        {
            (int lakeX, int lakeZ) = FindLake(session.Simulation.Grid);
            _steps.Add(Step.Photo("lagos-mapa", centreX, centreZ, CameraRig.MaxDistance, toMonth: 0, OverlayMode.None));
            _steps.Add(Step.Photo("lagos-perto", lakeX, lakeZ, 45f, toMonth: 0, OverlayMode.None));
            NextStep();
            return;
        }

        if (options.ContainsKey("art"))
        {
            // --art: a quick set of close photographs without the interface, to
            // judge models and materials (a village of every building, people, forest).
            // The status icons stay out of these: the art village has nobody at work.
            session.SetHudVisible(false);
            GameSettings.Current.Icons = IconSize.Hidden;
            (int artX, int artZ) = Sim.DevScenarios.AddArtVillage(session.Simulation);
            _steps.Add(Step.Photo("arte-pessoas", artX, artZ - 1, CameraRig.MinDistance, toMonth: 0, OverlayMode.None));
            _steps.Add(Step.Photo("arte-trabalho", artX, artZ - 1, CameraRig.MinDistance, toMonth: 0, OverlayMode.None));
            _steps.Add(Step.Photo("arte-golpe", artX, artZ - 1, CameraRig.MinDistance, toMonth: 0, OverlayMode.None));
            _steps.Add(Step.Photo("arte-golpe-lado", artX, artZ - 1, CameraRig.MinDistance, toMonth: 0, OverlayMode.None,
                () => session.Camera.JumpTo(artX, artZ - 1, CameraRig.MinDistance, 110f)));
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

            // The town hall and the school (task 29.2), which the art village does not have: placed only now,
            // so the photographs above keep their village.
            _steps.Add(Step.Photo("arte-camara", artX, artZ, 20f, toMonth: 0, OverlayMode.None, () =>
            {
                (int school, int hall) = Sim.DevScenarios.AddSchoolAndTownHall(session.Simulation, pupils: 0);
                _schoolForPhoto = school;
                FocusOn(session, hall, 20f);
            }));
            _steps.Add(Step.Photo("arte-escola", artX, artZ, 18f, toMonth: 0, OverlayMode.None, () => FocusOn(session, _schoolForPhoto, 18f)));

            // Disasters (task 13.4), last: they burn and break the village, so the photographs above come first.
            Sim.Simulation sim = session.Simulation;
            // A burning house as the fire takes hold, at its height and as the roof falls in (task 27.2:
            // FireView.ShowcaseBurn holds each stage), then a summer fire after the other disasters.
            _steps.Add(Step.Photo("arte-fogo-inicio", artX - 8, artZ - 9, 18f, toMonth: 0, OverlayMode.None, () =>
            {
                AimAtFire(session, Sim.DevScenarios.StartFire(sim));
                sim.Run(150); // a few seconds: the village puts it out after a while
            }, settleFrames: FireSettleFrames));
            _steps.Add(Step.Photo("arte-fogo", artX - 8, artZ - 9, 18f, toMonth: 0, OverlayMode.None, () => AimAtFire(session, sim.Fire.Count > 0 ? sim.Fire.SlotAt(0) : -1), settleFrames: FireStageFrames));
            _steps.Add(Step.Photo("arte-fogo-lado", artX - 8, artZ - 9, 18f, toMonth: 0, OverlayMode.None, () => AimAtFire(session, sim.Fire.Count > 0 ? sim.Fire.SlotAt(0) : -1, side: true), settleFrames: FireStageFrames));
            _steps.Add(Step.Photo("arte-fogo-arvore", artX - 8, artZ - 9, 18f, toMonth: 0, OverlayMode.None, () =>
            {
                // Close to a burning tree, low: the flames must start in its crown.
                if (sim.Fire.BurningTrees > 0)
                {
                    int cell = sim.Fire.TreeCellAt(0);
                    session.Camera.JumpTo((cell % sim.Grid.Width) + 0.5f, (cell / sim.Grid.Width) + 0.5f, CameraRig.MinDistance, 110f);
                }
            }, settleFrames: FireStageFrames));
            _steps.Add(Step.Photo("arte-fogo-fim", artX - 8, artZ - 9, 18f, toMonth: 0, OverlayMode.None, () => AimAtFire(session, sim.Fire.Count > 0 ? sim.Fire.SlotAt(0) : -1), settleFrames: FireStageFrames));
            _steps.Add(Step.Photo("arte-tornado", artX - 22, artZ - 62, 42f, toMonth: 0, OverlayMode.None, () =>
            {
                Sim.DevScenarios.StartTornado(sim);
                sim.Run(60);
            }));
            // The interface tour's tornado photograph, as it is taken there (autumn, the same focus and distance).
            _steps.Add(Step.Photo("arte-tornado-tour", artX - 22, artZ - 62, 42f, toMonth: 8.2f * month, OverlayMode.None, () =>
            {
                (float tornadoX, float tornadoZ) = sim.Tornado.Position;
                session.Camera.JumpTo(tornadoX + 8f, tornadoZ + 2f, 42f, 20f);
            }));
            // The same tornado from far off, as the interface tour sees it (the step before left it where it is).
            _steps.Add(Step.Photo("arte-tornado-longe", artX - 22, artZ - 62, 95f, toMonth: 0, OverlayMode.None, () =>
            {
                (float tornadoX, float tornadoZ) = sim.Tornado.Position;
                session.Camera.JumpTo(tornadoX, tornadoZ, 95f, 20f);
            }));
            _steps.Add(Step.Photo("arte-praga", artX - 8, artZ + 11, 16f, toMonth: 0, OverlayMode.None, () => Sim.DevScenarios.StartBlight(sim)));
            _steps.Add(Step.Photo("arte-fogo-verao", artX - 8, artZ - 9, 18f, toMonth: 16.5f * month, OverlayMode.None, () =>
            {
                AimAtFire(session, Sim.DevScenarios.StartFire(sim));
                sim.Run(150);
            }, settleFrames: FireSettleFrames));

            // How other kinds burn (task 27.2): one with a tower, waterside ones, a thatched shelter, a barn, the market's stalls.
            foreach ((string photo, string building) in (ReadOnlySpan<(string, string)>)[
                ("arte-fogo-capela", "chapel"), ("arte-fogo-posto", "trading_post"),
                ("arte-fogo-cais", "fishing_dock"), ("arte-fogo-cabana", "gatherers_hut"), ("arte-fogo-celeiro", "storage_barn"), ("arte-fogo-mercado", "market")])
            {
                _steps.Add(Step.Photo(photo, artX, artZ, 18f, toMonth: 0, OverlayMode.None, () => AimAtFire(session, Sim.DevScenarios.StartFireIn(sim, building)), settleFrames: FireStageFrames + 120));
            }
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
        _steps.Add(Step.Measure("maximo-10x", centreX, centreZ, CameraRig.MaxDistance, SimRunner.Speeds.Length - 1));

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

    private static int FirstAtWork(Sim.Simulation simulation)
    {
        Sim.Villagers.VillagerStore store = simulation.Villagers.Store;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            if (store.Slots.IsAlive(slot) && WorkMotions.Of(simulation, slot) != WorkMotion.None)
            {
                return slot;
            }
        }

        return 0;
    }

    public override void _Process(double delta)
    {
        if (_followed >= 0)
        {
            Vector3 at = _session.VillagerView.PositionOf(_followed);
            _session.Camera.JumpTo(at.X, at.Z, CameraRig.MinDistance, 20f);
            return;
        }

        if (_stepIndex < 0 || _stepIndex >= _steps.Count)
        {
            return;
        }

        Step step = _steps[_stepIndex];
        long now = Stopwatch.GetTimestamp();
        _frame++;

        if (step.IsPhoto)
        {
            if (_frame >= step.SettleFrames)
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
            VillagerView.ShowcaseWork = step.Name is "arte-trabalho" or "arte-golpe" or "arte-golpe-lado";
            VillagerView.ShowcasePhase = step.Name.StartsWith("arte-golpe", StringComparison.Ordinal) ? 0.995f : -1f;
            FireView.ShowcaseBurn = step.Name switch
            {
                "arte-fogo-inicio" => 0.12f,
                "arte-fogo" or "arte-fogo-verao" or "arte-fogo-lado" or "arte-fogo-arvore" => 0.5f,
                "arte-fogo-capela" or "arte-fogo-posto" or "arte-fogo-cais" or "arte-fogo-cabana" or "arte-fogo-celeiro" or "arte-fogo-mercado" => 0.55f,
                "arte-fogo-fim" => 0.88f,
                _ => -1f,
            };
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

    /// <summary>
    /// The middle of the largest lake: water that is not connected to the map edge (the river and the tributaries
    /// reach the edges; a lake never joins them, doc 05 D31). Falls back to the map centre when there is no lake.
    /// </summary>
    private static (int X, int Z) FindLake(WorldGrid grid)
    {
        int width = grid.Width;
        int height = grid.Height;
        var seen = new bool[width * height];
        var queue = new Queue<int>();
        int bestCount = 0;
        (int X, int Z) best = (width / 2, height / 2);
        for (int start = 0; start < seen.Length; start++)
        {
            if (seen[start] || grid.TerrainAt(start % width, start / width) != TerrainType.Water)
            {
                continue;
            }

            // Flood fill one body of water: its size, its centre and whether it reaches the edge.
            int count = 0;
            long sumX = 0;
            long sumY = 0;
            bool touchesEdge = false;
            seen[start] = true;
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                int cell = queue.Dequeue();
                int x = cell % width;
                int y = cell / width;
                count++;
                sumX += x;
                sumY += y;
                touchesEdge |= x == 0 || y == 0 || x == width - 1 || y == height - 1;
                Enqueue(x - 1, y);
                Enqueue(x + 1, y);
                Enqueue(x, y - 1);
                Enqueue(x, y + 1);
            }

            if (!touchesEdge && count > bestCount)
            {
                bestCount = count;
                best = ((int)(sumX / count), (int)(sumY / count));
            }

            void Enqueue(int nx, int ny)
            {
                if (nx < 0 || ny < 0 || nx >= width || ny >= height)
                {
                    return;
                }

                int next = (ny * width) + nx;
                if (!seen[next] && grid.TerrainAt(nx, ny) == TerrainType.Water)
                {
                    seen[next] = true;
                    queue.Enqueue(next);
                }
            }
        }

        return best;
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
    /// <summary>Points the camera at a burning building, from the north: the art village's barn stands south of it (no-op for -1).</summary>
    private static void AimAtFire(GameSession session, int slot, bool side = false)
    {
        if (slot < 0 || !session.Simulation.Buildings.Slots.IsAlive(slot))
        {
            return;
        }

        // From the side and close the camera is low: it shows whether the flames stand on the roof.
        (int x, int y, int width, int height) = session.Simulation.Buildings.RectOf(slot);
        session.Camera.JumpTo(x + (width * 0.5f), y + (height * 0.5f), side ? CameraRig.MinDistance : 16f, side ? 110f : 200f);
    }

    private sealed record Step(string Name, float X, float Z, float Distance, int SpeedIndex, bool IsPhoto, float TargetTick, OverlayMode Overlay, Action? Setup, int SettleFrames = PhotoSettleFrames)
    {
        public static Step Measure(string name, float x, float z, float distance, int speedIndex, Action? setup = null) =>
            new(name, x, z, distance, speedIndex, false, 0, OverlayMode.None, setup);

        /// <summary>A photograph; <paramref name="settleFrames"/> lets slow particles (smoke) fill in before it is taken.</summary>
        public static Step Photo(string name, float x, float z, float distance, float toMonth, OverlayMode overlay, Action? setup = null, int settleFrames = PhotoSettleFrames) =>
            new(name, x, z, distance, 0, true, toMonth, overlay, setup, settleFrames);
    }
}

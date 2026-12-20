using System.Diagnostics;
using System.Globalization;
using Emberfold.Game.UI;
using Emberfold.Sim;
using Emberfold.Sim.Data;
using Emberfold.Sim.World;
using Godot;

namespace Emberfold.Game;

/// <summary>
/// One game being played: owns the simulation and every node that shows it.
/// Created by <see cref="Main"/> when a game starts or loads, and freed as a
/// whole when the player leaves it, so nothing leaks between games.
/// </summary>
public partial class GameSession : Node3D
{
    /// <summary>Camera distance beyond which trees use their simplified models.</summary>
    private const float FarDetailDistance = 70f;
    private const float DistantDetailDistance = 125f;

    private static readonly StringName OverlayModeParam = "overlay_mode";
    private static readonly StringName ShowGridParam = "show_grid";

    private Main _app = null!;
    private SaveStore _store = null!;
    private TerrainView _terrain = null!;
    private TerrainPicker _picker = null!;
    private CameraRig _camera = null!;
    private DirectionalLight3D _sun = null!;
    private const float BaseExposure = 1.8f;

    private WorldEnvironment _environment = null!;
    private int _featureDetail;
    private MapDataTexture _mapData = null!;
    private GameUi _ui = null!;
    private Task? _saveTask;
    private string _saveMessage = string.Empty;
    private bool _wasPausedBeforeMenu;
    private bool _showGrid;
    private MeshInstance3D _pathLine = null!;
    private ImmediateMesh _pathMesh = null!;

    public Simulation Simulation { get; private set; } = null!;

    public SimRunner Runner { get; private set; } = null!;

    public FeatureView Features { get; private set; } = null!;

    public SeasonController Seasons { get; private set; } = null!;

    public CameraRig Camera => _camera;

    public OverlayMode Overlay { get; private set; }

    private OverlayMode? _overlayBeforeField;
    private MoodOverlayView _moodOverlay = null!;
    private FireView _fire = null!;
    private TornadoView _tornado = null!;

    /// <summary>The fire alarm rings at most this often (seconds), and not before <see cref="_nextAlarmSeconds"/>.</summary>
    private const double AlarmSpacingSeconds = 6.0;
    private double _nextAlarmSeconds;

    /// <summary>Between a tornado's start and its end (events come in that order): buildings it takes leave scorch marks.</summary>
    private bool _tornadoPassing;

    public VillagerView VillagerView { get; private set; } = null!;

    /// <summary>The status icons over the map (for the interface tour).</summary>
    public NeedIconView NeedIcons { get; private set; } = null!;

    public Interaction Interaction { get; private set; } = null!;

    /// <summary>Region of the settlement, to show which marked features nobody can reach.</summary>
    public int SettlementCell { get; private set; }

    public bool DebugVisible => _ui.DebugVisible;

    public bool StatisticsVisible => _ui.StatisticsVisible;

    public bool AchievementsVisible => _ui.AchievementsVisible;

    public bool TradeVisible => _ui.TradeVisible;

    public UI.TradePanel TradeWindow => _ui.Trade;

    public UI.TownHallPanel TownHallWindow => _ui.TownHall;

    public bool TownHallVisible => _ui.TownHallVisible;

    public Control? PauseMenu => _ui.PauseMenu;

    public UI.GameUi Hud => _ui;

    public UI.LimitsPanel LimitsWindow => _ui.Limits;

    public void ToggleLimits() => _ui.ToggleLimits();

    /// <summary>When false, a new game opens with the help panel (first steps).</summary>
    public static bool HelpAtStartDisabled { get; set; }

    /// <summary>Time taken to build the views, for profiling.</summary>
    public (double TerrainMs, double FeaturesMs, double DataMs) BuildTimes { get; private set; }

    public void Setup(Main app, Simulation simulation, SaveStore store)
    {
        _app = app;
        _store = store;
        Simulation = simulation;
        Runner = new SimRunner(simulation);
        WorldGrid grid = simulation.Grid;
        uint visualSeed = (uint)simulation.Params.Map.Seed;

        _environment = CreateEnvironment();
        AddChild(_environment);
        _sun = CreateSun();
        AddChild(_sun);

        long start = Stopwatch.GetTimestamp();
        _mapData = new MapDataTexture(grid, simulation.Navigation, simulation.Buildings);
        double dataMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;

        start = Stopwatch.GetTimestamp();
        _terrain = new TerrainView { Name = "Terrain" };
        AddChild(_terrain);
        _terrain.Build(grid, visualSeed, _mapData.Texture);
        double terrainMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;

        SettlementCell = simulation.Buildings.Slots.Count > 0
            ? simulation.Buildings.AccessCell(0, grid.Index(simulation.StartX, simulation.StartY))
            : grid.Index(simulation.StartX, simulation.StartY);

        start = Stopwatch.GetTimestamp();
        Features = new FeatureView { Name = "Features" };
        AddChild(Features);
        Features.MarkState = cell => !simulation.Tasks.IsMarked(cell)
            ? 0
            : simulation.Navigation.Reachable(SettlementCell, cell) ? 1 : 2;
        Features.Build(grid, visualSeed);
        double featuresMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        BuildTimes = (terrainMs, featuresMs, dataMs);
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"TIMING|build|terrain_ms={terrainMs:F0}|features_ms={featuresMs:F0}|map_data_ms={dataMs:F0}"));

        Seasons = new SeasonController(simulation, _terrain.Material, Features.Material, _terrain.WaterMaterial);
        Seasons.Snap();

        _picker = new TerrainPicker(_terrain, grid.Width, grid.Height);
        _camera = new CameraRig { Name = "CameraRig" };
        AddChild(_camera);
        _camera.Setup(new Vector2(grid.Width, grid.Height), _picker);
        _camera.JumpTo(simulation.StartX, simulation.StartY, 60f, 20f);
        _camera.RightClicked += OnRightClick;

        var buildings = new BuildingView { Name = "Buildings" };
        AddChild(buildings);
        buildings.Setup(simulation, _picker);

        _moodOverlay = new MoodOverlayView { Name = "MoodOverlay" };
        AddChild(_moodOverlay);
        _moodOverlay.Setup(simulation, _picker);

        var merchants = new MerchantView { Name = "Merchants" };
        AddChild(merchants);
        merchants.Setup(simulation);

        var nomads = new NomadsView { Name = "Nomads" };
        AddChild(nomads);
        nomads.Setup(simulation, _picker);

        var graves = new GraveView { Name = "Graves" };
        AddChild(graves);
        graves.Setup(simulation, _picker);

        var roads = new RoadView { Name = "Roads" };
        AddChild(roads);
        roads.Setup(grid, _picker);

        _fire = new FireView { Name = "Fire" };
        AddChild(_fire);
        _fire.Setup(simulation, _picker, buildings, Features, Seasons);

        _tornado = new TornadoView { Name = "Tornado" };
        AddChild(_tornado);
        _tornado.Setup(simulation, _picker);

        VillagerView = new VillagerView { Name = "Villagers" };
        AddChild(VillagerView);
        VillagerView.Setup(simulation, Runner, _picker);

        var crops = new FieldView { Name = "Crops" };
        AddChild(crops);
        crops.Setup(simulation, _picker);

        var orchards = new OrchardView { Name = "Orchards" };
        AddChild(orchards);
        orchards.Setup(simulation, _picker, Features.Material);

        var pastures = new PastureView { Name = "Pastures" };
        AddChild(pastures);
        pastures.Setup(simulation, Runner, _picker);

        var deer = new DeerView { Name = "Deer" };
        AddChild(deer);
        deer.Setup(simulation, Runner, _picker);

        var icons = new NeedIconView { Name = "NeedIcons" };
        NeedIcons = icons;
        AddChild(icons);
        icons.Setup(simulation, VillagerView, _picker);

        var sounds = new Audio.WorldSounds { Name = "Sounds" };
        AddChild(sounds);
        sounds.Setup(simulation, Runner, VillagerView, _camera, Seasons);

        Interaction = new Interaction(simulation, _picker, _camera, VillagerView, buildings, Features, _terrain.Material);

        var rings = new SelectionRings { Name = "SelectionRings" };
        AddChild(rings);
        rings.Setup(simulation, Interaction, VillagerView);

        _pathMesh = new ImmediateMesh();
        _pathLine = new MeshInstance3D
        {
            Name = "DebugPath",
            Mesh = _pathMesh,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoColor = new Color(1f, 0.9f, 0.2f),
                NoDepthTest = true,
            },
        };
        AddChild(_pathLine);

        _ui = new GameUi { Name = "GameUi" };
        AddChild(_ui);
        _ui.Setup(this);
        if (simulation.Clock.Tick == 0 && !HelpAtStartDisabled)
        {
            _ui.ToggleHelp(); // a new game opens with the first steps
        }
        Interaction.Message += _ui.ShowToast;
        if (simulation.End.Ended)
        {
            ShowEndScreen(record: false); // a lost village that was saved and loaded again
        }
    }

    public override void _Process(double delta)
    {
        Runner.Advance(delta);
        HandleEvents();
        PollSave();

        Seasons.Update(delta);
        _mapData.Update(delta);
        UpdateFieldOverlay();
        UpdateHover();
        DrawDebugPath();

        // Shadows only need to reach as far as the camera can see. A short
        // range close up means sharper shadows and far fewer trees to draw.
        _sun.DirectionalShadowMaxDistance = Math.Clamp((_camera.Distance * 2.2f) + 30f, 60f, 420f);

        // Soft shadows (a sun of some width) only with the four cascades used close up:
        // with two, any width lightened a wedge of the map with a straight edge (F-023).
        _sun.LightAngularDistance = SunWidth * (1f - Mathf.SmoothStep(30f, 44f, _camera.Distance));

        // Four cascades close up (crisp shadows on few objects), two from further
        // away, where every cascade means drawing thousands of trees again.
        GraphicsQuality quality = GameSettings.Current.Quality;
        DirectionalLight3D.ShadowMode wanted = _camera.Distance < 48f && quality != GraphicsQuality.Low
            ? DirectionalLight3D.ShadowMode.Parallel4Splits
            : DirectionalLight3D.ShadowMode.Parallel2Splits;
        if (_sun.DirectionalShadowMode != wanted && (_camera.Distance < 44f || _camera.Distance > 52f || quality == GraphicsQuality.Low))
        {
            _sun.DirectionalShadowMode = wanted;
        }

        // Contact shadows are smaller than a pixel from far away: not worth their cost there.
        Godot.Environment environment = _environment.Environment;
        if (quality != GraphicsQuality.High)
        {
            environment.SsaoEnabled = false;
        }
        else if (environment.SsaoEnabled ? _camera.Distance > 125f : _camera.Distance < 110f)
        {
            environment.SsaoEnabled = !environment.SsaoEnabled;
        }

        // Snow makes the whole scene bright: close the "iris" a little, as the eye would.
        float exposure = BaseExposure * (1f - (0.45f * Mathf.Min(1f, Seasons.Current.Snow * 2f)));
        if (Mathf.Abs(environment.TonemapExposure - exposure) > 0.004f)
        {
            environment.TonemapExposure = exposure;
        }

        // Two thresholds (hysteresis) so the models do not flicker at the boundary.
        float distance = _camera.Distance;
        if (distance > DistantDetailDistance)
        {
            _featureDetail = 2;
        }
        else if (distance > FarDetailDistance)
        {
            _featureDetail = _featureDetail == 2 && distance > DistantDetailDistance * 0.9f ? 2 : 1;
        }
        else if (distance < FarDetailDistance * 0.85f)
        {
            _featureDetail = 0;
        }
        else if (_featureDetail == 2)
        {
            _featureDetail = 1;
        }

        Features.SetDetail(_featureDetail);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_app.HasScreen)
        {
            return; // a menu screen (load, options) is on top and handles its own keys
        }

        if (_ui.PauseMenuOpen)
        {
            if (@event.IsActionPressed(InputActions.Menu))
            {
                ClosePauseMenu();
                GetViewport().SetInputAsHandled();
            }

            return;
        }

        if (Interaction.HandleInput(@event))
        {
            return;
        }

        if (@event.IsActionPressed(InputActions.Menu))
        {
            if (!GoBack() && !_ui.EndScreenOpen)
            {
                OpenPauseMenu();
            }
        }
        else if (@event.IsActionPressed(InputActions.Pause))
        {
            Runner.TogglePause();
        }
        else if (@event.IsActionPressed(InputActions.Speed1))
        {
            Runner.SetSpeedIndex(1);
        }
        else if (@event.IsActionPressed(InputActions.Speed2))
        {
            Runner.SetSpeedIndex(2);
        }
        else if (@event.IsActionPressed(InputActions.Speed3))
        {
            Runner.SetSpeedIndex(3);
        }
        else if (@event.IsActionPressed(InputActions.CycleOverlay))
        {
            SetOverlay((OverlayMode)(((int)Overlay + 1) % 4));
        }
        else if (@event.IsActionPressed(InputActions.ToggleGrid))
        {
            _showGrid = !_showGrid;
            _terrain.Material.SetShaderParameter(ShowGridParam, _showGrid);
        }
        else if (@event.IsActionPressed(InputActions.ToggleDebug))
        {
            _ui.ToggleDebug();
        }
        else if (@event.IsActionPressed(InputActions.ToggleProfessions))
        {
            _ui.ToggleProfessions();
        }
        else if (@event.IsActionPressed(InputActions.ToggleEventLog))
        {
            _ui.ToggleEventLog();
        }
        else if (@event.IsActionPressed(InputActions.ToggleHelp))
        {
            _ui.ToggleHelp();
        }
        else if (@event.IsActionPressed(InputActions.ToggleStatistics))
        {
            _ui.ToggleStatistics();
        }
        else if (@event.IsActionPressed(InputActions.ToggleAchievements))
        {
            _ui.ToggleAchievements();
        }
        else if (@event.IsActionPressed(InputActions.ToggleVillage))
        {
            _ui.ToggleVillage();
        }
        else if (@event.IsActionPressed(InputActions.QuickSave))
        {
            Save(QuickSaveName);
        }
        else if (@event.IsActionPressed(InputActions.QuickLoad))
        {
            if (_store.Exists(QuickSaveName))
            {
                _app.LoadGame(QuickSaveName);
            }
            else
            {
                _ui.ShowToast(UI.Texts.NoQuickSave);
            }
        }
    }

    /// <summary>
    /// What Escape and a right click do: close the open window, or leave the tool, or
    /// clear the selection. False when there was nothing to go back from.
    /// </summary>
    private bool GoBack() => _ui.CloseWindow() || Interaction.Cancel();

    /// <summary>A right click goes back as Escape does, but never opens the pause menu.</summary>
    private void OnRightClick()
    {
        if (!_app.HasScreen && !_ui.PauseMenuOpen)
        {
            GoBack();
        }
    }

    /// <summary>Hides the interface (for photographs of the world alone).</summary>
    public void SetHudVisible(bool visible) => _ui.Visible = visible;

    public void SetOverlay(OverlayMode mode)
    {
        Overlay = mode;
        _terrain.Material.SetShaderParameter(OverlayModeParam, (int)mode);
        _moodOverlay.Visible = mode == OverlayMode.Happiness;
    }

    /// <summary>While a field is being placed the soil's fertility shows; the player's own choice comes back after.</summary>
    private void UpdateFieldOverlay()
    {
        bool placingField = Interaction.PlaceDef is { IsField: true };
        if (placingField && _overlayBeforeField is null)
        {
            _overlayBeforeField = Overlay;
            SetOverlay(OverlayMode.Fertility);
        }
        else if (!placingField && _overlayBeforeField is { } previous)
        {
            _overlayBeforeField = null;
            SetOverlay(previous);
        }
    }

    /// <summary>
    /// Saves without stopping the game: the state is copied now (about 0.1 ms)
    /// and compressed and written on a background thread.
    /// </summary>
    public void Save(string name, bool quiet = false)
    {
        // A save still being written (the autosave) finishes first: dropping this one
        // would lose what the player asked to keep, without a word.
        FinishPendingSave();

        SaveGame.Snapshot snapshot = SaveGame.Capture(Simulation);
        _saveMessage = quiet ? string.Empty : UI.Texts.SaveDone;
        _saveTask = Task.Run(() => _store.Write(snapshot, name));
    }

    /// <summary>
    /// Waits for a save in progress, so leaving the game never cuts one short.
    /// A failed save is reported, never rethrown: leaving the game must always work.
    /// </summary>
    public void FinishPendingSave()
    {
        if (_saveTask is null)
        {
            return;
        }

        try
        {
            _saveTask.Wait();
        }
        catch (AggregateException e)
        {
            GD.PushError($"Save failed: {e.InnerException?.Message}");
        }

        _saveTask = null;
    }

    private string QuickSaveName => _store.NameFor(Simulation.Params);

    private void HandleEvents()
    {
        foreach (SimEvent simEvent in Simulation.Events.Pending)
        {
            switch (simEvent.Type)
            {
                // Autosave at the start of every season.
                case SimEventType.MonthStarted when simEvent.A % 3 == 0:
                    Save(SaveStore.AutosaveName, quiet: true);
                    break;
                case SimEventType.PlacementRejected:
                    _ui.ShowToast(UI.Texts.Placement((Sim.Buildings.PlacementResult)simEvent.A));
                    break;
                case SimEventType.GatherMarked when simEvent.A == 0:
                    _ui.ShowToast(UI.Texts.GatherNothing);
                    break;
                case SimEventType.VillagerDied:
                {
                    string name = $"{Simulation.Data.Names.FirstNames[simEvent.A >> 16]} {Simulation.Data.Names.FamilyNames[simEvent.A & 0xFFFF]}";
                    _ui.Notify(UI.Texts.Death(name, (Sim.Villagers.DeathCause)simEvent.B), toast: true);
                    break;
                }

                case SimEventType.SeedsFound:
                {
                    int resource = Simulation.Data.Config.Farming.Crops[simEvent.A].ResourceIndex;
                    _ui.Notify(UI.Texts.SeedsFound(Lang.Name(Simulation.Data.Resources[resource])), toast: true);
                    break;
                }

                case SimEventType.SaplingsFound:
                {
                    int resource = Simulation.Data.Config.Orchard.Trees[simEvent.A].ResourceIndex;
                    _ui.Notify(UI.Texts.SaplingsFound(Lang.Name(Simulation.Data.Resources[resource])), toast: true);
                    break;
                }

                case SimEventType.MerchantArrived:
                    _ui.Notify(UI.Texts.MerchantArrived(Lang.Name(Simulation.Data.Config.Trade.Merchants[simEvent.A])), toast: true);
                    break;

                case SimEventType.MerchantLeft:
                    _ui.Notify(UI.Texts.MerchantLeft(Lang.Name(Simulation.Data.Config.Trade.Merchants[simEvent.A])), toast: false);
                    break;

                case SimEventType.NomadsArrived:
                    _ui.Notify(UI.Texts.NomadsArrived(simEvent.A), toast: true);
                    break;

                case SimEventType.NomadsLeft:
                    _ui.Notify(UI.Texts.NomadsLeft(simEvent.A), toast: false);
                    break;

                case SimEventType.NomadsJoined:
                    _ui.Notify(UI.Texts.NomadsJoined(simEvent.A), toast: false);
                    break;

                // Wear (task 32.6): the warning, the collapse (the ruin comes back through the ruins system) and the repair.
                case SimEventType.BuildingWorn:
                    _ui.Notify(UI.Texts.BuildingWorn(Lang.Name(Simulation.Data.Buildings[simEvent.B])), toast: true);
                    break;

                case SimEventType.BuildingCollapsed:
                    _ui.Notify(UI.Texts.BuildingCollapsed(Lang.Name(Simulation.Data.Buildings[simEvent.B])), toast: true);
                    break;

                case SimEventType.BuildingRepaired:
                    _ui.Notify(UI.Texts.BuildingRepaired(Lang.Name(Simulation.Data.Buildings[simEvent.B])), toast: false);
                    break;

                case SimEventType.VillagerLeft:
                {
                    string name = $"{Simulation.Data.Names.FirstNames[simEvent.A >> 16]} {Simulation.Data.Names.FamilyNames[simEvent.A & 0xFFFF]}";
                    _ui.Notify(UI.Texts.Emigrated(name, simEvent.B), toast: true);
                    break;
                }

                case SimEventType.Outbreak:
                    _ui.Notify(UI.Texts.Outbreak(Lang.Name(Simulation.Data.Config.Disease.Diseases[simEvent.A])), toast: true);
                    break;

                case SimEventType.LivestockFound:
                    _ui.Notify(UI.Texts.LivestockFound(Simulation.Data.Config.Livestock.Animals[simEvent.A].Id), toast: true);
                    break;

                // The end (task 32.1): the profile keeps the best score and the game stops on the end screen.
                case SimEventType.VillageEnded:
                    ShowEndScreen(record: true);
                    break;

                case SimEventType.VillagerBorn:
                {
                    int first = simEvent.A >> 16;
                    string name = $"{Simulation.Data.Names.FirstNames[first]} {Simulation.Data.Names.FamilyNames[simEvent.A & 0xFFFF]}";
                    var sex = first < Simulation.Data.Names.FemaleNames.Length ? Sim.Villagers.Sex.Female : Sim.Villagers.Sex.Male;
                    _ui.Notify(UI.Texts.Born(name, sex), toast: true);
                    break;
                }

                case SimEventType.BuildingCompleted when simEvent.A >= 0:
                    _ui.Notify(UI.Texts.Completed(Lang.Name(Simulation.Data.Buildings[simEvent.B])), toast: false);
                    break;

                // Optional goals (task 14.3): the notice, and the profile keeps the win (no save holds it).
                case SimEventType.AchievementWon:
                {
                    AchievementDef achievement = Simulation.Achievements.Def(simEvent.A);
                    GameSettings.Current.RecordAchievement(achievement.Id);
                    _ui.Notify(UI.Texts.AchievementWon(Lang.Name(achievement)), toast: true);
                    break;
                }

                // Disasters (task 13.4). A fire starts the alarm bell (task 14.2), at most once every few seconds: fires spread.
                case SimEventType.FireStarted:
                    _ui.Notify(UI.Texts.FireStarted(Lang.Name(Simulation.Data.Buildings[simEvent.B])), toast: true, sound: FireAlarmDue() ? Audio.Sound.Alarm : Audio.Sound.Notice);
                    break;

                case SimEventType.BuildingBurnt:
                    _fire.Scorch(simEvent.A, simEvent.Tick);
                    _ui.Notify(UI.Texts.BuildingBurnt(Lang.Name(Simulation.Data.Buildings[simEvent.B])), toast: true);
                    break;

                case SimEventType.SkillTokenEarned:
                    _ui.Notify(UI.Texts.SkillTokenEarned(simEvent.A), toast: true);
                    break;
                case SimEventType.BuildingUnlocked:
                    _ui.Notify(UI.Texts.BuildingUnlocked(Lang.Name(Simulation.Data.Buildings[simEvent.A])), toast: true);
                    break;
                case SimEventType.RuinRebuilt:
                    _ui.Notify(UI.Texts.RuinRebuilt(Lang.Name(Simulation.Data.Buildings[simEvent.B])), toast: false);
                    break;

                case SimEventType.SoilWarning:
                    _ui.Notify(UI.Texts.SoilWarning(simEvent.A, simEvent.B, Simulation.Data.Config.Farming.TiredFertility), toast: true);
                    break;

                case SimEventType.FoodSpoiled:
                    _ui.Notify(UI.Texts.FoodSpoiled(simEvent.A), toast: false);
                    break;

                case SimEventType.FireOut:
                    _ui.Notify(UI.Texts.FireOut(Lang.Name(Simulation.Data.Buildings[simEvent.B])), toast: false);
                    break;

                case SimEventType.BuildingRemoved when _tornadoPassing:
                    _fire.Scorch(simEvent.A, simEvent.Tick);
                    break;

                case SimEventType.TornadoStarted:
                    _tornadoPassing = true;
                    _ui.Notify(UI.Texts.TornadoStarted, toast: true);
                    break;

                case SimEventType.TornadoEnded:
                    _tornadoPassing = false;
                    _ui.Notify(UI.Texts.TornadoEnded(simEvent.A, simEvent.B), toast: true);
                    break;

                // A slot that is gone by now (demolished meanwhile) has no crop or animal to name.
                case SimEventType.Blight when Simulation.Buildings.Slots.IsAlive(simEvent.A):
                {
                    bool orchard = Simulation.Buildings.DefOf(simEvent.A).IsOrchard;
                    string crop = orchard
                        ? Lang.Name(Simulation.Data.Resources[Simulation.Data.Config.Orchard.Trees[simEvent.B].ResourceIndex])
                        : Lang.Name(Simulation.Data.Resources[Simulation.Data.Config.Farming.Crops[simEvent.B].ResourceIndex]);
                    _ui.Notify(orchard ? UI.Texts.BlightOrchard(crop) : UI.Texts.BlightField(crop), toast: true);
                    break;
                }

                case SimEventType.LivestockSick when Simulation.Buildings.Slots.IsAlive(simEvent.A):
                    _ui.Notify(UI.Texts.LivestockSick(UI.Texts.Animals(Simulation.Data.Config.Livestock.Animals[simEvent.B].Id)), toast: true);
                    break;
            }
        }

        Simulation.Events.Clear();
    }

    /// <summary>
    /// The end screen (task 32.1). The game pauses behind it; "keep watching" only closes it and the player may
    /// unpause. With <paramref name="record"/>, the score goes to the player's profile first.
    /// </summary>
    private void ShowEndScreen(bool record)
    {
        Sim.Progress.VillageEnd end = Simulation.End;
        string level = Simulation.Params.DifficultyId;
        string climate = Simulation.Params.ClimateId;
        GameSettings settings = GameSettings.Current;
        int previous = settings.BestScore(level, climate);
        bool newRecord = record && settings.RecordScore(level, climate, end.Legacy.Total);
        if (!Runner.Paused)
        {
            Runner.TogglePause();
        }

        _ui.ClosePauseMenu();
        _ui.ShowEndScreen(UI.EndScreen.Create(
            Simulation,
            previous,
            newRecord,
            () => _ui.HideEndScreen(),
            _app.ShowNewGame,
            () => _app.ShowLoadGame(fromGame: true),
            _app.ShowMainMenu));
    }

    /// <summary>True when the alarm bell may ring now: it rings at most once in <see cref="AlarmSpacingSeconds"/>.</summary>
    private bool FireAlarmDue()
    {
        double now = Time.GetTicksMsec() / 1000.0;
        if (now < _nextAlarmSeconds)
        {
            return false;
        }

        _nextAlarmSeconds = now + AlarmSpacingSeconds;
        return true;
    }

    private void PollSave()
    {
        if (_saveTask is not { IsCompleted: true } task)
        {
            return;
        }

        if (task.IsFaulted)
        {
            GD.PushError($"Save failed: {task.Exception}");
            _ui.ShowToast(UI.Texts.SaveFailed);
        }
        else if (_saveMessage.Length > 0)
        {
            _ui.ShowToast(_saveMessage);
        }

        _saveTask = null;
    }

    /// <summary>Debug panel open and a villager selected: draw the rest of its path.</summary>
    private void DrawDebugPath()
    {
        _pathMesh.ClearSurfaces();
        if (!_ui.DebugVisible || !Interaction.HasVillagerSelected)
        {
            return;
        }

        int slot = Interaction.SelectedVillager.Slot;
        Sim.Villagers.VillagerStore store = Simulation.Villagers.Store;
        int length = store.PathLength[slot];
        if (length == 0)
        {
            return;
        }

        int width = Simulation.Grid.Width;
        _pathMesh.SurfaceBegin(Mesh.PrimitiveType.LineStrip);
        _pathMesh.SurfaceAddVertex(VillagerView.PositionOf(slot) + new Vector3(0f, 0.15f, 0f));
        for (int i = store.PathIndex[slot]; i < length; i++)
        {
            int cell = store.Path[slot][i];
            float x = (cell % width) + 0.5f;
            float z = (cell / width) + 0.5f;
            _pathMesh.SurfaceAddVertex(new Vector3(x, _picker.HeightAt(x, z) + 0.15f, z));
        }

        _pathMesh.SurfaceEnd();
    }

    private void UpdateHover()
    {
        // Over a button or a window the cursor points at that, not at the map behind it.
        bool onMap = !_ui.PauseMenuOpen && !_app.HasScreen && GetViewport().GuiGetHoveredControl() is null;
        Interaction.UpdateHover(onMap ? GetViewport().GetMousePosition() : null);
    }

    private void OpenPauseMenu()
    {
        _wasPausedBeforeMenu = Runner.Paused;
        if (!Runner.Paused)
        {
            Runner.TogglePause();
        }

        _camera.InputEnabled = false;
        _ui.OpenPauseMenu(
            ClosePauseMenu,
            () =>
            {
                Save(QuickSaveName);
                ClosePauseMenu();
            },
            () => _app.ShowLoadGame(fromGame: true),
            () => _app.ShowOptions(fromGame: true),
            _app.ShowMainMenu,
            _app.Quit);
    }

    private void ClosePauseMenu()
    {
        _ui.ClosePauseMenu();
        _camera.InputEnabled = true;
        if (!_wasPausedBeforeMenu && Runner.Paused)
        {
            Runner.TogglePause();
        }
    }

    private static WorldEnvironment CreateEnvironment() => new()
    {
        Name = "Environment",
        Environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color(0.62f, 0.77f, 0.90f),

            // A clear morning: a bright, nearly white sun and a blue sky that
            // fills the shadows, so they read blue rather than brown.
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.56f, 0.70f, 1.0f),
            AmbientLightEnergy = 0.62f,

            // AgX keeps hues as they brighten (no yellowing of the light
            // colours); it takes no 2x pre-scale, unlike Filmic.
            TonemapMode = Godot.Environment.ToneMapper.Agx,
            TonemapExposure = BaseExposure,
            TonemapAgxWhite = 8f,
            TonemapAgxContrast = 1.4f,

            // Contact shadows where walls meet the ground, under eaves and between trees.
            SsaoEnabled = true,
            SsaoRadius = 1.4f,
            SsaoIntensity = 2.4f,
            SsaoPower = 1.6f,
            SsaoDetail = 0.5f,
            SsaoLightAffect = 0.25f,

            // A little haze with distance.
            FogEnabled = true,
            // The fog light is scaled by the exposure like everything else: at
            // 1.9 a full-energy fog washed the far view out, so it gets half.
            FogLightColor = new Color(0.70f, 0.79f, 0.90f),
            FogLightEnergy = 0.5f,
            FogDensity = 0.0008f,
            FogSkyAffect = 0f,
            AdjustmentEnabled = true,
            AdjustmentContrast = 1.0f,
            AdjustmentSaturation = 1.12f,
        },
    };

    /// <summary>Apparent width of the sun in degrees: how soft shadows are close up.</summary>
    private const float SunWidth = 0.6f;

    private static DirectionalLight3D CreateSun() => new()
    {
        Name = "Sun",
        RotationDegrees = new Vector3(-46f, -38f, 0f),
        LightColor = new Color(1.0f, 0.97f, 0.90f),
        LightEnergy = 1.6f,
        LightAngularDistance = SunWidth,
        ShadowEnabled = true,
        ShadowBlur = 1.2f,
        DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits,
        DirectionalShadowBlendSplits = true,
        DirectionalShadowMaxDistance = 320f,
        ShadowBias = 0.06f,
    };
}

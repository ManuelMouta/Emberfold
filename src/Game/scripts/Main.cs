using System.Globalization;
using Emberfold.Game.UI;
using Emberfold.Sim;
using Emberfold.Sim.Data;
using Emberfold.Sim.World;
using Godot;

namespace Emberfold.Game;

/// <summary>
/// Application root: loads the game data, shows the menus and starts, loads
/// and ends game sessions. Scenes are built in code on purpose: everything
/// stays in text files that are easy to review, diff and generate.
/// </summary>
/// <remarks>
/// Command line options (after <c>--</c>):
/// <list type="bullet">
/// <item><c>--play</c>: skip the menu and start a game at once.</item>
/// <item><c>--saves=DIR</c>: use another save folder (automated runs use out/saves).</item>
/// <item><c>--ui-tour</c>: walk through the interface automatically (see <see cref="UiTour"/>).</item>
/// <item><c>--seed=N</c>, <c>--climate=mild|fair|harsh</c>, <c>--style=valleys|mountains</c>, <c>--difficulty=easy|medium|hard</c>.</item>
/// <item><c>--bench</c>: run the rendering benchmark and quit. Also <c>--out=DIR</c>
/// (screenshots), <c>--window=WIDTHxHEIGHT</c> and <c>--render-scale=X</c> (stress the GPU).</item>
/// </list>
/// </remarks>
public partial class Main : Node3D, IMenuHost
{
    private CanvasLayer _menuLayer = null!;
    private Control? _screen;
    private GameSession? _session;
    private GameData? _data;
    private SaveStore _store = null!;
    private Dictionary<string, string> _options = [];

    public override void _Ready()
    {
        InputActions.RegisterDefaults();
        Audio.GameAudio.Attach(this);
        _options = ParseOptions(OS.GetCmdlineUserArgs());
        if (_options.ContainsKey("stage"))
        {
            // The animation stage needs no game, no menu and none of the player's files.
            GameSettings.Persist = false;
            var stage = new AnimationStage { Name = "AnimationStage" };
            AddChild(stage);
            stage.Start(_options);
            return;
        }

        // Automated runs never touch the player's settings: their own file, or none.
        if (_options.TryGetValue("settings", out string? settingsPath) && settingsPath.Length > 0)
        {
            GameSettings.FilePath = settingsPath;
            GameSettings.Load(GetViewport());
        }
        else if (!_options.ContainsKey("bench") && !_options.ContainsKey("ui-tour"))
        {
            GameSettings.Load(GetViewport());
        }
        else
        {
            GameSettings.Persist = false;
        }

        // --lang=pt|en (automated runs) overrides the language of the settings.
        if (_options.TryGetValue("lang", out string? lang))
        {
            GameSettings.Current.Language = lang.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? Language.English : Language.Portuguese;
        }

        Lang.Use(GameSettings.Current.Language);
        _menuLayer = new CanvasLayer { Name = "Menus", Layer = 10 };
        AddChild(_menuLayer);
        // Automated runs pass --saves=DIR so they never touch the player's real saves.
        _store = new SaveStore(_options.TryGetValue("saves", out string? savesDirectory) && savesDirectory.Length > 0
            ? savesDirectory
            : ProjectSettings.GlobalizePath("user://saves"));

        try
        {
            _data = GameData.Load(new GodotDataSource());
        }
        catch (Exception e) when (e is GameDataException or FileNotFoundException)
        {
            GD.PushError(e.Message);
            ShowScreen(MessageScreen.Create(Texts.DataError, e.Message, Quit));
            return;
        }

        // Automated runs photograph the world: no help panel over it at the start.
        GameSession.HelpAtStartDisabled = _options.ContainsKey("bench") || _options.ContainsKey("ui-tour");
        if (_options.ContainsKey("bench") || _options.ContainsKey("play"))
        {
            StartNewGame(ParamsFromOptions());
        }
        else
        {
            ShowMainMenu();
        }

        if (_options.ContainsKey("ui-tour"))
        {
            // The window opens maximised: a size asked for is set here, to look at the layout on it.
            string[] size = _options.GetValueOrDefault("window", string.Empty).Split('x');
            if (size.Length == 2 && int.TryParse(size[0], out int width) && int.TryParse(size[1], out int height))
            {
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
                DisplayServer.WindowSetSize(new Vector2I(width, height));
            }

            var tour = new UiTour { Name = "UiTour" };
            AddChild(tour);
            tour.Start(this, _options.GetValueOrDefault("out", ProjectSettings.GlobalizePath("user://tour")));
        }
    }

    /// <summary>The game being played, if any.</summary>
    public GameSession? Session => _session;

    public SaveStore Store => _store;

    public void ShowMainMenu()
    {
        EndSession();
        ShowScreen(MainMenuScreen.Create(this, _store));
    }

    public void ShowOptions(bool fromGame) => ShowScreen(OptionsScreen.Create(fromGame ? CloseScreen : ShowMainMenu, () => ShowOptions(fromGame), fromGame));

    /// <summary>True while a menu screen (load, options) covers the game.</summary>
    public bool HasScreen => _screen is not null;

    public Control? TopScreen => _screen;

    public void ShowNewGame() => ShowScreen(NewGameScreen.Create(this, _data!));

    public void ShowLoadGame(bool fromGame)
    {
        Action back = fromGame ? CloseScreen : ShowMainMenu;
        ShowScreen(LoadGameScreen.Create(this, _store, _data!, back));
    }

    public async void StartNewGame(NewGameParams parameters)
    {
        await ShowLoading(Texts.Generating);
        try
        {
            StartSession(Simulation.CreateNew(_data!, parameters));
        }
        catch (Exception e) when (e is ArgumentException)
        {
            ShowScreen(MessageScreen.Create(Texts.CreateError, e.Message, ShowMainMenu));
        }
    }

    public async void LoadGame(string saveName)
    {
        _session?.FinishPendingSave();
        await ShowLoading(Texts.Loading);
        try
        {
            StartSession(_store.Load(saveName, _data!));
        }
        catch (Exception e) when (e is InvalidDataException or IOException)
        {
            EndSession();
            ShowScreen(MessageScreen.Create(Texts.LoadError, e.Message, ShowMainMenu));
        }
    }

    public void Quit()
    {
        _session?.FinishPendingSave();
        GetTree().Quit();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest)
        {
            _session?.FinishPendingSave();
        }
    }

    private void StartSession(Simulation simulation)
    {
        EndSession();
        _session = new GameSession { Name = "Session" };
        AddChild(_session);
        _session.Setup(this, simulation, _store);
        CloseScreen();

        if (_options.ContainsKey("bench"))
        {
            var benchmark = new BenchmarkRunner { Name = "Benchmark" };
            _session.AddChild(benchmark);
            benchmark.Setup(_session, _options);
        }
    }

    private void EndSession()
    {
        if (_session is null)
        {
            return;
        }

        _session.FinishPendingSave();
        _session.QueueFree();
        _session = null;
    }

    private async Task ShowLoading(string message)
    {
        EndSession();
        ShowScreen(MessageScreen.Create(message, Texts.Moment));

        // Let the loading screen reach the display before the heavy work.
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void ShowScreen(Control screen)
    {
        CloseScreen();
        _screen = screen;
        _menuLayer.AddChild(screen);
    }

    private void CloseScreen()
    {
        _screen?.QueueFree();
        _screen = null;
    }

    private NewGameParams ParamsFromOptions()
    {
        ulong seed = _options.TryGetValue("seed", out string? seedText)
            ? ulong.Parse(seedText, CultureInfo.InvariantCulture)
            : 12345;
        TerrainStyle style = _options.GetValueOrDefault("style", "valleys") == "mountains"
            ? TerrainStyle.Mountains
            : TerrainStyle.Valleys;
        // --size=small|medium|large (the ids in config.jsonc); large by default.
        string sizeId = _options.GetValueOrDefault("size", "large");
        int cells = 512;
        foreach (MapSizeDef size in _data!.Config.MapSizes)
        {
            cells = size.Id == sizeId ? size.Size : cells;
        }

        return new NewGameParams(
            new MapGenParams(seed, cells, cells, style),
            _options.GetValueOrDefault("climate", "fair"),
            _options.GetValueOrDefault("difficulty", "medium"),
            Texts.TestVillage,
            // Benchmarks start without disasters, so random fires never spoil the photographs (--disasters=on to add them).
            Disasters: _options.GetValueOrDefault("disasters", _options.ContainsKey("bench") ? "off" : "on") == "on",
            // Perishable food (task 14.4): on in a normal game, off in benchmarks (--perishable=on|off).
            PerishableFood: _options.GetValueOrDefault("perishable", _options.ContainsKey("bench") ? "off" : "on") == "on");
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
}

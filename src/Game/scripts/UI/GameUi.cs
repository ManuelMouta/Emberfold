using System.Globalization;
using System.Text;
using Emberfold.Sim;
using Emberfold.Sim.Data;
using Emberfold.Sim.Diagnostics;
using Emberfold.Sim.Entities;
using Emberfold.Sim.Navigation;
using Emberfold.Sim.World;
using Godot;

namespace Emberfold.Game.UI;

public enum OverlayMode
{
    None = 0,
    Fertility = 1,
    Walkability = 2,
    Happiness = 3,
}

/// <summary>
/// Everything drawn over the map during a game: status, messages, cell
/// information, the debug panel and the pause menu. Read-only views of the
/// simulation; actions go back to <see cref="GameSession"/>.
/// </summary>
public partial class GameUi : CanvasLayer
{
    /// <summary>Logs, stone, iron, firewood and tools are always in the resource bar; other goods once there are some.</summary>
    private const int AlwaysShownResources = 5;

    private const double RefreshSeconds = 0.2;
    private const double ToastSeconds = 2.5;

    private GameSession _session = null!;
    private Label _status = null!;
    private Label _overlay = null!;
    private PanelContainer _overlayPanel = null!;
    private Label _toast = null!;
    private PanelContainer _toastPanel = null!;
    private PanelContainer _cellPanel = null!;
    private Label _cellText = null!;
    private PanelContainer _debugPanel = null!;
    private Label _debugText = null!;
    private Control? _pauseMenu;
    private Control? _endScreen;
    private double _sinceRefresh = RefreshSeconds;
    private double _toastLeft;
    private double _simMsPeak;
    private long _lastRebuilds;
    private long _lastAllocated;
    private int _lastGen0;
    private double _sinceDebugSample;
    private string _debugRates = string.Empty;

    private static readonly StringName FontName = "font";
    private static readonly StringName FontSizeName = "font_size";

    private Label _resources = null!;
    private Control _statusPanel = null!;
    private Control _resourceBar = null!;
    private Control _rightColumn = null!;
    private Control _logHolder = null!;
    private Control _toastHolder = null!;

    /// <summary>How far above the bottom the notices sit: lower under an open window, clear of its close button.</summary>
    private const float ToastHeight = 120f;
    private const float ToastHeightUnderWindow = 66f;
    private Label _toolHint = null!;
    private PanelContainer _toolHintPanel = null!;
    private BuildMenu _buildMenu = null!;
    private BuildingPanel _buildingPanel = null!;
    private ProfessionPanel _professions = null!;
    private EventLog _log = null!;
    private HelpPanel _help = null!;
    private StatisticsPanel _statistics = null!;
    private AchievementsPanel _achievements = null!;
    private TradePanel _trade = null!;
    private TownHallPanel _townHall = null!;
    private LimitsPanel _limits = null!;
    private DemandsPanel _demands = null!;
    private SkillTreePanel _skills = null!;
    private VillagePanel _village = null!;
    private VillagerPanel _villagerPanel = null!;
    private Button _villageButton = null!;
    private StatBar[] _averages = [];
    private Button _skillsButton = null!;
    private int _warnedFirewood = -1;
    private int _warnedFood = -1;
    private int _warnedHomeless = -1;
    private int _warnedWorkers = -1;
    private int _warnedMaterialRoom = -1;
    private int _warnedFoodRoom = -1;
    private int[] _staff = []; // people per building slot, counted for the warning

    public bool PauseMenuOpen => _pauseMenu is not null;

    public Control? PauseMenu => _pauseMenu;

    /// <summary>The end screen (task 32.1) is up.</summary>
    public bool EndScreenOpen => _endScreen is not null;

    public Control? EndScreenRoot => _endScreen;

    public void ShowEndScreen(Control screen)
    {
        HideEndScreen();
        _endScreen = screen;
        AddChild(screen);
    }

    public void HideEndScreen()
    {
        _endScreen?.QueueFree();
        _endScreen = null;
    }

    public bool DebugVisible => _debugPanel.Visible;

    public void ToggleProfessions() => _professions.Toggle();

    public void ToggleEventLog() => _log.Toggle();

    public void ToggleHelp()
    {
        HideWindowsExcept(_help.Root);
        _help.Toggle();
    }

    public bool HelpVisible => _help.Visible;

    public void ToggleStatistics()
    {
        HideWindowsExcept(_statistics.Root);
        _statistics.Toggle();
    }

    public bool StatisticsVisible => _statistics.Visible;

    /// <summary>The achievements window (task 14.3).</summary>
    public void ToggleAchievements()
    {
        HideWindowsExcept(_achievements.Root);
        _achievements.Toggle();
    }

    public bool AchievementsVisible => _achievements.Visible;

    /// <summary>The production limits window (task 21.1).</summary>
    public void ToggleLimits()
    {
        HideWindowsExcept(_limits.Root);
        _limits.Toggle();
    }

    public LimitsPanel Limits => _limits;

    /// <summary>The village demands window (task 21.6).</summary>
    public void ToggleDemands()
    {
        HideWindowsExcept(_demands.Root);
        _demands.Toggle();
    }

    public DemandsPanel Demands => _demands;

    /// <summary>The skill tree window (task 21.8).</summary>
    public void ToggleSkills()
    {
        HideWindowsExcept(_skills.Root);
        _skills.Toggle();
    }

    public SkillTreePanel Skills => _skills;

    /// <summary>The trade window of a trading post (task 11.4).</summary>
    public TradePanel Trade => _trade;

    public bool TradeVisible => _trade.Visible;

    private void OpenTrade(EntityId post)
    {
        HideWindowsExcept(_trade.Root);
        _trade.Show(post);
    }

    /// <summary>The town hall window (task 12.4).</summary>
    public TownHallPanel TownHall => _townHall;

    public bool TownHallVisible => _townHall.Visible;

    public void HideTownHall() => _townHall.Hide();

    private void OpenTownHall(EntityId hall)
    {
        HideWindowsExcept(_townHall.Root);
        _townHall.Show(hall);
    }

    /// <summary>The village overview window (task 22.4).</summary>
    public void ToggleVillage()
    {
        HideWindowsExcept(_village.Root);
        _village.Toggle();
    }

    public VillagePanel Village => _village;

    public VillagerPanel VillagerPanel => _villagerPanel;

    public Button VillageButton => _villageButton;

    /// <summary>The windows in the middle of the screen.</summary>
    private (Control Root, Action Hide)[] _windows = [];

    /// <summary>One window in the middle at a time: opening one closes the others.</summary>
    private void HideWindowsExcept(Control? window)
    {
        foreach ((Control root, Action hide) in _windows)
        {
            if (root != window && root.Visible)
            {
                hide();
            }
        }
    }

    private bool WindowOpen
    {
        get
        {
            foreach ((Control root, _) in _windows)
            {
                if (root.Visible)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Closes the window in the middle; false when none is open.</summary>
    public bool CloseWindow()
    {
        bool open = WindowOpen;
        HideWindowsExcept(null);
        return open;
    }

    /// <summary>Adds a line to the event log with today's date, and optionally shows it as a notice with a sound.</summary>
    public void Notify(string message, bool toast, Audio.Sound sound = Audio.Sound.Notice)
    {
        Simulation sim = _session.Simulation;
        _log.Add(Texts.Date(sim.Clock.Year, sim.Clock.Month), message);
        if (toast)
        {
            ShowToast(message);
            Audio.GameAudio.Play(sound);
        }
    }

    private readonly Button[] _speedButtons = new Button[SimRunner.Speeds.Length];
    private int _speedShown = -1;

    /// <summary>Pause and the three speeds (task 21.5); the one in use is lit.</summary>
    private HBoxContainer SpeedControl()
    {
        string[] marks = ["‖", "▶", "▶▶", "▶▶▶"];
        HBoxContainer row = Ui.HBox(4);
        for (int i = 0; i < _speedButtons.Length; i++)
        {
            int index = i;
            Button button = Ui.Button(marks[Math.Min(i, marks.Length - 1)], () => _session.Runner.SetSpeedIndex(index), 44);
            button.ToggleMode = true;
            button.FocusMode = Control.FocusModeEnum.None;
            button.CustomMinimumSize = new Vector2(44, 26);
            button.AddThemeFontSizeOverride(FontSizeName, GameTheme.SmallFontSize - 1);
            button.TooltipText = i == 0 ? Texts.SpeedPause : Texts.SpeedTip(i, SimRunner.Speeds[i]);
            _speedButtons[i] = button;
            row.AddChild(button);
        }

        return row;
    }

    /// <summary>The button of the speed in use, for the interface tour.</summary>
    public Button SpeedButton(int index) => _speedButtons[index];

    public BuildMenu BuildMenu => _buildMenu;

    public Control BuildingPanelRoot => _buildingPanel.Root;

    private void RefreshSpeed()
    {
        int index = _session.Runner.SpeedIndex;
        if (index == _speedShown)
        {
            return;
        }

        _speedShown = index;
        for (int i = 0; i < _speedButtons.Length; i++)
        {
            _speedButtons[i].SetPressedNoSignal(i == index);
        }
    }

    private const float AverageNameWidth = 76f;
    private const float AverageValueWidth = 38f;

    /// <summary>Height kept free under the panels at the right, for the toolbar's row of buttons.</summary>
    private const float ToolbarClearance = 56f;

    public void Setup(GameSession session)
    {
        _session = session;
        Control root = Ui.ScreenRoot("GameUi");
        AddChild(root);

        _status = Ui.Label(string.Empty, GameTheme.FontSize);
        _professions = new ProfessionPanel(session.Simulation);
        _log = new EventLog();
        _averages =
        [
            new StatBar(Texts.BarFullness, AverageNameWidth, valueWidth: AverageValueWidth),
            new StatBar(Texts.BarWarmth, AverageNameWidth, valueWidth: AverageValueWidth),
            new StatBar(Texts.BarHealth, AverageNameWidth, valueWidth: AverageValueWidth),
            new StatBar(Texts.BarHappiness, AverageNameWidth, valueWidth: AverageValueWidth),
        ];
        _villageButton = Ui.Button(Texts.VillageButton, ToggleVillage);
        _villageButton.FocusMode = Control.FocusModeEnum.None;
        _villageButton.CustomMinimumSize = new Vector2(0, 26);
        _villageButton.AddThemeFontSizeOverride(FontSizeName, GameTheme.SmallFontSize);
        VBoxContainer averages = Ui.VBox(0);
        foreach (StatBar bar in _averages)
        {
            averages.AddChild(bar.Root);
        }

        _statusPanel = Ui.PassivePanel(Ui.VBox(6, _status, SpeedControl(), averages, _villageButton));
        _logHolder = Ui.VBox(0, _log.Root);
        _logHolder.MouseFilter = Control.MouseFilterEnum.Ignore;
        VBoxContainer left = Ui.VBox(8, _statusPanel, _professions.Root, _logHolder);
        left.MouseFilter = Control.MouseFilterEnum.Ignore;
        root.AddChild(Ui.Anchored(left, Control.LayoutPreset.TopLeft));

        _resources = Ui.Label(string.Empty, GameTheme.SmallFontSize + 1);
        _resources.MouseFilter = Control.MouseFilterEnum.Pass;
        _overlay = Ui.Label(string.Empty, GameTheme.SmallFontSize, GameTheme.Accent);
        _overlayPanel = Ui.PassivePanel(_overlay);
        _overlayPanel.Visible = false;
        Button professions = Ui.Button(Texts.ProfessionsTitle, ToggleProfessions);
        professions.FocusMode = Control.FocusModeEnum.None;
        Button achievements = Ui.Button(Texts.AchievementsButton, ToggleAchievements);
        achievements.FocusMode = Control.FocusModeEnum.None;
        Button limits = Ui.Button(Texts.LimitsButton, ToggleLimits);
        limits.FocusMode = Control.FocusModeEnum.None;
        Button demands = Ui.Button(Texts.DemandsButton, ToggleDemands);
        demands.FocusMode = Control.FocusModeEnum.None;
        _skillsButton = Ui.Button(Texts.SkillsButton(0), ToggleSkills);
        _skillsButton.FocusMode = Control.FocusModeEnum.None;
        _resourceBar = Ui.Panel(Ui.HBox(8, _resources, new VSeparator(), professions, demands, limits, _skillsButton, achievements));
        _resourceBar.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        VBoxContainer top = Ui.VBox(6, _resourceBar, _overlayPanel);
        top.MouseFilter = Control.MouseFilterEnum.Ignore;
        // At the right: the status panel has the left, and in the middle the two ran into each other.
        root.AddChild(Ui.Anchored(top, Control.LayoutPreset.TopRight, 12));

        _toast = Ui.Label(string.Empty, GameTheme.FontSize, GameTheme.Text, HorizontalAlignment.Center);
        _toastPanel = Ui.PassivePanel(_toast);
        _toastPanel.Visible = false;
        _toastHolder = Ui.Anchored(_toastPanel, Control.LayoutPreset.CenterBottom, (int)ToastHeight);
        root.AddChild(_toastHolder);

        _toolHint = Ui.Label(string.Empty, GameTheme.SmallFontSize, GameTheme.Accent, HorizontalAlignment.Center);
        _buildMenu = new BuildMenu(session.Simulation, session.Interaction);
        _toolHintPanel = Ui.PassivePanel(_toolHint); // small text over the map needs a background
        _toolHintPanel.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        _toolHintPanel.Visible = false;
        VBoxContainer toolbar = Ui.VBox(6, _toolHintPanel, _buildMenu.Root);
        toolbar.MouseFilter = Control.MouseFilterEnum.Ignore;
        root.AddChild(Ui.Anchored(toolbar, Control.LayoutPreset.CenterBottom, 12));

        Label help = Ui.Label(Texts.HudHint, GameTheme.SmallFontSize - 1, GameTheme.TextDim);
        root.AddChild(Ui.Anchored(Ui.PassivePanel(help), Control.LayoutPreset.BottomLeft));

        _help = new HelpPanel(session.Simulation, ToggleHelp);
        root.AddChild(Ui.Centered(_help.Root));
        _statistics = new StatisticsPanel(session.Simulation, ToggleStatistics);
        root.AddChild(Ui.Centered(_statistics.Root));
        _achievements = new AchievementsPanel(session.Simulation, ToggleAchievements);
        root.AddChild(Ui.Centered(_achievements.Root));
        _trade = new TradePanel(session.Simulation);
        root.AddChild(Ui.Centered(_trade.Root));
        _townHall = new TownHallPanel(session.Simulation);
        root.AddChild(Ui.Centered(_townHall.Root));
        _limits = new LimitsPanel(session.Simulation, ToggleLimits);
        root.AddChild(Ui.Centered(_limits.Root));
        _demands = new DemandsPanel(session.Simulation, ToggleDemands);
        root.AddChild(Ui.Centered(_demands.Root));
        _skills = new SkillTreePanel(session.Simulation, ToggleSkills);
        root.AddChild(Ui.Centered(_skills.Root));
        _village = new VillagePanel(session.Simulation, ToggleVillage);
        root.AddChild(Ui.Centered(_village.Root));
        _windows =
        [
            (_help.Root, _help.Hide), (_statistics.Root, _statistics.Hide), (_achievements.Root, _achievements.Hide),
            (_trade.Root, _trade.Hide), (_townHall.Root, _townHall.Hide), (_limits.Root, _limits.Hide),
            (_demands.Root, _demands.Hide), (_skills.Root, _skills.Hide), (_village.Root, _village.Hide),
        ];

        _cellText = Ui.Label(string.Empty, GameTheme.SmallFontSize);
        _cellText.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _cellText.CustomMinimumSize = new Vector2(BuildingPanel.Width, 0);
        _cellPanel = Ui.PassivePanel(_cellText);
        _cellPanel.Visible = false;
        _villagerPanel = new VillagerPanel(session.Simulation);
        _buildingPanel = new BuildingPanel(session.Simulation, OpenTrade, OpenTownHall);

        // Above the toolbar's line, so a wide building panel never sits under the buttons.
        VBoxContainer right = Ui.VBox(8, _cellPanel, _villagerPanel.Root, _buildingPanel.Root, Ui.Spacer(ToolbarClearance));
        right.MouseFilter = Control.MouseFilterEnum.Ignore;
        _rightColumn = Ui.Anchored(right, Control.LayoutPreset.BottomRight);
        root.AddChild(_rightColumn);

        // Notices show over the windows, not under them.
        root.MoveChild(_toastHolder, -1);

        _debugText = Ui.Label(string.Empty, GameTheme.SmallFontSize - 1);
        _debugPanel = Ui.PassivePanel(_debugText);
        _debugPanel.Visible = false;
        root.AddChild(Ui.Anchored(_debugPanel, Control.LayoutPreset.CenterRight));
    }

    public void ShowToast(string message)
    {
        _toast.Text = message;
        _toastPanel.Visible = true;
        _toastLeft = ToastSeconds;
    }

    public void ToggleDebug() => _debugPanel.Visible = !_debugPanel.Visible;

    public void OpenPauseMenu(Action resume, Action save, Action load, Action options, Action mainMenu, Action quit)
    {
        if (_pauseMenu is not null)
        {
            return;
        }

        Control root = Ui.ScreenRoot("PauseMenu");
        root.MouseFilter = Control.MouseFilterEnum.Stop;
        var dim = new ColorRect { Color = new Color(0, 0, 0, 0.45f) };
        dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(dim);
        VBoxContainer menu = Ui.VBox(
            10,
            Ui.Label(_session.Simulation.Params.VillageName, GameTheme.TitleFontSize, GameTheme.Accent, HorizontalAlignment.Center),
            Ui.Spacer(6),
            Ui.Button(Texts.MenuResume, resume, 260),
            Ui.Button(Texts.MenuSave, save, 260),
            Ui.Button(Texts.MenuLoad, load, 260),
            Ui.Button(Texts.MenuOptions, options, 260),
            Ui.Button(Texts.MenuMainMenu, mainMenu, 260),
            Ui.Button(Texts.MenuQuit, quit, 260));
        root.AddChild(Ui.Centered(Ui.Window(menu)));
        _pauseMenu = root;
        AddChild(root);
    }

    public void ClosePauseMenu()
    {
        _pauseMenu?.QueueFree();
        _pauseMenu = null;
    }

    public override void _Process(double delta)
    {
        // A window in the middle has the screen: the notes at the right would lie on top of it.
        bool window = WindowOpen;
        _rightColumn.Visible = !window;
        _toastHolder.OffsetTop = _toastHolder.OffsetBottom = -(window ? ToastHeightUnderWindow : ToastHeight);

        RefreshSpeed();

        // The profession list takes the left side down to the toolbar: the log waits.
        _logHolder.Visible = !_professions.Root.Visible;

        if (_toastLeft > 0)
        {
            _toastLeft -= delta;
            _toastPanel.Visible = _toastLeft > 0;
        }

        _simMsPeak = Math.Max(_simMsPeak, _session.Runner.LastFrameSimMs);
        _sinceDebugSample += delta;
        _sinceRefresh += delta;
        if (_sinceRefresh < RefreshSeconds)
        {
            return;
        }

        _sinceRefresh = 0;
        RefreshStatus();
        RefreshCell();
        _help.Refresh();
        _statistics.Refresh();
        _achievements.Refresh();
        _trade.Refresh();
        _townHall.Refresh();
        _limits.Refresh();
        _demands.Refresh();
        _skills.Refresh();
        _village.Refresh();
        _skillsButton.Text = Texts.SkillsButton(_session.Simulation.SkillTree.TokensFree);
        if (_debugPanel.Visible)
        {
            RefreshDebug();
        }

        _simMsPeak = 0;
    }

    /// <summary>With many goods the bar wraps onto a second line rather than cover the date at the left.</summary>
    private void FitResourceBar()
    {
        float needed = _resources.GetThemeFont(FontName)
            .GetStringSize(_resources.Text, HorizontalAlignment.Left, -1, _resources.GetThemeFontSize(FontSizeName)).X;
        float others = Math.Max(0f, _resourceBar.Size.X - _resources.Size.X);
        float room = _resources.GetViewportRect().Size.X - _statusPanel.Size.X - others - 48f;
        bool wraps = needed > room;
        _resources.AutowrapMode = wraps ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
        _resources.CustomMinimumSize = wraps ? new Vector2(room, 0) : Vector2.Zero;
    }

    private void RefreshStatus()
    {
        Simulation sim = _session.Simulation;
        SimRunner runner = _session.Runner;
        string speed = runner.Paused ? " · " + Texts.HudPaused : string.Empty; // the speed control shows the rest
        string throttled = runner.Throttled ? " " + Texts.HudSlowed : string.Empty;
        _status.Text = sim.Params.VillageName + "\n" + Texts.HudDate(sim.Clock.Year, sim.Clock.Month, sim.Clock.DayOfMonth) + "\n"
            + Texts.HudClimate(sim.Climate.TemperatureC, sim.Climate.Winter, sim.Climate.Summer) + speed + throttled
            + "\n" + Texts.HudDisasters(sim.Params.Disasters) + (sim.Params.PerishableFood ? " · " + Texts.HudPerishable : string.Empty);

        _overlay.Text = Texts.Overlay(_session.Overlay);
        _overlayPanel.Visible = _overlay.Text.Length > 0;

        // Totals in the village (storage, houses and workplaces), food grouped
        // as in the original's resource bar; the tooltip breaks food down.
        GameData data = sim.Data;
        var text = new StringBuilder();
        var foodDetail = new StringBuilder();
        Span<int> byGroup = stackalloc int[5];
        int food = 0;
        int storedFood = 0;
        foreach (ResourceDef resource in data.Resources)
        {
            int amount = VillageTotal(sim, resource.Index);
            if (resource.Category == ResourceCategory.Food)
            {
                food += amount;
                byGroup[(int)resource.Group] += amount;
                storedFood += sim.Buildings.TotalStock(resource.Index);
                if (amount > 0)
                {
                    foodDetail.Append(CultureInfo.InvariantCulture, $"  {Lang.Name(resource)}: {amount}\n");
                }
            }
            else if (amount > 0 || resource.Index < AlwaysShownResources)
            {
                // The basics always; the rest only once the village has some (the bar must not cover the date).
                text.Append(CultureInfo.InvariantCulture, $"{Lang.Name(resource).Replace(' ', '\u00A0')}\u00A0{amount}   ");
            }
        }

        text.Append(Texts.FoodCount(food, sim.Villagers.Store.Slots.Count));
        _resources.Text = text.ToString();
        FitResourceBar();
        _resources.TooltipText = Texts.FoodGroupsLine(byGroup[1], byGroup[2], byGroup[3], byGroup[4]) + "\n" + foodDetail.ToString().TrimEnd();
        _professions.Refresh();

        Sim.Statistics.VillageOverview village = Sim.Statistics.VillageOverview.Of(sim);
        _averages[0].Set(village.Fullness, VillagePanel.Levels.GoodFullness, VillagePanel.Levels.Fair);
        _averages[1].Set(village.Warmth, VillagePanel.Levels.GoodWarmth, VillagePanel.Levels.Fair);
        _averages[2].Set(village.Health, VillagePanel.Levels.GoodHealth, VillagePanel.Levels.Fair);
        _averages[3].Set(village.Happiness, VillagePanel.Levels.GoodHappiness, VillagePanel.Levels.FairHappiness);
        Warn(sim, storedFood);

        _buildMenu.Refresh();
        _toolHint.Text = _buildMenu.Hint;
        _toolHintPanel.Visible = _toolHint.Text.Length > 0;
    }

    /// <summary>A resource in every finished building that holds goods (storage, houses, workplaces).</summary>
    private static int VillageTotal(Simulation sim, int resource)
    {
        int total = 0;
        Sim.Buildings.BuildingStore buildings = sim.Buildings;
        for (int slot = 0; slot < buildings.Slots.HighWater; slot++)
        {
            if (buildings.Slots.IsAlive(slot) && buildings.IsComplete(slot))
            {
                total += buildings.AmountOf(slot, resource);
            }
        }

        return total;
    }

    /// <summary>Shortage warnings, at most once a month each.</summary>
    private void Warn(Simulation sim, int storedFood)
    {
        int month = (sim.Clock.Year * 12) + sim.Clock.Month;
        if (storedFood == 0 && sim.Villagers.Store.Slots.Count > 0 && _warnedFood != month)
        {
            _warnedFood = month;
            Notify(Texts.NoFood, toast: true);
        }

        int homeless = 0;
        int coldHouses = 0;
        Sim.Villagers.VillagerStore store = sim.Villagers.Store;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            homeless += store.Slots.IsAlive(slot) && sim.Villagers.HomeOf(slot) < 0 ? 1 : 0;
        }

        if (sim.Villagers.ColdDegrees > 0)
        {
            Sim.Buildings.BuildingStore buildings = sim.Buildings;
            for (int house = 0; house < buildings.Slots.HighWater; house++)
            {
                coldHouses += buildings.Slots.IsAlive(house) && buildings.IsHouse(house)
                    && buildings.HeatOf(house) == 0 && buildings.AmountOfCategory(house, ResourceCategory.Fuel) == 0
                    && sim.Villagers.ResidentsOf(house) > 0 ? 1 : 0;
            }
        }

        if (coldHouses > 0 && _warnedFirewood != month)
        {
            _warnedFirewood = month;
            Notify(Texts.NoFirewood, toast: true);
        }

        // Homelessness matters from autumn on, or at once when it is already cold (in spring the
        // settlers have no houses yet). Those without a house look for a fire that is not theirs,
        // but only a house of their own keeps them warm all winter (finding F-027).
        if (homeless > 0 && (sim.Clock.Month >= 6 || sim.Villagers.ColdDegrees > 0) && _warnedHomeless != month)
        {
            _warnedHomeless = month;
            Notify(Texts.Homeless(homeless), toast: true);
        }

        WarnStandstill(sim, month);
    }

    /// <summary>Workplaces nobody can staff and storage with no room left (task 24.4), at most once a month each.</summary>
    private void WarnStandstill(Simulation sim, int month)
    {
        Sim.Buildings.BuildingStore buildings = sim.Buildings;
        if (_warnedWorkers != month)
        {
            int empty = EmptyWorkplaces(sim);
            if (empty > 0)
            {
                _warnedWorkers = month;
                Notify(Texts.NoWorkersFor(empty), toast: true);
            }
        }

        if (_warnedMaterialRoom != month && StorageFull(buildings, ResourceCategory.Material))
        {
            _warnedMaterialRoom = month;
            Notify(Texts.StockpilesFull, toast: true);
        }

        if (_warnedFoodRoom != month && StorageFull(buildings, ResourceCategory.Food))
        {
            _warnedFoodRoom = month;
            Notify(Texts.BarnsFull, toast: true);
        }
    }

    /// <summary>
    /// Workplaces that want people and have none, while there is nobody free to
    /// send: with a free labourer they are only waiting for the next morning.
    /// </summary>
    private int EmptyWorkplaces(Simulation sim)
    {
        Sim.Villagers.VillagerStore store = sim.Villagers.Store;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            if (store.Slots.IsAlive(slot) && store.Profession[slot] == Sim.Villagers.Profession.Laborer && sim.Villagers.IsWorkingAdult(slot))
            {
                return 0;
            }
        }

        Sim.Buildings.BuildingStore buildings = sim.Buildings;
        if (_staff.Length < buildings.Slots.HighWater)
        {
            _staff = new int[Math.Max(buildings.Slots.HighWater, _staff.Length * 2)];
        }

        sim.Villagers.CountWorkers(_staff);
        int empty = 0;
        for (int building = 0; building < buildings.Slots.HighWater; building++)
        {
            empty += buildings.Slots.IsAlive(building) && buildings.IsWorkplace(building) && buildings.WorkerLimit(building) > 0 && _staff[building] == 0
                && sim.Villagers.StopOf(building, 0).Reason != Sim.Villagers.StopReason.OutOfReach ? 1 : 0;
        }

        return empty;
    }

    /// <summary>No storage that takes deliveries of this kind has room for another load.</summary>
    private static bool StorageFull(Sim.Buildings.BuildingStore buildings, ResourceCategory category)
    {
        const int Load = 100; // what a grown villager carries
        for (int slot = 0; slot < buildings.Slots.HighWater; slot++)
        {
            if (buildings.Slots.IsAlive(slot) && buildings.IsComplete(slot)
                && buildings.DefOf(slot) is { IsStorage: true, IsMarket: false } def
                && def.AcceptsCategory(category) && buildings.FreeWeight(slot) >= Load)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The panel of whatever is selected: a person, a building, or a cell with what stands on it.</summary>
    private void RefreshCell()
    {
        Interaction interaction = _session.Interaction;
        _cellPanel.Visible = false;
        if (interaction.HasBuildingSelected)
        {
            _villagerPanel.Hide();
            _buildingPanel.Show(interaction.SelectedBuilding);
            return;
        }

        _buildingPanel.Hide();
        if (interaction.HasVillagerSelected)
        {
            _villagerPanel.Show(interaction.SelectedVillager.Slot);
            return;
        }

        _villagerPanel.Hide();
        if (interaction.SelectedCell is not { } cell)
        {
            return;
        }

        WorldGrid grid = _session.Simulation.Grid;
        int index = grid.Index(cell.X, cell.Y);
        var terrain = (TerrainType)grid.Terrain[index];
        var kind = (FeatureKind)grid.Feature[index];
        byte data = grid.FeatureData[index];
        int cost = _session.Simulation.Navigation.CostAt(index);

        var text = new StringBuilder();
        string feature = Texts.Feature(kind);
        string marked = _session.Simulation.Tasks.IsMarked(index) ? "\n" + Texts.CellMarked : string.Empty;
        if (interaction.HasFeatureSelected)
        {
            // A tree, a bush or a rock: about the thing itself, not the ground under it.
            text.Append(
                Features.IsTree(kind) ? Texts.CellTree(feature, Texts.TreeStage(Features.StageOf(data)), data * 100 / 255)
                : kind == FeatureKind.BerryBush ? Texts.CellBerries(feature, data)
                : Texts.CellUnits(feature, data));
            text.Append(marked);
        }
        else
        {
            text.Append(Texts.CellTitle(cell.X, cell.Y)).Append('\n');
            text.Append(Texts.CellTerrain(terrain, grid.Elevation[index])).Append('\n');
            if (terrain == TerrainType.Grass)
            {
                text.Append(Texts.CellFertility(grid.Fertility[index])).Append('\n');
            }

            text.Append(cost == NavMap.Blocked ? Texts.CellBlocked : Texts.CellPassage(NavMap.BaseCost * 100 / cost)).Append(marked);
        }

        _cellText.Text = text.ToString();
        _cellPanel.Visible = true;
    }

    private void RefreshDebug()
    {
        if (_sinceDebugSample >= 1.0)
        {
            long rebuilds = _session.Features.RebuildCount;
            long allocated = GC.GetTotalAllocatedBytes();
            int gen0 = GC.CollectionCount(0);
            _debugRates = Texts.DebugChunks((rebuilds - _lastRebuilds) / _sinceDebugSample) + "\n"
                + Texts.DebugAllocated((allocated - _lastAllocated) / 1024.0 / _sinceDebugSample, gen0 - _lastGen0);
            _lastRebuilds = rebuilds;
            _lastAllocated = allocated;
            _lastGen0 = gen0;
            _sinceDebugSample = 0;
        }

        Simulation sim = _session.Simulation;
        SimTimings timings = sim.Timings;
        (float leaves, float autumn, float winter, float snow, float ice) = _session.Seasons.Current;
        _debugText.Text =
            Texts.DebugFps(Engine.GetFramesPerSecond(), Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000) + "\n"
            + Texts.DebugDraw(
                Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame),
                Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame) / 1e6) + "\n"
            + Texts.DebugVideo(Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / 1048576.0) + "\n"
            + Texts.DebugSimulation(_simMsPeak, _session.Runner.LastFrameTicks) + "\n"
            + Texts.DebugTick(timings.TickAverageUs, timings.TickPeakUs) + "\n"
            + Texts.DebugSystems(
                timings.AverageUs(SimSystem.Commands),
                timings.AverageUs(SimSystem.Climate),
                timings.AverageUs(SimSystem.Ecology),
                timings.AverageUs(SimSystem.Villagers),
                timings.PeakUs(SimSystem.Villagers)) + "\n"
            + Texts.DebugPaths(sim.Villagers.Paths.UsedThisTick, sim.Villagers.Paths.SearchCount, sim.Tasks.Slots.Count) + "\n"
            + _debugRates + "\n"
            + Texts.DebugObjects(_session.Features.InstanceTotal, sim.Clock.Tick) + "\n"
            + Texts.DebugSeason(leaves, autumn, winter, snow, ice);
        timings.ResetPeaks();
    }
}

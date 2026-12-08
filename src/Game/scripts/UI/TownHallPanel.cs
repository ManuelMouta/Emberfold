using System.Globalization;
using Banished2.Sim;
using Banished2.Sim.Buildings;
using Banished2.Sim.Data;
using Banished2.Sim.Entities;
using Banished2.Sim.Statistics;
using Banished2.Sim.Villagers;
using Godot;

namespace Banished2.Game.UI;

/// <summary>
/// The town hall window (task 12.4), in four tabs: the village's history over a
/// range of years, the stock of every good, the families and houses, and the
/// nomads waiting at the door with the buttons to take them in or turn them away.
/// Every change goes out as a command; the window is refreshed while it is open.
/// </summary>
public sealed class TownHallPanel
{
    private static readonly int[] Ranges = [1, 2, 5, 10, 25, 50, 100];
    private const int DefaultRange = 10;

    private static readonly (StatSeries Series, Color Color)[] Charts =
    [
        (StatSeries.Population, new Color(0.88f, 0.68f, 0.32f)),
        (StatSeries.Adults, new Color(0.80f, 0.72f, 0.55f)),
        (StatSeries.Students, new Color(0.66f, 0.55f, 0.85f)),
        (StatSeries.Children, new Color(0.95f, 0.66f, 0.80f)),
        (StatSeries.Food, new Color(0.55f, 0.78f, 0.42f)),
        (StatSeries.Firewood, new Color(0.85f, 0.45f, 0.28f)),
        (StatSeries.Tools, new Color(0.60f, 0.70f, 0.85f)),
        (StatSeries.Happiness, new Color(0.95f, 0.82f, 0.35f)),
        (StatSeries.Health, new Color(0.88f, 0.42f, 0.48f)),
    ];

    private const int Width = 840;
    private const int ChartsHeight = 400;
    private const int InventoryHeight = 380;
    private const int InventoryNameWidth = 140;
    private const int InventoryAmountWidth = 64;
    private const int TrendWidth = 170;
    private const int TrendHeight = 38;
    private const int ButtonWidth = 150;

    private readonly Simulation _simulation;
    private readonly TabContainer _tabs;
    private readonly Label _title;
    private readonly SeriesCharts _charts;
    private readonly ButtonGroup _ranges = new();
    private readonly Label[] _amounts;
    private readonly LineChart[] _trends;
    private readonly int[] _totals;
    private readonly Label _families;
    private readonly Label _houses;
    private readonly Label _homeless;
    private readonly Label _people;
    private readonly Label _stages;
    private readonly Label _nomadsWaiting;
    private readonly Label _nomadsLeave;
    private readonly Button _accept;
    private readonly Button _refuse;
    private int[] _familyMark = new int[64];
    private int _familyStamp;
    private int _months = DefaultRange * 12;
    private int _trendCount = -1;
    private int _trendFirst = -1;
    private int _trendMonths = -1;
    private EntityId _hall = EntityId.None;

    public TownHallPanel(Simulation simulation)
    {
        _simulation = simulation;
        GameData data = simulation.Data;

        // Charts: the village's history over the range of years chosen with the buttons above them.
        var rangeButtons = new List<Control> { Ui.Label(Texts.TownHallRange, GameTheme.FontSize, GameTheme.TextDim) };
        foreach (int years in Ranges)
        {
            Button button = Ui.Button(Texts.RangeYears(years), () => SetRange(years), 72);
            button.ToggleMode = true;
            button.ButtonGroup = _ranges;
            button.ButtonPressed = years == DefaultRange;
            button.FocusMode = Control.FocusModeEnum.None;
            rangeButtons.Add(button);
        }

        _charts = new SeriesCharts(simulation.Statistics, Charts, columns: 3, new Vector2(250, 100), separation: 18);
        _charts.Months = _months;
        VBoxContainer chartsPage = Ui.VBox(10, Ui.HBox(6, rangeButtons.ToArray()), ListOf(_charts.Root, Width - 40, ChartsHeight));
        chartsPage.Name = Texts.TownHallTabCharts;

        // Inventory: every good, what the village holds now, and its trend over the same range.
        int goods = data.Resources.Count;
        _amounts = new Label[goods];
        _trends = new LineChart[goods];
        _totals = new int[goods];
        var inventory = new GridContainer { Columns = 2 };
        inventory.AddThemeConstantOverride("h_separation", 36);
        inventory.AddThemeConstantOverride("v_separation", 4);
        foreach (ResourceDef resource in data.Resources)
        {
            _amounts[resource.Index] = Ui.Label(string.Empty, GameTheme.SmallFontSize, GameTheme.Text, HorizontalAlignment.Right);
            _amounts[resource.Index].CustomMinimumSize = new Vector2(InventoryAmountWidth, 0);
            _trends[resource.Index] = LineChart.OfStock(simulation.Statistics, resource.Index, GameTheme.Accent);
            _trends[resource.Index].CustomMinimumSize = new Vector2(TrendWidth, TrendHeight);
            _trends[resource.Index].Compact = true;
            Label name = Ui.Label(Lang.Name(resource), GameTheme.SmallFontSize, GameTheme.Text);
            name.CustomMinimumSize = new Vector2(InventoryNameWidth, 0);
            inventory.AddChild(Ui.HBox(10, name, _amounts[resource.Index], _trends[resource.Index]));
        }

        VBoxContainer inventoryPage = Ui.VBox(10, Note(Texts.TownHallInventoryNote), ListOf(inventory, Width - 40, InventoryHeight));
        inventoryPage.Name = Texts.TownHallTabInventory;

        // Families and houses: counts only.
        _families = Ui.Label(string.Empty, GameTheme.FontSize);
        _houses = Ui.Label(string.Empty, GameTheme.FontSize);
        _homeless = Ui.Label(string.Empty, GameTheme.FontSize);
        _people = Ui.Label(string.Empty, GameTheme.FontSize);
        _stages = Ui.Label(string.Empty, GameTheme.FontSize);
        VBoxContainer peoplePage = Ui.VBox(12, _families, _houses, _homeless, _people, _stages);
        peoplePage.Name = Texts.TownHallTabPeople;

        // Nomads: the group at the door, how long it stays, and the two answers.
        _nomadsWaiting = Ui.Label(string.Empty, GameTheme.FontSize, GameTheme.Accent);
        _nomadsLeave = Ui.Label(string.Empty, GameTheme.FontSize);
        _accept = Ui.Button(Texts.TownHallAccept, Accept, ButtonWidth);
        _refuse = Ui.Button(Texts.TownHallRefuse, Refuse, ButtonWidth);
        _accept.FocusMode = Control.FocusModeEnum.None;
        _refuse.FocusMode = Control.FocusModeEnum.None;
        VBoxContainer nomadsPage = Ui.VBox(14, _nomadsWaiting, _nomadsLeave, Note(Texts.TownHallNomadsNote), Ui.HBox(12, _accept, _refuse));
        nomadsPage.Name = Texts.TownHallTabNomads;

        _title = Ui.Title(string.Empty);
        _tabs = new TabContainer { CustomMinimumSize = new Vector2(Width, 480) };
        _tabs.AddChild(chartsPage);
        _tabs.AddChild(inventoryPage);
        _tabs.AddChild(peoplePage);
        _tabs.AddChild(nomadsPage);
        Button close = Ui.Button(Texts.TownHallClose, Hide, 120);
        close.FocusMode = Control.FocusModeEnum.None;
        close.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        Root = Ui.Window(Ui.VBox(10, _title, _tabs, close));
        Root.Visible = false;
    }

    public PanelContainer Root { get; }

    public bool Visible => Root.Visible;

    /// <summary>The tab shown: 0 charts, 1 inventory, 2 families and houses, 3 nomads.</summary>
    public int Tab
    {
        get => _tabs.CurrentTab;
        set => _tabs.CurrentTab = value;
    }

    /// <summary>The years the charts show (for the interface tour).</summary>
    public int Years => _months / 12;

    /// <summary>The button that takes the nomads in (for the interface tour).</summary>
    public Button AcceptButton => _accept;

    public void Show(EntityId hall)
    {
        if (!_simulation.Buildings.Slots.IsAlive(hall))
        {
            return;
        }

        _hall = hall;
        _title.Text = Lang.Name(_simulation.Buildings.DefOf(hall.Slot));
        Root.Visible = true;
        _charts.Invalidate();
        Refresh();
    }

    public void Hide()
    {
        Root.Visible = false;
        _hall = EntityId.None;
    }

    /// <summary>Re-reads the village for the tab shown; cheap enough for a few times a second while open.</summary>
    public void Refresh()
    {
        if (!Root.Visible)
        {
            return;
        }

        if (!Alive)
        {
            Hide();
            return;
        }

        switch (_tabs.CurrentTab)
        {
            case 0:
                _charts.Refresh();
                break;
            case 1:
                RefreshInventory();
                break;
            case 2:
                RefreshPeople();
                break;
            default:
                RefreshNomads();
                break;
        }
    }

    private bool Alive => _simulation.Buildings.Slots.IsAlive(_hall);

    private void SetRange(int years)
    {
        _months = years * 12;
        _charts.Months = _months;
        _charts.Refresh();
        _trendCount = -1;
    }

    private void RefreshInventory()
    {
        BuildingStore buildings = _simulation.Buildings;
        Array.Clear(_totals);
        for (int slot = 0; slot < buildings.Slots.HighWater; slot++)
        {
            if (buildings.Slots.IsAlive(slot) && buildings.IsComplete(slot))
            {
                for (int resource = 0; resource < _totals.Length; resource++)
                {
                    _totals[resource] += buildings.AmountOf(slot, resource);
                }
            }
        }

        for (int resource = 0; resource < _totals.Length; resource++)
        {
            _amounts[resource].Text = _totals[resource].ToString(CultureInfo.InvariantCulture);
        }

        // The trends are redrawn when a month comes in or the range changes.
        VillageStatistics stats = _simulation.Statistics;
        if (stats.Count == _trendCount && stats.FirstMonth == _trendFirst && _months == _trendMonths)
        {
            return;
        }

        _trendCount = stats.Count;
        _trendFirst = stats.FirstMonth;
        _trendMonths = _months;
        foreach (LineChart trend in _trends)
        {
            trend.Months = _months;
            trend.QueueRedraw();
        }
    }

    private void RefreshPeople()
    {
        VillagerSystem villagers = _simulation.Villagers;
        VillagerStore store = villagers.Store;
        int people = 0;
        int homeless = 0;
        int highest = -1;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            if (store.Slots.IsAlive(slot))
            {
                people++;
                homeless += villagers.HomeOf(slot) < 0 ? 1 : 0;
                highest = Math.Max(highest, store.Family[slot]);
            }
        }

        // Families are the households: counted once each, with a mark per family id.
        if (highest >= _familyMark.Length)
        {
            Array.Resize(ref _familyMark, highest * 2);
        }

        _familyStamp++;
        int families = 0;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            int family = store.Slots.IsAlive(slot) ? store.Family[slot] : -1;
            if (family >= 0 && _familyMark[family] != _familyStamp)
            {
                _familyMark[family] = _familyStamp;
                families++;
            }
        }

        BuildingStore buildings = _simulation.Buildings;
        int houses = 0;
        int empty = 0;
        for (int slot = 0; slot < buildings.Slots.HighWater; slot++)
        {
            if (buildings.Slots.IsAlive(slot) && buildings.IsHouse(slot))
            {
                houses++;
                empty += villagers.ResidentsOf(slot) == 0 ? 1 : 0;
            }
        }

        (int adults, int students, int children) = villagers.CountByStage();
        _families.Text = Texts.TownHallFamilies(families);
        _houses.Text = Texts.TownHallHouses(houses, empty);
        _homeless.Text = Texts.TownHallHomeless(homeless);
        _people.Text = Texts.TownHallPeople(people);
        _stages.Text = Texts.TownHallStages(adults, students, children);
    }

    private void RefreshNomads()
    {
        NomadSystem nomads = _simulation.Nomads;
        int waiting = nomads.Waiting;
        _nomadsWaiting.Text = waiting > 0 ? Texts.TownHallNomadsWaiting(waiting) : Texts.TownHallNoNomads;
        int ticksPerDay = _simulation.Data.Config.Time.TicksPerDay;
        _nomadsLeave.Visible = waiting > 0;
        _nomadsLeave.Text = waiting > 0 ? Texts.TownHallNomadsLeave(Texts.Days((int)Math.Max(0, nomads.WaitingUntil - _simulation.Clock.Tick), ticksPerDay)) : string.Empty;
        _accept.Disabled = waiting == 0;
        _refuse.Disabled = waiting == 0;
    }

    private void Accept() => _simulation.Commands.Enqueue(new AcceptNomadsCommand());

    private void Refuse() => _simulation.Commands.Enqueue(new RefuseNomadsCommand());

    private static Label Note(string text)
    {
        Label label = Ui.Label(text, GameTheme.SmallFontSize, GameTheme.TextDim);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }

    private static ScrollContainer ListOf(Control content, int width, int height)
    {
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(width, height), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        scroll.AddChild(content);
        return scroll;
    }
}

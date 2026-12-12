using Emberfold.Sim;
using Emberfold.Sim.Statistics;
using Godot;

namespace Emberfold.Game.UI;

/// <summary>
/// The village at a glance (task 22.4): how the people are, what they have, and whether the
/// stores last, each as a bar with a word on who is missing out. Read-only; refreshed while open.
/// </summary>
public sealed class VillagePanel
{
    private const float NameWidth = 130f;
    private const float BarWidth = 190f;
    private const float ValueWidth = 72f;
    private const float NoteWidth = 170f;

    private readonly Simulation _simulation;
    private readonly Label _people;
    private readonly Label _work;
    private readonly StatBar _fullness = Bar(Texts.BarFullness);
    private readonly StatBar _warmth = Bar(Texts.BarWarmth);
    private readonly StatBar _health = Bar(Texts.BarHealth);
    private readonly StatBar _happiness = Bar(Texts.BarHappiness);
    private readonly StatBar _food = Bar(Texts.BarFood);
    private readonly StatBar _fuel = Bar(Texts.BarFuel);
    private readonly StatBar _housed = Bar(Texts.BarHoused);
    private readonly StatBar _tools = Bar(Texts.BarWithTool);
    private readonly StatBar _coats = Bar(Texts.BarWithCoat);

    public VillagePanel(Simulation simulation, Action close)
    {
        _simulation = simulation;
        _people = Ui.Label(string.Empty, GameTheme.SmallFontSize + 1);
        _work = Ui.Label(string.Empty, GameTheme.SmallFontSize + 1);
        Button closeButton = Ui.Button(Texts.VillageClose, close, 120);
        closeButton.FocusMode = Control.FocusModeEnum.None;
        Root = Ui.Window(Ui.VBox(
            12,
            Ui.Title(simulation.Params.VillageName),
            Ui.VBox(2, _people, _work),
            Section(Texts.VillageWellBeing, _fullness, _warmth, _health, _happiness),
            Section(Texts.VillageReserves, _food, _fuel),
            Section(Texts.VillageBelongings, _housed, _tools, _coats),
            Ui.Footer(closeButton)));
        Root.Visible = false;
    }

    public PanelContainer Root { get; }

    public bool Visible => Root.Visible;

    public void Toggle()
    {
        Root.Visible = !Root.Visible;
        Refresh();
    }

    public void Hide() => Root.Visible = false;

    public void Refresh()
    {
        if (!Root.Visible)
        {
            return;
        }

        VillageOverview village = VillageOverview.Of(_simulation);
        _people.Text = Texts.VillagePeople(village.People, village.Adults, village.Students, village.Children);
        _work.Text = Texts.VillageWork(village.Workers, village.Laborers);
        _fullness.Set(village.Fullness, Levels.GoodFullness, Levels.Fair, note: Texts.VillageHungry(village.Hungry));
        _warmth.Set(village.Warmth, Levels.GoodWarmth, Levels.Fair, note: Texts.VillageCold(village.Cold));
        _health.Set(village.Health, Levels.GoodHealth, Levels.Fair, note: Texts.VillageSick(village.Sick));
        _happiness.Set(village.Happiness, Levels.GoodHappiness, Levels.FairHappiness, note: Texts.VillageUnhappy(village.Unhappy));

        // Full bars: a year of food, and one hard winter of firewood for the houses lived in.
        _food.Set(VillageOverview.Share(village.FoodMonths, 12), 60, 30, Texts.VillageMonths(village.FoodMonths), Texts.VillageUnits(village.Food));
        _fuel.Set(VillageOverview.Share(village.Fuel, village.FuelForWinter), 75, 40, note: Texts.VillageUnits(village.Fuel));

        _housed.Set(VillageOverview.Share(village.People - village.Homeless, village.People), 100, 80, note: Texts.VillageLacking(village.Homeless));
        _tools.Set(VillageOverview.Share(village.WithTool, village.Workers), 90, 60, note: Texts.VillageLacking(village.Workers - village.WithTool));
        _coats.Set(VillageOverview.Share(village.WithCoat, village.People), 80, 40, note: Texts.VillageLacking(village.People - village.WithCoat));
    }

    /// <summary>From what percentage the averages are good (green) or fair (gold), here and in the corner of the screen.</summary>
    public static class Levels
    {
        public const int Fair = 40;
        public const int GoodFullness = 50;
        public const int GoodWarmth = 75;
        public const int GoodHealth = 70;
        public const int GoodHappiness = 55;
        public const int FairHappiness = 35;
    }

    private static StatBar Bar(string name) => new(name, NameWidth, BarWidth, ValueWidth, NoteWidth, GameTheme.SmallFontSize + 1);

    private static VBoxContainer Section(string title, params StatBar[] bars)
    {
        VBoxContainer section = Ui.VBox(5, Ui.Label(title, GameTheme.FontSize, GameTheme.Accent));
        foreach (StatBar bar in bars)
        {
            section.AddChild(bar.Root);
        }

        return section;
    }
}

using System.Text;
using Banished2.Sim;
using Godot;

namespace Banished2.Game.UI;

/// <summary>
/// In-game help (task 7.5): every control with its current key (read from the
/// input map, so it follows rebinding), and a checklist of first steps that
/// ticks itself off as the village gets going. Opens by itself at the start of
/// a new game.
/// </summary>
public sealed class HelpPanel
{
    private const string Done = "✓";
    private const string Todo = "○";
    private const int FoodPerPersonForWinter = 150;

    private readonly Simulation _simulation;
    private readonly Label _controls;
    private readonly Label _controlsMore;
    private readonly Label _steps;
    private readonly Label _tips;
    private readonly HBoxContainer _body;
    private readonly ScrollContainer _scroll;

    /// <summary>Height kept for the title, the close button and the margins.</summary>
    private const float AroundBody = 150f;

    public HelpPanel(Simulation simulation, Action close)
    {
        _simulation = simulation;
        _controls = Ui.Label(string.Empty, GameTheme.SmallFontSize);
        _controlsMore = Ui.Label(string.Empty, GameTheme.SmallFontSize);
        _steps = Ui.Label(string.Empty, GameTheme.SmallFontSize);
        _steps.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _steps.CustomMinimumSize = new Vector2(360, 0);
        _tips = Ui.Label(string.Empty, GameTheme.SmallFontSize);
        _tips.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _tips.CustomMinimumSize = new Vector2(560, 0);

        // The controls are many: two columns, with the tips under them, keep the panel from growing taller than the screen.
        VBoxContainer controls = Ui.VBox(8, Ui.Label(Texts.HelpControlsTitle, GameTheme.FontSize, GameTheme.Accent), Ui.HBox(28, _controls, _controlsMore), _tips);
        VBoxContainer steps = Ui.VBox(8, Ui.Label(Texts.HelpStepsTitle, GameTheme.FontSize, GameTheme.Accent), _steps);
        Button closeButton = Ui.Button(Texts.HelpClose, close, 120);
        closeButton.FocusMode = Control.FocusModeEnum.None;
        closeButton.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        // The body scrolls when the window would be taller than the screen (small windows, more tips).
        _body = Ui.HBox(36, controls, new VSeparator(), steps);
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _scroll.AddChild(_body);
        VBoxContainer content = Ui.VBox(14, Ui.Title(Texts.HelpTitle), _scroll, closeButton);
        Root = Ui.Window(content);
        Root.Visible = false;
    }

    public PanelContainer Root { get; }

    public bool Visible => Root.Visible;

    public void Toggle()
    {
        Root.Visible = !Root.Visible;
        if (Root.Visible)
        {
            Refresh();
        }
    }

    public void Hide() => Root.Visible = false;

    /// <summary>Re-reads the keys and the village; cheap enough for a few times a second while open.</summary>
    public void Refresh()
    {
        if (!Root.Visible)
        {
            return;
        }

        var lines = new List<string>();
        foreach ((string action, string label) in Texts.ActionLabels)
        {
            lines.Add(label + ": " + KeysOf(action));
        }

        lines.AddRange(Texts.MouseHelp);
        int half = (lines.Count + 1) / 2;
        _controls.Text = string.Join('\n', lines.Take(half));
        _controlsMore.Text = string.Join('\n', lines.Skip(half));

        var steps = new StringBuilder();
        foreach ((bool done, string step) in FirstSteps())
        {
            steps.Append(done ? Done : Todo).Append("  ").Append(step).Append('\n');
        }

        _steps.Text = steps.ToString();

        var tips = new StringBuilder(Texts.HelpTips).Append('\n');
        foreach (string tip in Texts.HelpTipLines.Concat(SoilTips()))
        {
            tips.Append("• ").Append(tip).Append('\n');
        }

        _tips.Text = tips.ToString();

        Vector2 body = _body.GetCombinedMinimumSize();
        float room = Root.GetViewportRect().Size.Y - AroundBody;
        _scroll.CustomMinimumSize = new Vector2(body.X + 14f, Math.Clamp(body.Y, 120f, Math.Max(120f, room)));
        Root.ResetSize();
    }

    /// <summary>The keys bound to an action, as "W / Seta para cima".</summary>
    public static string KeysOf(string action)
    {
        if (!InputMap.HasAction(action))
        {
            return "—";
        }

        var keys = new List<string>();
        foreach (InputEvent e in InputMap.ActionGetEvents(action))
        {
            if (e is InputEventKey key)
            {
                Key code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
                keys.Add(Texts.KeyName(OS.GetKeycodeString(code)));
            }
        }

        return keys.Count == 0 ? "—" : string.Join(" / ", keys);
    }

    private IEnumerable<(bool Done, string Step)> FirstSteps()
    {
        Sim.Buildings.BuildingStore buildings = _simulation.Buildings;
        Sim.Villagers.VillagerSystem villagers = _simulation.Villagers;
        int log = _simulation.Data.Resource("log").Index;
        bool homeless = false;
        for (int slot = 0; slot < villagers.Store.Slots.HighWater; slot++)
        {
            homeless |= villagers.Store.Slots.IsAlive(slot) && villagers.HomeOf(slot) < 0;
        }

        yield return (Finished("stockpile") || Finished("storage_barn"), Texts.StepStorage);
        yield return (_simulation.Tasks.Slots.Count > 0 || buildings.TotalStock(log) > 0, Texts.StepGather);
        yield return (Finished("wooden_house") && !homeless, Texts.StepHouses);
        yield return (Finished("gatherers_hut") || Finished("hunting_cabin") || Finished("crop_field"), Texts.StepFood);
        yield return (Finished("wood_cutter"), Texts.StepFirewood);
        yield return (Finished("forester_lodge"), Texts.StepForester);
        yield return (FoodPerPerson() >= FoodPerPersonForWinter, Texts.StepFoodStock);
        yield return (Finished("blacksmith"), Texts.StepTools);
    }

    /// <summary>What a field gives and how its soil recovers, with this game's numbers (task 18.3).</summary>
    private string[] SoilTips()
    {
        Sim.Data.SimConfig config = _simulation.Data.Config;
        int cells = _simulation.Data.Building("crop_field").CellsPerWorker;
        int appetite = _simulation.Data.Difficulty(_simulation.Params.DifficultyId).AppetitePercent;
        return
        [
            Texts.HelpTipFields(cells, Sim.Farming.FarmingSystem.PeopleFedPerFarmer(config, cells, appetite)),
            Texts.HelpTipSoil(config.Farming.HarvestFertilityCost, config.Farming.FallowRecovery, config.Livestock.ManureRadius, config.Livestock.ManureRecovery),
        ];
    }

    /// <summary>Food in store for each villager (the step is done when the village has what a winter takes).</summary>
    private int FoodPerPerson()
    {
        Sim.Buildings.BuildingStore buildings = _simulation.Buildings;
        int food = 0;
        for (int slot = 0; slot < buildings.Slots.HighWater; slot++)
        {
            food += buildings.Slots.IsAlive(slot) ? buildings.AmountOfCategory(slot, Sim.Data.ResourceCategory.Food) : 0;
        }

        return food / Math.Max(1, _simulation.Villagers.Store.Slots.Count);
    }

    private bool Finished(string id)
    {
        Sim.Buildings.BuildingStore buildings = _simulation.Buildings;
        for (int slot = 0; slot < buildings.Slots.HighWater; slot++)
        {
            if (buildings.Slots.IsAlive(slot) && buildings.IsComplete(slot) && buildings.DefOf(slot).Id == id)
            {
                return true;
            }
        }

        return false;
    }
}

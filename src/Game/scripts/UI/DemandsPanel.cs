using Banished2.Sim;
using Banished2.Sim.Villagers;
using Godot;

namespace Banished2.Game.UI;

/// <summary>
/// What the village expects (task 21.6): for each expectation, from how many people it
/// counts and how many adults have it. Read-only; refreshed while open.
/// </summary>
public sealed class DemandsPanel
{
    private readonly Simulation _simulation;
    private readonly Label _summary;
    private readonly Label[] _names;
    private readonly Label[] _from;
    private readonly Label[] _states;

    public DemandsPanel(Simulation simulation, Action close)
    {
        _simulation = simulation;
        VillagerSystem villagers = simulation.Villagers;
        int count = villagers.DemandCount;
        _names = new Label[count];
        _from = new Label[count];
        _states = new Label[count];
        var rows = new GridContainer { Columns = 3 };
        rows.AddThemeConstantOverride("h_separation", 24);
        rows.AddThemeConstantOverride("v_separation", 6);
        for (int i = 0; i < count; i++)
        {
            _names[i] = Ui.Label(Lang.Name(villagers.Demand(i)), GameTheme.SmallFontSize + 1);
            _from[i] = Ui.Label(string.Empty, GameTheme.SmallFontSize, GameTheme.TextDim);
            _states[i] = Ui.Label(string.Empty, GameTheme.SmallFontSize);
            rows.AddChild(_names[i]);
            rows.AddChild(_from[i]);
            rows.AddChild(_states[i]);
        }

        _summary = Ui.Label(string.Empty, GameTheme.SmallFontSize, GameTheme.Accent);
        Label note = Ui.Label(Texts.DemandsNote(simulation.Data.Config.Demands.Penalty), GameTheme.SmallFontSize, GameTheme.TextDim);
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        note.CustomMinimumSize = new Vector2(520, 0);
        Button closeButton = Ui.Button(Texts.DemandsClose, close, 120);
        closeButton.FocusMode = Control.FocusModeEnum.None;
        closeButton.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        Root = Ui.Window(Ui.VBox(12, Ui.Title(Texts.DemandsTitle), note, _summary, rows, closeButton));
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

        VillagerSystem villagers = _simulation.Villagers;
        int people = villagers.Store.Slots.Count;
        int unhappy = 0;
        for (int slot = 0; slot < villagers.Store.Slots.HighWater; slot++)
        {
            unhappy += villagers.Store.Slots.IsAlive(slot) && villagers.HasDemands(slot) && !villagers.IsContent(slot) ? 1 : 0;
        }

        _summary.Text = Texts.DemandsSummary(people, unhappy);
        for (int i = 0; i < _states.Length; i++)
        {
            bool active = villagers.DemandActive(i);
            _from[i].Text = Texts.DemandsFrom(villagers.DemandFrom(i));
            (int met, int adults) = villagers.DemandMetBy(i);
            _states[i].Text = active ? Texts.DemandsMet(met, adults) : Texts.DemandsNotYet;
            Color colour = !active ? GameTheme.TextDim : met == adults ? GameTheme.Good : met * 2 >= adults ? GameTheme.Accent : GameTheme.Danger;
            _states[i].AddThemeColorOverride("font_color", colour);
            _names[i].AddThemeColorOverride("font_color", active ? GameTheme.Text : GameTheme.TextDim);
        }
    }
}

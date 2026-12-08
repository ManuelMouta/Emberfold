using Banished2.Sim;
using Banished2.Sim.Data;
using Godot;

namespace Banished2.Game.UI;

/// <summary>
/// The production limits window (task 21.1): for each category of goods, what the
/// stores hold and how much the village wants at most.
/// </summary>
public sealed class LimitsPanel
{
    private readonly Simulation _simulation;
    private readonly Label[] _stored;
    private readonly Label[] _limits;
    private readonly Button[] _remove;

    public LimitsPanel(Simulation simulation, Action close)
    {
        _simulation = simulation;
        LimitDef[] groups = simulation.Data.Config.Limits;
        _stored = new Label[groups.Length];
        _limits = new Label[groups.Length];
        _remove = new Button[groups.Length];
        var rows = new GridContainer { Columns = 6 };
        rows.AddThemeConstantOverride("h_separation", 14);
        rows.AddThemeConstantOverride("v_separation", 4);
        for (int i = 0; i < groups.Length; i++)
        {
            int group = i;
            _stored[i] = Ui.Label(string.Empty, GameTheme.SmallFontSize, GameTheme.TextDim);
            _limits[i] = Ui.Label(string.Empty, GameTheme.SmallFontSize);
            _limits[i].CustomMinimumSize = new Vector2(110, 0);
            _limits[i].HorizontalAlignment = HorizontalAlignment.Center;
            rows.AddChild(Ui.Label(Lang.Name(groups[i]), GameTheme.SmallFontSize));
            rows.AddChild(_stored[i]);
            rows.AddChild(Small("−", () => Change(group, -1), 34));
            rows.AddChild(_limits[i]);
            rows.AddChild(Small("+", () => Change(group, 1), 34));
            _remove[i] = Small(Texts.LimitsRemove, () => Set(group, 0), 0);
            rows.AddChild(_remove[i]);
        }

        Label note = Ui.Label(Texts.LimitsNote, GameTheme.SmallFontSize, GameTheme.TextDim);
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        note.CustomMinimumSize = new Vector2(560, 0);
        Button closeButton = Ui.Button(Texts.LimitsClose, close, 180);
        closeButton.FocusMode = Control.FocusModeEnum.None;
        closeButton.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        Root = Ui.Panel(Ui.VBox(12, Ui.Title(Texts.LimitsTitle), note, rows, closeButton), GameTheme.PanelStyle(padding: 22));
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

        for (int i = 0; i < _stored.Length; i++)
        {
            int stored = _simulation.Limits.StoredOf(i);
            int limit = _simulation.Limits.LimitOf(i);
            _stored[i].Text = Texts.LimitsStored(stored);
            _remove[i].Disabled = limit == 0;
            _limits[i].Text = limit == 0 ? Texts.LimitsNone : limit.ToString("N0", Lang.Culture);
            _limits[i].AddThemeColorOverride("font_color", limit > 0 && stored >= limit ? GameTheme.Accent : GameTheme.Text);
        }
    }

    private static Button Small(string text, Action pressed, int width)
    {
        Button button = Ui.Button(text, pressed, width);
        button.FocusMode = Control.FocusModeEnum.None;
        return button;
    }

    /// <summary>The first press starts just above what is stored, so that nothing stops by surprise.</summary>
    public void Change(int group, int direction)
    {
        int step = _simulation.Data.Config.Limits[group].Step;
        int limit = _simulation.Limits.LimitOf(group);
        Set(group, limit == 0 ? ((_simulation.Limits.StoredOf(group) / step) + 1) * step : Math.Max(step, limit + (direction * step)));
    }

    private void Set(int group, int limit) => _simulation.Commands.Enqueue(new SetProductionLimitCommand(group, limit));
}

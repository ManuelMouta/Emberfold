using Banished2.Sim;
using Banished2.Sim.Villagers;
using Godot;

namespace Banished2.Game.UI;

/// <summary>
/// The professions panel, as in the original: for each profession, how many
/// people have it and how many places there are, with buttons to want one
/// more or one fewer. The player sets numbers, not people.
/// </summary>
public sealed class ProfessionPanel
{
    private static readonly Profession[] Shown =
    [
        Profession.Builder, Profession.Farmer, Profession.Gatherer, Profession.Hunter, Profession.WoodCutter, Profession.Blacksmith,
    ];

    private readonly Simulation _simulation;
    private readonly Label[] _counts = new Label[Shown.Length];
    private readonly Label _laborers;

    public ProfessionPanel(Simulation simulation)
    {
        _simulation = simulation;
        var rows = new GridContainer { Columns = 4 };
        rows.AddThemeConstantOverride("h_separation", 10);
        rows.AddThemeConstantOverride("v_separation", 4);
        for (int i = 0; i < Shown.Length; i++)
        {
            Profession profession = Shown[i];
            _counts[i] = Ui.Label(string.Empty, 15);
            Button less = Ui.Button("−", () => Change(profession, -1), 34);
            Button more = Ui.Button("+", () => Change(profession, 1), 34);
            less.FocusMode = Control.FocusModeEnum.None;
            more.FocusMode = Control.FocusModeEnum.None;
            less.TooltipText = Texts.FewerOf(profession);
            more.TooltipText = Texts.MoreOf(profession);
            rows.AddChild(Ui.Label(Texts.Profession(profession), 15));
            rows.AddChild(_counts[i]);
            rows.AddChild(less);
            rows.AddChild(more);
        }

        _laborers = Ui.Label(string.Empty, 15, GameTheme.TextDim);
        Root = Ui.Panel(Ui.VBox(8, Ui.Label(Texts.ProfessionsTitle, GameTheme.FontSize, GameTheme.Accent), rows, _laborers));
        Root.Visible = false;
    }

    public PanelContainer Root { get; }

    public void Toggle() => Root.Visible = !Root.Visible;

    public void Refresh()
    {
        if (!Root.Visible)
        {
            return;
        }

        VillagerStore store = _simulation.Villagers.Store;
        for (int i = 0; i < Shown.Length; i++)
        {
            Profession profession = Shown[i];
            int current = store.CountWith(profession);
            int wanted = _simulation.Villagers.ProfessionTarget(profession);
            _counts[i].Text = profession == Profession.Builder
                ? $"{current} (quer {wanted})"
                : $"{current} de {_simulation.Villagers.ProfessionCapacity(profession)} (quer {wanted})";
        }

        _laborers.Text = $"{Texts.Profession(Profession.Laborer)}: {store.CountWith(Profession.Laborer)}";
    }

    private void Change(Profession profession, int delta)
    {
        int limit = profession == Profession.Builder
            ? _simulation.Villagers.Store.Slots.Count
            : _simulation.Villagers.ProfessionCapacity(profession);
        int target = Math.Clamp(_simulation.Villagers.ProfessionTarget(profession) + delta, 0, limit);
        _simulation.Commands.Enqueue(new SetProfessionCommand(profession, target));
    }
}

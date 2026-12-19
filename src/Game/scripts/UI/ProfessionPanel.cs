using Emberfold.Sim;
using Emberfold.Sim.Villagers;
using Godot;

namespace Emberfold.Game.UI;

/// <summary>
/// The professions panel, as in the original: for each profession, how many
/// people have it and how many places there are, with buttons to want one
/// more or one fewer. The player sets numbers, not people.
/// </summary>
public sealed class ProfessionPanel
{
    private static readonly Profession[] Shown =
    [
        Profession.Builder, Profession.Farmer, Profession.Gatherer, Profession.Hunter, Profession.Fisher, Profession.Herder, Profession.Stonecutter, Profession.Miner, Profession.Tailor, Profession.WoodCutter, Profession.Forester, Profession.Blacksmith, Profession.Cleric, Profession.Brewer, Profession.Herbalist, Profession.Physician, Profession.Vendor, Profession.Trader, Profession.Teacher,
    ];

    private readonly Simulation _simulation;
    private readonly Label[] _counts = new Label[Shown.Length];
    private readonly Label[] _skills = new Label[Shown.Length];
    private readonly Label _laborers;
    private readonly GridContainer _rows;
    private readonly ScrollContainer _scroll;

    /// <summary>Height left under the list for the title's neighbours: the labourers, the margins and the toolbar.</summary>
    private const float Below = 130f;

    public ProfessionPanel(Simulation simulation)
    {
        _simulation = simulation;
        var rows = new GridContainer { Columns = 5 };
        rows.AddThemeConstantOverride("h_separation", 10);
        rows.AddThemeConstantOverride("v_separation", 2);
        for (int i = 0; i < Shown.Length; i++)
        {
            Profession profession = Shown[i];
            _counts[i] = Ui.Label(string.Empty, GameTheme.SmallFontSize);
            Button less = Ui.Button("−", () => Change(profession, -1), 30);
            Button more = Ui.Button("+", () => Change(profession, 1), 30);
            less.FocusMode = Control.FocusModeEnum.None;
            more.FocusMode = Control.FocusModeEnum.None;
            less.TooltipText = Texts.FewerOf(profession);
            more.TooltipText = Texts.MoreOf(profession);
            rows.AddChild(Ui.Label(Texts.Profession(profession), GameTheme.SmallFontSize));
            rows.AddChild(_counts[i]);
            _skills[i] = Ui.Label(string.Empty, GameTheme.SmallFontSize - 1, GameTheme.TextDim);
            rows.AddChild(_skills[i]);
            rows.AddChild(less);
            rows.AddChild(more);
        }

        _laborers = Ui.Label(string.Empty, GameTheme.SmallFontSize, GameTheme.TextDim);
        _rows = rows;
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _scroll.AddChild(rows);
        Root = Ui.Panel(Ui.VBox(8, Ui.Label(Texts.ProfessionsTitle, GameTheme.FontSize, GameTheme.Accent), _scroll, _laborers));
        Root.Visible = false;
    }

    public PanelContainer Root { get; }

    public void Toggle()
    {
        Root.Visible = !Root.Visible;
        Refresh();
    }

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
                ? Texts.BuilderCount(current, wanted)
                : Texts.ProfessionCount(current, _simulation.Villagers.ProfessionCapacity(profession), wanted);
            _skills[i].Text = SkillSummary(profession);
        }

        _laborers.Text = $"{Texts.Profession(Profession.Laborer)}: {store.CountWith(Profession.Laborer)}";

        // As tall as the list, but never past the bottom of the screen: then it scrolls.
        Vector2 list = _rows.GetCombinedMinimumSize();
        float room = Root.GetViewportRect().Size.Y - _scroll.GlobalPosition.Y - Below;
        _scroll.CustomMinimumSize = new Vector2(list.X + 14f, Math.Clamp(room, 120f, Math.Max(120f, list.Y)));
    }

    /// <summary>"média 58 · melhor: Ana Costa (81)": the average among those in it, and the most skilled adult.</summary>
    private string SkillSummary(Profession profession)
    {
        VillagerStore store = _simulation.Villagers.Store;
        int sum = 0;
        int count = 0;
        int best = -1;
        int bestSkill = -1;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            if (!store.Slots.IsAlive(slot) || !_simulation.Villagers.IsWorkingAdult(slot))
            {
                continue;
            }

            int skill = _simulation.Villagers.SkillOf(slot, profession);
            if (store.Profession[slot] == profession)
            {
                sum += skill;
                count++;
            }

            if (skill > bestSkill)
            {
                bestSkill = skill;
                best = slot;
            }
        }

        string average = count > 0 ? Texts.Average(sum / count) : "—";
        return best >= 0 ? Texts.BestSkill(average, _simulation.Villagers.NameOf(best), bestSkill) : average;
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

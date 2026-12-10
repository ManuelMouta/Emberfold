using Emberfold.Sim;
using Emberfold.Sim.Achievements;
using Emberfold.Sim.Data;
using Godot;

namespace Emberfold.Game.UI;

/// <summary>
/// The achievements window (task 14.3): the original's optional goals, each with its name, what it asks for and
/// its state. A goal won in this village shows when; one won in an earlier game (the player's profile) is marked
/// as such; the goals that last for years show their progress in months. Redrawn only when a win or the progress
/// of a goal changes.
/// </summary>
public sealed class AchievementsPanel
{
    private readonly Simulation _simulation;
    private readonly Label _summary;
    private readonly Label[] _names;
    private readonly Label[] _details;
    private readonly Label[] _states;
    private int _drawn;

    public AchievementsPanel(Simulation simulation, Action close)
    {
        _simulation = simulation;
        int count = simulation.Achievements.Count;
        _names = new Label[count];
        _details = new Label[count];
        _states = new Label[count];
        var rows = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        rows.AddThemeConstantOverride("separation", 10);
        for (int i = 0; i < count; i++)
        {
            _names[i] = Ui.Label(string.Empty, GameTheme.SmallFontSize + 1, GameTheme.Text);
            _details[i] = Ui.Label(string.Empty, GameTheme.SmallFontSize, GameTheme.TextDim);
            _states[i] = Ui.Label(string.Empty, GameTheme.SmallFontSize, GameTheme.TextDim);
            _details[i].AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _states[i].AutowrapMode = TextServer.AutowrapMode.WordSmart;
            rows.AddChild(Ui.VBox(1, _names[i], _details[i], _states[i]));
        }

        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(600, 400), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        scroll.AddChild(rows);
        _summary = Ui.Label(string.Empty, GameTheme.SmallFontSize, GameTheme.TextDim);
        Label note = Ui.Label(Texts.AchievementsNote, GameTheme.SmallFontSize, GameTheme.TextDim);
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        Button closeButton = Ui.Button(Texts.AchievementsClose, close, 120);
        closeButton.FocusMode = Control.FocusModeEnum.None;
        closeButton.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        Root = Ui.Window(Ui.VBox(12, Ui.Title(Texts.AchievementsTitle), _summary, note, scroll, closeButton));
        Root.Visible = false;
    }

    public PanelContainer Root { get; }

    public bool Visible => Root.Visible;

    public void Toggle()
    {
        Root.Visible = !Root.Visible;
        _drawn = 0;
        Refresh();
    }

    public void Hide() => Root.Visible = false;

    public void Refresh()
    {
        if (!Root.Visible)
        {
            return;
        }

        AchievementSystem achievements = _simulation.Achievements;
        GameData data = _simulation.Data;
        HashSet<string> profile = GameSettings.Current.WonAchievements;
        int perYear = data.Config.Time.TicksPerYear;
        int perMonth = data.Config.Time.TicksPerMonth;

        // What is drawn: the wins, the months of progress and the profile. Nothing is redrawn when none of it changed.
        int signature = 1;
        int thisGame = 0;
        int everywhere = 0;
        for (int i = 0; i < achievements.Count; i++)
        {
            AchievementDef def = achievements.Def(i);
            bool won = achievements.IsWon(i);
            bool before = profile.Contains(def.Id);
            thisGame += won ? 1 : 0;
            everywhere += won || before ? 1 : 0;
            signature = (signature * 31) + (won ? 1 : 0) + (achievements.MonthsInARow(i) * 2) + (before ? 4 : 0);
        }

        _summary.Text = Texts.AchievementsSummary(thisGame, achievements.Count, everywhere);
        if (signature == _drawn)
        {
            return;
        }

        _drawn = signature;
        for (int i = 0; i < achievements.Count; i++)
        {
            AchievementDef def = achievements.Def(i);
            bool won = achievements.IsWon(i);
            bool elsewhere = profile.Contains(def.Id);

            // Won in this village: gold, with when. Won only in an earlier game: green, marked as such.
            Color name = won ? GameTheme.Accent : elsewhere ? GameTheme.Good : GameTheme.Text;
            string state;
            if (won)
            {
                long tick = achievements.WonAt(i);
                state = Texts.AchievementWonAt((int)(tick / perYear) + 1, (int)(tick % perYear / perMonth));
            }
            else
            {
                state = elsewhere ? Texts.AchievementWonElsewhere : Texts.AchievementNotWon;
            }

            if (!won && def.Years > 0)
            {
                state += "\n" + Texts.AchievementProgress(achievements.MonthsInARow(i), def.Years * 12);
            }

            _names[i].Text = Lang.Name(def);
            _names[i].AddThemeColorOverride("font_color", name);
            _details[i].Text = Lang.Description(def);
            _states[i].Text = state;
            _states[i].AddThemeColorOverride("font_color", elsewhere && !won ? GameTheme.Good : GameTheme.TextDim);
        }
    }
}

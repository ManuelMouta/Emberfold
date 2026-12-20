using Emberfold.Sim;
using Godot;

namespace Emberfold.Game.UI;

/// <summary>
/// The end screen (task 32.1): shown once, when the last villager dies. It says what killed them, adds up the
/// village's legacy, compares it with the best the player's profile holds for this level and climate, and offers
/// a new game, loading a game, going back to the menu or staying to watch the empty village.
/// </summary>
public static class EndScreen
{
    public static Control Create(Simulation simulation, int previousBest, bool newRecord, Action keepWatching, Action newGame, Action load, Action mainMenu)
    {
        Sim.Progress.VillageEnd end = simulation.End;
        Sim.Progress.LegacyBreakdown legacy = end.Legacy;
        int years = (int)(end.EndedAt / simulation.Clock.TicksPerYear);
        Sim.Data.ClimateDef climate = simulation.Data.Climate(simulation.Params.ClimateId);
        Sim.Data.DifficultyDef level = simulation.Data.Difficulty(simulation.Params.DifficultyId);

        Control root = Ui.ScreenRoot("EndScreen");
        root.MouseFilter = Control.MouseFilterEnum.Stop;
        var dim = new ColorRect { Color = new Color(0, 0, 0, 0.6f) };
        dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(dim);

        Label cause = Ui.Label(Texts.EndCause((Sim.Villagers.DeathCause)end.LastDeathCause), GameTheme.FontSize, GameTheme.Text, HorizontalAlignment.Center);
        cause.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        cause.CustomMinimumSize = new Vector2(420, 0);

        Label best = Ui.Label(
            newRecord ? Texts.EndNewRecord : Texts.EndBest(previousBest, Lang.Name(level), Lang.Name(climate)),
            GameTheme.SmallFontSize,
            newRecord ? GameTheme.Accent : GameTheme.TextDim,
            HorizontalAlignment.Center);
        best.AutowrapMode = TextServer.AutowrapMode.WordSmart;

        VBoxContainer menu = Ui.VBox(
            10,
            Ui.Label(Texts.EndTitle, GameTheme.TitleFontSize, GameTheme.Accent, HorizontalAlignment.Center),
            Ui.Label(simulation.Params.VillageName, GameTheme.FontSize, GameTheme.TextDim, HorizontalAlignment.Center),
            cause,
            Ui.Spacer(4),
            Row(Texts.EndPeople(end.PeakPopulation), legacy.Population),
            Row(Texts.EndYears(years), legacy.Years),
            Row(Texts.EndAchievements, legacy.Achievements),
            Row(Texts.EndStock, legacy.Stock),
            Row(Texts.EndTotal, legacy.Total, accent: true),
            best,
            Ui.Spacer(6),
            Ui.Button(Texts.EndKeepWatching, keepWatching, 280),
            Ui.Button(Texts.EndNewGame, newGame, 280),
            Ui.Button(Texts.MenuLoad, load, 280),
            Ui.Button(Texts.MenuMainMenu, mainMenu, 280));
        root.AddChild(Ui.Centered(Ui.Window(menu)));
        return root;
    }

    private static HBoxContainer Row(string caption, int points, bool accent = false)
    {
        Label name = Ui.Label(caption, GameTheme.FontSize, accent ? GameTheme.Accent : GameTheme.Text);
        name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        Label value = Ui.Label(Texts.EndPoints(points), GameTheme.FontSize, accent ? GameTheme.Accent : GameTheme.Text, HorizontalAlignment.Right);
        return Ui.HBox(16, name, value);
    }
}

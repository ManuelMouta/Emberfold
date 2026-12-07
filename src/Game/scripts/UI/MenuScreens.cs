using System.Globalization;
using Banished2.Sim;
using Banished2.Sim.Data;
using Banished2.Sim.World;
using Godot;

namespace Banished2.Game.UI;

/// <summary>What the menus ask the application to do.</summary>
public interface IMenuHost
{
    void StartNewGame(NewGameParams parameters);

    void LoadGame(string saveName);

    void ShowMainMenu();

    void ShowNewGame();

    void ShowLoadGame(bool fromGame);

    void ShowOptions(bool fromGame);

    void Quit();
}

/// <summary>Title screen.</summary>
public static class MainMenuScreen
{
    public static Control Create(IMenuHost host, SaveStore store)
    {
        Control root = Ui.ScreenRoot("MainMenu");
        root.MouseFilter = Control.MouseFilterEnum.Stop;
        root.AddChild(Backdrop());

        IReadOnlyList<SaveEntry> saves = store.List();
        SaveEntry? latest = saves.FirstOrDefault(s => s.Summary is not null);

        Button continueButton = Ui.Button(Texts.MenuContinue, () => host.LoadGame(latest!.Name), 280);
        continueButton.Disabled = latest is null;
        if (latest?.Summary is { } summary)
        {
            continueButton.TooltipText = Texts.ContinueTooltip(summary.VillageName, summary.Year);
        }

        VBoxContainer menu = Ui.VBox(
            12,
            Ui.Label(Texts.GameTitle, GameTheme.HeroFontSize, GameTheme.Accent, HorizontalAlignment.Center),
            Ui.Label(Texts.Tagline, GameTheme.FontSize, GameTheme.TextDim, HorizontalAlignment.Center),
            Ui.Spacer(24),
            continueButton,
            Ui.Button(Texts.MenuNewGame, host.ShowNewGame, 280),
            Ui.Button(Texts.MenuLoad, () => host.ShowLoadGame(fromGame: false), 280),
            Ui.Button(Texts.MenuOptions, () => host.ShowOptions(fromGame: false), 280),
            Ui.Button(Texts.MenuExit, host.Quit, 280));

        root.AddChild(Ui.Centered(menu));
        return root;
    }

    /// <summary>A plain dark gradient behind the menus.</summary>
    public static Control Backdrop()
    {
        var gradient = new Gradient();
        gradient.SetColor(0, new Color(0.16f, 0.18f, 0.13f));
        gradient.SetColor(1, new Color(0.05f, 0.05f, 0.04f));
        var texture = new GradientTexture2D
        {
            Gradient = gradient,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.35f),
            FillTo = new Vector2(1.1f, 1.1f),
            Width = 256,
            Height = 256,
        };
        var rect = new TextureRect { Texture = texture, StretchMode = TextureRect.StretchModeEnum.Scale, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize };
        rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        return rect;
    }
}

/// <summary>New game form: village name, seed, terrain, climate, difficulty.</summary>
public static class NewGameScreen
{
    public static Control Create(IMenuHost host, GameData data)
    {
        var random = new Random();
        Control root = Ui.ScreenRoot("NewGame");
        root.MouseFilter = Control.MouseFilterEnum.Stop;
        root.AddChild(MainMenuScreen.Backdrop());

        var name = new LineEdit { Text = Texts.RandomVillageName(random), MaxLength = 32 };
        var seed = new LineEdit { Text = RandomSeed(random), MaxLength = 12 };
        Button randomSeed = Ui.Button(Texts.NewGameRandomSeed, () => seed.Text = RandomSeed(random));

        OptionButton style = Ui.Options([Texts.Style(TerrainStyle.Valleys), Texts.Style(TerrainStyle.Mountains)]);
        MapSizeDef[] sizes = data.Config.MapSizes;
        OptionButton size = Ui.Options(sizes.Select(s => Lang.Name(s)), IndexOf(sizes.Select(s => s.Id), "large"));
        OptionButton climate = Ui.Options(data.Climates.Select(c => Lang.Name(c)), IndexOf(data.Climates.Select(c => c.Id), "fair"));
        OptionButton difficulty = Ui.Options(
            data.Difficulties.Select(d => Texts.DifficultyOption(Lang.Name(d), d.Families)),
            IndexOf(data.Difficulties.Select(d => d.Id), "medium"));
        Label difficultyInfo = Ui.Label(string.Empty, GameTheme.SmallFontSize, GameTheme.TextDim);
        difficultyInfo.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        difficultyInfo.CustomMinimumSize = new Vector2(360, 0);
        void ShowDifficulty(long index) => difficultyInfo.Text = Texts.DifficultyDescription(data.Difficulties[(int)index], data);
        difficulty.ItemSelected += ShowDifficulty;
        ShowDifficulty(difficulty.Selected);
        OptionButton disasters = Ui.Options([Texts.DisastersOn, Texts.DisastersOff]);
        OptionButton perishable = Ui.Options([Texts.PerishableOn, Texts.PerishableOff]);

        Label error = Ui.Label(string.Empty, GameTheme.SmallFontSize, GameTheme.Danger);

        void Start()
        {
            if (!ulong.TryParse(seed.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out ulong seedValue))
            {
                error.Text = Texts.NewGameBadSeed;
                return;
            }

            string village = string.IsNullOrWhiteSpace(name.Text) ? Texts.RandomVillageName(random) : name.Text.Trim();
            int cells = sizes[size.Selected].Size;
            var map = new MapGenParams(seedValue, cells, cells, style.Selected == 1 ? TerrainStyle.Mountains : TerrainStyle.Valleys);
            host.StartNewGame(new NewGameParams(
                map,
                data.Climates[climate.Selected].Id,
                data.Difficulties[difficulty.Selected].Id,
                village,
                Disasters: disasters.Selected == 0,
                PerishableFood: perishable.Selected == 0));
        }

        HBoxContainer seedRow = Ui.HBox(8, seed, randomSeed);
        seed.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;

        VBoxContainer form = Ui.VBox(
            14,
            Ui.Title(Texts.MenuNewGame),
            Ui.Field(Texts.NewGameName, name),
            Ui.Field(Texts.NewGameSeed, seedRow),
            Ui.Field(Texts.NewGameTerrain, style),
            Ui.Field(Texts.NewGameSize, size),
            Ui.Field(Texts.NewGameClimate, climate),
            Ui.Field(Texts.NewGameDifficulty, difficulty),
            Ui.Field(Texts.NewGameDisasters, disasters),
            Ui.Field(Texts.NewGamePerishable, perishable),
            error,
            Ui.HBox(10, Ui.Button(Texts.Back, host.ShowMainMenu, 150), Ui.Button(Texts.NewGameStart, Start, 150)));
        form.CustomMinimumSize = new Vector2(420, 0);

        // What the chosen level means sits beside the form, so the form keeps its height.
        VBoxContainer info = Ui.VBox(10, Ui.Label(Texts.NewGameDifficulty, GameTheme.FontSize, GameTheme.Accent), difficultyInfo);
        PanelContainer infoPanel = Ui.Panel(info, GameTheme.PanelStyle(padding: 24));
        infoPanel.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
        HBoxContainer columns = Ui.HBox(16, Ui.Panel(form, GameTheme.PanelStyle(padding: 24)), infoPanel);
        columns.Alignment = BoxContainer.AlignmentMode.Center;
        root.AddChild(Ui.Centered(columns));
        name.CallDeferred(Control.MethodName.GrabFocus);
        return root;
    }

    private static string RandomSeed(Random random) => random.Next(1, 999_999_999).ToString(CultureInfo.InvariantCulture);

    private static int IndexOf(IEnumerable<string> ids, string id) => Math.Max(0, ids.ToList().IndexOf(id));
}

/// <summary>List of saved games.</summary>
public static class LoadGameScreen
{
    public static Control Create(IMenuHost host, SaveStore store, GameData data, Action back)
    {
        Control root = Ui.ScreenRoot("LoadGame");
        root.MouseFilter = Control.MouseFilterEnum.Stop;
        var dim = new ColorRect { Color = new Color(0, 0, 0, 0.55f) };
        dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(dim);

        var list = new ItemList { CustomMinimumSize = new Vector2(560, 320), SelectMode = ItemList.SelectModeEnum.Single };
        Label status = Ui.Label(string.Empty, GameTheme.SmallFontSize, GameTheme.TextDim);
        IReadOnlyList<SaveEntry> entries = [];

        Button load = Ui.Button(Texts.LoadButton, () => { }, 140);
        Button delete = Ui.Button(Texts.DeleteButton, () => { }, 140);

        void Refresh()
        {
            entries = store.List();
            list.Clear();
            foreach (SaveEntry entry in entries)
            {
                list.AddItem(Describe(entry, data));
            }

            status.Text = entries.Count == 0 ? Texts.NoSaves : string.Empty;
            load.Disabled = true;
            delete.Disabled = true;
        }

        SaveEntry? Selected() => list.GetSelectedItems() is [int index] && index < entries.Count ? entries[index] : null;

        list.ItemSelected += _ =>
        {
            load.Disabled = Selected()?.Summary is null;
            delete.Disabled = Selected() is null;
        };
        list.ItemActivated += _ =>
        {
            if (Selected() is { Summary: not null } entry)
            {
                host.LoadGame(entry.Name);
            }
        };
        load.Pressed += () =>
        {
            if (Selected() is { Summary: not null } entry)
            {
                host.LoadGame(entry.Name);
            }
        };

        bool confirming = false;
        delete.Pressed += () =>
        {
            if (Selected() is not { } entry)
            {
                return;
            }

            if (!confirming)
            {
                confirming = true;
                delete.Text = Texts.Confirm;
                return;
            }

            store.Delete(entry.Name);
            confirming = false;
            delete.Text = Texts.DeleteButton;
            Refresh();
        };

        Refresh();

        VBoxContainer content = Ui.VBox(
            12,
            Ui.Title(Texts.MenuLoad),
            list,
            status,
            Ui.HBox(10, Ui.Button(Texts.Back, back, 140), delete, load));
        root.AddChild(Ui.Centered(Ui.Panel(content, GameTheme.PanelStyle(padding: 24))));
        return root;
    }

    private static string Describe(SaveEntry entry, GameData data)
    {
        string when = entry.LastWriteUtc.ToLocalTime().ToString("dd/MM HH:mm", CultureInfo.InvariantCulture);
        if (entry.Summary is not { } s)
        {
            return Texts.DamagedSave(entry.Name, when);
        }

        string climate = data.HasClimate(s.ClimateId) ? Lang.Name(data.Climate(s.ClimateId)) : s.ClimateId;
        string difficulty = data.HasDifficulty(s.DifficultyId) ? Lang.Name(data.Difficulty(s.DifficultyId)) : s.DifficultyId;
        string label = entry.Name == SaveStore.AutosaveName ? Texts.Autosave(s.VillageName) : s.VillageName;
        return Texts.SaveLine(label, s.Year, s.Month, climate, difficulty, when);
    }
}

/// <summary>Simple full-screen message (loading, errors).</summary>
public static class MessageScreen
{
    public static Control Create(string title, string message, Action? onClose = null)
    {
        Control root = Ui.ScreenRoot("Message");
        root.MouseFilter = Control.MouseFilterEnum.Stop;
        root.AddChild(MainMenuScreen.Backdrop());
        VBoxContainer content = Ui.VBox(12, Ui.Title(title), Ui.Label(message));
        if (onClose is not null)
        {
            content.AddChild(Ui.Button(Texts.Back, onClose, 160));
        }

        root.AddChild(Ui.Centered(Ui.Panel(content, GameTheme.PanelStyle(padding: 24))));
        return root;
    }
}

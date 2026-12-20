using Emberfold.Game.UI;
using Emberfold.Sim;
using Emberfold.Sim.Buildings;
using Emberfold.Sim.Data;
using Emberfold.Sim.Villagers;
using Godot;

namespace Emberfold.Game;

/// <summary>
/// The tour with the mouse (task 21.2). Every photograph checks that each button
/// on screen can be reached with the cursor, and the checks here do things the
/// way a player does: by clicking and dragging, with the game paused.
/// </summary>
public partial class UiTour
{
    private readonly List<string> _mouseFailures = [];
    private MouseProbe? _probe;

    private MouseProbe Mouse => _probe ??= new MouseProbe(this);

    private async Task AuditMouse(string screen)
    {
        // A menu or the pause menu covers the game on purpose: only its own buttons count then.
        Node root = _app.HasScreen ? _app.TopScreen! : _app.Session?.PauseMenu ?? _app.Session?.Hud.EndScreenRoot ?? (Node)GetTree().Root;
        foreach (string line in await Mouse.Unreachable(root))
        {
            // A window open in the middle lies over the HUD, as windows do.
            if (!line.Contains("CenterContainer/PanelContainer", StringComparison.Ordinal) || !line.Contains("<- GameUi/", StringComparison.Ordinal))
            {
                Check(false, $"{screen}: {line}");
            }
        }
    }

    private void Check(bool ok, string what)
    {
        if (!ok)
        {
            _mouseFailures.Add(what);
            GD.Print($"TOUR|mouse|FAIL|{what}");
        }
    }

    private static T? Find<T>(Node root, Func<T, bool> match)
        where T : Node
    {
        if (root is T node && match(node))
        {
            return node;
        }

        foreach (Node child in root.GetChildren())
        {
            if (!child.IsQueuedForDeletion() && Find(child, match) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private static List<T> FindAll<T>(Node root)
        where T : Node
    {
        var all = new List<T>();
        void Walk(Node node)
        {
            if (node is T match)
            {
                all.Add(match);
            }

            foreach (Node child in node.GetChildren())
            {
                Walk(child);
            }
        }

        Walk(root);
        return all;
    }

    private Button? ButtonSaying(string text, Node? root = null) =>
        Find<Button>(root ?? GetTree().Root, b => b.Text == text && b.IsVisibleInTree());

    private async Task<bool> ClickText(string text, Node? root = null)
    {
        Button? button = ButtonSaying(text, root);
        Check(button is not null, $"there is a button '{text}'");
        if (button is null)
        {
            return false;
        }

        await Mouse.Click(button);
        await Frames(20);
        return true;
    }

    /// <summary>Opens a drop-down with the mouse and picks one of its lines.</summary>
    private async Task Choose(OptionButton options, int index, string what)
    {
        await Mouse.Click(options);
        await Frames(10);
        PopupMenu popup = options.GetPopup();
        Check(popup.Visible, $"{what}: the list opens");
        if (!popup.Visible)
        {
            return;
        }

        // The list says which line is under the cursor: go down it until it is the one wanted.
        var at = new Vector2(popup.Position.X + (popup.Size.X / 2f), popup.Position.Y + 2f);
        while (at.Y < popup.Position.Y + popup.Size.Y)
        {
            await Mouse.Move(at);
            if (popup.GetFocusedItem() == index)
            {
                break;
            }

            at.Y += 6f;
        }

        await Mouse.Click(at);
        await Frames(10);
        Check(options.Selected == index, $"{what}: line {index} is chosen (is {options.Selected})");
    }

    private async Task ClickTab(TabContainer tabs, int index, string what)
    {
        TabBar bar = tabs.GetTabBar();
        await Mouse.Click(bar.GlobalPosition + bar.GetTabRect(index).GetCenter());
        await Frames(10);
        Check(tabs.CurrentTab == index, $"{what}: tab {index} opens");
    }

    /// <summary>Options, new game and load screens, from the main menu.</summary>
    private async Task CheckMenusWithMouse()
    {
        await ClickText(Texts.MenuOptions);
        Check(_app.TopScreen?.Name == "Options", "the options open");
        if (_app.TopScreen is { } options && Find<TabContainer>(options, _ => true) is { } tabs)
        {
            List<OptionButton> lists = FindAll<OptionButton>(options);
            GraphicsQuality quality = GameSettings.Current.Quality;
            await Choose(lists[1], ((int)quality + 1) % lists[1].ItemCount, "graphics quality");
            Check(GameSettings.Current.Quality != quality, "the quality changes");
            await Choose(lists[1], (int)quality, "graphics quality");
            CheckBox box = FindAll<CheckBox>(options)[1];
            bool on = box.ButtonPressed;
            await Mouse.Click(box);
            Check(box.ButtonPressed != on, "a check box toggles");
            await Mouse.Click(box);

            await ClickTab(tabs, 1, "options");
            HSlider slider = FindAll<HSlider>(options)[0];
            double volume = slider.Value;
            await Mouse.Click(slider.GetGlobalRect().Position + (slider.Size * new Vector2(volume > 50 ? 0.2f : 0.8f, 0.5f)));
            Check(slider.Value != volume, "a volume slider moves");
            slider.Value = volume;

            await ClickTab(tabs, 2, "options");
            Button key = Find<Button>(tabs.GetCurrentTabControl(), b => b.IsVisibleInTree())!;
            string bound = key.Text;
            await Mouse.Click(key);
            Check(key.Text == Texts.PressAKey, "a key button waits for a key");
            Input.ParseInputEvent(new InputEventKey { Keycode = Key.Escape, PhysicalKeycode = Key.Escape, Pressed = true });
            await Frames(5);
            Check(key.Text == bound, "Escape keeps the key");
            await ClickText(Texts.OptionsDone);
        }

        await ClickText(Texts.MenuNewGame);
        Check(_app.TopScreen?.Name == "NewGame", "the new game screen opens");
        if (_app.TopScreen is { } form)
        {
            List<OptionButton> lists = FindAll<OptionButton>(form);
            for (int i = 0; i < lists.Count; i++)
            {
                await Choose(lists[i], lists[i].Selected == 0 ? 1 : 0, $"new game list {i}");
            }

            LineEdit seed = FindAll<LineEdit>(form)[1];
            string before = seed.Text;
            await ClickText(Texts.NewGameRandomSeed);
            Check(seed.Text != before, "a new random seed");
            await Choose(lists[1], 0, "map size");
            await ClickText(Texts.NewGameStart);
            await Frames(90);
            Check(_app.Session is not null && !_app.HasScreen, "the start button starts a game");
            _app.ShowMainMenu();
            await Frames(10);
        }

        await ClickText(Texts.MenuLoad);
        Check(_app.TopScreen?.Name == "LoadGame", "the load screen opens");
        await ClickText(Texts.Back);
        Check(_app.TopScreen?.Name == "MainMenu", "back to the main menu");
        GD.Print("TOUR|mouse|menus checked");
    }

    private Vector2 ScreenCentre => GetViewport().GetVisibleRect().Size / 2f;

    private async Task LookAt(GameSession session, float x, float y, float distance = 40f)
    {
        session.Camera.JumpTo(x, y, distance, 0f);
        await Frames(10);
    }

    private async Task Drag(Vector2 from, Vector2 to)
    {
        await Mouse.Move(from);
        await Mouse.Button(from, true);
        for (int i = 1; i <= 4; i++)
        {
            await Mouse.Move(from.Lerp(to, i / 4f), MouseButtonMask.Left);
        }

        await Mouse.Button(to, false);
        await Frames(10);
    }

    private static int Find(Simulation sim, Func<BuildingDef, bool> match)
    {
        for (int slot = 0; slot < sim.Buildings.Slots.HighWater; slot++)
        {
            if (sim.Buildings.Slots.IsAlive(slot) && sim.Buildings.IsComplete(slot) && match(sim.Buildings.DefOf(slot)))
            {
                return slot;
            }
        }

        return -1;
    }

    /// <summary>Clicks on a building on the map; false when there is none of that kind.</summary>
    private async Task<int> Pick(GameSession session, Func<BuildingDef, bool> match, string what)
    {
        Simulation sim = session.Simulation;
        int slot = Find(sim, match);
        if (slot < 0)
        {
            GD.Print($"TOUR|mouse|skipped|no {what}");
            return -1;
        }

        (int x, int y, int width, int height) = sim.Buildings.RectOf(slot);
        session.Interaction.ClearSelection();
        await LookAt(session, x + (width / 2) + 0.5f, y + (height / 2) + 0.5f);
        Vector2 on = ScreenCentre;
        if (VisiblePoint(session, slot, ScreenCentre) is { } seen)
        {
            on = seen;
        }

        session.Interaction.UpdateHover(ScreenCentre);
        GD.Print($"TOUR|mouse|pick {what} at {on - ScreenCentre} from the middle, where there is {session.Interaction.Hovered}");
        await Mouse.Click(on);
        await Frames(20);
        bool picked = session.Interaction.HasBuildingSelected && session.Interaction.SelectedBuilding.Slot == slot;
        Check(picked, $"a click selects the {what}");
        return picked ? slot : -1;
    }

    /// <summary>
    /// The point closest to one given where the building itself shows: whatever stands in front
    /// (someone passing by, the crown of a tree) takes the click, as it does for the player.
    /// </summary>
    private static Vector2? VisiblePoint(GameSession session, int building, Vector2 around)
    {
        for (int attempt = 0; attempt < 400; attempt++)
        {
            Vector2 at = around + (new Vector2(14f, 0f) * MathF.Sqrt(attempt)).Rotated(attempt * 2.4f);
            session.Interaction.UpdateHover(at);
            if (session.Interaction.Hovered == new MapObject(MapObjectKind.Building, building))
            {
                return at;
            }
        }

        return null;
    }

    private async Task CheckGameWithMouse(GameSession session)
    {
        Simulation sim = session.Simulation;
        session.Runner.SetSpeedIndex(0);
        session.Interaction.SetTool(Tool.None);
        session.Interaction.ClearSelection();
        await Frames(20);

        // The windows of the top bar, and their buttons, with time stopped.
        await ClickText(Texts.ProfessionsTitle);
        int builders = sim.Villagers.ProfessionTarget(Profession.Builder);
        Button? plus = ButtonSaying("+");
        Check(plus is not null, "the professions list opens");
        if (plus is not null)
        {
            bool room = builders < sim.Villagers.Store.Slots.Count;
            await Mouse.Click(room ? plus : ButtonSaying("−")!);
            await Frames(10);
            Check(sim.Villagers.ProfessionTarget(Profession.Builder) == (room ? builders + 1 : builders - 1), $"the number of builders changes while paused ({builders} of {sim.Villagers.Store.Slots.Count})");
        }

        await ClickText(Texts.ProfessionsTitle);

        await ClickText(Texts.LimitsButton);
        Check(session.LimitsWindow.Visible, "the limits window opens by click");
        await ClickText("+", session.LimitsWindow.Root);
        Check(sim.Limits.LimitOf(0) > 0, "a limit is set while paused");
        await ClickText(Texts.LimitsRemove, session.LimitsWindow.Root);
        Check(sim.Limits.LimitOf(0) == 0, "the limit is removed");
        await ClickText(Texts.LimitsClose);
        Check(!session.LimitsWindow.Visible, "the limits window closes by click");

        await ClickText(Texts.DemandsButton);
        Check(session.Hud.Demands.Visible, "the demands window opens by click");
        await Shot("exigencias");
        await ClickText(Texts.DemandsClose);
        Check(!session.Hud.Demands.Visible, "the demands window closes by click");

        await CheckSkillsWithMouse(session);

        await ClickText(Texts.AchievementsButton);
        Check(session.AchievementsVisible, "the achievements open by click");
        await ClickText(Texts.AchievementsClose);
        Check(!session.AchievementsVisible, "the achievements close by click");

        Press(InputActions.ToggleHelp);
        await Frames(20);
        await ClickText(Texts.HelpClose);
        Press(InputActions.ToggleStatistics);
        await Frames(20);
        await ClickText(Texts.StatisticsClose);
        Check(!session.StatisticsVisible, "the statistics close by click");

        await ClickText(Texts.LimitsButton);
        await ClickText(Texts.AchievementsButton);
        Check(session.AchievementsVisible && !session.LimitsWindow.Visible, "one window replaces the other");
        await ClickText(Texts.AchievementsButton);

        await CheckCameraWithMouse(session);
        await CheckPlacingWithMouse(session);
        await CheckGatheringWithMouse(session);
        await CheckPanelsWithMouse(session);
        await CheckObjectsWithMouse(session);
        await CheckVillageWithMouse(session);

        // The pause menu.
        session.Interaction.ClearSelection();
        Press(InputActions.Menu);
        await Frames(10);
        await ClickText(Texts.MenuOptions);
        Check(_app.TopScreen?.Name == "Options", "options from the pause menu");
        await ClickText(Texts.OptionsDone);
        await ClickText(Texts.MenuResume);
        Check(session.PauseMenu is null, "resume closes the pause menu");

        // Saving and loading with the mouse alone; then the main menu and "continue".
        Press(InputActions.Menu);
        await Frames(10);
        await ClickText(Texts.MenuSave);
        session.FinishPendingSave();
        if (session.PauseMenu is null)
        {
            Press(InputActions.Menu);
            await Frames(10);
        }

        await ClickText(Texts.MenuLoad);
        if (_app.TopScreen is { } screen && Find<ItemList>(screen, _ => true) is { ItemCount: > 0 } list)
        {
            await Mouse.Click(list.GlobalPosition + list.GetItemRect(0).GetCenter());
            await Frames(10);
            Check(list.IsSelected(0), "a save is chosen by click");
            await ClickText(Texts.LoadButton);
            await Frames(60);
            Check(_app.Session is not null && _app.Session != session && !_app.HasScreen, "the chosen save loads");
        }
        else
        {
            Check(false, "the load screen lists the save");
        }

        Press(InputActions.Menu);
        await Frames(10);
        await ClickText(Texts.MenuMainMenu);
        Check(_app.Session is null && _app.TopScreen?.Name == "MainMenu", "back to the main menu by click");
        await ClickText(Texts.MenuContinue);
        await Frames(60);
        Check(_app.Session is not null, "continue starts the last game");
        GD.Print("TOUR|mouse|game checked");
    }

    /// <summary>Task 21.8: the skill tree opens, and a root takes two clicks.</summary>
    private async Task CheckSkillsWithMouse(GameSession session)
    {
        Simulation sim = session.Simulation;
        await ClickText(Texts.SkillsButton(sim.SkillTree.TokensFree));
        Check(session.Hud.Skills.Visible, "the skill tree opens by click");
        await Shot("competencias");
        await Mouse.Click(session.Hud.Skills.InfoButton(0));
        await Frames(10);
        Check(session.Hud.Skills.BuyButton.IsVisibleInTree(), "the i shows the details of a skill");
        await Shot("competencias-pormenor");
        int paired = sim.SkillTree.PlaceOf(sim.SkillTree.Combo(0).FirstIndex);
        await Mouse.Click(session.Hud.Skills.InfoButton(paired));
        await Frames(10);
        await Shot("competencias-par");
        await Mouse.Click(session.Hud.Skills.InfoButton(0));
        await Frames(10);
        if (sim.SkillTree.TokensFree > 0)
        {
            await Mouse.Click(session.Hud.Skills.BuyButton);
            await Frames(10);
            Check(!sim.SkillTree.IsOwned(0), "one press on a root only asks");
            await Mouse.Click(session.Hud.Skills.BuyButton);
            await Frames(20);
            Check(sim.SkillTree.IsOwned(0), "the second press takes it");
            await Shot("competencias-escolhida");
        }
        else
        {
            GD.Print("TOUR|mouse|skipped|no skill token");
        }

        await ClickText(Texts.SkillsClose);
        Check(!session.Hud.Skills.Visible, "the skill tree closes by click");
    }

    /// <summary>The wheel zooms, the right button drags the map and the middle one turns it.</summary>
    private async Task CheckCameraWithMouse(GameSession session)
    {
        CameraRig camera = session.Camera;
        await LookAt(session, session.Simulation.StartX, session.Simulation.StartY, 60f);
        await Mouse.Click(ScreenCentre, MouseButton.WheelDown);
        Check(camera.TargetDistance > 60f, "the wheel zooms out");

        await LookAt(session, session.Simulation.StartX, session.Simulation.StartY, 60f);
        Vector3 focus = camera.TargetFocus;
        await Mouse.Move(ScreenCentre);
        await Mouse.Button(ScreenCentre, true, MouseButton.Right);
        await Mouse.Move(ScreenCentre + new Vector2(150, 80), MouseButtonMask.Right);
        await Mouse.Button(ScreenCentre + new Vector2(150, 80), false, MouseButton.Right);
        await Frames(10);
        Check(camera.TargetFocus.DistanceTo(focus) > 1f, "the right button drags the map");

        float yaw = camera.TargetYaw;
        await Mouse.Move(ScreenCentre);
        await Mouse.Button(ScreenCentre, true, MouseButton.Middle);
        await Mouse.Move(ScreenCentre + new Vector2(150, 0), MouseButtonMask.Middle);
        await Mouse.Button(ScreenCentre + new Vector2(150, 0), false, MouseButton.Middle);
        Check(camera.TargetYaw != yaw, "the middle button turns it");
    }

    /// <summary>Task 21.5: the speed control on screen.</summary>
    private async Task CheckSpeedWithMouse(GameSession session)
    {
        await Mouse.Click(session.Hud.SpeedButton(2));
        Check(session.Runner.SpeedIndex == 2, "the speed control speeds the game up");
        await Mouse.Click(session.Hud.SpeedButton(3));
        Check(session.Runner.Speed == 10, "the fastest speed is 10×");
        await Frames(15);
        Check(session.Hud.SpeedButton(3).ButtonPressed && !session.Hud.SpeedButton(1).ButtonPressed, "the speed in use is lit");
        await Shot("velocidade");
        await Mouse.Click(session.Hud.SpeedButton(0));
        Check(session.Runner.Paused, "and pauses it");
    }

    /// <summary>Task 21.4: pointing at a building shows its card; one not yet unlocked is greyed out.</summary>
    private async Task CheckBuildCardWithMouse(GameSession session)
    {
        Simulation sim = session.Simulation;
        BuildingDef chapel = sim.Data.Building("chapel");
        await ClickText(Texts.Category(BuildingCategory.Services));
        Button? button = ButtonSaying(Lang.Name(chapel));
        Check(button is not null, "the chapel is in the services row");
        if (button is not null)
        {
            Check(button.Disabled == !sim.Unlocks.IsOpen(chapel.Index), "a building not yet unlocked is greyed out");
            await Mouse.Move(button.GetGlobalRect().GetCenter());
            await Frames(10);
            Check(session.Hud.BuildMenu.CardShows == chapel, "pointing at it shows its card");
            await Shot("menu-construcao-cartao");
            await Mouse.Move(ScreenCentre);
            await Frames(5);
            Check(session.Hud.BuildMenu.CardShows is null, "the card goes away");
        }

        await ClickText(Texts.Category(BuildingCategory.Services));
    }

    private async Task CheckPlacingWithMouse(GameSession session)
    {
        Simulation sim = session.Simulation;
        await CheckSpeedWithMouse(session);
        await CheckBuildCardWithMouse(session);

        // Every category opens, and every button in its row can be reached.
        foreach (BuildingCategory category in Enum.GetValues<BuildingCategory>())
        {
            if (ButtonSaying(Texts.Category(category)) is { } open)
            {
                await Mouse.Click(open);
                await Frames(20);
                await AuditMouse($"category {category}");
                await Mouse.Click(open);
                await Frames(10);
            }
        }

        BuildingDef house = sim.Data.Building("wooden_house");
        (int x, int y) = FreeSpot(sim, house);
        await LookAt(session, x + (house.Width / 2) + 0.5f, y + (house.Height / 2) + 0.5f);
        await ClickText(Texts.Category(BuildingCategory.Housing));
        await ClickText(Lang.Name(house));
        Check(session.Interaction.ActiveTool == Tool.Place, "a building is chosen by click");
        int before = sim.Buildings.Slots.Count;
        await Mouse.Move(ScreenCentre);
        await Mouse.Click(ScreenCentre);
        await Frames(20);
        Check(sim.Buildings.Slots.Count == before + 1, $"a click places it while paused ({session.Interaction.PlacementState})");
        await Frames(30);
        await Shot("rato-casa-em-pausa");
        await Mouse.Button(ScreenCentre, true, MouseButton.Right);
        await Mouse.Move(ScreenCentre + new Vector2(60, 0), MouseButtonMask.Right);
        await Mouse.Button(ScreenCentre + new Vector2(60, 0), false, MouseButton.Right);
        Check(session.Interaction.ActiveTool == Tool.Place, "dragging with the right button keeps the tool");
        await LookAt(session, x + (house.Width / 2) + 0.5f, y + (house.Height / 2) + 0.5f);
        await Mouse.Click(ScreenCentre, MouseButton.Right);
        Check(session.Interaction.ActiveTool == Tool.None, "a right click leaves the tool");
        await Mouse.Click(ScreenCentre, MouseButton.Right);
        Check(session.PauseMenu is null, "a right click with nothing to cancel does not open the pause menu");
        await ClickText(Texts.Category(BuildingCategory.Housing));

        await Mouse.Click(ScreenCentre);
        await Frames(20);
        Check(session.Interaction.HasBuildingSelected, "a click selects the new site");
        if (session.Interaction.HasBuildingSelected)
        {
            int site = session.Interaction.SelectedBuilding.Slot;
            await ClickText(Texts.PanelPause);
            Check(sim.Buildings.IsPaused(site), "the site is paused by click");
            await ClickText(Texts.PanelResume);
            Check(!sim.Buildings.IsPaused(site), "and resumed");
            await ClickText(Texts.PanelCancelSite);
            await ClickText(Texts.Confirm);
            Check(sim.Buildings.Slots.Count == before, "two clicks cancel the site");
        }

        // A resizable area is dragged.
        BuildingDef pile = sim.Data.Building(GameData.StockpileId);
        (x, y) = FreeSpot(sim, sim.Data.Building("storage_barn"));
        await LookAt(session, x + 2.5f, y + 2.5f);
        await ClickText(Texts.Category(BuildingCategory.Storage));
        await ClickText(Lang.Name(pile));
        before = sim.Buildings.Slots.Count;
        await Drag(ScreenCentre - new Vector2(30, 30), ScreenCentre + new Vector2(30, 30));
        Check(sim.Buildings.Slots.Count == before + 1, $"a drag lays a stockpile ({session.Interaction.PlacementState})");
        Press(InputActions.Menu);
        await ClickText(Texts.Category(BuildingCategory.Storage));

        // A road is dragged in a straight line.
        BuildingDef road = sim.Data.Building("dirt_road");
        (x, y) = FreeSpot(sim, sim.Data.Building("storage_barn"));
        await LookAt(session, x + 0.5f, y + 1.5f);
        await ClickText(Texts.Category(BuildingCategory.Infrastructure));
        await ClickText(Lang.Name(road));
        before = sim.Buildings.Slots.Count;
        await Drag(ScreenCentre, ScreenCentre + new Vector2(90, 0));
        Check(sim.Buildings.Slots.Count == before + 1, $"a drag lays a road ({session.Interaction.PlacementState})");
        Press(InputActions.Menu);
        await ClickText(Texts.Category(BuildingCategory.Infrastructure));
    }

    /// <summary>Somewhere near the start where the building fits.</summary>
    private static (int X, int Y) FreeSpot(Simulation sim, BuildingDef def)
    {
        for (int radius = 4; radius < 120; radius += 3)
        {
            for (int dy = -radius; dy <= radius; dy += 3)
            {
                for (int dx = -radius; dx <= radius; dx += 3)
                {
                    int x = sim.StartX + dx;
                    int y = sim.StartY + dy;
                    if (x > 8 && y > 8 && x < sim.Grid.Width - 12 && y < sim.Grid.Height - 12
                        && sim.Buildings.CheckPlacement(def, x, y, def.Width, def.Height) == PlacementResult.Ok)
                    {
                        return (x, y);
                    }
                }
            }
        }

        throw new InvalidOperationException("No room for a building anywhere near the start.");
    }

    private async Task CheckGatheringWithMouse(GameSession session)
    {
        Simulation sim = session.Simulation;
        await LookAt(session, sim.StartX, sim.StartY, 120f);
        var from = ScreenCentre - new Vector2(420, 250);
        var to = ScreenCentre + new Vector2(420, 250);
        await ClickText(Texts.CancelGatherButton);
        await Drag(from, to);
        int none = sim.Tasks.Slots.Count;
        await ClickText(Texts.GatherButton);
        Check(session.Interaction.ActiveTool == Tool.Gather, "the gather tool is chosen by click");
        await Drag(from, to);
        Check(sim.Tasks.Slots.Count > none, "a drag marks things to gather while paused");
        await Frames(30);
        await Shot("rato-recolha-em-pausa");
        await ClickText(Texts.CancelGatherButton);
        await Drag(from, to);
        Check(sim.Tasks.Slots.Count == none, "a drag takes the marks back");
        await ClickText(Texts.CancelGatherButton);
        Check(session.Interaction.ActiveTool == Tool.None, "a second click leaves the tool");

        // A drag that ends over the interface still counts, and leaves no drag behind.
        await ClickText(Texts.GatherButton);
        await Drag(from, ButtonSaying(Texts.GatherButton)!.GetGlobalRect().GetCenter());
        Check(sim.Tasks.Slots.Count > none, "a drag released over the toolbar marks");
        int marked = sim.Tasks.Slots.Count;
        await Mouse.Move(ScreenCentre - new Vector2(500, 300));
        await Mouse.Button(ScreenCentre - new Vector2(500, 300), false);
        await Frames(10);
        Check(sim.Tasks.Slots.Count == marked, "and nothing more is marked afterwards");
        await ClickText(Texts.CancelGatherButton);
        await Drag(from, to);
        await Drag(from, ScreenCentre + new Vector2(0, 100));
        await ClickText(Texts.CancelGatherButton);
    }

    private async Task CheckPanelsWithMouse(GameSession session)
    {
        Simulation sim = session.Simulation;
        BuildingStore buildings = sim.Buildings;

        int slot = await Pick(session, d => d.IsField, "field");
        if (slot >= 0)
        {
            int crop = buildings.NextCropOf(slot);
            await ClickText("▶", session.Hud.BuildingPanelRoot);
            Check(sim.Seeds.Count < 2 || buildings.NextCropOf(slot) != crop, "the next crop changes");
            bool fallow = buildings.IsFallow(slot);
            await ClickText(fallow ? Texts.PanelSowAgain : Texts.PanelFallow);
            Check(buildings.IsFallow(slot) != fallow, "fallow toggles");
            bool auto = buildings.IsAutoFallow(slot);
            if (Find<CheckBox>(GetTree().Root, c => c.Text == Texts.PanelAutoFallow && c.IsVisibleInTree()) is { } box)
            {
                await Mouse.Click(box);
                await Frames(20);
                Check(buildings.IsAutoFallow(slot) != auto, "automatic fallow toggles");
            }
        }

        slot = await Pick(session, d => d.IsWorkplace && !d.IsField && !d.IsMarket && !d.IsTradingPost, "workplace");
        if (slot >= 0)
        {
            int workers = buildings.WorkerLimit(slot);
            await ClickText(workers > 0 ? "−" : "+");
            Check(buildings.WorkerLimit(slot) != workers, "the number of workers changes");
        }

        slot = await Pick(session, d => d.Recipes.Length > 1 || d.Extraction is { Outputs.Length: > 1 }, "workshop with a choice");
        if (slot >= 0)
        {
            int made = buildings.CropOf(slot);
            await ClickText("▶", session.Hud.BuildingPanelRoot);
            Check(buildings.CropOf(slot) != made, "what is made changes");
        }

        slot = await Pick(session, d => d.IsOrchard, "orchard");
        slot = await Pick(session, d => d.IsPasture, "pasture");
        slot = await Pick(session, d => d.IsStorage, "storehouse");

        slot = await Pick(session, d => d.IsTradingPost, "trading post");
        if (slot >= 0)
        {
            await ClickText(Texts.PanelTrade);
            Check(session.TradeVisible, "the trade window opens by click");
            if (session.TradeVisible && Find<TabContainer>(GetTree().Root, t => t.IsVisibleInTree()) is { } tabs)
            {
                await ClickTab(tabs, 0, "trade");
                Button more = ButtonSaying("+10", tabs)!;
                int total = Targets(sim, slot);
                await Mouse.Click(more);
                await Frames(20);
                Check(Targets(sim, slot) == total + 10, "a target goes up while paused");
                await ClickTab(tabs, 1, "trade");
                await ClickTab(tabs, 2, "trade");
                List<OptionButton> lists = FindAll<OptionButton>(tabs.GetCurrentTabControl());
                await Choose(lists[0], 3, "order kind");
                await Choose(lists[1], 1, "order item");
                await Choose(lists[0], 0, "order kind");
                SpinBox amount = FindAll<SpinBox>(tabs.GetCurrentTabControl())[0];
                double was = amount.Value;
                Rect2 arrows = amount.GetGlobalRect();
                await Mouse.Click(new Vector2(arrows.End.X - 6f, arrows.Position.Y + (arrows.Size.Y * 0.25f)));
                Check(amount.Value == was + 1, "the arrow of an amount box adds one");
                await ClickText(Texts.TradePlace);
                Check(sim.Trade.OrderAt(slot).Amount > 0, "an order is placed");
                await ClickText(Texts.TradeCancelOrder);
                Check(sim.Trade.OrderAt(slot).Amount == 0, "and cancelled");
                await ClickText(Texts.TradeClose);
                Check(!session.TradeVisible, "the trade window closes by click");
                await ClickText(Texts.PanelTrade);
                Press(InputActions.Menu);
                await Frames(10);
                Check(!session.TradeVisible, "Escape closes the trade window");
            }
        }

        slot = await Pick(session, d => d.IsTownHall, "town hall");
        if (slot >= 0)
        {
            await ClickText(Texts.PanelTownHall);
            Check(session.TownHallVisible, "the town hall opens by click");
            if (session.TownHallVisible && Find<TabContainer>(GetTree().Root, t => t.IsVisibleInTree()) is { } tabs)
            {
                for (int tab = 1; tab < tabs.GetTabCount(); tab++)
                {
                    await ClickTab(tabs, tab, "town hall");
                }

                await ClickTab(tabs, 0, "town hall");
                await ClickText(Texts.RangeYears(5));
                Check(session.TownHallWindow.Years == 5, "the charts' range changes");
                await ClickText(Texts.TownHallClose);
                Check(!session.TownHallVisible, "the town hall closes by click");
            }
        }

        // A villager.
        VillagerStore store = sim.Villagers.Store;
        for (int person = 0; person < store.Slots.HighWater; person++)
        {
            if (store.Slots.IsAlive(person) && sim.Villagers.HomeOf(person) < 0)
            {
                Vector3 at = session.VillagerView.PositionOf(person);
                session.Interaction.ClearSelection();
                await LookAt(session, at.X, at.Z, 18f);
                await Mouse.Click(session.Camera.Camera.UnprojectPosition(at + new Vector3(0, 0.6f, 0)));
                await Frames(20);
                Check(session.Interaction.HasVillagerSelected || session.Interaction.HasBuildingSelected, "a click selects a villager");
                break;
            }
        }
    }

    /// <summary>Task 22.2: the roof of a building and the crown of a tree select the whole of them, wherever the ground behind is.</summary>
    private async Task CheckObjectsWithMouse(GameSession session)
    {
        Simulation sim = session.Simulation;
        var ground = new TerrainPicker(session.GetNode<TerrainView>("Terrain"), sim.Grid.Width, sim.Grid.Height);
        Camera3D camera = session.Camera.Camera;

        int house = Find(sim, d => d.IsHouse);
        Check(house >= 0, "there is a house to click");
        if (house >= 0)
        {
            (int x, int y, int width, int height) = sim.Buildings.RectOf(house);
            await LookAt(session, x + (width / 2f), y + (height / 2f), 26f);

            // Up the screen from the middle of the house: the last point that is still house.
            int above = 0;
            Vector2 roof = ScreenCentre;
            for (int up = 0; up < 400; up += 4)
            {
                Vector2 at = ScreenCentre - new Vector2(0, up);
                Vector2I? cell = ground.PickCell(camera, at);
                session.Interaction.UpdateHover(at);
                bool onHouse = session.Interaction.Hovered == new MapObject(MapObjectKind.Building, house);
                if (onHouse && cell is { } c && sim.Buildings.BuildingAt(sim.Grid.Index(c.X, c.Y)) != house)
                {
                    above++;
                    roof = at;
                }
            }

            Check(above > 3, $"the roof counts as the house over the ground behind it ({above} points)");
            await Mouse.Move(roof);
            await Frames(5);
            await Shot("objeto-casa-cursor");
            await Mouse.Click(roof);
            await Frames(15);
            Check(session.Interaction.HasBuildingSelected && session.Interaction.SelectedBuilding.Slot == house, "a click on the roof selects the house");
            await Mouse.Move(ScreenCentre + new Vector2(0, 250));
            await Shot("objeto-casa");
            await Mouse.Click(roof, MouseButton.Right);
            Check(!session.Interaction.HasBuildingSelected, "a right click clears the selection");
        }

        // It runs every frame: what it costs over the forest and the village, and no garbage once warm.
        await LookAt(session, sim.StartX, sim.StartY, 60f);
        Vector2 screen = ScreenCentre * 2f;
        long allocated = 0;
        double microseconds = 0;
        const int Points = 1000;
        for (int round = 0; round < 2; round++)
        {
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            allocated = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < Points; i++)
            {
                session.Interaction.UpdateHover(new Vector2(screen.X * ((i * 37) % 100) / 100f, screen.Y * ((i * 61) % 97) / 97f));
            }

            allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
            microseconds = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMicroseconds / Points;
        }

        GD.Print($"TOUR|mouse|pointing costs {microseconds:F0} us and {allocated / (double)Points:F0} B each");
        Check(microseconds < 1000, $"pointing at the map stays under a millisecond ({microseconds:F0} us)");

        // A grown tree with nothing close to it.
        for (int cell = 0; cell < sim.Grid.CellCount; cell++)
        {
            (int tx, int ty) = (cell % sim.Grid.Width, cell / sim.Grid.Width);
            if (Math.Abs(tx - sim.StartX) > 60 || Math.Abs(ty - sim.StartY) > 60 || !Alone(sim, tx, ty))
            {
                continue;
            }

            await LookAt(session, tx + 0.5f, ty + 0.5f, 26f);
            Vector2 crown = camera.UnprojectPosition(new Vector3(tx + 0.5f, ground.HeightAt(tx + 0.5f, ty + 0.5f) + 2.2f, ty + 0.5f));
            await Mouse.Click(crown);
            await Frames(15);
            Check(session.Interaction.HasFeatureSelected && session.Interaction.SelectedCell == new Vector2I(tx, ty), $"a click on the crown selects the tree ({session.Interaction.Hovered})");
            await Shot("objeto-arvore");
            session.Interaction.ClearSelection();
            break;
        }
    }

    private static bool Alone(Simulation sim, int x, int y)
    {
        if (!sim.Grid.InBounds(x - 5, y - 5) || !sim.Grid.InBounds(x + 5, y + 5)
            || !Sim.World.Features.IsTree(sim.Grid.FeatureAt(x, y)) || sim.Grid.FeatureData[sim.Grid.Index(x, y)] < 150)
        {
            return false;
        }

        for (int dy = -5; dy <= 5; dy++)
        {
            for (int dx = -5; dx <= 5; dx++)
            {
                int cell = sim.Grid.Index(x + dx, y + dy);
                if ((dx != 0 || dy != 0) && (sim.Grid.Feature[cell] != 0 || sim.Buildings.BuildingAt(cell) >= 0))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Tasks 22.3 and 22.4: the bars of a person, and the overview of the village.</summary>
    private async Task CheckVillageWithMouse(GameSession session)
    {
        VillagerStore store = session.Simulation.Villagers.Store;
        for (int person = 0; person < store.Slots.HighWater; person++)
        {
            if (store.Slots.IsAlive(person) && session.Simulation.Villagers.IsWorkingAdult(person))
            {
                session.Interaction.SelectVillager(person);
                Vector3 at = session.VillagerView.PositionOf(person);
                await LookAt(session, at.X, at.Z, 18f);
                await Frames(20);
                int fullness = store.Fullness[person] * 100 / session.Simulation.Data.Config.Needs.MaxFullness;
                Check(session.Hud.VillagerPanel.Root.IsVisibleInTree(), "the panel of a person shows");
                Check((int)session.Hud.VillagerPanel.NeedBars[0].Percent == fullness, "its first bar is the fullness");
                await Shot("pessoa-barras");
                break;
            }
        }

        session.Interaction.ClearSelection();
        await Mouse.Click(session.Hud.VillageButton);
        await Frames(20);
        Check(session.Hud.Village.Visible, "the village overview opens by click");
        await Shot("visao-geral");
        await Mouse.Click(new Vector2(ScreenCentre.X, 80), MouseButton.Right);
        await Frames(5);
        Check(!session.Hud.Village.Visible, "a right click on the map closes the window");
        Press(InputActions.ToggleVillage);
        await Frames(5);
        Check(session.Hud.Village.Visible, "V opens it");
        await ClickText(Texts.VillageClose);
        Check(!session.Hud.Village.Visible, "and its button closes it");
    }

    private static int Targets(Simulation sim, int post)
    {
        int total = 0;
        for (int resource = 0; resource < sim.Data.Resources.Count; resource++)
        {
            total += sim.Trade.TargetOf(post, resource);
        }

        return total;
    }
}

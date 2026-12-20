using Godot;

namespace Emberfold.Game;

/// <summary>
/// Automated walk through the menus, started with <c>tools/ui-tour.sh</c>:
/// main menu, new game form, a real game start, the camera controls, the debug panel, saving,
/// the pause menu, the load screen and loading the save back. Each step is
/// photographed to out/, so the interface can be checked without a person
/// clicking through it. Prints <c>TOUR|ok</c> when every step worked.
/// </summary>
public partial class UiTour : Node
{
    private const string TourSave = "tour-test";

    private Main _app = null!;
    private string _outputDirectory = string.Empty;

    public void Start(Main app, string outputDirectory)
    {
        _app = app;
        _outputDirectory = outputDirectory;
        Run();
    }

    private async void Run()
    {
        try
        {
            await Frames(10);
            await Shot("menu-principal");
            await CheckPlatform();
            await CheckOptions();
            await CheckMenusWithMouse();

            _app.ShowNewGame();
            await Frames(5);
            await Shot("menu-novo-jogo");

            // Medium: the cart brings stone, so a house and a barn can be finished.
            _app.StartNewGame(new Sim.NewGameParams(new Sim.World.MapGenParams(777), "harsh", "medium", "Vale da Prova", Disasters: true, PerishableFood: true));
            await Frames(30);
            GameSession session = _app.Session ?? throw new InvalidOperationException("The game did not start.");
            await CheckCamera(session);
            await CheckVillagerWork(session);
            await CheckConstruction(session);
            await CheckTrade(session);
            await CheckTownHall(session);
            await CheckSound(session);
            await CheckDisasters(session);
            await CheckAchievements(session);
            await CheckLimits(session);
            await CheckStandstill(session);
            session.Runner.SetSpeedIndex(SimRunner.Speeds.Length - 1);
            await Frames(60);
            Press(InputActions.ToggleDebug);
            Click(session, new Vector2(0.55f, 0.6f));
            await Frames(10);
            await Shot("jogo-depuracao");
            Press(InputActions.ToggleDebug);
            Press(InputActions.ToggleHelp);
            await Frames(10);
            await Shot("ajuda");
            Press(InputActions.ToggleHelp);
            Press(InputActions.ToggleDebug);

            // Asked for while another save is still being written: it must not be dropped.
            session.Save(TourSave + "-first", quiet: true);
            session.Save(TourSave);
            session.FinishPendingSave();
            await Frames(2);
            _app.Store.Delete(TourSave + "-first");
            if (!_app.Store.Exists(TourSave))
            {
                throw new InvalidOperationException("Saving did not create a file.");
            }

            Press(InputActions.ToggleDebug);
            Press(InputActions.Menu); // clears the selected cell
            Press(InputActions.Menu); // opens the pause menu
            await Frames(5);
            await Shot("jogo-pausa");

            _app.ShowLoadGame(fromGame: true);
            await Frames(5);
            await Shot("menu-carregar");

            long savedTick = session.Simulation.Clock.Tick;
            _app.LoadGame(TourSave);
            await Frames(30);
            GameSession loaded = _app.Session ?? throw new InvalidOperationException("Loading did not start a game.");
            if (loaded.Simulation.Params.VillageName != "Vale da Prova")
            {
                throw new InvalidOperationException("The loaded game is not the saved one.");
            }

            GD.Print($"TOUR|loaded|saved_tick={savedTick}|loaded_tick={loaded.Simulation.Clock.Tick}");
            await Shot("jogo-carregado");

            // Statistics after a year and a half of the loaded village (task 7.1).
            loaded.Runner.SetSpeedIndex(0);
            loaded.Simulation.Run(loaded.Simulation.Clock.TicksPerYear * 3 / 2);
            Press(InputActions.ToggleStatistics);
            await Frames(10);
            Expect(loaded.StatisticsVisible, "K opens the statistics");
            await Shot("estatisticas");
            Press(InputActions.ToggleStatistics);

            // Back to the village as it was saved: a year and a half on its own usually kills
            // everybody, and the checks with the mouse need people to give orders to (task 30.4).
            _app.LoadGame(TourSave);
            await Frames(30);
            _app.Store.Delete(TourSave);
            await CheckGameWithMouse(_app.Session!);
            if (_mouseFailures.Count > 0)
            {
                throw new InvalidOperationException($"{_mouseFailures.Count} mouse checks failed.");
            }

            await CheckWear(_app.Session!);
            await CheckEmigrationNotice(_app.Session!);
            await CheckEndScreen(_app.Session!);

            GD.Print("TOUR|ok");
        }
        catch (Exception e)
        {
            GD.PrintErr($"TOUR|failed|{e}");
        }

        GetTree().Quit();
    }

    /// <summary>
    /// Sends mouse and trackpad events to the camera and checks that each one
    /// moves it the right way. (Whether a real trackpad sends these exact
    /// events can only be confirmed on the hardware.)
    /// </summary>
    private async Task CheckCamera(GameSession session)
    {
        CameraRig camera = session.Camera;
        Vector2 size = GetViewport().GetVisibleRect().Size;
        var picker = new TerrainPicker(session.GetNode<TerrainView>("Terrain"), session.Simulation.Grid.Width, session.Simulation.Grid.Height);

        // Zoom towards a point right of centre: the focus must move towards it.
        Vector2 offCentre = size * new Vector2(0.8f, 0.5f);
        Vector3 target = picker.PickPoint(camera.Camera, offCentre) ?? throw new InvalidOperationException("Nothing under the cursor.");
        Vector3 before = camera.TargetFocus;
        float distanceBefore = camera.TargetDistance;
        camera._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = true, Position = offCentre });
        Expect(camera.TargetDistance < distanceBefore, "wheel zooms in");
        Expect(Flat(camera.TargetFocus - target).Length() < Flat(before - target).Length(), "zoom moves towards the cursor");
        await Frames(40);

        // Right-drag: the ground point grabbed must follow the cursor.
        Vector2 grab = size * 0.5f;
        Vector2 release = size * new Vector2(0.62f, 0.55f);
        Vector3 grabbed = picker.PickPoint(camera.Camera, grab) ?? throw new InvalidOperationException("Nothing under the cursor.");
        camera._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true, Position = grab });
        camera._UnhandledInput(new InputEventMouseMotion { Position = release, Relative = release - grab, ButtonMask = MouseButtonMask.Right });
        camera._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = false, Position = release });
        await Frames(40);
        Vector3 underCursor = picker.PickPoint(camera.Camera, release) ?? throw new InvalidOperationException("Nothing under the cursor.");
        Expect(Flat(underCursor - grabbed).Length() < 2.5f, $"right-drag keeps the grabbed point under the cursor (off by {Flat(underCursor - grabbed).Length():F1} m)");

        // Middle-drag rotates.
        float yaw = camera.TargetYaw;
        camera._UnhandledInput(new InputEventMouseMotion { Position = grab, Relative = new Vector2(80, 0), ButtonMask = MouseButtonMask.Middle });
        Expect(Math.Abs(camera.TargetYaw - yaw) > 0.1f, "middle-drag rotates");

        // Trackpad: two-finger pan moves, pinch zooms.
        before = camera.TargetFocus;
        camera._UnhandledInput(new InputEventPanGesture { Position = grab, Delta = new Vector2(6, 0) });
        Expect(Flat(camera.TargetFocus - before).Length() > 0.5f, "trackpad pan moves the camera");
        distanceBefore = camera.TargetDistance;
        camera._UnhandledInput(new InputEventMagnifyGesture { Position = grab, Factor = 1.25f });
        Expect(camera.TargetDistance < distanceBefore, "pinch zooms in");

        await Frames(30);
        GD.Print("TOUR|camera|ok");
    }

    /// <summary>
    /// End to end through the interface: place a stockpile and mark trees with
    /// the real tools and mouse events, let the villagers work, and check that
    /// logs reach storage. Then select a villager by clicking on it.
    /// </summary>
    private async Task CheckVillagerWork(GameSession session)
    {
        Sim.Simulation sim = session.Simulation;
        CameraRig camera = session.Camera;
        int startX = sim.StartX;
        int startY = sim.StartY;
        int log = sim.Data.Resource("log").Index;
        int logsBefore = sim.Buildings.TotalStock(log);

        // A clear 4x4 spot near the settlers for the stockpile.
        Sim.Data.BuildingDef pile = sim.Data.Building(Sim.Data.GameData.StockpileId);
        (int px, int py) = (-1, -1);
        for (int r = 3; r < 30 && px < 0; r++)
        {
            for (int dy = -r; dy <= r && px < 0; dy++)
            {
                for (int dx = -r; dx <= r && px < 0; dx++)
                {
                    if (sim.Buildings.CheckPlacement(pile, startX + dx, startY + dy, 4, 4) == Sim.Buildings.PlacementResult.Ok)
                    {
                        (px, py) = (startX + dx, startY + dy);
                    }
                }
            }
        }

        Expect(px >= 0, "a clear spot for a stockpile exists");
        camera.JumpTo(px + 2, py + 2, 45f, 20f);
        await Frames(5);
        int buildingsBefore = sim.Buildings.Slots.Count;
        Press(InputActions.ToolStockpile);
        await Frames(2);
        Vector2 spot = Screen(session, px + 0.5f, py + 0.5f);
        session._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = spot });
        session._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = spot });
        await Frames(10);
        Expect(sim.Buildings.Slots.Count == buildingsBefore + 1, "the stockpile tool placed a stockpile");

        // Drag a gather rectangle over the forest around the settlers.
        Press(InputActions.ToolGather);
        await Frames(2);
        camera.JumpTo(startX, startY, 80f, 20f);
        await Frames(5);
        Vector2 from = Screen(session, startX - 14, startY - 14);
        Vector2 to = Screen(session, startX + 14, startY + 14);
        session._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = from });
        session._UnhandledInput(new InputEventMouseMotion { Position = to, Relative = to - from, ButtonMask = MouseButtonMask.Left });
        await Frames(3);
        await Shot("ferramenta-recolha");
        session._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = to });
        Press(InputActions.Menu); // leave the tool
        await Frames(10);
        int marked = sim.Tasks.Slots.Count;
        Expect(marked > 0, "the gather tool marked features");
        await Shot("marcado");

        // Let them work for a few game days, then look.
        sim.Run(sim.Data.Config.Time.TicksPerDay * 8);
        await Frames(20);
        int stockpile = sim.Buildings.BuildingAt(sim.Grid.Index(px, py));
        int inStockpile = sim.Buildings.AmountOf(stockpile, log);
        int gathered = sim.Buildings.TotalStock(log) - logsBefore;
        GD.Print($"TOUR|work|marked={marked}|left={sim.Tasks.Slots.Count}|logs={gathered}|in_stockpile={inStockpile}");
        // Until the stockpile's ground is cleared the settlers' cart takes the logs.
        Expect(inStockpile > 0 && inStockpile * 2 >= gathered, "logs reached the stockpile");
        camera.JumpTo(px + 2, py + 2, 30f, 20f);
        await Frames(40);
        await Shot("pilha-com-toros");

        // Click on a villager to select it.
        int villager = 0;
        Vector3 body = session.VillagerView.PositionOf(villager) + new Vector3(0f, 0.6f, 0f);
        camera.JumpTo(body.X, body.Z, 25f, 20f);
        await Frames(3);
        body = session.VillagerView.PositionOf(villager) + new Vector3(0f, 0.6f, 0f);
        session.Runner.SetSpeedIndex(0);
        await Frames(2);
        Vector2 onScreen = camera.Camera.UnprojectPosition(session.VillagerView.PositionOf(villager) + new Vector3(0f, 0.6f, 0f));
        session._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = onScreen });
        Expect(session.Interaction.HasVillagerSelected, "clicking a villager selects it");
        Press(InputActions.FollowSelected);
        Press(InputActions.ToggleDebug);
        session.Runner.SetSpeedIndex(1);
        await Frames(30);
        await Shot("aldeao-selecionado");
        Press(InputActions.ToggleDebug);
        Press(InputActions.ToggleProfessions);
        await Frames(15);
        await Shot("profissoes");
        Press(InputActions.ToggleProfessions);
        session.Interaction.ClearSelection();
        GD.Print("TOUR|villagers|ok");
    }

    /// <summary>
    /// Places a house and a road with the real placement tool, lets the
    /// villagers work, and checks that materials reach the site and that
    /// selecting it opens the building panel.
    /// </summary>
    private async Task CheckConstruction(GameSession session)
    {
        Sim.Simulation sim = session.Simulation;
        CameraRig camera = session.Camera;
        Sim.Data.BuildingDef house = sim.Data.Building("wooden_house");
        (int hx, int hy) = (-1, -1);
        for (int r = 5; r < 40 && hx < 0; r++)
        {
            for (int dy = -r; dy <= r && hx < 0; dy += 2)
            {
                for (int dx = -r; dx <= r && hx < 0; dx += 2)
                {
                    if (sim.Buildings.CheckPlacement(house, sim.StartX + dx - 2, sim.StartY + dy - 2, 4, 4) == Sim.Buildings.PlacementResult.Ok)
                    {
                        (hx, hy) = (sim.StartX + dx, sim.StartY + dy);
                    }
                }
            }
        }

        Expect(hx >= 0, "a spot for a house exists");
        camera.JumpTo(hx, hy, 40f, 20f);
        await Frames(5);

        int before = sim.Buildings.Slots.Count;
        Press(InputActions.ToolHouse);
        await Frames(2);
        Vector2 spot = Screen(session, hx + 0.5f, hy + 0.5f);
        session._UnhandledInput(new InputEventMouseMotion { Position = spot });
        session._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = spot });
        session._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = spot });
        await Frames(5);
        sim.Run(1); // commands apply on the next tick; at 1x that can be a dozen frames away
        Vector2I? picked = new TerrainPicker(session.GetNode<TerrainView>("Terrain"), sim.Grid.Width, sim.Grid.Height).PickCell(camera.Camera, spot);
        Expect(
            sim.Buildings.Slots.Count == before + 1,
            $"the house tool placed a construction site (target {hx},{hy}, picked {picked}, state {session.Interaction.PlacementState}, tool {session.Interaction.ActiveTool})");
        int site = sim.Buildings.BuildingAt(sim.Grid.Index(hx, hy));
        Expect(site >= 0 && !sim.Buildings.IsComplete(site), "the site is a construction site");

        // A road beside it, dragged as a line.
        Press(InputActions.ToolRoad);
        await Frames(2);
        Vector2 roadFrom = Screen(session, hx - 6.5f, hy + 3.5f);
        Vector2 roadTo = Screen(session, hx + 6.5f, hy + 3.5f);
        session._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = roadFrom });
        session._UnhandledInput(new InputEventMouseMotion { Position = roadTo, ButtonMask = MouseButtonMask.Left });
        session._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = roadTo });
        Press(InputActions.Menu);
        await Frames(5);

        // A barn on the other side of the road (placed directly: same rules, already shown above).
        Sim.Data.BuildingDef barnDef = sim.Data.Building("storage_barn");
        int barn = -1;
        for (int dx = -8; dx <= 8 && barn < 0; dx++)
        {
            int bx = hx + dx;
            int by = hy + 5;
            if (sim.Buildings.CheckPlacement(barnDef, bx, by, 5, 6) == Sim.Buildings.PlacementResult.Ok)
            {
                sim.Commands.Enqueue(new Sim.PlaceBuildingCommand("storage_barn", bx, by, 5, 6));
                sim.Run(1);
                barn = sim.Buildings.BuildingAt(sim.Grid.Index(bx, by));
            }
        }

        Expect(barn >= 0, "a barn site was placed");

        // Let the village work until both are finished (or give up after 60 days).
        for (int day = 0; day < 60 && !(sim.Buildings.IsComplete(site) && sim.Buildings.IsComplete(barn)); day++)
        {
            sim.Run(sim.Data.Config.Time.TicksPerDay);
        }

        GD.Print($"TOUR|construction|house={sim.Buildings.StateOf(site)}|barn={sim.Buildings.StateOf(barn)}|road_cells={sim.Grid.RoadCellCount}|day={sim.Clock.DayOfYear}");
        Expect(sim.Buildings.IsComplete(site) && sim.Buildings.IsComplete(barn), "the house and the barn were finished");
        Expect(sim.Grid.RoadCellCount > 0, "the road was finished");
        await Frames(30);

        // Click the house: the building panel opens.
        camera.JumpTo(hx, hy + 3, 38f, 20f);
        await Frames(10);
        Vector2 onSite = Screen(session, hx + 0.5f, hy + 0.5f);
        session._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = onSite });
        Expect(session.Interaction.HasBuildingSelected, "clicking a building selects it");
        await Frames(20);
        await Shot("construcao");
        session.Interaction.ClearSelection();

        // Panels of a storage barn and of a workplace with its workers (task 7.2).
        await ShowBuildingPanel(session, barn, "painel-celeiro");
        Sim.Data.BuildingDef cutterDef = sim.Data.Building("wood_cutter");
        int cutter = -1;
        for (int dx = -14; dx <= 14 && cutter < 0; dx += 2)
        {
            if (sim.Buildings.CheckPlacement(cutterDef, hx + dx, hy - 7, cutterDef.Width, cutterDef.Height) == Sim.Buildings.PlacementResult.Ok)
            {
                cutter = sim.Buildings.Add(cutterDef, hx + dx, hy - 7, cutterDef.Width, cutterDef.Height).Slot;
            }
        }

        Expect(cutter >= 0, "a wood cutter could be placed");
        sim.Buildings.Deposit(cutter, sim.Data.Resource("log").Index, 20);
        sim.Run(sim.Data.Config.Time.TicksPerDay * 2);
        await ShowBuildingPanel(session, cutter, "painel-oficina");

        // A gatherer's hut: selecting it shows its work circle (task 7.3).
        Sim.Data.BuildingDef hutDef = sim.Data.Building("gatherers_hut");
        int hut = -1;
        for (int dx = -16; dx <= 16 && hut < 0; dx += 2)
        {
            if (sim.Buildings.CheckPlacement(hutDef, hx + dx, hy - 13, hutDef.Width, hutDef.Height) == Sim.Buildings.PlacementResult.Ok)
            {
                hut = sim.Buildings.Add(hutDef, hx + dx, hy - 13, hutDef.Width, hutDef.Height).Slot;
            }
        }

        Expect(hut >= 0, "a gatherer's hut could be placed");
        await ShowBuildingPanel(session, hut, "raio-de-trabalho", distance: 90f);

        // Phase 8: the panels of an orchard and a pasture; Phase 10: the services.
        foreach ((string id, string shot) in new[]
        {
            ("orchard", "painel-pomar"), ("pasture", "painel-pasto"), ("chapel", "painel-capela"), ("tavern", "painel-taberna"),
            ("cemetery", "painel-cemiterio"), ("hospital", "painel-hospital"), ("herbalist", "painel-ervanario"), ("well", "painel-poco"),
        })
        {
            Sim.Data.BuildingDef def = sim.Data.Building(id);
            int width = def.Resizable ? 8 : def.Width;
            int height = def.Resizable ? 8 : def.Height;
            int placed = -1;
            for (int dx = -20; dx <= 20 && placed < 0; dx += 3)
            {
                for (int dy = 8; dy <= 40 && placed < 0; dy += 3)
                {
                    if (sim.Buildings.CheckPlacement(def, hx + dx, hy + dy, width, height) == Sim.Buildings.PlacementResult.Ok)
                    {
                        placed = sim.Buildings.Add(def, hx + dx, hy + dy, width, height).Slot;
                    }
                }
            }

            Expect(placed >= 0, $"a {id} could be placed");
            sim.Run(sim.Data.Config.Time.TicksPerDay * 3);
            await ShowBuildingPanel(session, placed, shot, distance: 35f);
        }

        // Need icons: an empty house and a hungry villager (forced here, to look at them).
        foreach (Sim.Data.ResourceDef resource in sim.Data.Resources)
        {
            sim.Buildings.Withdraw(site, resource.Index, sim.Buildings.AmountOf(site, resource.Index));
        }

        sim.Villagers.Store.Fullness[0] = sim.Data.Config.Needs.HungryAt / 4;
        Vector3 hungry = session.VillagerView.PositionOf(0);
        camera.JumpTo((hungry.X + hx) / 2f, (hungry.Z + hy) / 2f, 45f, 20f);
        await Frames(40);
        await Shot("necessidades");

        // Deer: look at the first herd for a moment.
        if (sim.Deer.HerdCount > 0)
        {
            int herd = sim.Deer.HerdCenter(0);
            camera.JumpTo(herd % sim.Grid.Width, herd / sim.Grid.Width, 22f, 20f);
            await Frames(90);
            await Shot("veados");
        }

        // A field: placed with the tool's command, its crop shown half grown and then ripe.
        Sim.Data.BuildingDef fieldDef = sim.Data.Building("crop_field");
        int field = -1;
        for (int r = 6; r < 40 && field < 0; r++)
        {
            int fx = hx + r;
            int fy = hy;
            if (sim.Buildings.CheckPlacement(fieldDef, fx, fy, 8, 7) == Sim.Buildings.PlacementResult.Ok)
            {
                field = sim.Buildings.Add(fieldDef, fx, fy, 8, 7).Slot;
                Sim.DevScenarios.ShowCrop(sim, field, Sim.Buildings.CropStage.Growing, 50, 0);
                camera.JumpTo(fx + 4, fy + 3, 28f, 20f);
            }
        }

        Expect(field >= 0, "a field could be placed");
        await Frames(30);
        Vector2 onField = camera.Camera.UnprojectPosition(new Vector3(sim.Buildings.FieldCell(field, 20) % sim.Grid.Width + 0.5f, 0.2f, sim.Buildings.FieldCell(field, 20) / sim.Grid.Width + 0.5f));
        session._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = onField });
        await Frames(20);
        await Shot("campo-a-crescer");
        Sim.DevScenarios.ShowCrop(sim, field, Sim.Buildings.CropStage.Ripe, 100, 20);
        await Frames(30);
        await Shot("campo-maduro");

        // Worn-out soil: the line in the panel and the yearly warning (task 18.3).
        for (int number = 0; number < sim.Buildings.Area(field); number++)
        {
            sim.Grid.SetFertility(sim.Buildings.FieldCell(field, number), 20);
        }

        Sim.Farming.FarmingSystem.WarnAboutSoil(sim.Buildings, sim.Grid, sim.Data.Config.Farming, sim.Clock.Tick, sim.Events);
        await Frames(30);
        await Shot("campo-gasto");

        // Automatic fallow (task 20.3): ticked in the panel, the worn field rests by itself.
        sim.Commands.Enqueue(new Sim.SetAutoFallowCommand(field, sim.Buildings.Slots.IdOf(field).Generation, true));
        sim.Tick();
        Sim.Farming.FarmingSystem.RestFieldsByThemselves(sim.Buildings, sim.Grid, sim.Data.Config.Farming);
        await Frames(30);
        Expect(sim.Buildings.IsAutoFallow(field) && sim.Buildings.IsFallow(field), "a worn field set to rest by itself is left fallow");
        await Shot("campo-pousio-auto");
        session.Interaction.ClearSelection();

        // Saved and loaded, the finished village is still there.
        using var stream = new MemoryStream();
        Sim.SaveGame.Save(sim, stream);
        stream.Position = 0;
        Sim.Simulation reloaded = Sim.SaveGame.Load(stream, sim.Data);
        Expect(reloaded.ComputeStateHash() == sim.ComputeStateHash(), "the saved village loads identically");
        Expect(reloaded.Buildings.IsComplete(site) && reloaded.Buildings.IsComplete(barn), "the loaded village keeps its buildings");
        GD.Print("TOUR|construction|ok");
    }

    /// <summary>
    /// A trading post with a merchant moored and goods in store (task 11.4): its
    /// panel, then the trade window through its own button, in each of its three
    /// tabs, with a barter made from the window. The post is placed directly (the
    /// tour's map has no big river).
    /// </summary>
    private async Task CheckTrade(GameSession session)
    {
        Sim.Simulation sim = session.Simulation;
        CameraRig camera = session.Camera;
        Sim.Data.BuildingDef postDef = sim.Data.Building("trading_post");
        Sim.Data.BuildingDef pile = sim.Data.Building(Sim.Data.GameData.StockpileId);
        (int px, int py) = (-1, -1);
        for (int r = 3; r < 40 && px < 0; r++)
        {
            for (int dy = -r; dy <= r && px < 0; dy++)
            {
                for (int dx = -r; dx <= r && px < 0; dx++)
                {
                    if (sim.Buildings.CheckPlacement(pile, sim.StartX + dx, sim.StartY + dy, postDef.Width, postDef.Height) == Sim.Buildings.PlacementResult.Ok)
                    {
                        (px, py) = (sim.StartX + dx, sim.StartY + dy);
                    }
                }
            }
        }

        Expect(px >= 0, "a spot for a trading post exists");
        int post = sim.Buildings.Add(postDef, px, py, postDef.Width, postDef.Height).Slot;
        int generation = sim.Buildings.Slots.IdOf(post).Generation;
        Sim.DevScenarios.MoorMerchant(sim, post, "general");
        int log = sim.Data.Resource("log").Index;
        int tool = sim.Data.Resource("tool").Index;
        sim.Buildings.Deposit(post, log, 40);
        sim.Buildings.Deposit(post, sim.Data.Resource("stone").Index, 12);
        sim.Buildings.Deposit(post, sim.Data.Resource("wheat").Index, 30);
        sim.Buildings.Deposit(post, tool, 6);
        sim.Commands.Enqueue(new Sim.SetTradeTargetCommand(post, generation, log, 30));
        sim.Commands.Enqueue(new Sim.PlaceOrderCommand(post, generation, Sim.Trade.OfferKind.Goods, tool, 6));
        sim.Run(1);
        Expect(sim.Trade.MerchantAt(post) >= 0, "a merchant is moored at the post");
        Expect(sim.Trade.TargetOf(post, log) == 30, "a stock target is set by its command");
        Expect(sim.Trade.OrderAt(post).Amount == 6, "an order is placed by its command");

        // The post selected: its panel shows the merchant and the order.
        (int x, int y, int w, int h) = sim.Buildings.RectOf(post);
        camera.JumpTo(x + (w / 2f), y + (h / 2f) + 3, 35f, 20f);
        await Frames(10);
        session._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = Screen(session, x + (w / 2f), y + (h / 2f)) });
        Expect(session.Interaction.HasBuildingSelected, "clicking the trading post selects it");
        await Frames(20);
        await Shot("painel-posto-comercio");

        // Its trade button opens the window on the stock tab.
        Button? open = FindButton(session, UI.Texts.PanelTrade) ?? throw new InvalidOperationException("The trading post panel has no trade button.");
        open.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(20);
        Expect(session.TradeVisible, "the trade button opens the trade window");
        await Shot("comercio-armazem");

        // Barter: one of the merchant's goods for logs; the trade button is enabled only for a fair barter.
        UI.TradePanel trade = session.TradeWindow;
        trade.Tab = 1;
        int line = -1;
        for (int l = 0; l < Sim.Trade.TradeSystem.MaxOffers && line < 0; l++)
        {
            line = sim.Trade.OfferKindOf(post, l) == Sim.Trade.OfferKind.Goods ? l : -1;
        }

        Expect(line >= 0, "the merchant offers goods");
        trade.TakeSpin(line).Value = 1;
        trade.GiveSpin(log).Value = 20;
        await Frames(20);
        Button? exchange = FindButton(session, UI.Texts.TradeTrade) ?? throw new InvalidOperationException("The trade window has no trade button.");
        Expect(!exchange.Disabled, "a fair barter can be made");
        await Shot("comercio-troca");
        int logsBefore = sim.Buildings.AmountOf(post, log);
        exchange.EmitSignal(BaseButton.SignalName.Pressed);
        sim.Run(1);
        Expect(sim.Buildings.AmountOf(post, log) == logsBefore - 20, "the barter gave the logs to the merchant");
        await Frames(20);
        await Shot("comercio-troca-feita");

        // Order: the order waiting for the next visit.
        trade.Tab = 2;
        await Frames(20);
        await Shot("comercio-encomenda");

        FindButton(session, UI.Texts.TradeClose)?.EmitSignal(BaseButton.SignalName.Pressed);
        Expect(!session.TradeVisible, "close hides the trade window");
        session.Interaction.ClearSelection();
        GD.Print("TOUR|trade|ok");
    }

    /// <summary>
    /// The school and the town hall (tasks 12.1 to 12.4): the school panel and a pupil at school; the
    /// town hall window on each tab, a range of years, and the nomads waiting at its door taken in.
    /// </summary>
    private async Task CheckTownHall(GameSession session)
    {
        Sim.Simulation sim = session.Simulation;
        CameraRig camera = session.Camera;
        (int school, int hall) = Sim.DevScenarios.AddSchoolAndTownHall(sim);
        Expect(school >= 0 && hall >= 0, "a school and a town hall fit near the start");

        // A teacher comes, the pupils go to lessons, and within a few months a group of nomads waits at the door.
        int day = sim.Data.Config.Time.TicksPerDay;
        for (int d = 0; d < 400 && sim.Nomads.Waiting == 0; d++)
        {
            sim.Run(day);
        }

        Expect(sim.Villagers.IsStaffed(school), "a teacher works at the school");
        Expect(sim.Villagers.PupilsAt(school) > 0, "pupils go to the school");
        Expect(sim.Nomads.Waiting > 0, "a group of nomads waits at the town hall door");

        await ShowBuildingPanel(session, school, "painel-escola", distance: 35f);
        // A pupil at lessons is inside the school, so it is selected directly rather than clicked.
        int pupil = -1;
        for (int p = 0; p < sim.Villagers.Store.Slots.HighWater && pupil < 0; p++)
        {
            pupil = sim.Villagers.Store.Slots.IsAlive(p) && sim.Villagers.IsPupil(p) ? p : -1;
        }

        Expect(pupil >= 0, "a pupil has a place at the school");
        session.Interaction.SelectVillager(pupil);
        Expect(session.Interaction.HasVillagerSelected && session.Interaction.SelectedVillager.Slot == pupil, "a pupil can be selected");
        await Frames(20);
        await Shot("aldeao-na-escola");
        session.Interaction.ClearSelection();

        // The town hall's panel, and its button opens the window on the charts.
        await ShowBuildingPanel(session, hall, "painel-camara", distance: 40f);
        Button? open = FindButton(session, UI.Texts.PanelTownHall) ?? throw new InvalidOperationException("The town hall panel has no button.");
        open.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(20);
        Expect(session.TownHallVisible, "the town hall button opens the town hall window");
        UI.TownHallPanel hallWindow = session.TownHallWindow;
        await Shot("camara-graficos");

        // A range of one year; the charts show only the last twelve months.
        Button? oneYear = FindButton(session, UI.Texts.RangeYears(1)) ?? throw new InvalidOperationException("The town hall has no one-year range button.");
        oneYear.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(20);
        Expect(hallWindow.Years == 1, "the range button shows one year");
        await Shot("camara-graficos-um-ano");

        hallWindow.Tab = 1;
        await Frames(20);
        await Shot("camara-inventario");
        hallWindow.Tab = 2;
        await Frames(20);
        await Shot("camara-familias");

        // The nomads: the group waiting, and taking it in joins it to the village.
        hallWindow.Tab = 3;
        await Frames(20);
        await Shot("camara-nomadas");
        int waiting = sim.Nomads.Waiting;
        int villagers = sim.Villagers.Store.Slots.Count;
        hallWindow.AcceptButton.EmitSignal(BaseButton.SignalName.Pressed);
        sim.Run(1);
        Expect(sim.Nomads.Waiting == 0 && sim.Villagers.Store.Slots.Count == villagers + waiting, "accepting the nomads joins them to the village");
        await Frames(20);
        await Shot("camara-nomadas-aceites");

        FindButton(session, UI.Texts.TownHallClose)?.EmitSignal(BaseButton.SignalName.Pressed);
        Expect(!session.TownHallVisible, "close hides the town hall window");
        session.Interaction.ClearSelection();
        GD.Print("TOUR|town-hall|ok");
    }

    /// <summary>The first visible button with this text under a node, as a player would find it.</summary>
    private static Button? FindButton(Node node, string text)
    {
        foreach (Node child in node.GetChildren())
        {
            if (child is Button button && button.Text == text && button.IsVisibleInTree())
            {
                return button;
            }

            if (FindButton(child, text) is { } deeper)
            {
                return deeper;
            }
        }

        return null;
    }

    /// <summary>Clicks the middle of a building and photographs its panel.</summary>
    private async Task ShowBuildingPanel(GameSession session, int building, string shot, float distance = 30f)
    {
        Sim.Simulation sim = session.Simulation;
        (int x, int y, int w, int h) = sim.Buildings.RectOf(building);
        session.Camera.JumpTo(x + (w / 2f), y + (h / 2f) + 3, distance, 20f);
        await Frames(10);

        // The middle first. Whatever stands in front takes the click (someone passing by, the crown
        // of a tree), as it does for the player: then around it, where the building itself shows.
        if (VisiblePoint(session, building, Screen(session, x + (w / 2f), y + (h / 2f))) is { } on)
        {
            session._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = on });
        }

        Expect(session.Interaction.HasBuildingSelected, $"clicking selects building {building} ({sim.Buildings.DefOf(building).Id}, hovering {session.Interaction.Hovered})");
        await Frames(20);
        await Shot(shot);
        session.Interaction.ClearSelection();
    }

    /// <summary>The options screen: every tab photographed, and a key rebound and reset (task 7.4).</summary>
    private async Task CheckOptions()
    {
        _app.ShowOptions(fromGame: false);
        await Frames(5);
        TabContainer tabs = FindChild<TabContainer>(GetTree().Root) ?? throw new InvalidOperationException("No options tabs.");
        string[] names = ["opcoes-graficos", "opcoes-som", "opcoes-teclas"];
        for (int tab = 0; tab < names.Length; tab++)
        {
            tabs.CurrentTab = tab;
            await Frames(3);
            await Shot(names[tab]);
        }

        GameSettings.Current.Bind(InputActions.ToggleGrid, Key.Y);
        Expect(HelpPanelKeys(InputActions.ToggleGrid) == "Y", "the grid key was rebound to Y");
        GameSettings.Current.Bind(InputActions.ToggleGrid, Key.J);
        Expect(HelpPanelKeys(InputActions.ToggleProfessions) == "—", "a key taken by another action leaves it");
        GameSettings.Current.ResetKeys();
        Expect(HelpPanelKeys(InputActions.ToggleGrid) == "G" && HelpPanelKeys(InputActions.ToggleProfessions) == "J", "reset restores the default keys");

        // Saved and read back from disk: quality, a volume and a key survive.
        GameSettings.Current.Quality = GraphicsQuality.Low;
        GameSettings.Current.Volumes[(int)Audio.AudioBus.Effects] = 0.35f;
        GameSettings.Current.Bind(InputActions.ToggleGrid, Key.Y);
        GameSettings.Current.Save();
        GameSettings.Current.ResetKeys();
        GameSettings.Load(GetViewport());
        Expect(GameSettings.Current.Quality == GraphicsQuality.Low, "the quality was saved");
        Expect(Mathf.Abs(GameSettings.Current.Volumes[(int)Audio.AudioBus.Effects] - 0.35f) < 0.01f, "the volume was saved");
        Expect(HelpPanelKeys(InputActions.ToggleGrid) == "Y", "the key was saved");
        Expect(Mathf.IsEqualApprox(GetViewport().Scaling3DScale, 0.75f), "low quality draws the 3D at 75%");
        GameSettings.Current.ResetKeys();
        GameSettings.Current.Quality = GraphicsQuality.High;
        GameSettings.Current.Volumes[(int)Audio.AudioBus.Effects] = 0.8f;
        GameSettings.Current.Apply(GetViewport());
        GameSettings.Current.Save();
        _app.ShowMainMenu();
        await Frames(3);
        GD.Print("TOUR|options|ok");

        static string HelpPanelKeys(string action) => UI.HelpPanel.KeysOf(action);
    }

    /// <summary>
    /// Disasters (task 13.4): a house set alight with trees beside it, a tornado crossing the map north of
    /// the village, and blight in a field with a sick pasture. Each is photographed on the map and in its
    /// building panel, and the fire is followed until it burns down or is put out.
    /// </summary>
    private async Task CheckDisasters(GameSession session)
    {
        Sim.Simulation sim = session.Simulation;
        CameraRig camera = session.Camera;
        Expect(sim.Params.Disasters, "this game was started with disasters");

        int house = Sim.DevScenarios.StartFire(sim);
        Expect(house >= 0 && sim.Fire.IsBurning(house), "a house catches fire");
        (int x, int y, int w, int h) = sim.Buildings.RectOf(house);
        sim.Run(120);
        Expect(sim.Fire.IsBurning(house), "the fire is still burning a few seconds later");
        camera.JumpTo(x + (w / 2f), y + (h / 2f), 26f, 20f);
        await Frames(20);
        await Shot("desastres-fogo");

        (int tornadoX, int tornadoY) = Sim.DevScenarios.StartTornado(sim);
        Expect(tornadoX >= 0 && sim.Tornado.Active, "a tornado crosses the map");
        sim.Run(60);
        camera.JumpTo(tornadoX + 8f, tornadoY + 2f, 42f, 20f);
        await Frames(20);
        await Shot("desastres-tornado");

        (int field, int pasture) = Sim.DevScenarios.StartBlight(sim);
        Expect(field >= 0 && sim.Blight.IsBlighted(field), "a field is struck by blight");
        Expect(pasture >= 0 && sim.Blight.IsSick(pasture), "a pasture's animals fall sick");
        await ShowBuildingPanel(session, field, "desastres-praga", distance: 30f);
        await ShowBuildingPanel(session, pasture, "desastres-doentes", distance: 30f);

        // The fire goes on until the house burns down or the villagers put it out.
        for (int step = 0; step < 40 && sim.Fire.IsBurning(house); step++)
        {
            sim.Run(200);
        }

        Expect(!sim.Fire.IsBurning(house), "the fire ends (burnt down or put out)");
        camera.JumpTo(x + (w / 2f), y + (h / 2f), 26f, 20f);
        await Frames(20);
        await Shot("desastres-ruinas");
        GD.Print("TOUR|disasters|ok");
    }

    /// <summary>Task 21.1: the limits window opens, a press sets a limit just above the stock, Escape closes it.</summary>
    private async Task CheckLimits(GameSession session)
    {
        Sim.Simulation sim = session.Simulation;
        int tools = Array.FindIndex(sim.Data.Config.Limits, l => l.Id == "tool");
        session.ToggleLimits();
        await Frames(10);
        Expect(session.LimitsWindow.Visible, "the limits window opens");
        session.LimitsWindow.Change(tools, 1);
        session.Runner.SetSpeedIndex(1);
        await Frames(30);
        Expect(sim.Limits.LimitOf(tools) > sim.Limits.StoredOf(tools), "a first press sets a limit above the stock");
        await Shot("limites");
        session.ToggleLimits();
        await Frames(5);
        Expect(!session.LimitsWindow.Visible, "the limits window closes");
        GD.Print("TOUR|limits|ok");
    }

    /// <summary>
    /// What stands still says so (task 24): icons over the buildings, the reason in the panel, the
    /// option that hides the icons, and the forester among the professions.
    /// </summary>
    private async Task CheckStandstill(GameSession session)
    {
        Sim.Simulation sim = session.Simulation;
        session.Runner.SetSpeedIndex(0);
        (int off, int paused, int smithy) = Sim.DevScenarios.AddStoppedBuildings(sim);
        Expect(off >= 0 && paused >= 0 && smithy >= 0, "there is room for three buildings by the village");
        sim.Run(sim.Data.Config.Time.TicksPerDay);
        (int x, int y, _, _) = sim.Buildings.RectOf(paused);
        session.Camera.JumpTo(x + 2, y + 3, 45f, 0f);
        await Frames(40);
        Expect(session.NeedIcons.Shown >= 2, $"icons show over what stands still ({session.NeedIcons.Shown})");
        await Shot("parados");
        StatusIconAtlas.Preview().SavePng(Path.Combine(_outputDirectory, "tour-icones.png"));

        foreach ((int building, string name, Sim.Villagers.StopReason expected) in new[]
        {
            (off, "painel-desligado", Sim.Villagers.StopReason.TurnedOff),
            (paused, "painel-pausa", Sim.Villagers.StopReason.Paused),
            (smithy, "painel-sem-materiais", Sim.Villagers.StopReason.NoInputs),
        })
        {
            (int bx, int by, int width, int height) = sim.Buildings.RectOf(building);
            session.Camera.JumpTo(bx + (width / 2f), by + (height / 2f) + 3, 34f, 0f);
            await Frames(10);
            Vector2 on = Screen(session, bx + (width / 2f), by + (height / 2f));
            session._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = on });
            await Frames(20);
            Expect(session.Interaction.HasBuildingSelected, $"the building is selected ({name})");
            Sim.Villagers.BuildingStop stop = sim.Villagers.StopOf(building, sim.Villagers.WorkersAt(building));
            GD.Print($"TOUR|standstill|{name}|{stop.Reason}");
            Expect(stop.Reason == expected, $"the building stands still for the expected reason ({name}: {stop.Reason})");
            await Shot(name);
            session.Interaction.ClearSelection();
            await Frames(5);
        }

        IconSize chosen = GameSettings.Current.Icons;
        GameSettings.Current.Icons = IconSize.Hidden;
        await Frames(30);
        Expect(session.NeedIcons.Shown == 0, "the option hides the icons");
        GameSettings.Current.Icons = chosen;
        await Frames(30);
        Expect(session.NeedIcons.Shown > 0, "and brings them back");
        GD.Print("TOUR|standstill|ok");
    }

    /// <summary>A worn house (task 32.6) says so in its panel and carries the repair icon over its roof.</summary>
    private async Task CheckWear(GameSession session)
    {
        Sim.Simulation sim = session.Simulation;
        int house = -1;
        for (int b = 0; b < sim.Buildings.Slots.HighWater && house < 0; b++)
        {
            house = sim.Buildings.Slots.IsAlive(b) && sim.Buildings.IsComplete(b) && sim.Buildings.IsHouse(b) && sim.Buildings.DefOf(b).WearPerYear > 0 ? b : -1;
        }

        Expect(house >= 0, "the village has a house that can wear");
        Sim.DevScenarios.WearOut(sim, house, 35);
        await ShowBuildingPanel(session, house, "painel-casa-gasta", distance: 30f);
        Expect(sim.Buildings.ConditionPercent(house) <= 35, "the house is worn");
        session.Interaction.ClearSelection();
        await Frames(20);
        await Shot("casa-gasta-icone");
        Sim.DevScenarios.WearOut(sim, house, 100);
        GD.Print("TOUR|wear|ok");
    }

    /// <summary>A household leaving the village (task 32.4) is announced as a notice, alone or with the family.</summary>
    private async Task CheckEmigrationNotice(GameSession session)
    {
        Sim.Simulation sim = session.Simulation;
        int slot = Enumerable.Range(0, sim.Villagers.Store.Slots.HighWater).First(s => sim.Villagers.Store.Slots.IsAlive(s));
        Sim.DevScenarios.AnnounceDeparture(sim, slot, 4);
        await Frames(15);
        await Shot("emigracao-aviso");
        Sim.DevScenarios.AnnounceDeparture(sim, slot, 1);
        await Frames(15);
        GD.Print("TOUR|emigration|ok");
    }

    /// <summary>
    /// The end of the game (task 32.1): when the last villager dies the game pauses on the end screen, which says
    /// why and what the village leaves behind; the profile keeps the score; "keep watching" closes it.
    /// </summary>
    private async Task CheckEndScreen(GameSession session)
    {
        Sim.Simulation sim = session.Simulation;
        Expect(!sim.End.Ended && !session.Hud.EndScreenOpen, "the village is alive and there is no end screen");
        Sim.DevScenarios.LoseVillage(sim);
        await Frames(20);
        Expect(sim.End.Ended, "with nobody left the village is lost");
        Expect(session.Hud.EndScreenOpen && session.Runner.Paused, "the end screen opens and the game pauses");
        await Shot("fim-do-jogo");
        Expect(GameSettings.Current.BestScore(sim.Params.DifficultyId, sim.Params.ClimateId) == sim.End.Legacy.Total, "the profile keeps the score");

        await ClickText(UI.Texts.EndKeepWatching);
        await Frames(5);
        Expect(!session.Hud.EndScreenOpen, "keep watching closes the end screen");
        GD.Print("TOUR|end|ok");
    }

    /// <summary>
    /// The achievements (task 14.3): C opens the window, which marks a goal won in an earlier game; twenty wells
    /// win Firefighter at once, the notice shows, and the profile keeps the win.
    /// </summary>
    private async Task CheckAchievements(GameSession session)
    {
        Sim.Simulation sim = session.Simulation;

        // A win from an earlier game, as the player's profile remembers it (this tour's own settings file).
        GameSettings.Current.RecordAchievement("settlement");
        Press(InputActions.ToggleAchievements);
        await Frames(10);
        Expect(session.AchievementsVisible, "C opens the achievements");
        await Shot("conquistas");
        Press(InputActions.ToggleAchievements);
        await Frames(5);
        Expect(!session.AchievementsVisible, "C closes the achievements");

        int firefighter = -1;
        for (int i = 0; i < sim.Achievements.Count; i++)
        {
            firefighter = sim.Achievements.Def(i).Id == "firefighter" ? i : firefighter;
        }

        Expect(firefighter >= 0 && !sim.Achievements.IsWon(firefighter), "Firefighter is not won yet");
        Expect(Sim.DevScenarios.WinFirefighter(sim) == 20, "twenty wells are built");
        Expect(sim.Achievements.IsWon(firefighter), "twenty wells win Firefighter");
        await Frames(15);
        await Shot("conquista-aviso");

        Press(InputActions.ToggleAchievements);
        await Frames(10);
        await Shot("conquistas-ganha");
        Press(InputActions.ToggleAchievements);
        await Frames(5);
        Expect(GameSettings.Current.WonAchievements.Contains("firefighter"), "the profile keeps the win");
        GD.Print("TOUR|achievements|ok");
    }

    /// <summary>
    /// Sound reaches the mixer (task 7.8): the ambience bus plays, and the work
    /// bus peaks when the camera is next to someone working. Work comes and goes
    /// (a trip to storage, a meal, a quiet winter day), so the check has a few
    /// tries: each waits for someone at work, takes the camera there and listens.
    /// </summary>
    private async Task CheckSound(GameSession session)
    {
        Sim.Simulation sim = session.Simulation;
        session.Runner.SetSpeedIndex(1);
        float ambience = -200f;
        float effects = -200f;
        int ambienceBus = AudioServer.GetBusIndex(Audio.GameAudio.BusName(Audio.AudioBus.Ambience));
        int effectsBus = AudioServer.GetBusIndex(Audio.GameAudio.BusName(Audio.AudioBus.Effects));
        int heard = -1;
        for (int attempt = 0; attempt < 6 && effects <= -60f; attempt++)
        {
            int worker = -1;
            for (int wait = 0; wait < 10 && worker < 0; wait++)
            {
                worker = SomeoneAtWork(sim);
                if (worker < 0)
                {
                    await Frames(30);
                }
            }

            if (worker < 0)
            {
                continue;
            }

            Vector3 at = session.VillagerView.PositionOf(worker);
            session.Camera.JumpTo(at.X, at.Z, 20f, 20f);
            for (int frame = 0; frame < 120; frame++)
            {
                await NextFrame();
                ambience = Math.Max(ambience, AudioServer.GetBusPeakVolumeLeftDb(ambienceBus, 0));
                effects = Math.Max(effects, AudioServer.GetBusPeakVolumeLeftDb(effectsBus, 0));
            }

            heard = attempt;
        }

        GD.Print($"TOUR|sound|driver={AudioServer.GetDriverName()}|ambience_db={ambience:F0}|effects_db={effects:F0}|try={heard}");
        Expect(heard >= 0, "someone is working");
        Expect(ambience > -60f, "the ambience is audible");
        Expect(effects > -60f, "work near the camera is audible");
        session.Runner.SetSpeedIndex(0);
    }

    /// <summary>
    /// The machine the tour runs on, printed for the Windows test report (issue #1):
    /// operating system, rendering and audio drivers, graphics adapter and display
    /// size and scale. Then the symbols and accented letters the interface shows are
    /// checked against the fonts, and full screen is switched on and off. Sound, the
    /// camera and saving are checked elsewhere in the tour; what a person still has
    /// to confirm by ear and eye is listed in docs/10-windows.md.
    /// </summary>
    private async Task CheckPlatform()
    {
        Vector2I window = DisplayServer.WindowGetSize();
        Vector2I screen = DisplayServer.ScreenGetSize();
        GD.Print($"TOUR|platform|os={System.Runtime.InteropServices.RuntimeInformation.OSDescription}|arch={System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}|godot={Engine.GetVersionInfo()["string"]}|display_server={DisplayServer.GetName()}|driver={RenderingServer.GetCurrentRenderingDriverName()}|adapter={RenderingServer.GetVideoAdapterName()}|audio={AudioServer.GetDriverName()}|window={window.X}x{window.Y}|screen={screen.X}x{screen.Y}|scale={DisplayServer.ScreenGetScale():F2}");

        // Every symbol the interface draws (docs/10-windows.md) and the accented letters of both languages.
        const string symbols = "▶◀‖✓◆○↑↓−";
        const string accented = "àáâãçéêíóôõúÀÁÂÃÇÉÊÍÓÔÕÚ«»·°×…—•µ";
        string Missing(Font font, string text) => string.Concat(text.Where(c => !font.HasChar(c)));
        string bodyMissing = Missing(UI.GameTheme.BodyFont, symbols + accented);
        string headingMissing = Missing(UI.GameTheme.HeadingFont, accented);
        GD.Print($"TOUR|fonts|body_missing={bodyMissing}|heading_missing={headingMissing}");
        Expect(bodyMissing.Length == 0, $"the body font is missing glyphs: {bodyMissing}");
        Expect(headingMissing.Length == 0, $"the heading font is missing letters: {headingMissing}");

        if (DisplayServer.GetName() == "headless")
        {
            GD.Print("TOUR|fullscreen|skipped");
            return;
        }

        // Full screen on and back, through the same settings the options checkbox uses.
        bool wasFullscreen = GameSettings.Current.Fullscreen;
        DisplayServer.WindowMode beforeMode = DisplayServer.WindowGetMode();
        await SetFullscreen(true);
        await SetFullscreen(false);
        GameSettings.Current.Fullscreen = wasFullscreen;
        GameSettings.Current.Apply(GetViewport());
        if (beforeMode == DisplayServer.WindowMode.Maximized)
        {
            DisplayServer.WindowSetMode(DisplayServer.WindowMode.Maximized);
        }

        GD.Print("TOUR|fullscreen|ok");
        return;

        async Task SetFullscreen(bool on)
        {
            GameSettings.Current.Fullscreen = on;
            GameSettings.Current.Apply(GetViewport());
            await Frames(5);
            bool isFullscreen = DisplayServer.WindowGetMode() is DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen;
            Expect(isFullscreen == on, on ? "full screen switches on" : "full screen switches off");
        }
    }

    private static int SomeoneAtWork(Sim.Simulation sim)
    {
        for (int slot = 0; slot < sim.Villagers.Store.Slots.HighWater; slot++)
        {
            if (sim.Villagers.Store.Slots.IsAlive(slot) && WorkMotions.Of(sim, slot) != WorkMotion.None)
            {
                return slot;
            }
        }

        return -1;
    }

    private static T? FindChild<T>(Node node)
        where T : Node
    {
        foreach (Node child in node.GetChildren())
        {
            if (child is T found)
            {
                return found;
            }

            if (FindChild<T>(child) is { } deeper)
            {
                return deeper;
            }
        }

        return null;
    }

    private static Vector2 Screen(GameSession session, float x, float z) =>
        session.Camera.Camera.UnprojectPosition(new Vector3(x, session.Simulation.Grid.Elevation[session.Simulation.Grid.Index((int)x, (int)z)], z));

    private static Vector2 Flat(Vector3 v) => new(v.X, v.Z);

    private static void Expect(bool condition, string what)
    {
        if (!condition)
        {
            throw new InvalidOperationException($"Camera check failed: {what}.");
        }
    }

    private static void Press(string action)
    {
        var press = new InputEventAction { Action = action, Pressed = true };
        Input.ParseInputEvent(press);
        Input.ParseInputEvent(new InputEventAction { Action = action, Pressed = false });
    }

    private void Click(GameSession session, Vector2 relative)
    {
        Vector2 size = GetViewport().GetVisibleRect().Size;
        var click = new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = size * relative };
        session._UnhandledInput(click);
    }

    private SignalAwaiter NextFrame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    private async Task Frames(int count)
    {
        for (int i = 0; i < count; i++)
        {
            await NextFrame();
        }
    }

    private async Task Shot(string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        DirAccess.MakeDirRecursiveAbsolute(_outputDirectory);
        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_outputDirectory, $"tour-{name}.png"));
        GD.Print($"TOUR|shot|{name}");
        await AuditMouse(name);
    }
}

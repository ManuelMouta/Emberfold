using Godot;

namespace Banished2.Game;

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

            _app.ShowNewGame();
            await Frames(5);
            await Shot("menu-novo-jogo");

            _app.StartNewGame(new Sim.NewGameParams(new Sim.World.MapGenParams(777), "harsh", "hard", "Vale da Prova"));
            await Frames(30);
            GameSession session = _app.Session ?? throw new InvalidOperationException("The game did not start.");
            await CheckCamera(session);
            session.Runner.SetSpeedIndex(4);
            await Frames(60);
            Press(InputActions.ToggleDebug);
            Click(session, new Vector2(0.55f, 0.6f));
            await Frames(10);
            await Shot("jogo-depuracao");

            session.Save(TourSave);
            session.FinishPendingSave();
            await Frames(2);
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

            _app.Store.Delete(TourSave);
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
    }
}

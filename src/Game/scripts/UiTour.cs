using Godot;

namespace Banished2.Game;

/// <summary>
/// Automated walk through the menus, started with <c>tools/ui-tour.sh</c>:
/// main menu, new game form, a real game start, the debug panel, saving,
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

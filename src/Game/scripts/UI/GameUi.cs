using System.Globalization;
using System.Text;
using Banished2.Sim;
using Banished2.Sim.Data;
using Banished2.Sim.Diagnostics;
using Banished2.Sim.Navigation;
using Banished2.Sim.World;
using Godot;

namespace Banished2.Game.UI;

public enum OverlayMode
{
    None = 0,
    Fertility = 1,
    Walkability = 2,
}

/// <summary>
/// Everything drawn over the map during a game: status, messages, cell
/// information, the debug panel and the pause menu. Read-only views of the
/// simulation; actions go back to <see cref="GameSession"/>.
/// </summary>
public partial class GameUi : CanvasLayer
{
    private const double RefreshSeconds = 0.2;
    private const double ToastSeconds = 2.5;

    private GameSession _session = null!;
    private Label _status = null!;
    private Label _overlay = null!;
    private PanelContainer _overlayPanel = null!;
    private Label _toast = null!;
    private PanelContainer _toastPanel = null!;
    private PanelContainer _cellPanel = null!;
    private Label _cellText = null!;
    private PanelContainer _debugPanel = null!;
    private Label _debugText = null!;
    private Control? _pauseMenu;
    private double _sinceRefresh = RefreshSeconds;
    private double _toastLeft;
    private double _simMsPeak;
    private long _lastRebuilds;
    private long _lastAllocated;
    private int _lastGen0;
    private double _sinceDebugSample;
    private string _debugRates = string.Empty;

    private Label _resources = null!;
    private Label _toolHint = null!;
    private Label _builders = null!;
    private BuildMenu _buildMenu = null!;
    private BuildingPanel _buildingPanel = null!;

    public bool PauseMenuOpen => _pauseMenu is not null;

    public bool DebugVisible => _debugPanel.Visible;

    /// <summary>"Construtores 2 [−] [+]": the first profession control (task 4.17 adds the full panel).</summary>
    private HBoxContainer BuilderControl()
    {
        _builders = Ui.Label(string.Empty, 15);
        Button less = Ui.Button("−", () => ChangeBuilders(-1), 34);
        Button more = Ui.Button("+", () => ChangeBuilders(1), 34);
        less.FocusMode = Control.FocusModeEnum.None;
        more.FocusMode = Control.FocusModeEnum.None;
        less.TooltipText = "Menos construtores";
        more.TooltipText = "Mais construtores";
        return Ui.HBox(6, _builders, less, more);
    }

    private void ChangeBuilders(int delta)
    {
        Simulation sim = _session.Simulation;
        int target = Math.Clamp(sim.Villagers.ProfessionTarget(Sim.Villagers.Profession.Builder) + delta, 0, sim.Villagers.Store.Slots.Count);
        sim.Commands.Enqueue(new SetProfessionCommand(Sim.Villagers.Profession.Builder, target));
    }

    public void Setup(GameSession session)
    {
        _session = session;
        Control root = Ui.ScreenRoot("GameUi");
        AddChild(root);

        _status = Ui.Label(string.Empty, 17);
        root.AddChild(Ui.Anchored(Ui.PassivePanel(_status), Control.LayoutPreset.TopLeft));

        _resources = Ui.Label(string.Empty, 15);
        _overlay = Ui.Label(string.Empty, GameTheme.SmallFontSize, GameTheme.Accent);
        _overlayPanel = Ui.PassivePanel(_overlay);
        _overlayPanel.Visible = false;
        VBoxContainer top = Ui.VBox(6, Ui.Panel(Ui.HBox(16, _resources, new VSeparator(), BuilderControl())), _overlayPanel);
        top.MouseFilter = Control.MouseFilterEnum.Ignore;
        root.AddChild(Ui.Anchored(top, Control.LayoutPreset.CenterTop, 12));

        _toast = Ui.Label(string.Empty, GameTheme.FontSize, GameTheme.Text, HorizontalAlignment.Center);
        _toastPanel = Ui.PassivePanel(_toast);
        _toastPanel.Visible = false;
        root.AddChild(Ui.Anchored(_toastPanel, Control.LayoutPreset.CenterBottom, 120));

        _toolHint = Ui.Label(string.Empty, GameTheme.SmallFontSize, GameTheme.Accent, HorizontalAlignment.Center);
        _buildMenu = new BuildMenu(session.Simulation, session.Interaction);
        VBoxContainer toolbar = Ui.VBox(6, _toolHint, _buildMenu.Root);
        toolbar.MouseFilter = Control.MouseFilterEnum.Ignore;
        root.AddChild(Ui.Anchored(toolbar, Control.LayoutPreset.CenterBottom, 12));

        Label help = Ui.Label(
            "WASD mover · botão direito arrastar · Q/E rodar · scroll zoom\nEspaço pausa · 1-4 velocidade · O sobreposição · G grelha\nP pilha · H casa · N estrada · T rodar · F seguir\nF3 depuração · F5/F9 gravar/carregar · Esc menu",
            12,
            GameTheme.TextDim);
        root.AddChild(Ui.Anchored(Ui.PassivePanel(help), Control.LayoutPreset.BottomLeft));

        _cellText = Ui.Label(string.Empty, 14);
        _cellPanel = Ui.PassivePanel(_cellText);
        _cellPanel.Visible = false;
        _buildingPanel = new BuildingPanel(session.Simulation);
        VBoxContainer right = Ui.VBox(8, _cellPanel, _buildingPanel.Root);
        right.MouseFilter = Control.MouseFilterEnum.Ignore;
        root.AddChild(Ui.Anchored(right, Control.LayoutPreset.BottomRight));

        _debugText = Ui.Label(string.Empty, 12);
        _debugPanel = Ui.PassivePanel(_debugText);
        _debugPanel.Visible = false;
        root.AddChild(Ui.Anchored(_debugPanel, Control.LayoutPreset.TopRight));
    }

    public void ShowToast(string message)
    {
        _toast.Text = message;
        _toastPanel.Visible = true;
        _toastLeft = ToastSeconds;
    }

    public void ToggleDebug() => _debugPanel.Visible = !_debugPanel.Visible;

    public void OpenPauseMenu(Action resume, Action save, Action load, Action mainMenu, Action quit)
    {
        if (_pauseMenu is not null)
        {
            return;
        }

        Control root = Ui.ScreenRoot("PauseMenu");
        root.MouseFilter = Control.MouseFilterEnum.Stop;
        var dim = new ColorRect { Color = new Color(0, 0, 0, 0.45f) };
        dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(dim);
        VBoxContainer menu = Ui.VBox(
            10,
            Ui.Label(_session.Simulation.Params.VillageName, GameTheme.TitleFontSize, GameTheme.Accent, HorizontalAlignment.Center),
            Ui.Spacer(6),
            Ui.Button("Continuar", resume, 260),
            Ui.Button("Gravar jogo", save, 260),
            Ui.Button("Carregar jogo", load, 260),
            Ui.Button("Menu principal", mainMenu, 260),
            Ui.Button("Sair do jogo", quit, 260));
        root.AddChild(Ui.Centered(Ui.Panel(menu, GameTheme.PanelStyle(padding: 24))));
        _pauseMenu = root;
        AddChild(root);
    }

    public void ClosePauseMenu()
    {
        _pauseMenu?.QueueFree();
        _pauseMenu = null;
    }

    public override void _Process(double delta)
    {
        if (_toastLeft > 0)
        {
            _toastLeft -= delta;
            _toastPanel.Visible = _toastLeft > 0;
        }

        _simMsPeak = Math.Max(_simMsPeak, _session.Runner.LastFrameSimMs);
        _sinceDebugSample += delta;
        _sinceRefresh += delta;
        if (_sinceRefresh < RefreshSeconds)
        {
            return;
        }

        _sinceRefresh = 0;
        RefreshStatus();
        RefreshCell();
        if (_debugPanel.Visible)
        {
            RefreshDebug();
        }

        _simMsPeak = 0;
    }

    private void RefreshStatus()
    {
        Simulation sim = _session.Simulation;
        SimRunner runner = _session.Runner;
        string speed = runner.Paused ? "em pausa" : $"{runner.Speed}×";
        string throttled = runner.Throttled ? " (limitado)" : string.Empty;
        _status.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"{sim.Params.VillageName}\nAno {sim.Clock.Year} · {Texts.Month(sim.Clock.Month)} · dia {sim.Clock.DayOfMonth + 1}\n{sim.Climate.TemperatureC:F0} °C · inverno {Texts.Winter(sim.Climate.Winter)} · verão {Texts.Summer(sim.Climate.Summer)} · {speed}{throttled}");

        _overlay.Text = _session.Overlay switch
        {
            OverlayMode.Fertility => "Sobreposição: fertilidade do solo (O para mudar)",
            OverlayMode.Walkability => "Sobreposição: facilidade de passagem (O para mudar)",
            _ => string.Empty,
        };
        _overlayPanel.Visible = _overlay.Text.Length > 0;

        // Totals in all storage, food grouped as in the original's resource bar.
        GameData data = sim.Data;
        var text = new StringBuilder();
        int food = 0;
        foreach (ResourceDef resource in data.Resources)
        {
            int amount = sim.Buildings.TotalStock(resource.Index);
            if (resource.Category == ResourceCategory.Food)
            {
                food += amount;
            }
            else
            {
                text.Append(CultureInfo.InvariantCulture, $"{resource.Name} {amount}   ");
            }
        }

        text.Append(CultureInfo.InvariantCulture, $"Comida {food}   ·   {sim.Villagers.Store.Slots.Count} aldeões");
        _resources.Text = text.ToString();

        int builders = sim.Villagers.Store.CountWith(Sim.Villagers.Profession.Builder);
        _builders.Text = $"Construtores {builders}";

        _buildMenu.Refresh();
        _toolHint.Text = _buildMenu.Hint;
    }

    private void RefreshCell()
    {
        if (_session.Interaction.HasBuildingSelected)
        {
            _cellPanel.Visible = false;
            _buildingPanel.Show(_session.Interaction.SelectedBuilding);
            return;
        }

        _buildingPanel.Hide();
        if (_session.Interaction.HasVillagerSelected)
        {
            RefreshVillager();
            return;
        }

        if (_session.Interaction.SelectedCell is not { } cell)
        {
            _cellPanel.Visible = false;
            return;
        }

        WorldGrid grid = _session.Simulation.Grid;
        int index = grid.Index(cell.X, cell.Y);
        var terrain = (TerrainType)grid.Terrain[index];
        var kind = (FeatureKind)grid.Feature[index];
        byte data = grid.FeatureData[index];
        int cost = _session.Simulation.Navigation.CostAt(index);

        CultureInfo culture = CultureInfo.InvariantCulture;
        var text = new StringBuilder();
        text.Append(culture, $"Célula {cell.X}, {cell.Y}\n");
        text.Append(culture, $"Terreno: {Texts.Terrain(terrain)} · altitude {grid.Elevation[index]:F1} m\n");
        if (terrain == TerrainType.Grass)
        {
            text.Append(culture, $"Fertilidade: {grid.Fertility[index]}%\n");
        }

        text.Append(Texts.Feature(kind));
        if (Features.IsTree(kind))
        {
            text.Append(culture, $" · {Texts.TreeStage(Features.StageOf(data))} ({data * 100 / 255}% da vida)");
        }
        else if (kind == FeatureKind.BerryBush)
        {
            text.Append(culture, $" · {data} bagas");
        }
        else if (kind is FeatureKind.Stone or FeatureKind.IronOre)
        {
            text.Append(culture, $" · {data} unidades");
        }

        text.Append('\n');
        text.Append(cost == NavMap.Blocked
            ? "Intransitável"
            : string.Create(CultureInfo.InvariantCulture, $"Passagem: {NavMap.BaseCost * 100 / cost}% da velocidade normal"));

        int building = _session.Simulation.Buildings.BuildingAt(index);
        if (building >= 0)
        {
            text.Append(culture, $"\n{_session.Simulation.Buildings.DefOf(building).Name}");
        }

        if (_session.Simulation.Tasks.IsMarked(index))
        {
            text.Append("\nMarcado para recolha");
        }

        _cellText.Text = text.ToString();
        _cellPanel.Visible = true;
    }

    private void RefreshVillager()
    {
        Simulation sim = _session.Simulation;
        int slot = _session.Interaction.SelectedVillager.Slot;
        Sim.Villagers.VillagerStore store = sim.Villagers.Store;
        string activity = Texts.Activity(sim.Villagers.ActivityOf(slot));
        string carrying = store.CarryAmount[slot] > 0
            ? $"\nLeva {store.CarryAmount[slot]} × {sim.Data.Resources[store.CarryResource[slot]].Name.ToLowerInvariant()}"
            : string.Empty;
        _cellText.Text = $"{sim.Villagers.NameOf(slot)}\n{Texts.Profession(store.Profession[slot])}\n{activity}{carrying}\n(F para seguir com a câmara)";
        _cellPanel.Visible = true;
    }

    private void RefreshDebug()
    {
        if (_sinceDebugSample >= 1.0)
        {
            long rebuilds = _session.Features.RebuildCount;
            long allocated = GC.GetTotalAllocatedBytes();
            int gen0 = GC.CollectionCount(0);
            // The project uses invariant globalisation, so plain interpolation is culture-safe.
            _debugRates = $"chunks reconstruídos/s: {(rebuilds - _lastRebuilds) / _sinceDebugSample:F0}\n"
                + $"memória alocada: {(allocated - _lastAllocated) / 1024.0 / _sinceDebugSample:F0} KB/s · GC gen0: {gen0 - _lastGen0}";
            _lastRebuilds = rebuilds;
            _lastAllocated = allocated;
            _lastGen0 = gen0;
            _sinceDebugSample = 0;
        }

        Simulation sim = _session.Simulation;
        SimTimings timings = sim.Timings;
        (float leaves, float autumn, float winter, float snow, float ice) = _session.Seasons.Current;
        _debugText.Text =
            $"{Engine.GetFramesPerSecond():F0} FPS · {Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000:F2} ms process\n"
            + $"desenho: {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame):F0} chamadas · "
            + $"{Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame) / 1e6:F2} M triângulos\n"
            + $"memória vídeo: {Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / 1048576:F0} MB\n"
            + $"simulação por fotograma: {_simMsPeak:F2} ms (pico) · {_session.Runner.LastFrameTicks} ticks\n"
            + $"tick: {timings.TickAverageUs:F1} µs médio · {timings.TickPeakUs:F0} µs pico\n"
            + $"  comandos {timings.AverageUs(SimSystem.Commands):F2} · clima {timings.AverageUs(SimSystem.Climate):F2} · ecologia {timings.AverageUs(SimSystem.Ecology):F2} · aldeões {timings.AverageUs(SimSystem.Villagers):F1} µs (pico {timings.PeakUs(SimSystem.Villagers):F0})\n"
            + $"caminhos: {sim.Villagers.Paths.UsedThisTick:N0} nós no último tick · {sim.Villagers.Paths.SearchCount:N0} pesquisas · {sim.Tasks.Slots.Count:N0} tarefas\n"
            + $"{_debugRates}\n"
            + $"objetos: {_session.Features.InstanceTotal:N0} · tick {sim.Clock.Tick:N0}\n"
            + $"estação: folhas {leaves:F2} · outono {autumn:F2} · inverno {winter:F2} · neve {snow:F2} · gelo {ice:F2}";
        timings.ResetPeaks();
    }
}

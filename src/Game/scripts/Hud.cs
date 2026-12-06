using System.Globalization;
using Banished2.Sim;
using Banished2.Sim.Climate;
using Godot;

namespace Banished2.Game;

/// <summary>Minimal on-screen information for the foundations build: date, weather and performance.</summary>
public partial class Hud : CanvasLayer
{
    private const double RefreshSeconds = 0.25;

    private static readonly string[] MonthNames =
    [
        "Início da primavera", "Primavera", "Fim da primavera",
        "Início do verão", "Verão", "Fim do verão",
        "Início do outono", "Outono", "Fim do outono",
        "Início do inverno", "Inverno", "Fim do inverno",
    ];

    private Label _status = null!;
    private Label _debug = null!;
    private Simulation _simulation = null!;
    private SimRunner _runner = null!;
    private FeatureView _features = null!;
    private double _sinceRefresh = RefreshSeconds;
    private double _simMsPeak;

    public void Setup(Simulation simulation, SimRunner runner, FeatureView features)
    {
        _simulation = simulation;
        _runner = runner;
        _features = features;

        _status = AddPanel(Control.LayoutPreset.TopLeft, 18);
        _debug = AddPanel(Control.LayoutPreset.TopRight, 13);
        Label help = AddPanel(Control.LayoutPreset.BottomLeft, 13);
        help.Text = "WASD mover · Q/E rodar · scroll zoom · Espaço pausa · 1-4 velocidade";
    }

    public override void _Process(double delta)
    {
        _simMsPeak = Math.Max(_simMsPeak, _runner.LastFrameSimMs);
        _sinceRefresh += delta;
        if (_sinceRefresh < RefreshSeconds)
        {
            return;
        }

        _sinceRefresh = 0;
        CultureInfo culture = CultureInfo.InvariantCulture;
        ClimateSystem climate = _simulation.Climate;
        string speed = _runner.Paused ? "em pausa" : $"{_runner.Speed}×";

        _status.Text = string.Create(
            culture,
            $"Ano {_simulation.Clock.Year} · {MonthNames[_simulation.Clock.Month]} · dia {_simulation.Clock.DayOfMonth + 1}\n"
            + $"{climate.TemperatureC:F0} °C · neve {climate.SnowDepth * 100:F0}% · {speed}");

        _debug.Text = string.Create(
            culture,
            $"{Engine.GetFramesPerSecond():F0} FPS\n"
            + $"simulação: {_simMsPeak:F2} ms (pico){(_runner.Throttled ? " LIMITADA" : string.Empty)}\n"
            + $"objetos: {_features.InstanceTotal:N0}\n"
            + $"inverno: {WinterName(climate.Winter)} · verão: {SummerName(climate.Summer)}");
        _simMsPeak = 0;
    }

    private static string WinterName(WinterSeverity winter) => winter switch
    {
        WinterSeverity.Harsh => "rigoroso",
        WinterSeverity.Mild => "suave",
        _ => "normal",
    };

    private static string SummerName(SummerKind summer) => summer switch
    {
        SummerKind.Dry => "seco",
        SummerKind.Wet => "chuvoso",
        _ => "normal",
    };

    private Label AddPanel(Control.LayoutPreset preset, int fontSize)
    {
        var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        margin.SetAnchorsAndOffsetsPreset(preset, Control.LayoutPresetMode.Minsize, 12);
        margin.GrowHorizontal = preset is Control.LayoutPreset.TopRight
            ? Control.GrowDirection.Begin
            : Control.GrowDirection.End;
        margin.GrowVertical = preset is Control.LayoutPreset.BottomLeft
            ? Control.GrowDirection.Begin
            : Control.GrowDirection.End;

        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.08f, 0.09f, 0.08f, 0.72f),
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6,
            ContentMarginLeft = 12,
            ContentMarginRight = 12,
            ContentMarginTop = 8,
            ContentMarginBottom = 8,
        });

        var label = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", fontSize);

        panel.AddChild(label);
        margin.AddChild(panel);
        AddChild(margin);
        return label;
    }
}

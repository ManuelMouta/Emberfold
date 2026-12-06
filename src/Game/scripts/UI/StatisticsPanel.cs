using Banished2.Sim;
using Banished2.Sim.Statistics;
using Godot;

namespace Banished2.Game.UI;

/// <summary>
/// The statistics panel (task 7.1): one chart per series of the village
/// history (population, food, firewood, tools, happiness, health), a point per month. Redrawn
/// only when a new month comes in.
/// </summary>
public sealed class StatisticsPanel
{
    private static readonly (StatSeries Series, Color Color)[] Charts =
    [
        (StatSeries.Population, new Color(0.88f, 0.68f, 0.32f)),
        (StatSeries.Food, new Color(0.55f, 0.78f, 0.42f)),
        (StatSeries.Firewood, new Color(0.85f, 0.45f, 0.28f)),
        (StatSeries.Tools, new Color(0.60f, 0.70f, 0.85f)),
        (StatSeries.Happiness, new Color(0.95f, 0.82f, 0.35f)),
        (StatSeries.Health, new Color(0.88f, 0.42f, 0.48f)),
    ];

    private readonly Simulation _simulation;
    private readonly LineChart[] _charts = new LineChart[Charts.Length];
    private readonly Label[] _values = new Label[Charts.Length];
    private int _drawnCount = -1;
    private int _drawnFirst = -1;

    public StatisticsPanel(Simulation simulation, Action close)
    {
        _simulation = simulation;
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 24);
        grid.AddThemeConstantOverride("v_separation", 16);
        for (int i = 0; i < Charts.Length; i++)
        {
            (StatSeries series, Color color) = Charts[i];
            _values[i] = Ui.Label(string.Empty, GameTheme.SmallFontSize, GameTheme.TextDim);
            _charts[i] = new LineChart(simulation.Statistics, series, color) { CustomMinimumSize = new Vector2(420, 130) };
            grid.AddChild(Ui.VBox(4, Ui.HBox(12, Ui.Label(Texts.StatTitle(series), GameTheme.FontSize, color), _values[i]), _charts[i]));
        }

        Button closeButton = Ui.Button(Texts.StatisticsClose, close, 180);
        closeButton.FocusMode = Control.FocusModeEnum.None;
        closeButton.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        Root = Ui.Panel(Ui.VBox(14, Ui.Title(Texts.StatisticsTitle), grid, Ui.Label(Texts.StatisticsNote, GameTheme.SmallFontSize, GameTheme.TextDim), closeButton), GameTheme.PanelStyle(padding: 22));
        Root.Visible = false;
    }

    public PanelContainer Root { get; }

    public bool Visible => Root.Visible;

    public void Toggle()
    {
        Root.Visible = !Root.Visible;
        _drawnCount = -1;
        Refresh();
    }

    public void Hide() => Root.Visible = false;

    public void Refresh()
    {
        VillageStatistics stats = _simulation.Statistics;
        if (!Root.Visible || (stats.Count == _drawnCount && stats.FirstMonth == _drawnFirst))
        {
            return;
        }

        _drawnCount = stats.Count;
        _drawnFirst = stats.FirstMonth;
        for (int i = 0; i < Charts.Length; i++)
        {
            StatSeries series = Charts[i].Series;
            int now = stats.Count > 0 ? stats.Value(series, stats.Count - 1) : 0;
            _values[i].Text = Texts.StatValue(now, stats.Max(series));
            _charts[i].QueueRedraw();
        }
    }
}

/// <summary>A line chart of one statistics series: soft area under the line, year marks along the bottom.</summary>
public partial class LineChart : Control
{
    private const float Margin = 6f;
    private const float AxisWidth = 44f;

    private readonly VillageStatistics _stats;
    private readonly StatSeries _series;
    private readonly Color _color;

    public LineChart(VillageStatistics stats, StatSeries series, Color color)
    {
        _stats = stats;
        _series = series;
        _color = color;
    }

    // Godot needs a parameterless constructor for every script class.
    public LineChart()
    {
        _stats = new VillageStatistics();
    }

    public override void _Draw()
    {
        Font font = GetThemeDefaultFont();
        int fontSize = GameTheme.SmallFontSize - 2;
        var area = new Rect2(AxisWidth, Margin, Size.X - AxisWidth - Margin, Size.Y - (Margin * 2) - fontSize - 4);
        DrawRect(area, new Color(0f, 0f, 0f, 0.25f));

        int count = _stats.Count;
        int max = Math.Max(1, NiceCeiling(_stats.Max(_series)));
        Color grid = GameTheme.Border with { A = 0.35f };
        for (int step = 0; step <= 4; step++)
        {
            float y = area.End.Y - (area.Size.Y * step / 4f);
            DrawLine(new Vector2(area.Position.X, y), new Vector2(area.End.X, y), grid);
            DrawString(font, new Vector2(0f, y + (fontSize / 3f)), Texts.Compact(max * step / 4), HorizontalAlignment.Right, AxisWidth - 6f, fontSize, GameTheme.TextDim);
        }

        if (count == 0)
        {
            return;
        }

        // One point per month; a single month is drawn as a flat line across.
        float dx = count > 1 ? area.Size.X / (count - 1) : 0f;
        var points = new Vector2[Math.Max(2, count)];
        for (int i = 0; i < count; i++)
        {
            float v = _stats.Value(_series, i) / (float)max;
            points[i] = new Vector2(area.Position.X + (dx * i), area.End.Y - (area.Size.Y * v));
        }

        if (count == 1)
        {
            points[1] = new Vector2(area.End.X, points[0].Y);
            points[0].X = area.Position.X;
        }

        // Year marks: a tick and the year number at each January.
        int first = _stats.FirstMonth;
        int labelEvery = Math.Max(1, (int)MathF.Ceiling(count / 12f / 8f)); // at most about eight labels
        for (int i = 0; i < count; i++)
        {
            int month = first + i;
            if (month % 12 == 0 && (month / 12) % labelEvery == 0)
            {
                float x = area.Position.X + (dx * i);
                DrawLine(new Vector2(x, area.Position.Y), new Vector2(x, area.End.Y), grid);
                DrawString(font, new Vector2(x - 20f, Size.Y - 2f), Texts.YearMark(month / 12), HorizontalAlignment.Center, 40f, fontSize, GameTheme.TextDim);
            }
        }

        var fill = new Vector2[points.Length + 2];
        points.CopyTo(fill, 0);
        fill[points.Length] = new Vector2(points[^1].X, area.End.Y);
        fill[points.Length + 1] = new Vector2(points[0].X, area.End.Y);
        DrawColoredPolygon(fill, _color with { A = 0.18f });
        DrawPolyline(points, _color, 2f, antialiased: true);
    }

    /// <summary>Rounds up to 1, 2 or 5 times a power of ten, so the axis has round numbers.</summary>
    private static int NiceCeiling(int value)
    {
        if (value <= 4)
        {
            return 4;
        }

        int power = 1;
        while (power * 10 <= value)
        {
            power *= 10;
        }

        foreach (int factor in (ReadOnlySpan<int>)[1, 2, 4, 5, 10])
        {
            if (factor * power >= value)
            {
                return factor * power;
            }
        }

        return 10 * power;
    }
}

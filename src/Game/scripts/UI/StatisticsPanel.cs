using Banished2.Sim;
using Banished2.Sim.Statistics;
using Godot;

namespace Banished2.Game.UI;

/// <summary>
/// The statistics panel (task 7.1): one chart per series of the village
/// history (population, food, firewood, tools, happiness, health), a point per month. Redrawn
/// only when a new month comes in. The town hall window (task 12.4) shows the same kind of charts
/// with a range of years.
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

    private readonly SeriesCharts _charts;

    public StatisticsPanel(Simulation simulation, Action close)
    {
        _charts = new SeriesCharts(simulation.Statistics, Charts, columns: 2, new Vector2(420, 130), separation: 24);
        Button closeButton = Ui.Button(Texts.StatisticsClose, close, 180);
        closeButton.FocusMode = Control.FocusModeEnum.None;
        closeButton.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        Root = Ui.Panel(Ui.VBox(14, Ui.Title(Texts.StatisticsTitle), _charts.Root, Ui.Label(Texts.StatisticsNote, GameTheme.SmallFontSize, GameTheme.TextDim), closeButton), GameTheme.PanelStyle(padding: 22));
        Root.Visible = false;
    }

    public PanelContainer Root { get; }

    public bool Visible => Root.Visible;

    public void Toggle()
    {
        Root.Visible = !Root.Visible;
        _charts.Invalidate();
        Refresh();
    }

    public void Hide() => Root.Visible = false;

    public void Refresh()
    {
        if (Root.Visible)
        {
            _charts.Refresh();
        }
    }
}

/// <summary>
/// A grid of line charts of village series, each with its title, latest value and largest value
/// in the window. The window is the last <see cref="Months"/> months (all of them when 0).
/// Redrawn only when a new month comes in or the window changes.
/// </summary>
public sealed class SeriesCharts
{
    private readonly VillageStatistics _stats;
    private readonly LineChart[] _charts;
    private readonly Label[] _values;
    private int _months;
    private int _drawnCount = -1;
    private int _drawnFirst = -1;
    private int _drawnMonths = -1;

    public SeriesCharts(VillageStatistics stats, (StatSeries Series, Color Color)[] series, int columns, Vector2 chartSize, int separation)
    {
        _stats = stats;
        var grid = new GridContainer { Columns = columns };
        grid.AddThemeConstantOverride("h_separation", separation);
        grid.AddThemeConstantOverride("v_separation", 16);
        _charts = new LineChart[series.Length];
        _values = new Label[series.Length];
        for (int i = 0; i < series.Length; i++)
        {
            (StatSeries kind, Color color) = series[i];
            _values[i] = Ui.Label(string.Empty, GameTheme.SmallFontSize, GameTheme.TextDim);
            _charts[i] = new LineChart(stats, kind, color) { CustomMinimumSize = chartSize };
            grid.AddChild(Ui.VBox(4, Ui.HBox(12, Ui.Label(Texts.StatTitle(kind), GameTheme.FontSize, color), _values[i]), _charts[i]));
        }

        Root = grid;
    }

    public GridContainer Root { get; }

    /// <summary>The window in months, from the latest month back; 0 for all of the history.</summary>
    public int Months
    {
        get => _months;
        set => _months = value;
    }

    /// <summary>Forces a redraw at the next refresh (the panel was hidden and shown again).</summary>
    public void Invalidate() => _drawnCount = -1;

    public void Refresh()
    {
        if (_stats.Count == _drawnCount && _stats.FirstMonth == _drawnFirst && _months == _drawnMonths)
        {
            return;
        }

        _drawnCount = _stats.Count;
        _drawnFirst = _stats.FirstMonth;
        _drawnMonths = _months;
        for (int i = 0; i < _charts.Length; i++)
        {
            _charts[i].Months = _months;
            (int now, int max) = _charts[i].Summary();
            _values[i].Text = Texts.StatValue(now, max);
            _charts[i].QueueRedraw();
        }
    }
}

/// <summary>
/// A line chart of one statistics series, or of the stock of one good: soft area under the line,
/// year marks along the bottom.
/// </summary>
public partial class LineChart : Control
{
    private const float Margin = 6f;
    private const float AxisWidth = 44f;

    private readonly VillageStatistics _stats;
    private readonly StatSeries _series;
    private readonly int _resource;
    private readonly Color _color;

    public LineChart(VillageStatistics stats, StatSeries series, Color color)
        : this(stats, series, -1, color)
    {
    }

    private LineChart(VillageStatistics stats, StatSeries series, int resource, Color color)
    {
        _stats = stats;
        _series = series;
        _resource = resource;
        _color = color;
    }

    // Godot needs a parameterless constructor for every script class.
    public LineChart()
    {
        _stats = new VillageStatistics();
        _resource = -1;
    }

    /// <summary>The stock of one good in the village, a point per month (task 12.4).</summary>
    public static LineChart OfStock(VillageStatistics stats, int resource, Color color) => new(stats, StatSeries.Population, resource, color);

    /// <summary>The last months shown; 0 for all of the history.</summary>
    public int Months { get; set; }

    /// <summary>A small trend with no axis labels (the inventory's, task 12.4).</summary>
    public bool Compact { get; set; }

    /// <summary>The latest value shown and the largest one in the window.</summary>
    public (int Now, int Max) Summary()
    {
        int shown = Window(out int first);
        int now = shown > 0 ? Sample(first + shown - 1) : 0;
        int max = 0;
        for (int i = 0; i < shown; i++)
        {
            max = Math.Max(max, Sample(first + i));
        }

        return (now, max);
    }

    public override void _Draw()
    {
        Font font = GetThemeDefaultFont();
        int fontSize = GameTheme.SmallFontSize - 2;
        float axis = Compact ? Margin : AxisWidth;
        var area = new Rect2(axis, Margin, Size.X - axis - Margin, Size.Y - (Margin * 2) - fontSize - 4);
        DrawRect(area, new Color(0f, 0f, 0f, 0.25f));

        int shown = Window(out int first);
        int max = AxisTop(Summary().Max);
        Color grid = GameTheme.Border with { A = 0.35f };
        for (int step = 0; step <= 4; step++)
        {
            float y = area.End.Y - (area.Size.Y * step / 4f);
            DrawLine(new Vector2(area.Position.X, y), new Vector2(area.End.X, y), grid);
            if (!Compact)
            {
                DrawString(font, new Vector2(0f, y + (fontSize / 3f)), Texts.Compact(max * step / 4), HorizontalAlignment.Right, AxisWidth - 6f, fontSize, GameTheme.TextDim);
            }
        }

        if (shown == 0)
        {
            return;
        }

        // One point per month; a single month is drawn as a flat line across.
        float dx = shown > 1 ? area.Size.X / (shown - 1) : 0f;
        var points = new Vector2[Math.Max(2, shown)];
        for (int i = 0; i < shown; i++)
        {
            float v = Sample(first + i) / (float)max;
            points[i] = new Vector2(area.Position.X + (dx * i), area.End.Y - (area.Size.Y * v));
        }

        if (shown == 1)
        {
            points[1] = new Vector2(area.End.X, points[0].Y);
            points[0].X = area.Position.X;
        }

        // Year marks: a tick and the year number at each January.
        int firstMonth = _stats.FirstMonth + first;
        int labelEvery = Math.Max(1, (int)MathF.Ceiling(shown / 12f / 8f)); // at most about eight labels
        for (int i = 0; i < shown; i++)
        {
            int month = firstMonth + i;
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

    /// <summary>How many samples the window holds, and the index of the first one.</summary>
    private int Window(out int first)
    {
        int count = _stats.Count;
        int shown = Months > 0 ? Math.Min(Months, count) : count;
        first = count - shown;
        return shown;
    }

    private int Sample(int index) => _resource < 0 ? _stats.Value(_series, index) : _stats.Stock(_resource, index);

    /// <summary>
    /// The top of the axis: four equal steps of a round size (1, 2, 2.5 or 5 times a
    /// power of ten), so the five marks are whole numbers and never repeat.
    /// </summary>
    private static int AxisTop(int value)
    {
        int needed = Math.Max(1, (value + 3) / 4);
        for (int power = 1; ; power *= 10)
        {
            foreach (int tenths in (ReadOnlySpan<int>)[10, 20, 25, 50])
            {
                int step = tenths * power;
                if (step % 10 == 0 && step / 10 >= needed)
                {
                    return 4 * (step / 10);
                }
            }
        }
    }
}

using Godot;

namespace Banished2.Game.UI;

/// <summary>
/// The village's recent events (deaths, finished buildings, shortages), newest
/// first, each with its date. Important ones also appear as a notice.
/// </summary>
public sealed class EventLog
{
    private const int Kept = 8;

    private readonly Label _text;
    private readonly List<string> _lines = [];
    private bool _hidden;

    public EventLog()
    {
        _text = Ui.Label(string.Empty, GameTheme.SmallFontSize - 1);
        _text.CustomMinimumSize = new Vector2(300, 0);
        _text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        Root = Ui.PassivePanel(Ui.VBox(4, Ui.Label(Texts.EventLogTitle, GameTheme.SmallFontSize, GameTheme.Accent), _text));
        Root.Visible = false;
    }

    public PanelContainer Root { get; }

    /// <summary>Hides or shows the log; while hidden, new events do not open it.</summary>
    public void Toggle()
    {
        _hidden = !_hidden;
        Root.Visible = !_hidden && _lines.Count > 0;
    }

    public void Add(string date, string message)
    {
        _lines.Insert(0, $"{date} · {message}");
        if (_lines.Count > Kept)
        {
            _lines.RemoveAt(_lines.Count - 1);
        }

        _text.Text = string.Join('\n', _lines);
        Root.Visible = !_hidden;
    }
}

using Godot;

namespace Emberfold.Game.UI;

/// <summary>
/// One figure as a bar (task 22.3): its name, a bar that fills with it, coloured by how
/// well it stands, the value, and (in the wide windows) a short note after it.
/// </summary>
public sealed class StatBar
{
    private static readonly StringName FontColor = "font_color";
    private const float BarHeight = 9f;

    private readonly Label _name;
    private readonly ProgressBar _bar;
    private readonly StyleBoxFlat _fill;
    private readonly Label _value;
    private readonly Label? _note;

    public StatBar(string name, float nameWidth, float barWidth = 0f, float valueWidth = 46f, float noteWidth = 0f, int fontSize = GameTheme.SmallFontSize)
    {
        _name = Ui.Label(name, fontSize);
        _name.CustomMinimumSize = new Vector2(nameWidth, 0);
        _fill = new StyleBoxFlat { BgColor = GameTheme.Good };
        _fill.SetCornerRadiusAll(4);
        _bar = new ProgressBar
        {
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(barWidth, BarHeight),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _bar.AddThemeStyleboxOverride("fill", _fill);
        _value = Ui.Label(string.Empty, fontSize, GameTheme.Text, HorizontalAlignment.Right);
        _value.CustomMinimumSize = new Vector2(valueWidth, 0);
        Root = Ui.HBox(8, _name, _bar, _value);
        Root.MouseFilter = Control.MouseFilterEnum.Ignore;
        if (noteWidth > 0f)
        {
            _note = Ui.Label(string.Empty, fontSize, GameTheme.TextDim);
            _note.CustomMinimumSize = new Vector2(noteWidth, 0);
            Root.AddChild(_note);
        }
    }

    public HBoxContainer Root { get; }

    /// <summary>What the bar shows, 0 to 100 (for the interface tour).</summary>
    public double Percent => _bar.Value;

    /// <summary>Shows a figure: green from <paramref name="good"/> percent, gold from <paramref name="fair"/>, red below.</summary>
    public void Set(int percent, int good, int fair, string? value = null, string note = "")
    {
        percent = Math.Clamp(percent, 0, 100);
        Color colour = percent >= good ? GameTheme.Good : percent >= fair ? GameTheme.Accent : GameTheme.Danger;
        _bar.Value = percent;
        if (_fill.BgColor != colour)
        {
            _fill.BgColor = colour;
        }

        _value.Text = value ?? Texts.Percent(percent, 100);
        _value.AddThemeColorOverride(FontColor, percent >= fair ? GameTheme.Text : GameTheme.Danger);
        if (_note is not null)
        {
            _note.Text = note;
        }
    }

    public void Rename(string name) => _name.Text = name;
}

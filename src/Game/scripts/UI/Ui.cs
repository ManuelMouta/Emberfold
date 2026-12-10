using Godot;

namespace Emberfold.Game.UI;

/// <summary>
/// Small factory for interface elements built in code. Keeps screens short
/// and consistent: every label, button and panel comes from here.
/// </summary>
public static class Ui
{
    public static Label Label(string text = "", int fontSize = GameTheme.FontSize, Color? color = null, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var label = new Label { Text = text, HorizontalAlignment = align, MouseFilter = Control.MouseFilterEnum.Ignore };
        if (fontSize != GameTheme.FontSize)
        {
            label.AddThemeFontSizeOverride("font_size", fontSize);
        }

        if (color is { } c)
        {
            label.AddThemeColorOverride("font_color", c);
        }

        return label;
    }

    public static Label Title(string text)
    {
        Label title = Label(text, GameTheme.TitleFontSize, GameTheme.Accent);
        title.AddThemeFontOverride("font", GameTheme.HeadingFont);
        return title;
    }

    /// <summary>The name of the game: big, centred, in the heading serif with its letters spaced out.</summary>
    public static Label Hero(string text)
    {
        Label hero = Label(text, GameTheme.HeroFontSize, GameTheme.Accent, HorizontalAlignment.Center);
        hero.AddThemeFontOverride("font", GameTheme.HeroFont);
        return hero;
    }

    public static Button Button(string text, Action onPressed, int minWidth = 0)
    {
        var button = new Button { Text = text, CustomMinimumSize = new Vector2(minWidth, GameTheme.ControlHeight) };
        button.Pressed += () => Audio.GameAudio.Play(Audio.Sound.Click);
        button.Pressed += onPressed;
        return button;
    }

    public static VBoxContainer VBox(int separation = 10, params Control[] children)
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", separation);
        foreach (Control child in children)
        {
            box.AddChild(child);
        }

        return box;
    }

    public static HBoxContainer HBox(int separation = 10, params Control[] children)
    {
        var box = new HBoxContainer();
        box.AddThemeConstantOverride("separation", separation);
        foreach (Control child in children)
        {
            box.AddChild(child);
        }

        return box;
    }

    public static PanelContainer Panel(Control content, StyleBox? style = null)
    {
        var panel = new PanelContainer();
        if (style is not null)
        {
            panel.AddThemeStyleboxOverride("panel", style);
        }

        panel.AddChild(content);
        return panel;
    }

    /// <summary>A panel that ignores the mouse (for read-only overlays such as the HUD).</summary>
    public static PanelContainer PassivePanel(Control content)
    {
        PanelContainer panel = Panel(content);
        panel.MouseFilter = Control.MouseFilterEnum.Ignore;
        return panel;
    }

    public static Control Spacer(float height = 0, bool expand = false) => new()
    {
        CustomMinimumSize = new Vector2(0, height),
        SizeFlagsVertical = expand ? Control.SizeFlags.ExpandFill : Control.SizeFlags.Fill,
        MouseFilter = Control.MouseFilterEnum.Ignore,
    };

    /// <summary>A row of buttons at the foot of a window, to the right, as dialogs have them.</summary>
    public static HBoxContainer Footer(params Control[] buttons)
    {
        HBoxContainer row = HBox(8, buttons);
        row.Alignment = BoxContainer.AlignmentMode.End;
        return row;
    }

    /// <summary>The panel of a window or menu in the middle of the screen.</summary>
    public static PanelContainer Window(Control content) => Panel(content, GameTheme.PanelStyle(padding: GameTheme.WindowPadding));

    /// <summary>A label above a field, as used in forms.</summary>
    public static VBoxContainer Field(string caption, Control field)
    {
        field.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return VBox(3, Label(caption, GameTheme.SmallFontSize, GameTheme.TextDim), field);
    }

    public static OptionButton Options(IEnumerable<string> items, int selected = 0)
    {
        var options = new OptionButton { CustomMinimumSize = new Vector2(0, GameTheme.ControlHeight) };
        foreach (string item in items)
        {
            options.AddItem(item);
        }

        options.Selected = selected;
        return options;
    }

    /// <summary>Wraps a control so it is centred on the whole screen.</summary>
    public static CenterContainer Centered(Control content)
    {
        // The wrapper covers the screen even while its content is hidden: it must
        // not take the mouse, or nothing under it (the HUD, the map) can be clicked.
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        center.AddChild(content);
        return center;
    }

    /// <summary>Places a control in a screen corner with a margin.</summary>
    public static MarginContainer Anchored(Control content, Control.LayoutPreset preset, int margin = 12)
    {
        var container = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        container.SetAnchorsAndOffsetsPreset(preset, Control.LayoutPresetMode.Minsize, margin);
        container.GrowHorizontal = preset is Control.LayoutPreset.TopRight or Control.LayoutPreset.BottomRight or Control.LayoutPreset.CenterRight
            ? Control.GrowDirection.Begin
            : preset is Control.LayoutPreset.CenterTop or Control.LayoutPreset.CenterBottom ? Control.GrowDirection.Both : Control.GrowDirection.End;
        container.GrowVertical = preset is Control.LayoutPreset.BottomLeft or Control.LayoutPreset.BottomRight or Control.LayoutPreset.CenterBottom
            ? Control.GrowDirection.Begin
            : Control.GrowDirection.End;
        container.AddChild(content);
        return container;
    }

    /// <summary>A full-screen root for a screen, using the game theme.</summary>
    public static Control ScreenRoot(string name)
    {
        var root = new Control { Name = name, Theme = GameTheme.Theme, MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        return root;
    }
}

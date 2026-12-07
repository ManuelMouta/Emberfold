using Godot;

namespace Banished2.Game.UI;

/// <summary>
/// The look of every interface element, defined once. Earthy, muted colours
/// in the spirit of the original game. Screens never set colours or sizes
/// themselves; they use the theme and the <see cref="Ui"/> helpers.
/// </summary>
public static class GameTheme
{
    public static readonly Color Background = new(0.085f, 0.078f, 0.065f, 0.93f);
    public static readonly Color BackgroundLight = new(0.155f, 0.14f, 0.115f, 0.95f);
    public static readonly Color Border = new(0.46f, 0.38f, 0.25f, 0.55f);
    public static readonly Color Text = new(0.93f, 0.89f, 0.80f);
    public static readonly Color TextDim = new(0.70f, 0.66f, 0.58f);
    public static readonly Color Accent = new(0.88f, 0.68f, 0.32f);
    public static readonly Color Danger = new(0.85f, 0.35f, 0.28f);
    public static readonly Color Good = new(0.55f, 0.78f, 0.42f);

    // Sizes (task 17.4): a little larger than before for the screens people read (the
    // game is played on a big, sharp screen), with a clear step between body, caption and title.
    public const int FontSize = 17;
    public const int SmallFontSize = 14;
    public const int TitleFontSize = 28;
    public const int HeroFontSize = 68;

    private const int CornerRadius = 9;

    private static Theme? _theme;
    private static Font? _body;
    private static Font? _heading;
    private static Font? _hero;

    public static Theme Theme => _theme ??= Build();

    /// <summary>
    /// Text everywhere: Avenir Next, a clean humanist sans that ships with macOS (the game
    /// is for the Mac only), regular weight. The names after it
    /// are what is used if it is not there.
    /// </summary>
    public static Font BodyFont => _body ??= VariableSystemFont("/System/Library/Fonts/SFNS.ttf", 450) ?? SystemFont(["Avenir Next", "Helvetica Neue"], 400); // font names and a system file, not texts

    /// <summary>Titles and headings: Iowan Old Style bold, a warm serif in keeping with the game's look.</summary>
    public static Font HeadingFont => _heading ??= SystemFont(["Iowan Old Style", "New York", "Georgia"], 700); // font names, not texts

    /// <summary>The name of the game on the main menu: the heading font, a little spaced out.</summary>
    public static Font HeroFont => _hero ??= new FontVariation { BaseFont = HeadingFont, SpacingGlyph = 3 };

    /// <summary>
    /// A variable font file of the system (San Francisco, the macOS interface font), at a weight
    /// the system font lookup cannot pick; null when the file is not there.
    /// </summary>
    private static Font? VariableSystemFont(string path, int weight)
    {
        if (!System.IO.File.Exists(path))
        {
            return null;
        }

        var file = new FontFile
        {
            Data = System.IO.File.ReadAllBytes(path),
            Antialiasing = TextServer.FontAntialiasing.Gray,
            SubpixelPositioning = TextServer.SubpixelPositioning.Auto,
            Hinting = TextServer.Hinting.None,
            GenerateMipmaps = true,
        };
        TextServer server = TextServerManager.GetPrimaryInterface();
        return new FontVariation
        {
            BaseFont = file,

            // Weight, and the optical size for reading text (the default is for big titles, with tight spacing).
            VariationOpentype = new Godot.Collections.Dictionary { [server.NameToTag("wght")] = weight, [server.NameToTag("opsz")] = 22 },
        };
    }

    private static Font SystemFont(string[] names, int weight) => new SystemFont
    {
        FontNames = names,
        FontWeight = weight,
        Antialiasing = TextServer.FontAntialiasing.Gray,
        SubpixelPositioning = TextServer.SubpixelPositioning.Auto,
        Hinting = TextServer.Hinting.None,
        GenerateMipmaps = true,
    };

    public static StyleBoxFlat PanelStyle(Color? background = null, int padding = 12) => new()
    {
        BgColor = background ?? Background,
        BorderColor = Border,
        BorderWidthLeft = 1,
        BorderWidthTop = 1,
        BorderWidthRight = 1,
        BorderWidthBottom = 1,
        CornerRadiusTopLeft = CornerRadius,
        CornerRadiusTopRight = CornerRadius,
        CornerRadiusBottomLeft = CornerRadius,
        CornerRadiusBottomRight = CornerRadius,
        ContentMarginLeft = padding,
        ContentMarginRight = padding,
        ContentMarginTop = padding * 0.75f,
        ContentMarginBottom = padding * 0.75f,
        ShadowColor = new Color(0f, 0f, 0f, 0.35f),
        ShadowSize = 10,
        ShadowOffset = new Vector2(0, 3),
    };

    private static Theme Build()
    {
        var theme = new Theme { DefaultFontSize = FontSize, DefaultFont = BodyFont };

        theme.SetStylebox("panel", "PanelContainer", PanelStyle());
        theme.SetStylebox("panel", "Panel", PanelStyle());
        theme.SetColor("font_color", "Label", Text);

        Button(theme, "Button");
        Button(theme, "OptionButton");
        theme.SetConstant("h_separation", "Button", 8);

        StyleBoxFlat field = PanelStyle(new Color(0.05f, 0.045f, 0.038f, 0.95f), 10);
        field.ShadowSize = 0;
        theme.SetStylebox("normal", "LineEdit", field);
        StyleBoxFlat fieldFocus = PanelStyle(new Color(0.05f, 0.045f, 0.038f, 0.95f), 10);
        fieldFocus.ShadowSize = 0;
        fieldFocus.BorderColor = Accent;
        theme.SetStylebox("focus", "LineEdit", fieldFocus);
        theme.SetColor("font_color", "LineEdit", Text);
        theme.SetColor("caret_color", "LineEdit", Accent);

        theme.SetStylebox("panel", "PopupMenu", PanelStyle(BackgroundLight, 6));
        theme.SetColor("font_color", "PopupMenu", Text);
        theme.SetColor("font_hover_color", "PopupMenu", Accent);
        theme.SetStylebox("hover", "PopupMenu", PanelStyle(new Color(0.28f, 0.23f, 0.15f), 4));

        theme.SetStylebox("panel", "ItemList", field);
        theme.SetColor("font_color", "ItemList", Text);
        theme.SetColor("font_selected_color", "ItemList", Accent);
        theme.SetStylebox("selected", "ItemList", PanelStyle(new Color(0.28f, 0.23f, 0.15f), 4));
        theme.SetStylebox("selected_focus", "ItemList", PanelStyle(new Color(0.32f, 0.26f, 0.16f), 4));
        theme.SetConstant("v_separation", "ItemList", 8);

        theme.SetStylebox("separator", "HSeparator", new StyleBoxLine { Color = Border with { A = 0.6f }, Thickness = 1 });

        Tabs(theme);
        Scrolling(theme);

        return theme;
    }

    /// <summary>Tabs: no boxes, the chosen one marked by a gold line under it.</summary>
    private static void Tabs(Theme theme)
    {
        StyleBoxFlat Tab(Color text, Color line, int lineWidth)
        {
            var tab = new StyleBoxFlat
            {
                BgColor = new Color(0f, 0f, 0f, 0f),
                ContentMarginLeft = 16,
                ContentMarginRight = 16,
                ContentMarginTop = 8,
                ContentMarginBottom = 8,
                BorderColor = line,
                BorderWidthBottom = lineWidth,
            };
            return tab;
        }

        theme.SetStylebox("tab_selected", "TabContainer", Tab(Text, Accent, 2));
        theme.SetStylebox("tab_unselected", "TabContainer", Tab(TextDim, new Color(0f, 0f, 0f, 0f), 2));
        theme.SetStylebox("tab_hovered", "TabContainer", Tab(Text, Border, 2));
        theme.SetStylebox("tab_focus", "TabContainer", new StyleBoxEmpty());
        theme.SetStylebox("tabbar_background", "TabContainer", new StyleBoxEmpty());
        StyleBoxFlat panel = PanelStyle(new Color(0f, 0f, 0f, 0.18f), 12);
        panel.ShadowSize = 0;
        panel.BorderColor = Border with { A = 0.25f };
        theme.SetStylebox("panel", "TabContainer", panel);
        theme.SetColor("font_selected_color", "TabContainer", Accent);
        theme.SetColor("font_unselected_color", "TabContainer", TextDim);
        theme.SetColor("font_hovered_color", "TabContainer", Text);
    }

    /// <summary>Scroll bars and sliders: thin, rounded, in the same earth colours.</summary>
    private static void Scrolling(Theme theme)
    {
        StyleBoxFlat Bar(Color colour, int radius = 4)
        {
            var bar = new StyleBoxFlat { BgColor = colour };
            bar.SetCornerRadiusAll(radius);
            return bar;
        }

        // Without margins a scroll bar has no width at all: lists looked cut off, with nothing to drag.
        StyleBoxFlat Wide(Color colour)
        {
            StyleBoxFlat bar = Bar(colour);
            bar.ContentMarginLeft = bar.ContentMarginRight = bar.ContentMarginTop = bar.ContentMarginBottom = 4;
            return bar;
        }

        foreach (string type in (ReadOnlySpan<string>)["VScrollBar", "HScrollBar"])
        {
            theme.SetStylebox("scroll", type, Wide(new Color(0f, 0f, 0f, 0.25f)));
            theme.SetStylebox("scroll_focus", type, Wide(new Color(0f, 0f, 0f, 0.25f)));
            theme.SetStylebox("grabber", type, Wide(Border with { A = 0.8f }));
            theme.SetStylebox("grabber_highlight", type, Wide(Accent with { A = 0.8f }));
            theme.SetStylebox("grabber_pressed", type, Wide(Accent));
        }

        foreach (string type in (ReadOnlySpan<string>)["HSlider", "VSlider"])
        {
            // A track needs a size of its own (the margins), or it has no thickness at all.
            StyleBoxFlat Track(Color colour)
            {
                StyleBoxFlat track = Bar(colour);
                track.ContentMarginTop = 3;
                track.ContentMarginBottom = 3;
                track.ContentMarginLeft = 3;
                track.ContentMarginRight = 3;
                return track;
            }

            theme.SetStylebox("slider", type, Track(new Color(0f, 0f, 0f, 0.5f)));
            theme.SetStylebox("grabber_area", type, Track(Accent with { A = 0.7f }));
            theme.SetStylebox("grabber_area_highlight", type, Track(Accent));
        }
    }

    private static void Button(Theme theme, string type)
    {
        // Flat controls: no shadow of their own (the panel they sit on has one), the
        // accent colour showing on hover and a clear ring when a key has focus.
        StyleBoxFlat normal = PanelStyle(BackgroundLight, 12);
        normal.ShadowSize = 0;
        normal.BorderColor = Border with { A = 0.4f };
        theme.SetStylebox("normal", type, normal);
        StyleBoxFlat hover = PanelStyle(new Color(0.24f, 0.205f, 0.145f, 0.98f), 12);
        hover.ShadowSize = 0;
        hover.BorderColor = Accent;
        theme.SetStylebox("hover", type, hover);
        StyleBoxFlat pressed = PanelStyle(new Color(0.34f, 0.27f, 0.15f, 0.98f), 12);
        pressed.ShadowSize = 0;
        pressed.BorderColor = Accent;
        theme.SetStylebox("pressed", type, pressed);
        StyleBoxFlat focus = PanelStyle(new Color(0f, 0f, 0f, 0f), 12);
        focus.ShadowSize = 0;
        focus.DrawCenter = false;
        focus.BorderColor = Accent with { A = 0.8f };
        focus.SetBorderWidthAll(2);
        theme.SetStylebox("focus", type, focus);
        StyleBoxFlat disabled = PanelStyle(new Color(0.12f, 0.11f, 0.09f, 0.7f), 12);
        disabled.ShadowSize = 0;
        disabled.BorderColor = Border with { A = 0.35f };
        theme.SetStylebox("disabled", type, disabled);
        theme.SetColor("font_color", type, Text);
        theme.SetColor("font_hover_color", type, Accent);
        theme.SetColor("font_pressed_color", type, Accent);
        theme.SetColor("font_disabled_color", type, TextDim with { A = 0.5f });
    }
}

using Godot;

namespace Emberfold.Game.UI;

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

    // Sizes (task 21.3): denser than task 17.4's, which the player found a little large,
    // still with a clear step between body, caption and title.
    public const int FontSize = 15;
    public const int SmallFontSize = 13;
    public const int TitleFontSize = 23;
    public const int HeroFontSize = 60;

    /// <summary>Height of buttons, lists and amount boxes.</summary>
    public const int ControlHeight = 32;

    /// <summary>Inner margin of the windows in the middle of the screen and of the menus.</summary>
    public const int WindowPadding = 18;

    private const int CornerRadius = 8;

    private static Theme? _theme;
    private static Font? _body;
    private static Font? _heading;
    private static Font? _hero;

    public static Theme Theme => _theme ??= Build();

    /// <summary>
    /// Text everywhere: San Francisco, read from its macOS system file, with Avenir Next
    /// or Helvetica Neue if it is not there. Windows has none of these and uses Segoe UI; Linux
    /// uses Noto Sans or DejaVu Sans (both have the symbols of the interface), or the system's sans-serif.
    /// </summary>
    public static Font BodyFont => _body ??= VariableSystemFont("/System/Library/Fonts/SFNS.ttf", 450) ?? SystemFont(["Avenir Next", "Helvetica Neue", "Segoe UI", "Noto Sans", "DejaVu Sans", "sans-serif"], 400); // font names and a system file, not texts

    /// <summary>
    /// Titles and headings: Iowan Old Style bold (Georgia on Windows, Noto Serif or DejaVu Serif on Linux),
    /// a warm serif in keeping with the game's look.
    /// </summary>
    public static Font HeadingFont => _heading ??= SystemFont(["Iowan Old Style", "New York", "Georgia", "Noto Serif", "DejaVu Serif", "serif"], 700); // font names, not texts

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
            Fallbacks = SymbolFallbacks(),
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

    /// <summary>
    /// Fonts that carry the interface symbols (play, pause, ticks, diamond, arrows...),
    /// for glyphs the body and heading fonts lack: Segoe UI Symbol on Windows, the Noto
    /// symbol fonts on Linux, Apple Symbols on macOS. A name a system does not have is skipped.
    /// </summary>
    private static Godot.Collections.Array<Font> SymbolFallbacks()
    {
        var fallbacks = new Godot.Collections.Array<Font>();
        foreach (string name in new[] { "Segoe UI Symbol", "Noto Sans Symbols 2", "Noto Sans Symbols", "DejaVu Sans", "Apple Symbols" }) // font names, not texts
        {
            fallbacks.Add(new SystemFont { FontNames = [name] });
        }

        return fallbacks;
    }

    private static Font SystemFont(string[] names, int weight) => new SystemFont
    {
        FontNames = names,
        Fallbacks = SymbolFallbacks(),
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
        CheckBoxes(theme);

        StyleBoxFlat field = PanelStyle(new Color(0.05f, 0.045f, 0.038f, 0.95f), 10);
        field.ContentMarginTop = field.ContentMarginBottom = 5;
        field.ShadowSize = 0;
        theme.SetStylebox("normal", "LineEdit", field);
        StyleBoxFlat fieldFocus = PanelStyle(new Color(0.05f, 0.045f, 0.038f, 0.95f), 10);
        fieldFocus.ContentMarginTop = fieldFocus.ContentMarginBottom = 5;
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
        theme.SetConstant("v_separation", "ItemList", 6);
        theme.SetStylebox("normal", "SpinBox", field);
        theme.SetStylebox("normal", "LineEdit", field);
        theme.SetStylebox("item_selected", "PopupMenu", PanelStyle(new Color(0.28f, 0.23f, 0.15f), 4));
        theme.SetConstant("v_separation", "PopupMenu", 6);

        theme.SetStylebox("separator", "HSeparator", new StyleBoxLine { Color = Border with { A = 0.6f }, Thickness = 1 });

        // Progress bars: a dark track with a gold fill.
        var track = new StyleBoxFlat { BgColor = new Color(0f, 0f, 0f, 0.4f) };
        track.SetCornerRadiusAll(4);
        var fill = new StyleBoxFlat { BgColor = Accent };
        fill.SetCornerRadiusAll(4);
        theme.SetStylebox("background", "ProgressBar", track);
        theme.SetStylebox("fill", "ProgressBar", fill);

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
                ContentMarginLeft = 12,
                ContentMarginRight = 12,
                ContentMarginTop = 6,
                ContentMarginBottom = 6,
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
        StyleBoxFlat panel = PanelStyle(new Color(0f, 0f, 0f, 0.18f), 14);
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

    /// <summary>Check boxes: just the box and its text, no button around them.</summary>
    private static void CheckBoxes(Theme theme)
    {
        foreach (string state in (ReadOnlySpan<string>)["normal", "hover", "pressed", "hover_pressed", "disabled", "focus"])
        {
            theme.SetStylebox(state, "CheckBox", new StyleBoxEmpty { ContentMarginTop = 4, ContentMarginBottom = 4, ContentMarginLeft = 2, ContentMarginRight = 4 });
        }

        theme.SetColor("font_color", "CheckBox", Text);
        theme.SetColor("font_hover_color", "CheckBox", Accent);
        theme.SetColor("font_pressed_color", "CheckBox", Text);
        theme.SetColor("font_hover_pressed_color", "CheckBox", Accent);
        theme.SetConstant("h_separation", "CheckBox", 8);

        // The engine's own boxes are dark grey on dark brown: an empty one could not be seen.
        theme.SetIcon("unchecked", "CheckBox", CheckIcon(false, TextDim));
        theme.SetIcon("checked", "CheckBox", CheckIcon(true, Accent));
        theme.SetIcon("unchecked_disabled", "CheckBox", CheckIcon(false, TextDim with { A = 0.4f }));
        theme.SetIcon("checked_disabled", "CheckBox", CheckIcon(true, Accent with { A = 0.4f }));
    }

    /// <summary>A rounded box with a light edge, and when ticked a filled box with a dark tick.</summary>
    private static ImageTexture CheckIcon(bool ticked, Color colour)
    {
        const int Size = 16;
        Image image = Image.CreateEmpty(Size, Size, false, Image.Format.Rgba8);
        var tick = new Color(0.12f, 0.09f, 0.05f);
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                bool corner = (x is 0 or Size - 1) && (y is 0 or Size - 1);
                bool edge = x is 0 or 1 or Size - 2 or Size - 1 || y is 0 or 1 or Size - 2 or Size - 1;
                if (corner)
                {
                    continue;
                }

                if (ticked)
                {
                    image.SetPixel(x, y, colour);
                }
                else if (edge)
                {
                    image.SetPixel(x, y, colour with { A = colour.A * 0.9f });
                }
            }
        }

        if (ticked)
        {
            // The tick: down from (4, 8) to (7, 11), then up to (12, 4), two pixels thick.
            for (int i = 0; i <= 3; i++)
            {
                image.SetPixel(4 + i, 8 + i, tick);
                image.SetPixel(4 + i, 7 + i, tick);
            }

            for (int i = 0; i <= 5; i++)
            {
                image.SetPixel(7 + i, 11 - i - 1, tick);
                image.SetPixel(7 + i, 11 - i, tick);
            }
        }

        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>A button's box: comfortable at the sides, compact above and below.</summary>
    private static StyleBoxFlat ButtonBox(Color background)
    {
        StyleBoxFlat box = PanelStyle(background, 14);
        box.ContentMarginTop = box.ContentMarginBottom = 4;
        box.ShadowSize = 0;
        box.SetCornerRadiusAll(6);
        return box;
    }

    private static void Button(Theme theme, string type)
    {
        // Flat controls: no shadow of their own (the panel they sit on has one), the
        // accent colour showing on hover and a clear ring when a key has focus.
        StyleBoxFlat normal = ButtonBox(BackgroundLight);
        normal.ShadowSize = 0;
        normal.BorderColor = Border with { A = 0.4f };
        theme.SetStylebox("normal", type, normal);
        StyleBoxFlat hover = ButtonBox(new Color(0.24f, 0.205f, 0.145f, 0.98f));
        hover.ShadowSize = 0;
        hover.BorderColor = Accent;
        theme.SetStylebox("hover", type, hover);
        StyleBoxFlat pressed = ButtonBox(new Color(0.34f, 0.27f, 0.15f, 0.98f));
        pressed.ShadowSize = 0;
        pressed.BorderColor = Accent;
        theme.SetStylebox("pressed", type, pressed);
        StyleBoxFlat focus = ButtonBox(new Color(0f, 0f, 0f, 0f));
        focus.ShadowSize = 0;
        focus.DrawCenter = false;
        focus.BorderColor = Accent with { A = 0.8f };
        focus.SetBorderWidthAll(2);
        theme.SetStylebox("focus", type, focus);
        StyleBoxFlat disabled = ButtonBox(new Color(0.12f, 0.11f, 0.09f, 0.7f));
        disabled.ShadowSize = 0;
        disabled.BorderColor = Border with { A = 0.35f };
        theme.SetStylebox("disabled", type, disabled);
        theme.SetColor("font_color", type, Text);
        theme.SetColor("font_hover_color", type, Accent);
        theme.SetColor("font_pressed_color", type, Accent);
        theme.SetColor("font_disabled_color", type, TextDim with { A = 0.6f });
    }
}

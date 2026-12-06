using Godot;

namespace Banished2.Game.UI;

/// <summary>
/// The look of every interface element, defined once. Earthy, muted colours
/// in the spirit of the original game. Screens never set colours or sizes
/// themselves; they use the theme and the <see cref="Ui"/> helpers.
/// </summary>
public static class GameTheme
{
    public static readonly Color Background = new(0.10f, 0.09f, 0.075f, 0.94f);
    public static readonly Color BackgroundLight = new(0.17f, 0.15f, 0.12f, 0.96f);
    public static readonly Color Border = new(0.46f, 0.38f, 0.25f);
    public static readonly Color Text = new(0.93f, 0.89f, 0.80f);
    public static readonly Color TextDim = new(0.70f, 0.66f, 0.58f);
    public static readonly Color Accent = new(0.88f, 0.68f, 0.32f);
    public static readonly Color Danger = new(0.85f, 0.35f, 0.28f);
    public static readonly Color Good = new(0.55f, 0.78f, 0.42f);

    public const int FontSize = 16;
    public const int SmallFontSize = 13;
    public const int TitleFontSize = 24;
    public const int HeroFontSize = 54;

    private static Theme? _theme;

    public static Theme Theme => _theme ??= Build();

    public static StyleBoxFlat PanelStyle(Color? background = null, int padding = 12) => new()
    {
        BgColor = background ?? Background,
        BorderColor = Border,
        BorderWidthLeft = 1,
        BorderWidthTop = 1,
        BorderWidthRight = 1,
        BorderWidthBottom = 1,
        CornerRadiusTopLeft = 6,
        CornerRadiusTopRight = 6,
        CornerRadiusBottomLeft = 6,
        CornerRadiusBottomRight = 6,
        ContentMarginLeft = padding,
        ContentMarginRight = padding,
        ContentMarginTop = padding * 0.75f,
        ContentMarginBottom = padding * 0.75f,
    };

    private static Theme Build()
    {
        var theme = new Theme { DefaultFontSize = FontSize };

        theme.SetStylebox("panel", "PanelContainer", PanelStyle());
        theme.SetStylebox("panel", "Panel", PanelStyle());
        theme.SetColor("font_color", "Label", Text);

        Button(theme, "Button");
        Button(theme, "OptionButton");
        theme.SetConstant("h_separation", "Button", 8);

        StyleBoxFlat field = PanelStyle(new Color(0.06f, 0.055f, 0.045f, 0.95f), 8);
        theme.SetStylebox("normal", "LineEdit", field);
        StyleBoxFlat fieldFocus = PanelStyle(new Color(0.06f, 0.055f, 0.045f, 0.95f), 8);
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

        return theme;
    }

    private static void Button(Theme theme, string type)
    {
        theme.SetStylebox("normal", type, PanelStyle(BackgroundLight, 10));
        StyleBoxFlat hover = PanelStyle(new Color(0.25f, 0.21f, 0.15f, 0.98f), 10);
        hover.BorderColor = Accent;
        theme.SetStylebox("hover", type, hover);
        theme.SetStylebox("pressed", type, PanelStyle(new Color(0.32f, 0.26f, 0.16f, 0.98f), 10));
        theme.SetStylebox("focus", type, new StyleBoxEmpty());
        StyleBoxFlat disabled = PanelStyle(new Color(0.12f, 0.11f, 0.09f, 0.7f), 10);
        disabled.BorderColor = Border with { A = 0.35f };
        theme.SetStylebox("disabled", type, disabled);
        theme.SetColor("font_color", type, Text);
        theme.SetColor("font_hover_color", type, Accent);
        theme.SetColor("font_pressed_color", type, Accent);
        theme.SetColor("font_disabled_color", type, TextDim with { A = 0.5f });
    }
}

using System.Globalization;
using System.Text;
using Godot;

namespace Emberfold.Game;

/// <summary>The status icons, in the order they sit in the atlas.</summary>
public enum StatusIcon
{
    Hunger,
    Cold,
    Nobody,
    TurnedOff,
    Paused,
    AtLimit,
    MissingGoods,
    NoRoom,
    DepositSpent,
    Sick,
    NoTool,

    /// <summary>A building worn below the warning condition (task 32.6).</summary>
    NeedsRepair,
}

/// <summary>
/// Draws the status icons into one row of cells at start-up, from SVG written
/// here (no image files, as with the rest of the art, D20). Each icon is a dark
/// map marker with a pointer towards what it is about, a ring in the colour of
/// how pressing it is, and a line sign: red for what hurts people, amber for
/// what the player should see to, slate for what the player chose. Each marker
/// keeps a margin in its cell so that the smaller mipmaps do not bleed into the
/// neighbours.
/// </summary>
public static class StatusIconAtlas
{
    public const int Cell = 128;
    public const int Count = (int)StatusIcon.NeedsRepair + 1;

    // The panels' colours (GameTheme): the dark of the background, the cream of the text.
    private const string Body = "#1a1712";
    private const string Sign = "#f5efe3";

    private const string Urgent = "#ef6a55";
    private const string Attention = "#e7b24e";
    private const string Chosen = "#a3acb8";
    private const string Ice = "#8fd0ff";

    public static ImageTexture Build()
    {
        Image image = BuildImage();
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>The atlas with its mipmaps (one row of <see cref="Count"/> cells).</summary>
    public static Image BuildImage()
    {
        Image image = Image.CreateEmpty(Cell * Count, Cell, false, Image.Format.Rgba8);
        Error error = image.LoadSvgFromString(Svg());
        if (error != Error.Ok)
        {
            throw new InvalidOperationException($"The status icons did not draw: {error}");
        }

        image.Convert(Image.Format.Rgba8);
        image.GenerateMipmaps();
        return image;
    }

    /// <summary>
    /// For the UI tour: the icons on grass and on snow, at full size and at the
    /// size they have on screen from afar, to judge them side by side.
    /// </summary>
    public static Image Preview()
    {
        Image atlas = BuildImage();
        atlas.ClearMipmaps();
        const int Small = 36;
        int band = Cell + Small + 24;
        int width = (Cell * Count) + 32;
        Image preview = Image.CreateEmpty(width, band * 2, false, Image.Format.Rgba8);
        preview.FillRect(new Rect2I(0, 0, width, band), new Color(0.34f, 0.47f, 0.22f));
        preview.FillRect(new Rect2I(0, band, width, band), new Color(0.88f, 0.9f, 0.93f));

        Image small = (Image)atlas.Duplicate();
        small.Resize(Small * Count, Small, Image.Interpolation.Lanczos);
        for (int i = 0; i < Count; i++)
        {
            for (int row = 0; row < 2; row++)
            {
                int top = (row * band) + 8;
                preview.BlendRect(atlas, new Rect2I(i * Cell, 0, Cell, Cell), new Vector2I(16 + (i * Cell), top));
                preview.BlendRect(small, new Rect2I(i * Small, 0, Small, Small), new Vector2I(16 + (i * Cell) + ((Cell - Small) / 2), top + Cell + 4));
            }
        }

        return preview;
    }

    private static string Svg()
    {
        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture, $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{Cell * Count}\" height=\"{Cell}\" viewBox=\"0 0 {Cell * Count} {Cell}\">");

        Marker(svg, StatusIcon.Hunger, Urgent,
            // A bowl of hot food.
            Stroke("M30,56 H98") +
            Stroke("M36,56 C36,76 50,86 64,86 C78,86 92,76 92,56") +
            Stroke("M50,44 C44,38 56,32 50,24 M64,44 C58,38 70,32 64,24 M78,44 C72,38 84,32 78,24", width: 5));

        Marker(svg, StatusIcon.Cold, Urgent,
            // A thermometer run low.
            Stroke("M56,64 V32 A8,8 0 0 1 72,32 V64 A14,14 0 1 1 56,64 Z") +
            $"<circle cx=\"64\" cy=\"76\" r=\"7\" fill=\"{Ice}\"/>" +
            Stroke("M64,76 V58", Ice) +
            Stroke("M82,36 H90 M82,48 H90 M82,60 H88", width: 5));

        Marker(svg, StatusIcon.Nobody, Attention,
            // An empty place for a worker: a figure and a plus.
            Stroke("M54,40 m-12,0 a12,12 0 1 0 24,0 a12,12 0 1 0 -24,0") +
            Stroke("M30,86 C30,68 41,60 54,60 C67,60 78,68 78,86") +
            Stroke("M92,34 V58 M80,46 H104"));

        Marker(svg, StatusIcon.TurnedOff, Chosen,
            // The power sign.
            Stroke("M48.6,38.4 A25,25 0 1 0 79.4,38.4") +
            Stroke("M64,26 V56"));

        Marker(svg, StatusIcon.Paused, Chosen,
            $"<rect x=\"45\" y=\"32\" width=\"13\" height=\"46\" rx=\"5\" fill=\"{Sign}\"/>" +
            $"<rect x=\"70\" y=\"32\" width=\"13\" height=\"46\" rx=\"5\" fill=\"{Sign}\"/>");

        Marker(svg, StatusIcon.AtLimit, Chosen,
            // A gauge with the needle at its end.
            Stroke("M33,74 A31,31 0 0 1 95,74") +
            Stroke("M64,74 L89,60") +
            $"<circle cx=\"64\" cy=\"74\" r=\"7\" fill=\"{Sign}\"/>" +
            Stroke("M41,52 L36,48 M64,43 V36 M87,52 L92,48", width: 5));

        Marker(svg, StatusIcon.MissingGoods, Attention,
            // An empty crate, drawn in dashes.
            Stroke("M64,26 L92,40 L64,54 L36,40 Z") +
            Stroke("M36,40 V70 L64,84 L92,70 V40 M64,54 V84", dash: "9 7"));

        Marker(svg, StatusIcon.NoRoom, Attention,
            // A bin filled to the brim.
            Stroke("M32,34 V84 H96 V34") +
            $"<rect x=\"42\" y=\"66\" width=\"44\" height=\"10\" rx=\"3\" fill=\"{Sign}\"/>" +
            $"<rect x=\"42\" y=\"51\" width=\"44\" height=\"10\" rx=\"3\" fill=\"{Sign}\"/>" +
            $"<rect x=\"42\" y=\"36\" width=\"44\" height=\"10\" rx=\"3\" fill=\"{Sign}\"/>" +
            $"<rect x=\"48\" y=\"21\" width=\"32\" height=\"10\" rx=\"3\" fill=\"{Sign}\"/>");

        Marker(svg, StatusIcon.DepositSpent, Chosen,
            // A pick laid over bare ground.
            Stroke("M42,80 L80,36") +
            Stroke("M60,26 Q88,26 98,52") +
            Stroke("M28,90 H100", width: 5));

        Marker(svg, StatusIcon.Sick, Urgent,
            // A germ.
            Germ());

        Marker(svg, StatusIcon.NoTool, Attention,
            // A wrench.
            Stroke("M40,86 L68,58", width: 11) +
            Stroke("M80,46 m-14,0 a14,14 0 1 0 28,0 a14,14 0 1 0 -28,0", width: 8) +
            $"<rect x=\"84\" y=\"26\" width=\"12\" height=\"20\" fill=\"{Body}\" transform=\"rotate(45 90 36)\"/>");

        Marker(svg, StatusIcon.NeedsRepair, Attention,
            // A hammer over a cracked wall.
            Stroke("M30,86 H98") +
            Stroke("M44,86 V62 H60 V86 M76,86 V70 H98") +
            Stroke("M52,54 L44,42 L56,34 L48,22", width: 5) +
            Stroke("M72,40 L96,16", width: 8) +
            Stroke("M80,14 L102,36", width: 11));

        svg.Append("</svg>");
        return svg.ToString();
    }

    /// <summary>The marker of one cell: a rounded tag with a pointer below, and the sign inside.</summary>
    private static void Marker(StringBuilder svg, StatusIcon icon, string ring, string sign)
    {
        const string Shape = "M42,8 H86 A27,27 0 0 1 113,35 V73 A27,27 0 0 1 86,100 H76 L64,117 L52,100 H42 A27,27 0 0 1 15,73 V35 A27,27 0 0 1 42,8 Z";
        svg.Append(CultureInfo.InvariantCulture, $"<g transform=\"translate({(int)icon * Cell},0)\">");
        // A soft dark edge first, so the marker stands out on snow as on grass.
        svg.Append(CultureInfo.InvariantCulture, $"<path d=\"{Shape}\" fill=\"none\" stroke=\"#000\" stroke-opacity=\"0.35\" stroke-width=\"12\" stroke-linejoin=\"round\"/>");
        svg.Append(CultureInfo.InvariantCulture, $"<path d=\"{Shape}\" fill=\"{Body}\" fill-opacity=\"0.92\" stroke=\"{ring}\" stroke-width=\"6\" stroke-linejoin=\"round\"/>");
        svg.Append(sign);
        svg.Append("</g>");
    }

    private static string Stroke(string path, string colour = Sign, float width = 7f, string? dash = null)
    {
        string dashes = dash == null ? string.Empty : $" stroke-dasharray=\"{dash}\"";
        return string.Create(CultureInfo.InvariantCulture,
            $"<path d=\"{path}\" fill=\"none\" stroke=\"{colour}\" stroke-width=\"{width}\" stroke-linecap=\"round\" stroke-linejoin=\"round\"{dashes}/>");
    }

    private static string Germ()
    {
        var germ = new StringBuilder();
        germ.Append(Stroke("M64,54 m-15,0 a15,15 0 1 0 30,0 a15,15 0 1 0 -30,0"));
        for (int spoke = 0; spoke < 8; spoke++)
        {
            float angle = spoke * Mathf.Pi / 4f;
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);
            germ.Append(Stroke(string.Create(CultureInfo.InvariantCulture, $"M{64 + (cos * 15):0.0},{54 + (sin * 15):0.0} L{64 + (cos * 25):0.0},{54 + (sin * 25):0.0}"), width: 5));
            germ.Append(CultureInfo.InvariantCulture, $"<circle cx=\"{64 + (cos * 28):0.0}\" cy=\"{54 + (sin * 28):0.0}\" r=\"5\" fill=\"{Sign}\"/>");
        }

        germ.Append(CultureInfo.InvariantCulture, $"<circle cx=\"59\" cy=\"50\" r=\"4\" fill=\"{Sign}\"/>");
        germ.Append(CultureInfo.InvariantCulture, $"<circle cx=\"69\" cy=\"60\" r=\"3\" fill=\"{Sign}\"/>");
        return germ.ToString();
    }
}

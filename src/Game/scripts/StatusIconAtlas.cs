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
}

/// <summary>
/// Draws the status icons into one row of cells at start-up: a white sign on a
/// coloured disc with a dark rim. Each disc keeps a margin in its cell so that
/// the smaller mipmaps do not bleed into the neighbours.
/// </summary>
public static class StatusIconAtlas
{
    public const int Cell = 64;
    public const int Count = (int)StatusIcon.NoTool + 1;
    private const int Margin = 4;

    private static readonly Color Rim = new(0.1f, 0.08f, 0.06f);
    private static readonly Color White = new(1f, 1f, 1f);

    public static ImageTexture Build()
    {
        Image image = Image.CreateEmpty(Cell * Count, Cell, false, Image.Format.Rgba8);
        var orange = new Color(0.86f, 0.52f, 0.16f);
        var blue = new Color(0.30f, 0.55f, 0.85f);
        var amber = new Color(0.78f, 0.58f, 0.08f); // a building that needs looking at
        var grey = new Color(0.42f, 0.42f, 0.44f);  // the player's own doing
        var red = new Color(0.76f, 0.22f, 0.18f);
        var brown = new Color(0.50f, 0.36f, 0.22f);

        // Hunger: fork and knife.
        Disc(image, StatusIcon.Hunger, orange);
        Line(image, StatusIcon.Hunger, 24, 17, 24, 47, 3);
        Line(image, StatusIcon.Hunger, 19, 17, 19, 28, 2);
        Line(image, StatusIcon.Hunger, 29, 17, 29, 28, 2);
        Line(image, StatusIcon.Hunger, 19, 28, 29, 28, 2);
        Line(image, StatusIcon.Hunger, 40, 17, 40, 47, 3);
        Line(image, StatusIcon.Hunger, 40, 17, 44, 30, 3);

        // Cold: snowflake.
        Disc(image, StatusIcon.Cold, blue);
        for (int arm = 0; arm < 6; arm++)
        {
            float angle = arm * Mathf.Pi / 3f;
            Line(image, StatusIcon.Cold, 32, 32, 32 + (int)(Mathf.Cos(angle) * 17f), 32 + (int)(Mathf.Sin(angle) * 17f), 3);
        }

        // Nobody at work: a question mark.
        Disc(image, StatusIcon.Nobody, amber);
        Line(image, StatusIcon.Nobody, 24, 24, 27, 19, 5);
        Line(image, StatusIcon.Nobody, 27, 19, 33, 17, 5);
        Line(image, StatusIcon.Nobody, 33, 17, 39, 20, 5);
        Line(image, StatusIcon.Nobody, 39, 20, 40, 25, 5);
        Line(image, StatusIcon.Nobody, 40, 25, 32, 33, 5);
        Line(image, StatusIcon.Nobody, 32, 33, 32, 37, 5);
        Box(image, StatusIcon.Nobody, 30, 44, 35, 49);

        // Turned off: a stop sign.
        Disc(image, StatusIcon.TurnedOff, red);
        Box(image, StatusIcon.TurnedOff, 22, 22, 42, 42);

        // Paused: two bars.
        Disc(image, StatusIcon.Paused, grey);
        Box(image, StatusIcon.Paused, 22, 19, 28, 45);
        Box(image, StatusIcon.Paused, 36, 19, 42, 45);

        // At the production limit: an arrow up against a bar.
        Disc(image, StatusIcon.AtLimit, grey);
        Box(image, StatusIcon.AtLimit, 20, 16, 44, 20);
        Line(image, StatusIcon.AtLimit, 32, 26, 32, 47, 5);
        Line(image, StatusIcon.AtLimit, 32, 25, 23, 35, 4);
        Line(image, StatusIcon.AtLimit, 32, 25, 41, 35, 4);

        // Missing materials: a struck-out circle.
        Disc(image, StatusIcon.MissingGoods, amber);
        for (int step = 0; step < 24; step++)
        {
            float a = step * Mathf.Tau / 24f;
            float b = (step + 1) * Mathf.Tau / 24f;
            Line(image, StatusIcon.MissingGoods, 32 + (int)(Mathf.Cos(a) * 15f), 32 + (int)(Mathf.Sin(a) * 15f), 32 + (int)(Mathf.Cos(b) * 15f), 32 + (int)(Mathf.Sin(b) * 15f), 4);
        }

        Line(image, StatusIcon.MissingGoods, 22, 22, 42, 42, 5);

        // Nowhere to store: a heap of boxes with no room left.
        Disc(image, StatusIcon.NoRoom, amber);
        Box(image, StatusIcon.NoRoom, 18, 34, 31, 46);
        Box(image, StatusIcon.NoRoom, 33, 34, 46, 46);
        Box(image, StatusIcon.NoRoom, 26, 20, 38, 32);

        // Deposit spent: an arrow down to bare ground.
        Disc(image, StatusIcon.DepositSpent, grey);
        Line(image, StatusIcon.DepositSpent, 32, 16, 32, 36, 5);
        Line(image, StatusIcon.DepositSpent, 32, 38, 23, 29, 4);
        Line(image, StatusIcon.DepositSpent, 32, 38, 41, 29, 4);
        Box(image, StatusIcon.DepositSpent, 19, 44, 45, 48);

        // Sick: a cross.
        Disc(image, StatusIcon.Sick, red);
        Box(image, StatusIcon.Sick, 27, 18, 37, 46);
        Box(image, StatusIcon.Sick, 18, 27, 46, 37);

        // Working without a tool: a hammer, tilted so it does not read as a letter.
        Disc(image, StatusIcon.NoTool, brown);
        Line(image, StatusIcon.NoTool, 21, 45, 35, 31, 5);  // handle
        Line(image, StatusIcon.NoTool, 30, 19, 45, 34, 9);  // head, across the handle
        Line(image, StatusIcon.NoTool, 30, 19, 23, 21, 3);  // claw

        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private static void Disc(Image image, StatusIcon icon, Color color)
    {
        int ox = (int)icon * Cell;
        float r = (Cell / 2f) - Margin;
        for (int y = 0; y < Cell; y++)
        {
            for (int x = 0; x < Cell; x++)
            {
                float dx = x + 0.5f - (Cell / 2f);
                float dy = y + 0.5f - (Cell / 2f);
                float d = Mathf.Sqrt((dx * dx) + (dy * dy));
                if (d <= r)
                {
                    image.SetPixel(ox + x, y, d > r - 3f ? Rim : color);
                }
            }
        }
    }

    private static void Box(Image image, StatusIcon icon, int x0, int y0, int x1, int y1)
    {
        int ox = (int)icon * Cell;
        for (int y = y0; y < y1; y++)
        {
            for (int x = x0; x < x1; x++)
            {
                image.SetPixel(ox + x, y, White);
            }
        }
    }

    private static void Line(Image image, StatusIcon icon, int x0, int y0, int x1, int y1, int thickness)
    {
        int ox = (int)icon * Cell;
        int steps = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
        for (int i = 0; i <= steps; i++)
        {
            float t = steps == 0 ? 0f : (float)i / steps;
            int x = (int)Mathf.Round(x0 + ((x1 - x0) * t));
            int y = (int)Mathf.Round(y0 + ((y1 - y0) * t));
            for (int dy = -thickness / 2; dy <= thickness / 2; dy++)
            {
                for (int dx = -thickness / 2; dx <= thickness / 2; dx++)
                {
                    image.SetPixel(ox + Math.Clamp(x + dx, 0, Cell - 1), Math.Clamp(y + dy, 0, Cell - 1), White);
                }
            }
        }
    }
}

using Godot;

namespace Banished2.Game.UI;

/// <summary>
/// The drawing of a skill (task 21.8): simple line pictures made in code, in one colour
/// on a round badge, so they match the theme and need no image files. Drawn only when
/// something changes, never per frame.
/// </summary>
public partial class SkillIcon : Control
{
    private string _icon = string.Empty;
    private Color _ink = GameTheme.Text;
    private Color _badge = GameTheme.BackgroundLight;
    private Color _ring = GameTheme.Border;

    public SkillIcon()
        : this(32f)
    {
    }

    public SkillIcon(float size)
    {
        CustomMinimumSize = new Vector2(size, size);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>Which drawing, its line colour, the badge behind it and the ring around it.</summary>
    public void Set(string icon, Color ink, Color badge, Color ring)
    {
        if (icon == _icon && ink == _ink && badge == _badge && ring == _ring)
        {
            return;
        }

        _icon = icon;
        _ink = ink;
        _badge = badge;
        _ring = ring;
        QueueRedraw();
    }

    private float S => Math.Min(Size.X, Size.Y);

    private Vector2 P(float x, float y) => new(x * S, y * S);

    private float W => Math.Max(1.5f, S * 0.065f);

    private void Line(float x0, float y0, float x1, float y1, float width = 1f) => DrawLine(P(x0, y0), P(x1, y1), _ink, W * width, true);

    private void Dot(float x, float y, float r) => DrawCircle(P(x, y), r * S, _ink);

    private void Ring(float x, float y, float r, float width = 1f) => DrawArc(P(x, y), r * S, 0f, Mathf.Tau, 32, _ink, W * width, true);

    private void Arc(float x, float y, float r, float fromDegrees, float toDegrees, float width = 1f) =>
        DrawArc(P(x, y), r * S, Mathf.DegToRad(fromDegrees), Mathf.DegToRad(toDegrees), 24, _ink, W * width, true);

    private void Shape(params float[] xy)
    {
        var points = new Vector2[xy.Length / 2];
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = P(xy[i * 2], xy[(i * 2) + 1]);
        }

        DrawColoredPolygon(points, _ink);
    }

    private void Outline(params float[] xy)
    {
        var points = new Vector2[(xy.Length / 2) + 1];
        for (int i = 0; i < points.Length - 1; i++)
        {
            points[i] = P(xy[i * 2], xy[(i * 2) + 1]);
        }

        points[^1] = points[0];
        DrawPolyline(points, _ink, W, true);
    }

    private void Box(float x, float y, float w, float h, bool filled = false) =>
        DrawRect(new Rect2(P(x, y), new Vector2(w * S, h * S)), _ink, filled, filled ? -1f : W, true);

    public override void _Draw()
    {
        DrawCircle(P(0.5f, 0.5f), 0.48f * S, _badge);
        DrawArc(P(0.5f, 0.5f), 0.47f * S, 0f, Mathf.Tau, 48, _ring, Math.Max(1.5f, S * 0.04f), true);
        switch (_icon)
        {
            case "Sickle":
                Arc(0.52f, 0.46f, 0.22f, 180f, 380f, 1.3f);
                Line(0.32f, 0.5f, 0.24f, 0.78f, 1.4f);
                break;
            case "Grain":
                Line(0.5f, 0.8f, 0.5f, 0.24f);
                for (int i = 0; i < 4; i++)
                {
                    float y = 0.3f + (i * 0.1f);
                    Dot(0.43f, y, 0.045f);
                    Dot(0.57f, y, 0.045f);
                }

                Dot(0.5f, 0.24f, 0.045f);
                break;
            case "Soil":
                Line(0.2f, 0.62f, 0.8f, 0.62f);
                Line(0.24f, 0.72f, 0.76f, 0.72f);
                Line(0.3f, 0.82f, 0.7f, 0.82f);
                Line(0.5f, 0.62f, 0.5f, 0.34f);
                Shape(0.5f, 0.42f, 0.34f, 0.3f, 0.5f, 0.34f);
                Shape(0.5f, 0.38f, 0.68f, 0.26f, 0.5f, 0.3f);
                break;
            case "Animal":
                Shape(0.22f, 0.42f, 0.66f, 0.42f, 0.7f, 0.62f, 0.22f, 0.62f);
                Dot(0.74f, 0.38f, 0.09f);
                Line(0.28f, 0.62f, 0.28f, 0.76f);
                Line(0.38f, 0.62f, 0.38f, 0.76f);
                Line(0.56f, 0.62f, 0.56f, 0.76f);
                Line(0.64f, 0.62f, 0.64f, 0.76f);
                Line(0.22f, 0.46f, 0.16f, 0.58f);
                break;
            case "Wool":
                Dot(0.36f, 0.52f, 0.12f);
                Dot(0.5f, 0.44f, 0.13f);
                Dot(0.64f, 0.52f, 0.12f);
                Dot(0.43f, 0.6f, 0.11f);
                Dot(0.57f, 0.6f, 0.11f);
                Line(0.4f, 0.68f, 0.4f, 0.8f);
                Line(0.6f, 0.68f, 0.6f, 0.8f);
                break;
            case "Bowl":
                Shape(0.2f, 0.52f, 0.8f, 0.52f, 0.72f, 0.66f, 0.6f, 0.74f, 0.4f, 0.74f, 0.28f, 0.66f);
                Arc(0.4f, 0.36f, 0.06f, 90f, 270f);
                Arc(0.4f, 0.24f, 0.06f, -90f, 90f);
                Arc(0.6f, 0.36f, 0.06f, 90f, 270f);
                Arc(0.6f, 0.24f, 0.06f, -90f, 90f);
                break;
            case "Jar":
                Outline(0.32f, 0.36f, 0.68f, 0.36f, 0.7f, 0.8f, 0.3f, 0.8f);
                Box(0.38f, 0.26f, 0.24f, 0.1f, filled: true);
                Line(0.34f, 0.56f, 0.66f, 0.56f);
                break;
            case "Barn":
                Outline(0.22f, 0.8f, 0.22f, 0.46f, 0.5f, 0.24f, 0.78f, 0.46f, 0.78f, 0.8f);
                Outline(0.4f, 0.8f, 0.4f, 0.58f, 0.6f, 0.58f, 0.6f, 0.8f);
                Line(0.4f, 0.58f, 0.6f, 0.8f, 0.7f);
                Line(0.6f, 0.58f, 0.4f, 0.8f, 0.7f);
                break;
            case "Shield":
                Outline(0.5f, 0.2f, 0.76f, 0.3f, 0.72f, 0.56f, 0.5f, 0.8f, 0.28f, 0.56f, 0.24f, 0.3f);
                Line(0.38f, 0.5f, 0.47f, 0.6f, 1.1f);
                Line(0.47f, 0.6f, 0.64f, 0.38f, 1.1f);
                break;
            case "Basket":
                Shape(0.24f, 0.52f, 0.76f, 0.52f, 0.68f, 0.78f, 0.32f, 0.78f);
                Arc(0.5f, 0.52f, 0.2f, 180f, 360f);
                Dot(0.4f, 0.46f, 0.06f);
                Dot(0.52f, 0.44f, 0.06f);
                Dot(0.62f, 0.47f, 0.05f);
                break;
            case "Axe":
                Line(0.3f, 0.8f, 0.64f, 0.26f, 1.3f);
                Shape(0.56f, 0.24f, 0.78f, 0.3f, 0.72f, 0.5f, 0.6f, 0.4f);
                break;
            case "Needle":
                Line(0.28f, 0.76f, 0.7f, 0.26f, 1f);
                Ring(0.68f, 0.28f, 0.05f, 0.7f);
                Arc(0.42f, 0.5f, 0.2f, 120f, 300f, 0.6f);
                break;
            case "Coat":
                Shape(0.38f, 0.22f, 0.62f, 0.22f, 0.8f, 0.36f, 0.74f, 0.5f, 0.66f, 0.44f, 0.66f, 0.8f, 0.34f, 0.8f, 0.34f, 0.44f, 0.26f, 0.5f, 0.2f, 0.36f);
                DrawLine(P(0.5f, 0.24f), P(0.5f, 0.8f), _badge, W, true);
                break;
            case "Snow":
                for (int i = 0; i < 3; i++)
                {
                    float a = i * Mathf.Pi / 3f;
                    Vector2 d = new(Mathf.Cos(a) * 0.28f, Mathf.Sin(a) * 0.28f);
                    Line(0.5f - d.X, 0.5f - d.Y, 0.5f + d.X, 0.5f + d.Y);
                }

                Dot(0.5f, 0.5f, 0.05f);
                break;
            case "Herb":
                Arc(0.68f, 0.78f, 0.36f, 180f, 250f);
                Shape(0.42f, 0.5f, 0.24f, 0.42f, 0.3f, 0.56f);
                Shape(0.48f, 0.38f, 0.62f, 0.24f, 0.64f, 0.38f);
                Shape(0.38f, 0.66f, 0.2f, 0.66f, 0.3f, 0.76f);
                break;
            case "Heart":
                Dot(0.4f, 0.42f, 0.13f);
                Dot(0.6f, 0.42f, 0.13f);
                Shape(0.28f, 0.47f, 0.72f, 0.47f, 0.5f, 0.76f);
                break;
            case "Tree":
                Box(0.46f, 0.64f, 0.08f, 0.16f, filled: true);
                Shape(0.5f, 0.2f, 0.7f, 0.46f, 0.3f, 0.46f);
                Shape(0.5f, 0.34f, 0.76f, 0.66f, 0.24f, 0.66f);
                break;
            case "Hammer":
                Line(0.34f, 0.8f, 0.6f, 0.4f, 1.3f);
                Shape(0.42f, 0.3f, 0.66f, 0.22f, 0.78f, 0.42f, 0.54f, 0.5f);
                break;
            case "Pick":
                Line(0.32f, 0.8f, 0.58f, 0.34f, 1.3f);
                Arc(0.58f, 0.56f, 0.3f, 220f, 330f, 1.4f);
                break;
            case "Rock":
                Shape(0.22f, 0.7f, 0.3f, 0.44f, 0.5f, 0.3f, 0.7f, 0.38f, 0.8f, 0.62f, 0.66f, 0.76f, 0.36f, 0.78f);
                DrawLine(P(0.5f, 0.3f), P(0.46f, 0.56f), _badge, W * 0.8f, true);
                DrawLine(P(0.46f, 0.56f), P(0.66f, 0.76f), _badge, W * 0.8f, true);
                break;
            case "Anvil":
                Shape(0.2f, 0.36f, 0.78f, 0.36f, 0.66f, 0.5f, 0.58f, 0.5f, 0.58f, 0.64f, 0.7f, 0.76f, 0.3f, 0.76f, 0.42f, 0.64f, 0.42f, 0.5f, 0.32f, 0.5f);
                break;
            case "Tool":
                Line(0.28f, 0.76f, 0.58f, 0.44f, 1.3f);
                Arc(0.66f, 0.36f, 0.13f, 70f, 380f, 1.2f);
                break;
            case "Gear":
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.Pi / 4f;
                    Line(0.5f + (Mathf.Cos(a) * 0.2f), 0.5f + (Mathf.Sin(a) * 0.2f), 0.5f + (Mathf.Cos(a) * 0.3f), 0.5f + (Mathf.Sin(a) * 0.3f), 1.6f);
                }

                Ring(0.5f, 0.5f, 0.2f, 1.1f);
                Dot(0.5f, 0.5f, 0.06f);
                break;
            case "House":
                Outline(0.24f, 0.8f, 0.24f, 0.5f, 0.5f, 0.26f, 0.76f, 0.5f, 0.76f, 0.8f);
                Box(0.44f, 0.6f, 0.12f, 0.2f, filled: true);
                Line(0.62f, 0.38f, 0.62f, 0.26f, 1.2f);
                break;
            case "Brick":
                Box(0.22f, 0.32f, 0.56f, 0.12f);
                Box(0.22f, 0.44f, 0.28f, 0.12f);
                Box(0.5f, 0.44f, 0.28f, 0.12f);
                Box(0.22f, 0.56f, 0.56f, 0.12f);
                Box(0.22f, 0.68f, 0.28f, 0.12f);
                Box(0.5f, 0.68f, 0.28f, 0.12f);
                break;
            case "Flame":
                Shape(0.5f, 0.18f, 0.66f, 0.42f, 0.7f, 0.62f, 0.6f, 0.78f, 0.4f, 0.78f, 0.3f, 0.62f, 0.36f, 0.44f, 0.44f, 0.52f);
                DrawCircle(P(0.5f, 0.66f), 0.07f * S, _badge);
                break;
            case "Sack":
                Shape(0.42f, 0.34f, 0.58f, 0.34f, 0.74f, 0.56f, 0.72f, 0.76f, 0.28f, 0.76f, 0.26f, 0.56f);
                Line(0.4f, 0.3f, 0.6f, 0.3f, 1.2f);
                Shape(0.44f, 0.3f, 0.5f, 0.2f, 0.56f, 0.3f);
                break;
            case "Book":
                Outline(0.5f, 0.34f, 0.24f, 0.3f, 0.24f, 0.72f, 0.5f, 0.76f, 0.76f, 0.72f, 0.76f, 0.3f);
                Line(0.5f, 0.34f, 0.5f, 0.76f);
                Line(0.3f, 0.44f, 0.44f, 0.46f, 0.6f);
                Line(0.3f, 0.56f, 0.44f, 0.58f, 0.6f);
                Line(0.56f, 0.46f, 0.7f, 0.44f, 0.6f);
                break;
            case "Ship":
                Shape(0.2f, 0.62f, 0.8f, 0.62f, 0.68f, 0.76f, 0.32f, 0.76f);
                Line(0.5f, 0.62f, 0.5f, 0.2f);
                Shape(0.52f, 0.24f, 0.72f, 0.56f, 0.52f, 0.56f);
                Shape(0.48f, 0.32f, 0.48f, 0.56f, 0.32f, 0.56f);
                break;
            case "Coin":
                Ring(0.5f, 0.5f, 0.26f, 1.2f);
                Ring(0.5f, 0.5f, 0.17f, 0.6f);
                Line(0.5f, 0.38f, 0.5f, 0.62f);
                break;
            case "Scroll":
                Box(0.3f, 0.28f, 0.4f, 0.44f);
                Ring(0.3f, 0.28f, 0.05f, 0.8f);
                Ring(0.7f, 0.72f, 0.05f, 0.8f);
                Line(0.36f, 0.4f, 0.62f, 0.4f, 0.6f);
                Line(0.36f, 0.5f, 0.62f, 0.5f, 0.6f);
                Line(0.36f, 0.6f, 0.54f, 0.6f, 0.6f);
                break;
            case "Mug":
                Box(0.3f, 0.36f, 0.32f, 0.42f, filled: true);
                Arc(0.62f, 0.56f, 0.11f, -90f, 90f, 1.2f);
                Dot(0.36f, 0.32f, 0.07f);
                Dot(0.46f, 0.3f, 0.08f);
                Dot(0.56f, 0.32f, 0.07f);
                break;
            case "Smile":
                Ring(0.5f, 0.5f, 0.27f, 1.1f);
                Dot(0.41f, 0.43f, 0.04f);
                Dot(0.59f, 0.43f, 0.04f);
                Arc(0.5f, 0.5f, 0.15f, 20f, 160f, 1.1f);
                break;
            case "Cradle":
                Arc(0.5f, 0.46f, 0.26f, 10f, 170f, 1.4f);
                Line(0.26f, 0.78f, 0.74f, 0.78f);
                Line(0.32f, 0.64f, 0.28f, 0.78f);
                Line(0.68f, 0.64f, 0.72f, 0.78f);
                Dot(0.5f, 0.4f, 0.09f);
                break;
            default:
                Dot(0.5f, 0.5f, 0.12f);
                break;
        }
    }
}

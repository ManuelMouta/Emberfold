using Godot;

namespace Banished2.Game.Art;

/// <summary>
/// Villagers and animals. An adult stands about 1.05 units tall and faces +Z.
/// </summary>
/// <remarks>
/// For villager.gdshader the vertex colour alpha names the part (1 = main
/// clothing, 0.75 = second garment, 0.5 = hair, 0 = its own colour) and the
/// tag names the limb it swings when walking (1, 2 = legs; 3, 4 = arms),
/// about the hip (y = 0.5) or the shoulder (y = 0.8).
/// </remarks>
public static class PeopleModels
{
    public const float HipY = 0.5f;
    public const float ShoulderY = 0.8f;

    private const float Main = 1f;
    private const float Second = 0.75f;
    private const float Hair = 0.5f;
    private const float Own = 0f;

    private static readonly Color Skin = new(0.87f, 0.68f, 0.54f);
    private static readonly Color Leather = new(0.22f, 0.15f, 0.10f);
    private static readonly Color White = new(1f, 1f, 1f);

    public static ArrayMesh Man()
    {
        var b = new ModelBuilder();
        foreach (float side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            b.Tag = side < 0f ? 1f : 2f;
            b.Part = Second;
            b.Cylinder(new Vector3(0.075f * side, HipY, 0f), new Vector3(0.08f * side, 0.1f, 0f), 0.075f, 0.055f, 6, Surface.Plain, White);
            b.Part = Own;
            b.Blob(new Vector3(0.08f * side, 0.055f, 0.025f), new Vector3(0.06f, 0.055f, 0.105f), 3, 6, Surface.Plain, Leather);
        }

        b.Tag = 0f;
        b.Part = Main;
        b.Cylinder(new Vector3(0f, 0.38f, 0f), new Vector3(0f, 0.6f, 0f), 0.165f, 0.15f, 8, Surface.Plain, White); // tunic skirt
        b.Cylinder(new Vector3(0f, 0.6f, 0f), new Vector3(0f, 0.8f, 0f), 0.15f, 0.175f, 8, Surface.Plain, White);
        b.Blob(new Vector3(0f, 0.8f, 0f), new Vector3(0.2f, 0.07f, 0.12f), 3, 8, Surface.Plain, White);
        b.Part = Own;
        b.Cylinder(new Vector3(0f, 0.5f, 0f), new Vector3(0f, 0.54f, 0f), 0.16f, 0.158f, 8, Surface.Plain, Leather);
        Arms(b, 0.2f, 0.052f);
        Head(b, 0f);
        b.Part = Hair;
        b.Blob(new Vector3(0f, 0.985f, -0.02f), new Vector3(0.105f, 0.09f, 0.105f), 4, 8, Surface.Plain, White);
        return b.ToMesh();
    }

    public static ArrayMesh Woman()
    {
        var b = new ModelBuilder();
        foreach (float side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            b.Tag = side < 0f ? 1f : 2f;
            b.Part = Own;
            b.Blob(new Vector3(0.07f * side, 0.05f, 0.03f), new Vector3(0.05f, 0.05f, 0.095f), 3, 6, Surface.Plain, Leather);
        }

        b.Tag = 0f;
        b.Part = Main;
        b.Cylinder(new Vector3(0f, 0.06f, 0f), new Vector3(0f, 0.52f, 0f), 0.24f, 0.135f, 10, Surface.Plain, White); // skirt
        b.Part = Second;
        b.Cylinder(new Vector3(0f, 0.52f, 0f), new Vector3(0f, 0.8f, 0f), 0.13f, 0.155f, 8, Surface.Plain, White); // bodice
        b.Blob(new Vector3(0f, 0.8f, 0f), new Vector3(0.175f, 0.065f, 0.11f), 3, 8, Surface.Plain, White);
        b.Part = Own;
        var apron = new Color(0.86f, 0.82f, 0.72f);
        b.Quad(new Vector3(-0.1f, 0.52f, 0.137f), new Vector3(0.1f, 0.52f, 0.137f), new Vector3(0.14f, 0.16f, 0.225f), new Vector3(-0.14f, 0.16f, 0.225f), new Vector3(0f, 0.2f, 1f), Surface.Plain, apron);
        Arms(b, 0.175f, 0.045f);
        Head(b, 0f);
        b.Part = Hair;
        b.Blob(new Vector3(0f, 0.985f, -0.025f), new Vector3(0.108f, 0.095f, 0.11f), 4, 8, Surface.Plain, White);
        b.Blob(new Vector3(0f, 0.93f, -0.11f), new Vector3(0.06f, 0.07f, 0.055f), 3, 6, Surface.Plain, White); // bun
        return b.ToMesh();
    }

    private static void Arms(ModelBuilder b, float shoulder, float radius)
    {
        foreach (float side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            b.Tag = side < 0f ? 3f : 4f;
            b.Part = Main;
            b.Cylinder(new Vector3(shoulder * side, ShoulderY, 0f), new Vector3((shoulder + 0.03f) * side, 0.5f, 0.01f), radius, radius * 0.8f, 6, Surface.Plain, White);
            b.Part = Own;
            b.Blob(new Vector3((shoulder + 0.032f) * side, 0.465f, 0.012f), new Vector3(0.04f, 0.05f, 0.04f), 3, 5, Surface.Plain, Skin);
        }

        b.Tag = 0f;
    }

    private static void Head(ModelBuilder b, float tilt)
    {
        _ = tilt;
        b.Part = Own;
        b.Cylinder(new Vector3(0f, 0.8f, 0f), new Vector3(0f, 0.88f, 0f), 0.05f, 0.045f, 6, Surface.Plain, Skin);
        b.Blob(new Vector3(0f, 0.955f, 0.005f), new Vector3(0.092f, 0.105f, 0.098f), 5, 8, Surface.Plain, Skin);
    }

    /// <summary>A deer, about 1.3 long and 1 at the shoulder, facing +Z.</summary>
    public static ArrayMesh Deer()
    {
        var b = new ModelBuilder { Part = 1f };
        var hide = new Color(0.50f, 0.34f, 0.20f);
        var dark = new Color(0.28f, 0.19f, 0.12f);
        var pale = new Color(0.80f, 0.72f, 0.58f);
        b.Blob(new Vector3(0f, 0.74f, -0.05f), new Vector3(0.19f, 0.2f, 0.5f), 5, 8, Surface.Plain, hide);
        b.Blob(new Vector3(0f, 0.72f, 0.3f), new Vector3(0.17f, 0.2f, 0.22f), 4, 7, Surface.Plain, hide); // chest
        b.Blob(new Vector3(0f, 0.63f, 0f), new Vector3(0.14f, 0.1f, 0.38f), 3, 6, Surface.Plain, pale);  // belly
        b.Blob(new Vector3(0f, 0.8f, -0.52f), new Vector3(0.06f, 0.07f, 0.06f), 3, 5, Surface.Plain, pale); // tail
        foreach (float x in (ReadOnlySpan<float>)[-0.1f, 0.1f])
        {
            b.Cylinder(new Vector3(x, 0.66f, 0.33f), new Vector3(x, 0.32f, 0.36f), 0.05f, 0.03f, 5, Surface.Plain, hide);
            b.Cylinder(new Vector3(x, 0.32f, 0.36f), new Vector3(x, 0f, 0.34f), 0.03f, 0.025f, 5, Surface.Plain, dark);
            b.Cylinder(new Vector3(x, 0.7f, -0.4f), new Vector3(x, 0.34f, -0.48f), 0.065f, 0.035f, 5, Surface.Plain, hide);
            b.Cylinder(new Vector3(x, 0.34f, -0.48f), new Vector3(x, 0f, -0.44f), 0.035f, 0.025f, 5, Surface.Plain, dark);
        }

        b.Cylinder(new Vector3(0f, 0.8f, 0.42f), new Vector3(0f, 1.12f, 0.6f), 0.1f, 0.065f, 6, Surface.Plain, hide); // neck
        b.Blob(new Vector3(0f, 1.17f, 0.66f), new Vector3(0.075f, 0.085f, 0.11f), 4, 7, Surface.Plain, hide);
        b.Blob(new Vector3(0f, 1.13f, 0.78f), new Vector3(0.045f, 0.05f, 0.08f), 3, 6, Surface.Plain, dark); // muzzle
        foreach (float s in (ReadOnlySpan<float>)[-1f, 1f])
        {
            b.Blob(new Vector3(0.09f * s, 1.25f, 0.6f), new Vector3(0.03f, 0.06f, 0.02f), 2, 4, Surface.Plain, hide); // ear
            var bone = new Color(0.82f, 0.76f, 0.62f);
            b.Beam(new Vector3(0.04f * s, 1.24f, 0.63f), new Vector3(0.14f * s, 1.45f, 0.58f), 0.02f, 0.02f, Surface.Plain, bone);
            b.Beam(new Vector3(0.14f * s, 1.45f, 0.58f), new Vector3(0.12f * s, 1.6f, 0.66f), 0.016f, 0.016f, Surface.Plain, bone);
            b.Beam(new Vector3(0.1f * s, 1.37f, 0.6f), new Vector3(0.2f * s, 1.5f, 0.68f), 0.014f, 0.014f, Surface.Plain, bone);
        }

        return b.ToMesh();
    }

    /// <summary>Two logs carried on the shoulder.</summary>
    public static ArrayMesh CarriedLogs()
    {
        var b = new ModelBuilder();
        var cut = new Color(0.78f, 0.62f, 0.40f);
        b.Cylinder(new Vector3(0.16f, 0.88f, -0.4f), new Vector3(0.16f, 0.88f, 0.42f), 0.065f, 0.06f, 6, Surface.Bark, caps: Surface.Plain, capTint: cut);
        b.Cylinder(new Vector3(0.22f, 0.97f, -0.36f), new Vector3(0.22f, 0.97f, 0.4f), 0.055f, 0.05f, 6, Surface.Bark, caps: Surface.Plain, capTint: cut);
        return b.ToMesh();
    }

    /// <summary>A rock held against the chest.</summary>
    public static ArrayMesh CarriedRock(Color tint)
    {
        var b = new ModelBuilder { Scale = 1.5f };
        b.Blob(new Vector3(0f, 0.6f, 0.2f), new Vector3(0.14f, 0.11f, 0.12f), 3, 6, Surface.Rock, tint, 77, 0.2f);
        return b.ToMesh();
    }

    /// <summary>A sack over the shoulder (food, firewood, tools and everything else).</summary>
    public static ArrayMesh CarriedSack()
    {
        var b = new ModelBuilder();
        b.Blob(new Vector3(0.14f, 0.9f, -0.08f), new Vector3(0.14f, 0.17f, 0.14f), 4, 7, Surface.Canvas, new Color(0.82f, 0.72f, 0.55f), 3, 0.08f);
        return b.ToMesh();
    }
}

using Godot;

namespace Banished2.Game.Art;

/// <summary>
/// Villagers and animals. An adult stands about 1.05 units tall and faces +Z.
/// The people are modelled in Blender (tools/art/people.py); the deer and
/// what people carry are built here.
/// </summary>
public static class PeopleModels
{
    /// <summary>How many looks each sex has (apron or headscarf; bare-headed or hat and beard).</summary>
    public const int Variants = 2;

    public static ArrayMesh Man(int variant) => ModelFile.Load($"res://models/man{variant}.mdl");

    public static ArrayMesh Woman(int variant) => ModelFile.Load($"res://models/woman{variant}.mdl");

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

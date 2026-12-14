using Godot;

namespace Emberfold.Game.Art;

/// <summary>
/// Villagers and animals. An adult stands about 1.05 units tall and faces +Z.
/// People and deer are modelled in Blender (tools/art/figures.py); what
/// people carry is built here.
/// </summary>
public static class PeopleModels
{
    /// <summary>How many looks each sex has (apron or headscarf; bare-headed or hat and beard).</summary>
    public const int Variants = 2;

    public static ArrayMesh Man(int variant) => ModelFile.Load($"res://models/man{variant}.mdl");

    public static ArrayMesh Woman(int variant) => ModelFile.Load($"res://models/woman{variant}.mdl");

    /// <summary>Livestock (Phase 8), modelled in Blender: "cow", "sheep" or "chicken".</summary>
    public static ArrayMesh Animal(string id) => ModelFile.Load($"res://models/{id}.mdl");

    /// <summary>A stag, about 1.3 long and 0.75 at the shoulder, facing +Z.</summary>
    public static ArrayMesh Deer() => ModelFile.Load("res://models/deer.mdl");

    /// <summary>Two logs carried on the shoulder. Carried goods are modelled for a person at rest (PersonRig).</summary>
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
        b.Blob(new Vector3(0f, 0.66f, 0.21f), new Vector3(0.14f, 0.11f, 0.12f), 3, 6, Surface.Rock, tint, 77, 0.2f);
        return b.ToMesh();
    }

    /// <summary>A wooden bucket hanging from the right hand, carried by those who fight a fire.</summary>
    public static ArrayMesh CarriedBucket()
    {
        var b = new ModelBuilder();
        var hand = new Vector3(0.194f, 0.49f, 0.04f);
        b.Cylinder(new Vector3(0.194f, 0.24f, 0.04f), new Vector3(0.194f, 0.41f, 0.04f), 0.07f, 0.088f, 8, Surface.Planks, capTint: new Color(0.55f, 0.42f, 0.28f));
        b.Cylinder(new Vector3(0.194f, 0.405f, -0.045f), hand, 0.008f, 0.008f, 4, Surface.Planks);
        b.Cylinder(new Vector3(0.194f, 0.405f, 0.125f), hand, 0.008f, 0.008f, 4, Surface.Planks);
        return b.ToMesh();
    }

    /// <summary>A sack slung down the back (food, firewood, tools and everything else).</summary>
    public static ArrayMesh CarriedSack()
    {
        var b = new ModelBuilder();
        var cloth = new Color(0.82f, 0.72f, 0.55f);
        b.Blob(new Vector3(0.14f, 0.76f, -0.18f), new Vector3(0.13f, 0.17f, 0.12f), 4, 7, Surface.Canvas, cloth, 3, 0.08f);

        // The neck of the sack, over the shoulder into the hand.
        var shoulder = new Vector3(0.16f, 0.88f, -0.02f);
        b.Cylinder(new Vector3(0.15f, 0.89f, -0.15f), shoulder, 0.045f, 0.028f, 5, Surface.Canvas, cloth);
        b.Cylinder(shoulder, new Vector3(0.17f, 0.8f, 0.145f), 0.028f, 0.018f, 5, Surface.Canvas, cloth);
        return b.ToMesh();
    }
}

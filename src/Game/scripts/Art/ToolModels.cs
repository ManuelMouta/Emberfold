using Godot;

namespace Emberfold.Game.Art;

/// <summary>
/// What villagers hold while they work (task 25.2): axe, pick, hammer, scythe,
/// rod and bow in a hand, a seed bag at the hip, and a basket or pail set on
/// the ground.
/// <para>
/// The tools are drawn with the villagers' shader and the villager's own
/// instance data, so the pose that moves the hand moves the tool with it. Each
/// is modelled where it should be at the moment that matters (the blow, the
/// cast, the full draw) and then carried back to the rest pose by undoing the
/// arm's joints as they are at that moment (<see cref="PersonRig.HandOf"/>).
/// </para>
/// </summary>
public static class ToolModels
{
    public const int Count = (int)HeldTool.Cleaver + 1;

    /// <summary>The women's hands sit this much nearer the middle than the men's.</summary>
    public const float WomenHandShift = 0.022f;

    // The men's hands, arm hanging (tools/art/figures.py). The right one swings in Hammer and Anvil.
    private static readonly Vector3 RightHand = new(0.194f, 0.497f, 0.04f);
    private static readonly Vector3 LeftHand = new(-0.194f, 0.497f, 0.04f);

    /// <summary>Where the archer's bow is drawn (PoseLibrary.Aim).</summary>
    private const float FullDraw = 0.9f;

    /// <summary>Where each tool meets the work, in the pose it is modelled in.</summary>
    private static readonly Vector3[] Heads = new Vector3[Count];

    private static readonly Color Wood = new(0.56f, 0.40f, 0.24f);
    private static readonly Color DarkWood = new(0.36f, 0.24f, 0.14f);
    private static readonly Color Steel = new(0.74f, 0.76f, 0.80f);
    private static readonly Color Iron = new(0.30f, 0.31f, 0.34f);
    private static readonly Color Wicker = new(0.74f, 0.58f, 0.34f);
    private static readonly Color Canvas = new(0.82f, 0.74f, 0.58f);
    private static readonly Color String = new(0.92f, 0.90f, 0.82f);

    /// <summary>Which hand holds the tool: 1 the right, -1 the left, 0 none (set on the ground).</summary>
    public static int HandOf(HeldTool tool) => tool switch
    {
        HeldTool.Bow => -1,
        HeldTool.Basket or HeldTool.SeedBag or HeldTool.Pail or HeldTool.None => 0,
        _ => 1,
    };

    public static ArrayMesh Build(HeldTool tool)
    {
        var b = new ModelBuilder { Part = 0f };
        switch (tool)
        {
            case HeldTool.Axe:
                Axe(b);
                break;
            case HeldTool.Pick:
                Pick(b);
                break;
            case HeldTool.Hammer:
                Hammer(b);
                break;
            case HeldTool.Scythe:
                Scythe(b);
                break;
            case HeldTool.Rod:
                Rod(b);
                break;
            case HeldTool.Bow:
                Bow(b);
                break;
            case HeldTool.Basket:
                Basket(b);
                break;
            case HeldTool.SeedBag:
                SeedBag(b);
                break;
            case HeldTool.Pail:
                Pail(b);
                break;
            case HeldTool.Cleaver:
                Cleaver(b);
                break;
        }

        return b.ToMesh();
    }

    /// <summary>
    /// Sets the builder to model in the pose of <paramref name="clip"/> at
    /// <paramref name="phase"/>, riding the hand, and returns where the hand is then.
    /// </summary>
    private static Vector3 Grip(ModelBuilder b, bool right, PoseClip clip, float phase)
    {
        Transform3D pose = PersonRig.HandOf(PoseLibrary.Sample(clip, phase), right);
        b.Tag = (right ? PersonRig.RightArm : PersonRig.LeftArm) + PersonRig.Hand;
        b.Transform = pose.AffineInverse();
        return pose * (right ? RightHand : LeftHand);
    }

    /// <summary>
    /// Where the head of a tool is when the stroke of <paramref name="clip"/>
    /// lands: the start of the chips. Call after <see cref="Build"/>.
    /// </summary>
    public static Vector3 StrikeOf(HeldTool tool, PoseClip clip)
    {
        PoseClip modelled = tool switch
        {
            HeldTool.Pick => PoseClip.Pick,
            HeldTool.Hammer => PoseClip.Hammer,
            _ => PoseClip.Chop,
        };
        Transform3D then = PersonRig.HandOf(PoseLibrary.Sample(modelled, 0f), right: true);
        Transform3D now = PersonRig.HandOf(PoseLibrary.Sample(clip, 0f), right: true);
        return now * (then.AffineInverse() * Heads[(int)tool]);
    }

    /// <summary>A direction in the plane the arms swing in: <paramref name="up"/> radians above straight ahead.</summary>
    private static Vector3 Ahead(float up) => new(0f, Mathf.Sin(up), Mathf.Cos(up));

    /// <summary>At the bottom of the blow (Chop): handle out ahead, blade down into the wood.</summary>
    private static void Axe(ModelBuilder b)
    {
        Vector3 hand = Grip(b, right: true, PoseClip.Chop, 0f);
        Vector3 along = Ahead(-0.2f);
        Vector3 down = new(0f, -along.Z, along.Y);
        b.Cylinder(hand - (along * 0.12f), hand + (along * 0.5f), 0.017f, 0.015f, 6, Surface.Plain, Wood);
        Plate(b, hand, along, down, 0.026f, Steel,
            (0.40f, -0.045f), (0.49f, -0.045f), (0.515f, 0.05f), (0.555f, 0.14f), (0.35f, 0.14f), (0.385f, 0.05f));
        Heads[(int)HeldTool.Axe] = hand + (along * 0.45f) + (down * 0.13f);
    }

    /// <summary>At the bottom of the blow (Pick): the long point driven down into the rock ahead.</summary>
    private static void Pick(ModelBuilder b)
    {
        Vector3 hand = Grip(b, right: true, PoseClip.Pick, 0f);
        Vector3 along = Ahead(-0.4f);
        Vector3 down = new(0f, -along.Z, along.Y);
        b.Cylinder(hand - (along * 0.11f), hand + (along * 0.5f), 0.017f, 0.015f, 6, Surface.Plain, Wood);

        // A bar across the end of the handle, bowed back towards it, pointed at both ends.
        Vector3 Head(float t) => hand + (along * (0.48f - (0.07f * t * t))) + (down * (t * 0.19f));
        (float T, float Radius)[] stations = [(-0.85f, 0.004f), (-0.45f, 0.017f), (0f, 0.026f), (0.5f, 0.018f), (1f, 0.004f)];
        for (int i = 0; i < stations.Length - 1; i++)
        {
            b.Cylinder(Head(stations[i].T), Head(stations[i + 1].T), stations[i].Radius, stations[i + 1].Radius, 6, Surface.Plain, Iron);
        }

        Heads[(int)HeldTool.Pick] = Head(1f);
    }

    /// <summary>At the blow (Hammer, Anvil): short handle ahead, head striking down.</summary>
    private static void Hammer(ModelBuilder b)
    {
        Vector3 hand = Grip(b, right: true, PoseClip.Hammer, 0f);
        Vector3 along = Ahead(-0.2f);
        Vector3 down = new(0f, -along.Z, along.Y);
        b.Cylinder(hand - (along * 0.05f), hand + (along * 0.28f), 0.016f, 0.014f, 6, Surface.Plain, Wood);
        Vector3 head = hand + (along * 0.27f);
        b.Beam(head - (down * 0.06f), head + (down * 0.09f), 0.055f, 0.065f, Surface.Plain, Iron);
        Heads[(int)HeldTool.Hammer] = head + (down * 0.09f);
    }

    /// <summary>In the middle of the sweep (Reap): the snath down to the ground ahead, the blade flat across the crop.</summary>
    private static void Scythe(ModelBuilder b)
    {
        Vector3 hand = Grip(b, right: true, PoseClip.Reap, 0f);
        var top = hand + new Vector3(-0.02f, 0.11f, -0.09f);
        var heel = new Vector3(hand.X + 0.08f, 0.1f, hand.Z + 0.42f);
        b.Cylinder(top, heel, 0.016f, 0.014f, 6, Surface.Plain, Wood);

        // The second grip, sticking out from the snath for the other hand.
        Vector3 nib = top.Lerp(heel, 0.3f);
        b.Cylinder(nib, nib + new Vector3(-0.1f, 0.02f, 0f), 0.012f, 0.011f, 5, Surface.Plain, DarkWood);

        // The blade: a long curve to the other side, just above the crop's roots, narrowing to its tip.
        Vector3[] spine =
        [
            heel,
            heel + new Vector3(-0.2f, -0.02f, 0.09f),
            heel + new Vector3(-0.43f, -0.03f, 0.08f),
            heel + new Vector3(-0.62f, -0.03f, -0.02f),
            heel + new Vector3(-0.72f, -0.03f, -0.15f),
        ];
        float[] radius = [0.032f, 0.029f, 0.023f, 0.014f, 0.003f];
        for (int i = 0; i < spine.Length - 1; i++)
        {
            b.Cylinder(spine[i], spine[i + 1], radius[i], radius[i + 1], 6, Surface.Plain, Steel);
        }
    }

    /// <summary>At the bottom of the blow (Chop): a short knife with a broad blade.</summary>
    private static void Cleaver(ModelBuilder b)
    {
        Vector3 hand = Grip(b, right: true, PoseClip.Chop, 0f);
        Vector3 along = Ahead(-0.2f);
        Vector3 down = new(0f, -along.Z, along.Y);
        b.Cylinder(hand - (along * 0.05f), hand + (along * 0.1f), 0.016f, 0.016f, 6, Surface.Plain, DarkWood);
        Plate(b, hand, along, down, 0.012f, Steel, (0.09f, -0.03f), (0.27f, -0.03f), (0.27f, 0.07f), (0.09f, 0.07f));
    }

    /// <summary>
    /// What flies off a blow: six small chips around the origin, each with its
    /// launch direction in the vertex colour (see chips.gdshader).
    /// </summary>
    public static ArrayMesh Chips()
    {
        Vector3[] directions =
        [
            new(0.5f, 0.8f, 0.3f), new(-0.6f, 0.7f, 0.4f), new(0.1f, 0.9f, -0.4f),
            new(0.8f, 0.4f, -0.1f), new(-0.4f, 0.6f, -0.6f), new(-0.1f, 0.75f, 0.65f),
        ];
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var colours = new List<Color>();
        const float Size = 0.028f;
        Vector3[] corners = [new(Size, 0f, 0f), new(-Size * 0.5f, 0f, Size * 0.8f), new(-Size * 0.5f, 0f, -Size * 0.8f), new(0f, Size * 1.2f, 0f)];
        int[] faces = [0, 1, 2, 0, 3, 1, 1, 3, 2, 2, 3, 0];
        for (int chip = 0; chip < directions.Length; chip++)
        {
            Vector3 direction = directions[chip].Normalized();
            var colour = new Color((direction.X * 0.5f) + 0.5f, (direction.Y * 0.5f) + 0.5f, (direction.Z * 0.5f) + 0.5f, (chip * 0.37f) % 1f);
            for (int i = 0; i < faces.Length; i += 3)
            {
                Vector3 a = corners[faces[i]], c = corners[faces[i + 1]], d = corners[faces[i + 2]];
                Vector3 normal = (c - a).Cross(d - a).Normalized();
                foreach (Vector3 corner in (ReadOnlySpan<Vector3>)[a, c, d])
                {
                    vertices.Add(corner);
                    normals.Add(normal);
                    colours.Add(colour);
                }
            }
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = colours.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    /// <summary>At the end of the cast (Cast): the rod raised ahead.</summary>
    private static void Rod(ModelBuilder b)
    {
        Vector3 hand = Grip(b, right: true, PoseClip.Cast, 0f);
        Vector3 along = Ahead(0.5f);
        Vector3 butt = hand - (along * 0.12f);
        Vector3 tip = hand + (along * 1.35f);
        b.Cylinder(butt, hand + (along * 0.45f), 0.016f, 0.011f, 6, Surface.Plain, DarkWood);
        b.Cylinder(hand + (along * 0.45f), tip, 0.011f, 0.004f, 5, Surface.Plain, Wood);
    }

    /// <summary>Held out in the left hand at full draw (Aim), with an arrow on the string.</summary>
    private static void Bow(ModelBuilder b)
    {
        Vector3 hand = Grip(b, right: false, PoseClip.Aim, FullDraw);
        const int Segments = 6;
        const float Half = 0.38f;
        Vector3 Limb(float u) => hand + new Vector3(0f, Half * u, -0.11f * u * u);
        for (int i = 0; i < Segments; i++)
        {
            float u0 = -1f + (2f * i / Segments);
            float u1 = -1f + (2f * (i + 1) / Segments);
            b.Cylinder(Limb(u0), Limb(u1), Radius(u0), Radius(u1), 5, Surface.Plain, DarkWood);
        }

        b.Cylinder(Limb(-1f), Limb(1f), 0.003f, 0.003f, 4, Surface.Plain, String);
        Vector3 nock = hand + new Vector3(0.01f, 0f, -0.11f);
        b.Cylinder(nock, hand + new Vector3(0.01f, 0f, 0.2f), 0.005f, 0.005f, 4, Surface.Plain, Wood);
        b.Cylinder(hand + new Vector3(0.01f, 0f, 0.2f), hand + new Vector3(0.01f, 0f, 0.25f), 0.011f, 0.001f, 4, Surface.Plain, Iron);

        static float Radius(float u) => 0.017f - (0.01f * MathF.Abs(u));
    }

    /// <summary>A wicker basket on the ground by the worker, half full.</summary>
    private static void Basket(ModelBuilder b)
    {
        b.Tag = PersonRig.Ground;
        var at = new Vector3(-0.27f, 0f, 0.3f);
        b.Cylinder(at, at + new Vector3(0f, 0.14f, 0f), 0.085f, 0.11f, 9, Surface.Plain, Wicker, caps: Surface.Plain, capTint: Wicker);
        b.Blob(at + new Vector3(0f, 0.13f, 0f), new Vector3(0.09f, 0.035f, 0.09f), 3, 8, Surface.Plain, new Color(0.55f, 0.2f, 0.18f), 5, 0.25f);
        Vector3 rim = at + new Vector3(0f, 0.14f, 0f);
        b.Cylinder(rim + new Vector3(-0.1f, 0f, 0f), rim + new Vector3(-0.06f, 0.1f, 0f), 0.008f, 0.008f, 4, Surface.Plain, Wicker);
        b.Cylinder(rim + new Vector3(-0.06f, 0.1f, 0f), rim + new Vector3(0.06f, 0.1f, 0f), 0.008f, 0.008f, 4, Surface.Plain, Wicker);
        b.Cylinder(rim + new Vector3(0.06f, 0.1f, 0f), rim + new Vector3(0.1f, 0f, 0f), 0.008f, 0.008f, 4, Surface.Plain, Wicker);
    }

    /// <summary>The bag of seed at the sower's hip, under the left hand.</summary>
    private static void SeedBag(ModelBuilder b)
    {
        b.Tag = PersonRig.Trunk;
        var at = new Vector3(-0.13f, 0.52f, 0.15f);
        b.Blob(at + new Vector3(0f, 0.07f, 0f), new Vector3(0.075f, 0.08f, 0.065f), 4, 8, Surface.Plain, Canvas, 9, 0.08f);
        b.Cylinder(at + new Vector3(0f, 0.13f, 0f), at + new Vector3(0f, 0.17f, 0f), 0.035f, 0.05f, 6, Surface.Plain, Canvas);

        // The strap over the shoulder, across the chest.
        b.Cylinder(at + new Vector3(0.02f, 0.15f, -0.02f), new Vector3(0.11f, 0.85f, 0.075f), 0.009f, 0.009f, 4, Surface.Plain, DarkWood);
    }

    /// <summary>A pail of milk on the ground by the herder.</summary>
    private static void Pail(ModelBuilder b)
    {
        b.Tag = PersonRig.Ground;
        var at = new Vector3(0.03f, 0f, 0.4f);
        b.Cylinder(at, at + new Vector3(0f, 0.15f, 0f), 0.07f, 0.085f, 9, Surface.Plain, Wood, caps: Surface.Plain, capTint: new Color(0.94f, 0.93f, 0.88f));
        b.Cylinder(at + new Vector3(0f, 0.03f, 0f), at + new Vector3(0f, 0.045f, 0f), 0.076f, 0.078f, 9, Surface.Plain, Iron);
        b.Cylinder(at + new Vector3(0f, 0.115f, 0f), at + new Vector3(0f, 0.13f, 0f), 0.083f, 0.085f, 9, Surface.Plain, Iron);
    }

    /// <summary>
    /// A flat piece with some thickness (a blade), its outline given as points
    /// (distance along the handle, distance down from it) around a convex shape.
    /// </summary>
    private static void Plate(ModelBuilder b, Vector3 hand, Vector3 along, Vector3 down, float thickness, Color colour, params (float Along, float Down)[] outline)
    {
        var side = new Vector3(thickness * 0.5f, 0f, 0f);
        Vector3 centre = Vector3.Zero;
        var points = new Vector3[outline.Length];
        for (int i = 0; i < outline.Length; i++)
        {
            points[i] = hand + (along * outline[i].Along) + (down * outline[i].Down);
            centre += points[i];
        }

        centre /= outline.Length;
        for (int i = 0; i < points.Length; i++)
        {
            Vector3 p = points[i];
            Vector3 q = points[(i + 1) % points.Length];
            b.Triangle(centre + side, p + side, q + side, Vector3.Right, Surface.Plain, colour);
            b.Triangle(centre - side, p - side, q - side, Vector3.Left, Surface.Plain, colour);
            Vector3 middle = ((p + q) * 0.5f) - centre;
            b.Quad(p + side, q + side, q - side, p - side, middle, Surface.Plain, colour);
        }
    }
}

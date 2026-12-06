using Godot;

namespace Banished2.Game.Art;

/// <summary>
/// Trees, bushes and boulders. Conifers are tiers of drooping boughs (cards
/// with a cut-out needle texture) around a tapering trunk; broadleaves are a
/// branching trunk carrying several leafy clumps over a dark core, so light
/// and sky show through the crown.
/// </summary>
/// <remarks>
/// The vertex colour alpha tells features.gdshader what each part is:
/// 1 = deciduous foliage (turns in autumn, thins out and falls), 0.5 =
/// evergreen foliage, 0 = everything else. Deciduous crowns are centred near
/// (0, 3, 0), the point the shader draws falling leaves towards.
/// </remarks>
public static class NatureModels
{
    public const float Deciduous = 1f;
    public const float Evergreen = 0.5f;
    public const float Solid = 0f;

    public static ArrayMesh Conifer(bool far = false)
    {
        var b = new ModelBuilder { Part = Solid };
        const float Height = 4.7f;
        b.Cylinder(Vector3.Zero, new Vector3(0f, Height * 0.9f, 0f), 0.16f, 0.03f, far ? 3 : 5, Surface.Bark);

        b.Part = Evergreen;
        int tiers = far ? 4 : 7;
        int boughs = far ? 5 : 7;
        for (int tier = 0; tier < tiers; tier++)
        {
            float t = (float)tier / (tiers - 1);
            float y = Mathf.Lerp(0.95f, Height * 0.86f, t);
            float reach = Mathf.Lerp(1.5f, 0.42f, Mathf.Pow(t, 0.85f));
            float droop = Mathf.Lerp(0.55f, 0.2f, t) * reach;
            float width = reach * (far ? 1.15f : 0.95f);
            float shade = 0.78f + (0.3f * t);
            var tint = new Color(shade, shade, shade);
            for (int i = 0; i < boughs; i++)
            {
                float angle = (Mathf.Tau * i / boughs) + (tier * 1.1f);
                var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var side = new Vector3(-dir.Z, 0f, dir.X) * (width * 0.5f);
                float lift = ((i * 7) + (tier * 3)) % 5 * 0.03f;
                Vector3 root = new Vector3(0f, y + lift, 0f) - (dir * 0.05f);
                Vector3 tip = root + (dir * reach) - new Vector3(0f, droop, 0f);
                var normal = (Vector3.Up + (dir * 0.6f)).Normalized();
                b.Card(root - side, root + side, tip + side, tip - side, Surface.Needles, tint, normal);
            }
        }

        // The leader: three upright boughs.
        for (int i = 0; i < 3; i++)
        {
            float angle = Mathf.Tau * i / 3f;
            var side = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 0.22f;
            var bottom = new Vector3(0f, Height * 0.8f, 0f);
            var top = new Vector3(0f, Height, 0f);
            b.Card(bottom - side, bottom + side, top + side, top - side, Surface.Needles, new Color(1.05f, 1.05f, 1.05f), (side.Cross(Vector3.Up) + Vector3.Up).Normalized());
        }

        return b.ToMesh();
    }

    public static ArrayMesh Broadleaf(bool far = false)
    {
        var b = new ModelBuilder { Part = Solid };
        var fork = new Vector3(0.05f, 2.0f, 0f);
        b.Cylinder(Vector3.Zero, fork, 0.2f, 0.13f, far ? 4 : 6, Surface.Bark);
        (Vector3 Centre, float Size)[] clumps =
        [
            (new Vector3(0.95f, 2.95f, 0.25f), 0.95f),
            (new Vector3(-0.8f, 3.1f, 0.65f), 0.85f),
            (new Vector3(-0.35f, 2.9f, -0.95f), 0.9f),
            (new Vector3(0.55f, 3.25f, -0.7f), 0.7f),
            (new Vector3(0.05f, 3.3f, 0.95f), 0.72f),
            (new Vector3(0.1f, 3.85f, 0.0f), 1.0f),
        ];
        foreach ((Vector3 centre, float size) in clumps)
        {
            Vector3 end = centre - new Vector3(0f, size * 0.35f, 0f);
            b.Cylinder(fork, end, 0.085f, 0.03f, far ? 3 : 4, Surface.Bark);
        }

        b.Part = Deciduous;
        if (far)
        {
            b.Blob(new Vector3(0f, 3.1f, 0f), new Vector3(1.2f, 0.95f, 1.2f), 3, 5, Surface.Plain, new Color(0.08f, 0.15f, 0.055f), 5, 0.1f);
            b.Blob(new Vector3(0f, 3.3f, 0f), new Vector3(1.75f, 1.3f, 1.75f), 4, 7, Surface.Foliage, new Color(0.9f, 0.9f, 0.9f), 11, 0.2f);
            return b.ToMesh();
        }

        // A dark heart, then the leafy clumps around it.
        b.Blob(new Vector3(0f, 3.15f, 0f), new Vector3(1.15f, 0.85f, 1.15f), 3, 6, Surface.Plain, new Color(0.07f, 0.14f, 0.05f), 5, 0.1f);
        uint seed = 20;
        foreach ((Vector3 centre, float size) in clumps)
        {
            float shade = 0.8f + ((centre.Y - 2.9f) * 0.35f);
            b.Blob(centre, new Vector3(size, size * 0.72f, size), 4, 7, Surface.Foliage, new Color(shade, shade, shade * 0.9f), seed++, 0.22f);
        }

        return b.ToMesh();
    }

    public static ArrayMesh BerryBush()
    {
        var b = new ModelBuilder { Part = Solid, Scale = 1.1f };
        b.Blob(new Vector3(0f, 0.28f, 0f), new Vector3(0.36f, 0.26f, 0.36f), 3, 6, Surface.Plain, new Color(0.09f, 0.17f, 0.07f), 3, 0.1f);
        b.Blob(new Vector3(0f, 0.34f, 0f), new Vector3(0.52f, 0.38f, 0.52f), 4, 7, Surface.Foliage, new Color(0.8f, 0.9f, 0.8f), 21, 0.18f);
        var berry = new Color(0.62f, 0.08f, 0.16f);
        for (int i = 0; i < 7; i++)
        {
            float angle = i * 2.4f;
            float h = 0.3f + ((i % 3) * 0.12f);
            float r = 0.47f - ((i % 3) * 0.08f);
            b.Blob(new Vector3(Mathf.Cos(angle) * r, h, Mathf.Sin(angle) * r), new Vector3(0.05f, 0.05f, 0.05f), 2, 4, Surface.Plain, berry);
        }

        return b.ToMesh();
    }

    /// <summary>A boulder with a couple of smaller stones beside it.</summary>
    public static ArrayMesh Rock(Color tint, uint seed)
    {
        var b = new ModelBuilder { Part = Solid, Scale = 0.9f };
        b.Blob(new Vector3(0f, 0.16f, 0f), new Vector3(0.52f, 0.3f, 0.42f), 4, 7, Surface.Rock, tint, seed, 0.24f);
        b.Blob(new Vector3(0.36f, 0.1f, 0.24f), new Vector3(0.24f, 0.18f, 0.2f), 3, 6, Surface.Rock, tint * 0.9f, seed + 1, 0.22f);
        b.Blob(new Vector3(-0.3f, 0.06f, -0.3f), new Vector3(0.15f, 0.11f, 0.13f), 3, 5, Surface.Rock, tint * 1.05f, seed + 2, 0.22f);
        return b.ToMesh();
    }
}

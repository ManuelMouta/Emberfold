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
        int tiers = far ? 3 : 6;
        int boughs = far ? 4 : 6;
        for (int tier = 0; tier < tiers; tier++)
        {
            float t = (float)tier / (tiers - 1);
            float y = Mathf.Lerp(0.95f, Height * 0.86f, t);
            float reach = Mathf.Lerp(1.65f, 0.5f, Mathf.Pow(t, 0.85f));
            float droop = Mathf.Lerp(0.5f, 0.25f, t) * reach;
            float width = reach * (far ? 1.7f : 1.25f);
            float shade = 0.7f + (0.4f * t);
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

        // The leader: upright boughs.
        for (int i = 0; i < (far ? 2 : 3); i++)
        {
            float angle = Mathf.Pi * i / (far ? 2f : 3f);
            var side = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (far ? 0.4f : 0.24f);
            var bottom = new Vector3(0f, Height * (far ? 0.62f : 0.8f), 0f);
            var top = new Vector3(0f, Height, 0f);
            b.Card(bottom - side, bottom + side, top + side, top - side, Surface.Needles, new Color(1.05f, 1.05f, 1.05f), (side.Cross(Vector3.Up) + Vector3.Up).Normalized());
        }

        return b.ToMesh();
    }

    private const int SpraysPerClump = 14;
    private const int FarSpraysPerClump = 7;

    /// <summary>From very far: one leafy mass (its gaps and sprays are too small to see).</summary>
    public static ArrayMesh BroadleafDistant()
    {
        var b = new ModelBuilder { Part = Solid };
        b.Cylinder(Vector3.Zero, new Vector3(0.05f, 2.6f, 0f), 0.2f, 0.13f, 3, Surface.Bark);
        b.Part = Deciduous;
        b.Blob(new Vector3(0f, 3.3f, 0f), new Vector3(1.7f, 1.3f, 1.7f), 3, 6, Surface.Foliage, new Color(0.82f, 0.82f, 0.82f), 11, 0.22f);
        return b.ToMesh();
    }

    public static ArrayMesh Broadleaf(bool far = false)
    {
        var b = new ModelBuilder { Part = Solid };
        var fork = new Vector3(0.05f, 2.0f, 0f);
        b.Cylinder(Vector3.Zero, far ? new Vector3(0.05f, 2.6f, 0f) : fork, 0.2f, 0.13f, far ? 3 : 6, Surface.Bark);
        (Vector3 Centre, float Size)[] clumps =
        [
            (new Vector3(0.95f, 2.95f, 0.25f), 0.95f),
            (new Vector3(-0.8f, 3.1f, 0.65f), 0.85f),
            (new Vector3(-0.35f, 2.9f, -0.95f), 0.9f),
            (new Vector3(0.35f, 3.2f, 0.95f), 0.78f),
            (new Vector3(0.1f, 3.85f, 0.0f), 1.0f),
        ];
        if (far)
        {
            // From far away: the same crown in three bigger clumps with fewer, larger sprays.
            clumps =
            [
                (new Vector3(0.75f, 3.0f, 0.45f), 1.2f),
                (new Vector3(-0.75f, 3.0f, -0.3f), 1.2f),
                (new Vector3(0.05f, 3.7f, 0.0f), 1.15f),
            ];
        }
        else
        {
            foreach ((Vector3 centre, float size) in clumps)
            {
                Vector3 end = centre - new Vector3(0f, size * 0.35f, 0f);
                b.Cylinder(fork, end, 0.085f, 0.03f, 3, Surface.Bark);
            }
        }

        int sprays = far ? FarSpraysPerClump : SpraysPerClump;

        b.Part = Deciduous;

        // Each clump: a dark leafy heart, wrapped in sprays of leaves that face
        // outwards (lit like a ball, with a ragged outline).
        b.Blob(new Vector3(0f, 3.15f, 0f), new Vector3(1.0f, 0.75f, 1.0f) * (far ? 1.25f : 1f), 3, 6, Surface.Plain, new Color(0.06f, 0.12f, 0.04f), 5, 0.1f);
        uint seed = 20;
        foreach ((Vector3 centre, float size) in clumps)
        {
            if (!far)
            {
                b.Blob(centre, new Vector3(size, size * 0.72f, size) * 0.66f, 4, 7, Surface.Plain, new Color(0.08f, 0.16f, 0.05f), seed, 0.12f);
            }

            for (int i = 0; i < sprays; i++)
            {
                // Spread evenly over the ball (golden-angle spiral), leaving out the underside.
                float y = 1f - ((i + 0.5f) / sprays * 1.55f);
                float ring = Mathf.Sqrt(Mathf.Max(0f, 1f - (y * y)));
                float turn = (i * 2.39996f) + (seed * 1.7f);
                var outward = new Vector3(Mathf.Cos(turn) * ring, y, Mathf.Sin(turn) * ring);
                Vector3 middle = centre + (new Vector3(outward.X * size, outward.Y * size * 0.72f, outward.Z * size) * 0.86f);
                Vector3 across = outward.Cross(Vector3.Up);
                across = across.LengthSquared() < 0.01f ? Vector3.Right : across.Normalized();
                Vector3 along = across.Cross(outward).Normalized();
                float spin = Rand(seed, (uint)i, 1) * Mathf.Tau;
                Vector3 u = ((across * Mathf.Cos(spin)) + (along * Mathf.Sin(spin))) * size * ((far ? 0.72f : 0.56f) + (Rand(seed, (uint)i, 2) * 0.14f));
                Vector3 v = outward.Cross(u);

                // Tip each spray a little so no two lie in the same plane.
                Vector3 tilt = outward * (Rand(seed, (uint)i, 3) - 0.5f) * size * 0.3f;
                float shade = (0.74f + (0.30f * ((outward.Y * 0.5f) + 0.5f))) * (0.9f + (Rand(seed, (uint)i, 4) * 0.2f)) * (0.86f + ((centre.Y - 2.9f) * 0.2f));
                var tint = new Color(shade, shade, shade * 0.92f);
                Vector3 normal = (outward + (Vector3.Up * 0.35f)).Normalized();
                b.Card(middle - u - v - tilt, middle + u - v + tilt, middle + u + v + tilt, middle - u + v - tilt, Surface.Leaves, tint, normal);
            }

            seed++;
        }

        return b.ToMesh();
    }

    /// <summary>
    /// Fruit hanging on the crown of an orchard tree (the distant broadleaf's
    /// three clumps): small white balls, coloured per instance by the kind of fruit.
    /// </summary>
    public static ArrayMesh FruitCluster()
    {
        var b = new ModelBuilder { Part = Solid };
        (Vector3 Centre, float Size)[] clumps =
        [
            (new Vector3(0.75f, 3.0f, 0.45f), 1.2f),
            (new Vector3(-0.75f, 3.0f, -0.3f), 1.2f),
            (new Vector3(0.05f, 3.7f, 0.0f), 1.15f),
        ];
        int i = 0;
        foreach ((Vector3 centre, float size) in clumps)
        {
            for (int k = 0; k < 7; k++, i++)
            {
                // Spread over the sides and top of the clump, never underneath.
                float y = 0.75f - ((k + 0.5f) / 7f * 1.2f);
                float ring = Mathf.Sqrt(Mathf.Max(0f, 1f - (y * y)));
                float turn = (k * 2.39996f) + (i * 0.7f);
                var at = new Vector3(Mathf.Cos(turn) * ring, y * 0.72f, Mathf.Sin(turn) * ring) * size * 0.92f;
                b.Blob(centre + at, new Vector3(0.13f, 0.14f, 0.13f), 3, 6, Surface.Plain, new Color(1f, 1f, 1f), (uint)i + 3, 0.05f);
            }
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

    private static float Rand(uint a, uint b, uint c)
    {
        uint h = (a * 0x9E3779B1u) ^ (b * 0x85EBCA77u) ^ (c * 0xC2B2AE3Du);
        h ^= h >> 15;
        h *= 0x2C1B3C6Du;
        h ^= h >> 12;
        return (h & 0xFFFFFF) / (float)0x1000000;
    }
}

using Banished2.Sim.Core;
using Godot;

namespace Banished2.Game;

/// <summary>
/// Placeholder low-poly models built in code, so the project needs no art
/// files to run. Each model is flat shaded and coloured per vertex; they will
/// be replaced by authored models without touching the simulation.
/// </summary>
/// <remarks>
/// The vertex colour alpha marks each part for features.gdshader:
/// 1 = deciduous foliage, 0.5 = evergreen foliage, 0 = everything else.
/// Deciduous canopies must be centred near (0, 3, 0), the point the shader
/// shrinks them towards when the leaves fall.
/// </remarks>
public static class MeshLibrary
{
    public const float Deciduous = 1f;
    public const float Evergreen = 0.5f;
    public const float Solid = 0f;

    private static readonly Color Bark = new(0.36f, 0.26f, 0.17f, Solid);

    public static ArrayMesh Conifer()
    {
        var builder = new Builder();
        builder.Cylinder(0f, 1.1f, 0.13f, 5, Bark);
        builder.Cone(0.8f, 2.5f, 1.15f, 7, new Color(0.13f, 0.33f, 0.18f, Evergreen));
        builder.Cone(1.9f, 3.4f, 0.90f, 7, new Color(0.15f, 0.37f, 0.20f, Evergreen));
        builder.Cone(2.9f, 4.5f, 0.62f, 7, new Color(0.18f, 0.41f, 0.22f, Evergreen));
        return builder.ToMesh();
    }

    public static ArrayMesh Broadleaf()
    {
        var builder = new Builder();
        builder.Cylinder(0f, 2.3f, 0.16f, 5, Bark);

        // Branches: hidden inside the canopy in summer, visible in winter.
        builder.Tube(new Vector3(0f, 1.9f, 0f), new Vector3(0.9f, 3.4f, 0.2f), 0.07f, 4, Bark);
        builder.Tube(new Vector3(0f, 2.0f, 0f), new Vector3(-0.7f, 3.6f, 0.5f), 0.07f, 4, Bark);
        builder.Tube(new Vector3(0f, 2.1f, 0f), new Vector3(-0.2f, 3.5f, -0.9f), 0.06f, 4, Bark);
        builder.Tube(new Vector3(0f, 2.2f, 0f), new Vector3(0.3f, 4.1f, 0.1f), 0.06f, 4, Bark);

        builder.Ellipsoid(new Vector3(0f, 3.0f, 0f), new Vector3(1.35f, 1.25f, 1.35f), 4, 7, new Color(0.26f, 0.46f, 0.17f, Deciduous), 11);
        builder.Ellipsoid(new Vector3(0.5f, 3.7f, 0.3f), new Vector3(0.85f, 0.75f, 0.85f), 3, 6, new Color(0.31f, 0.52f, 0.19f, Deciduous), 12);
        return builder.ToMesh();
    }

    /// <summary>Simplified conifer for distant views: about a third of the triangles.</summary>
    public static ArrayMesh ConiferFar()
    {
        var builder = new Builder();
        builder.Cone(0.6f, 3.0f, 1.10f, 5, new Color(0.14f, 0.35f, 0.19f, Evergreen));
        builder.Cone(2.2f, 4.5f, 0.75f, 5, new Color(0.17f, 0.40f, 0.21f, Evergreen));
        return builder.ToMesh();
    }

    /// <summary>Simplified broadleaf for distant views: a stick of trunk and one coarse canopy.</summary>
    public static ArrayMesh BroadleafFar()
    {
        var builder = new Builder();
        builder.Tube(new Vector3(0f, 0f, 0f), new Vector3(0f, 3.8f, 0f), 0.18f, 3, Bark);
        builder.Ellipsoid(new Vector3(0.1f, 3.0f, 0.05f), new Vector3(1.45f, 1.45f, 1.45f), 3, 5, new Color(0.28f, 0.48f, 0.18f, Deciduous), 11);
        return builder.ToMesh();
    }

    public static ArrayMesh BerryBush()
    {
        var builder = new Builder();
        builder.Ellipsoid(new Vector3(0f, 0.32f, 0f), new Vector3(0.48f, 0.36f, 0.48f), 3, 6, new Color(0.20f, 0.38f, 0.16f, Solid), 21);
        builder.Ellipsoid(new Vector3(0.22f, 0.50f, 0.10f), new Vector3(0.10f, 0.10f, 0.10f), 2, 4, new Color(0.62f, 0.12f, 0.22f, Solid), 22);
        builder.Ellipsoid(new Vector3(-0.20f, 0.46f, -0.16f), new Vector3(0.10f, 0.10f, 0.10f), 2, 4, new Color(0.62f, 0.12f, 0.22f, Solid), 23);
        return builder.ToMesh();
    }

    public static ArrayMesh Rock(Color color, uint seed)
    {
        color.A = Solid;
        var builder = new Builder();
        builder.Ellipsoid(new Vector3(0f, 0.22f, 0f), new Vector3(0.50f, 0.34f, 0.42f), 3, 6, color, seed, jitter: 0.22f);
        builder.Ellipsoid(new Vector3(0.30f, 0.13f, 0.22f), new Vector3(0.24f, 0.18f, 0.22f), 2, 5, color.Darkened(0.12f), seed + 1, jitter: 0.2f);
        return builder.ToMesh();
    }

    /// <summary>
    /// A settler, about 1 m tall. Vertex alpha 1 marks clothing, which the
    /// villager shader colours per person; alpha 0 parts keep their colour.
    /// </summary>
    public static ArrayMesh Villager()
    {
        var builder = new Builder();
        var clothes = new Color(1f, 1f, 1f, 1f);
        var skin = new Color(0.86f, 0.66f, 0.52f, 0f);
        var dark = new Color(0.22f, 0.17f, 0.13f, 0f);
        builder.Cylinder(0f, 0.42f, 0.11f, 6, dark);          // legs
        builder.Cylinder(0.38f, 0.78f, 0.17f, 7, clothes);    // body
        builder.Ellipsoid(new Vector3(0f, 0.9f, 0f), new Vector3(0.12f, 0.13f, 0.12f), 3, 6, skin, 41, 0.02f);
        builder.Cone(0.97f, 1.08f, 0.12f, 6, dark);           // hair or cap
        return builder.ToMesh();
    }

    /// <summary>Goods carried on the shoulder, by resource category look.</summary>
    public static ArrayMesh CarriedLogs()
    {
        var builder = new Builder();
        builder.Tube(new Vector3(-0.35f, 0.82f, 0.12f), new Vector3(0.35f, 0.82f, 0.12f), 0.07f, 5, Bark);
        builder.Tube(new Vector3(-0.3f, 0.92f, 0.08f), new Vector3(0.3f, 0.92f, 0.08f), 0.06f, 5, Bark);
        return builder.ToMesh();
    }

    public static ArrayMesh CarriedRock(Color color)
    {
        color.A = Solid;
        var builder = new Builder();
        builder.Ellipsoid(new Vector3(0f, 0.86f, 0.18f), new Vector3(0.14f, 0.11f, 0.12f), 2, 5, color, 77, 0.2f);
        return builder.ToMesh();
    }

    /// <summary>The settlers' cart, 3 x 2 cells.</summary>
    public static ArrayMesh Cart()
    {
        var builder = new Builder();
        var wood = new Color(0.48f, 0.34f, 0.2f, Solid);
        var canvas = new Color(0.82f, 0.77f, 0.64f, Solid);
        builder.Box(new Vector3(0.3f, 0.45f, 0.35f), new Vector3(2.7f, 0.75f, 1.65f), wood);
        builder.Box(new Vector3(0.4f, 0.75f, 0.45f), new Vector3(2.6f, 1.45f, 1.55f), canvas);
        builder.Tube(new Vector3(0.8f, 0.3f, 0.25f), new Vector3(0.8f, 0.3f, 0.3f), 0.3f, 8, wood);
        builder.Tube(new Vector3(0.8f, 0.3f, 1.7f), new Vector3(0.8f, 0.3f, 1.75f), 0.3f, 8, wood);
        builder.Tube(new Vector3(2.2f, 0.3f, 0.25f), new Vector3(2.2f, 0.3f, 0.3f), 0.3f, 8, wood);
        builder.Tube(new Vector3(2.2f, 0.3f, 1.7f), new Vector3(2.2f, 0.3f, 1.75f), 0.3f, 8, wood);
        builder.Box(new Vector3(-0.6f, 0.5f, 0.9f), new Vector3(0.3f, 0.56f, 1.1f), wood);
        return builder.ToMesh();
    }

    /// <summary>One cell of stockpile ground: a frame of planks (1 x 1 cell).</summary>
    public static ArrayMesh StockpileCell()
    {
        var builder = new Builder();
        var plank = new Color(0.55f, 0.43f, 0.28f, Solid);
        builder.Box(new Vector3(0.05f, 0f, 0.05f), new Vector3(0.95f, 0.06f, 0.95f), plank);
        return builder.ToMesh();
    }

    /// <summary>A unit stack of goods (scaled per cell by how full the stockpile is).</summary>
    public static ArrayMesh GoodsStack()
    {
        var builder = new Builder();
        var goods = new Color(1f, 1f, 1f, Solid);
        builder.Box(new Vector3(0.15f, 0.06f, 0.15f), new Vector3(0.85f, 1f, 0.85f), goods);
        return builder.ToMesh();
    }

    /// <summary>Collects flat-shaded triangles and turns them into a mesh.</summary>
    private sealed class Builder
    {
        private readonly List<Vector3> _vertices = [];
        private readonly List<Vector3> _normals = [];
        private readonly List<Color> _colors = [];

        public void Cylinder(float bottomY, float topY, float radius, int sides, Color color)
        {
            for (int i = 0; i < sides; i++)
            {
                (Vector3 a, Vector3 b) = RingPair(i, sides, radius);
                var bottomA = new Vector3(a.X, bottomY, a.Z);
                var bottomB = new Vector3(b.X, bottomY, b.Z);
                var topA = new Vector3(a.X * 0.75f, topY, a.Z * 0.75f);
                var topB = new Vector3(b.X * 0.75f, topY, b.Z * 0.75f);
                Vector3 outward = new((a.X + b.X) * 0.5f, 0f, (a.Z + b.Z) * 0.5f);
                Triangle(bottomA, topA, topB, color, outward);
                Triangle(bottomA, topB, bottomB, color, outward);
            }
        }

        /// <summary>An axis-aligned box between two corners.</summary>
        public void Box(Vector3 min, Vector3 max, Color color)
        {
            Vector3 centre = (min + max) * 0.5f;
            Vector3[] c =
            [
                new(min.X, min.Y, min.Z), new(max.X, min.Y, min.Z), new(max.X, min.Y, max.Z), new(min.X, min.Y, max.Z),
                new(min.X, max.Y, min.Z), new(max.X, max.Y, min.Z), new(max.X, max.Y, max.Z), new(min.X, max.Y, max.Z),
            ];
            int[][] faces = [[0, 1, 2, 3], [4, 5, 6, 7], [0, 1, 5, 4], [2, 3, 7, 6], [1, 2, 6, 5], [0, 3, 7, 4]];
            foreach (int[] f in faces)
            {
                Vector3 outward = ((c[f[0]] + c[f[1]] + c[f[2]] + c[f[3]]) * 0.25f) - centre;
                Triangle(c[f[0]], c[f[1]], c[f[2]], color, outward);
                Triangle(c[f[0]], c[f[2]], c[f[3]], color, outward);
            }
        }

        /// <summary>A tapered tube between two arbitrary points (branches).</summary>
        public void Tube(Vector3 from, Vector3 to, float radius, int sides, Color color)
        {
            Vector3 axis = (to - from).Normalized();
            Vector3 side = Mathf.Abs(axis.Y) > 0.95f ? Vector3.Right : axis.Cross(Vector3.Up).Normalized();
            Vector3 other = axis.Cross(side).Normalized();
            for (int i = 0; i < sides; i++)
            {
                float a = Mathf.Tau * i / sides;
                float b = Mathf.Tau * (i + 1) / sides;
                Vector3 offsetA = ((side * Mathf.Cos(a)) + (other * Mathf.Sin(a))) * radius;
                Vector3 offsetB = ((side * Mathf.Cos(b)) + (other * Mathf.Sin(b))) * radius;
                Vector3 outward = (offsetA + offsetB) * 0.5f;
                Triangle(from + offsetA, to + (offsetA * 0.5f), to + (offsetB * 0.5f), color, outward);
                Triangle(from + offsetA, to + (offsetB * 0.5f), from + offsetB, color, outward);
            }
        }

        public void Cone(float bottomY, float topY, float radius, int sides, Color color)
        {
            var apex = new Vector3(0f, topY, 0f);
            for (int i = 0; i < sides; i++)
            {
                (Vector3 a, Vector3 b) = RingPair(i, sides, radius);
                var baseA = new Vector3(a.X, bottomY, a.Z);
                var baseB = new Vector3(b.X, bottomY, b.Z);
                Vector3 outward = new((a.X + b.X) * 0.5f, radius * 0.5f, (a.Z + b.Z) * 0.5f);

                // Slightly different shade per face gives the canopy some depth.
                Color shade = color.Lightened(((i * 37) % 5) * 0.012f);
                Triangle(apex, baseA, baseB, shade, outward);
            }
        }

        public void Ellipsoid(Vector3 centre, Vector3 radii, int rings, int segments, Color color, uint seed, float jitter = 0.10f)
        {
            Vector3 Point(int ring, int segment)
            {
                segment %= segments;
                if (ring == 0)
                {
                    return centre + new Vector3(0f, radii.Y, 0f);
                }

                if (ring == rings)
                {
                    return centre - new Vector3(0f, radii.Y, 0f);
                }

                float polar = Mathf.Pi * ring / rings;
                float azimuth = Mathf.Tau * segment / segments;
                float wobble = 1f + ((Hashing.Cell01(ring, segment, seed) - 0.5f) * 2f * jitter);
                return centre + new Vector3(
                    radii.X * Mathf.Sin(polar) * Mathf.Cos(azimuth) * wobble,
                    radii.Y * Mathf.Cos(polar) * wobble,
                    radii.Z * Mathf.Sin(polar) * Mathf.Sin(azimuth) * wobble);
            }

            for (int ring = 0; ring < rings; ring++)
            {
                for (int segment = 0; segment < segments; segment++)
                {
                    Vector3 a = Point(ring, segment);
                    Vector3 b = Point(ring, segment + 1);
                    Vector3 c = Point(ring + 1, segment);
                    Vector3 d = Point(ring + 1, segment + 1);
                    Color shade = color.Lightened(Hashing.Cell01(ring + 50, segment, seed) * 0.06f);

                    if (ring > 0)
                    {
                        Triangle(a, b, c, shade, ((a + b + c) / 3f) - centre);
                    }

                    if (ring < rings - 1)
                    {
                        Triangle(b, d, c, shade, ((b + c + d) / 3f) - centre);
                    }
                }
            }
        }

        public ArrayMesh ToMesh()
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = _vertices.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = _colors.ToArray();

            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return mesh;
        }

        private static (Vector3 A, Vector3 B) RingPair(int index, int sides, float radius)
        {
            float angleA = Mathf.Tau * index / sides;
            float angleB = Mathf.Tau * (index + 1) / sides;
            return (
                new Vector3(Mathf.Cos(angleA) * radius, 0f, Mathf.Sin(angleA) * radius),
                new Vector3(Mathf.Cos(angleB) * radius, 0f, Mathf.Sin(angleB) * radius));
        }

        /// <summary>
        /// Adds a triangle, ordering its corners so that it faces
        /// <paramref name="outward"/>. Godot treats clockwise as the front face.
        /// </summary>
        private void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color, Vector3 outward)
        {
            Vector3 normal = (c - a).Cross(b - a);
            if (normal.Dot(outward) < 0f)
            {
                (b, c) = (c, b);
                normal = -normal;
            }

            normal = normal.Normalized();
            _vertices.Add(a);
            _vertices.Add(b);
            _vertices.Add(c);
            _normals.Add(normal);
            _normals.Add(normal);
            _normals.Add(normal);
            _colors.Add(color);
            _colors.Add(color);
            _colors.Add(color);
        }
    }
}

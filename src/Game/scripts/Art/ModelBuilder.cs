using Godot;

namespace Emberfold.Game.Art;

/// <summary>
/// Builds textured models in code: every face carries a <see cref="Surface"/>
/// (a layer of <see cref="TextureLibrary"/>), a tint, texture coordinates laid
/// out in world units so neighbouring pieces line up, and a tangent for the
/// normal map. Pieces are added in the space of <see cref="Transform"/>, so a
/// prop can be modelled once at the origin and placed anywhere.
/// </summary>
public sealed class ModelBuilder
{
    /// <summary>Texture tiles per unit of length: one tile covers two cells.</summary>
    public const float DefaultScale = 0.5f;

    private static readonly Color White = new(1f, 1f, 1f);

    private readonly List<Vector3> _vertices = [];
    private readonly List<Vector3> _normals = [];
    private readonly List<float> _tangents = [];
    private readonly List<Color> _colors = [];
    private readonly List<Vector2> _uvs = [];
    private readonly List<Vector2> _layers = [];

    /// <summary>Where the next pieces go (applied to their points and directions).</summary>
    public Transform3D Transform { get; set; } = Transform3D.Identity;

    /// <summary>Texture tiles per unit for the next pieces.</summary>
    public float Scale { get; set; } = DefaultScale;

    /// <summary>Value written to the vertex colour alpha (shaders use it to tell parts apart).</summary>
    public float Part { get; set; } = 1f;

    /// <summary>A number written to UV2.y for the next pieces (shaders use it to animate limbs).</summary>
    public float Tag { get; set; }

    /// <summary>Colour of roof tiles given no tint of their own: each building sets its roof colour once.</summary>
    public Color RoofColour { get; set; } = White;

    public int TriangleCount => _vertices.Count / 3;

    private Color DefaultTint(Surface surface) => surface is Surface.Tiles or Surface.StoneSlates ? RoofColour : White;

    /// <summary>Runs <paramref name="build"/> with a transform applied on top of the current one.</summary>
    public void At(Transform3D local, Action build)
    {
        Transform3D saved = Transform;
        Transform = saved * local;
        build();
        Transform = saved;
    }

    public void At(Vector3 offset, Action build) => At(new Transform3D(Basis.Identity, offset), build);

    public void At(Vector3 offset, float yawDegrees, Action build) =>
        At(new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yawDegrees)), offset), build);

    // --- Flat pieces ----------------------------------------------------------------

    /// <summary>A flat four-sided face; its front is the side <paramref name="outward"/> points to.</summary>
    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Surface surface, Color? tint = null)
    {
        Triangle(a, b, c, outward, surface, tint);
        Triangle(a, c, d, outward, surface, tint);
    }

    public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Surface surface, Color? tint = null)
    {
        a = Transform * a;
        b = Transform * b;
        c = Transform * c;
        outward = Transform.Basis * outward;
        Vector3 normal = (c - a).Cross(b - a);
        if (normal.Dot(outward) < 0f)
        {
            (b, c) = (c, b);
            normal = -normal;
        }

        if (normal.LengthSquared() < 1e-12f)
        {
            return;
        }

        normal = normal.Normalized();
        (Vector3 u, Vector3 v) = FaceAxes(normal);
        float w = normal.Cross(u).Dot(v) > 0f ? 1f : -1f;
        Color color = tint ?? DefaultTint(surface);
        color.A = Part;
        float scale = Scale * Density(surface);
        Add(a, normal, u, w, color, new Vector2(a.Dot(u), -a.Dot(v)) * scale, surface);
        Add(b, normal, u, w, color, new Vector2(b.Dot(u), -b.Dot(v)) * scale, surface);
        Add(c, normal, u, w, color, new Vector2(c.Dot(u), -c.Dot(v)) * scale, surface);
    }

    /// <summary>How finely each surface repeats, so shingles, stones and logs come out the right size.</summary>
    private static float Density(Surface surface) => surface switch
    {
        Surface.Tiles => 1.8f,
        Surface.Stone => 1.7f,
        Surface.Rubble => 1.2f,
        Surface.StoneSlates => 1.0f,
        Surface.Shingles => 1.6f,
        Surface.Logs => 1.7f,
        Surface.Planks => 1.35f,
        Surface.Thatch => 1.3f,
        Surface.Bark => 1.5f,
        _ => 1f,
    };

    /// <summary>Texture axes of a face: v points up the face (or along +Z on level faces).</summary>
    private static (Vector3 U, Vector3 V) FaceAxes(Vector3 normal)
    {
        if (Mathf.Abs(normal.Y) > 0.95f)
        {
            return (Vector3.Right, Vector3.Back);
        }

        Vector3 v = (Vector3.Up - (normal * normal.Y)).Normalized();
        return (v.Cross(normal).Normalized(), v);
    }

    /// <summary>An axis-aligned box. <paramref name="bottom"/> false leaves out the underside (boxes standing on the ground).</summary>
    public void Box(Vector3 min, Vector3 max, Surface surface, Color? tint = null, bool bottom = false)
    {
        Vector3 a = new(min.X, min.Y, min.Z), b = new(max.X, min.Y, min.Z), c = new(max.X, min.Y, max.Z), d = new(min.X, min.Y, max.Z);
        Vector3 e = new(min.X, max.Y, min.Z), f = new(max.X, max.Y, min.Z), g = new(max.X, max.Y, max.Z), h = new(min.X, max.Y, max.Z);
        Quad(e, f, g, h, Vector3.Up, surface, tint);
        Quad(a, b, f, e, Vector3.Forward, surface, tint);
        Quad(d, c, g, h, Vector3.Back, surface, tint);
        Quad(b, c, g, f, Vector3.Right, surface, tint);
        Quad(a, d, h, e, Vector3.Left, surface, tint);
        if (bottom)
        {
            Quad(a, b, c, d, Vector3.Down, surface, tint);
        }
    }

    /// <summary>A beam of rectangular section between two points (posts, rafters, rails).</summary>
    public void Beam(Vector3 from, Vector3 to, float width, float depth, Surface surface, Color? tint = null)
    {
        Vector3 axis = to - from;
        float length = axis.Length();
        if (length < 1e-5f)
        {
            return;
        }

        axis /= length;
        Vector3 side = Mathf.Abs(axis.Y) > 0.95f ? Vector3.Right : axis.Cross(Vector3.Up).Normalized();
        Vector3 other = axis.Cross(side).Normalized();
        Vector3 sx = side * (width * 0.5f);
        Vector3 sy = other * (depth * 0.5f);
        Vector3 a = from - sx - sy, b = from + sx - sy, c = from + sx + sy, d = from - sx + sy;
        Vector3 e = to - sx - sy, f = to + sx - sy, g = to + sx + sy, h = to - sx + sy;
        Quad(a, b, f, e, -other, surface, tint);
        Quad(d, c, g, h, other, surface, tint);
        Quad(b, c, g, f, side, surface, tint);
        Quad(a, d, h, e, -side, surface, tint);
        Quad(a, b, c, d, -axis, surface, tint);
        Quad(e, f, g, h, axis, surface, tint);
    }

    /// <summary>
    /// A sloping slab with thickness (a roof plane): the four corners of its top
    /// face, in order around it, and the thickness below.
    /// </summary>
    public void Slab(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float thickness, Surface surface, Color? tint = null, Surface? edge = null)
    {
        Vector3 normal = (b - a).Cross(d - a).Normalized();
        if (normal.Y < 0f)
        {
            normal = -normal;
        }

        Vector3 down = -normal * thickness;
        Surface side = edge ?? surface;
        Quad(a, b, c, d, normal, surface, tint);
        Quad(a + down, b + down, c + down, d + down, -normal, Surface.Timber, tint);
        Vector3 centre = (a + b + c + d) * 0.25f;
        Edge(a, b);
        Edge(b, c);
        Edge(c, d);
        Edge(d, a);

        void Edge(Vector3 p, Vector3 q) => Quad(p, q, q + down, p + down, ((p + q) * 0.5f) - centre, side, tint);
    }

    /// <summary>
    /// A flat piece with thickness of any convex outline (a hipped roof plane,
    /// a point of a thatched ridge): the corners of its top face in order
    /// around it, and the thickness below.
    /// </summary>
    public void Plate(ReadOnlySpan<Vector3> top, float thickness, Surface surface, Color? tint = null)
    {
        Vector3 normal = (top[1] - top[0]).Cross(top[^1] - top[0]).Normalized();
        if (normal.Y < 0f)
        {
            normal = -normal;
        }

        Vector3 down = -normal * thickness;
        Vector3 centre = Vector3.Zero;
        foreach (Vector3 p in top)
        {
            centre += p;
        }

        centre /= top.Length;
        for (int i = 1; i < top.Length - 1; i++)
        {
            Triangle(top[0], top[i], top[i + 1], normal, surface, tint);
            Triangle(top[0] + down, top[i] + down, top[i + 1] + down, -normal, Surface.Timber, tint);
        }

        for (int i = 0; i < top.Length; i++)
        {
            Vector3 p = top[i], q = top[(i + 1) % top.Length];
            Quad(p, q, q + down, p + down, ((p + q) * 0.5f) - centre, surface, tint);
        }
    }

    // --- Round pieces ---------------------------------------------------------------

    /// <summary>
    /// A round bar between two points, with smooth sides and flat ends. The
    /// texture wraps around it, v along its length.
    /// </summary>
    public void Cylinder(Vector3 from, Vector3 to, float radiusFrom, float radiusTo, int sides, Surface surface, Color? tint = null, Surface? caps = null, Color? capTint = null)
    {
        Vector3 axis = (to - from).Normalized();
        Vector3 side = Mathf.Abs(axis.Y) > 0.95f ? Vector3.Right : axis.Cross(Vector3.Up).Normalized();
        Vector3 other = axis.Cross(side).Normalized();
        float length = (to - from).Length();
        float around = Mathf.Tau * Math.Max(radiusFrom, radiusTo);
        Color color = tint ?? DefaultTint(surface);
        color.A = Part;
        for (int i = 0; i < sides; i++)
        {
            float a0 = Mathf.Tau * i / sides;
            float a1 = Mathf.Tau * (i + 1) / sides;
            Vector3 n0 = (side * Mathf.Cos(a0)) + (other * Mathf.Sin(a0));
            Vector3 n1 = (side * Mathf.Cos(a1)) + (other * Mathf.Sin(a1));
            Vector3 p00 = from + (n0 * radiusFrom), p01 = from + (n1 * radiusFrom);
            Vector3 p10 = to + (n0 * radiusTo), p11 = to + (n1 * radiusTo);
            float u0 = around * i / sides * Scale;
            float u1 = around * (i + 1) / sides * Scale;
            float v1 = length * Scale;

            var c00 = new Corner(p00, n0, axis, new Vector2(u0, 0f));
            var c10 = new Corner(p10, n0, axis, new Vector2(u0, v1));
            var c11 = new Corner(p11, n1, axis, new Vector2(u1, v1));
            var c01 = new Corner(p01, n1, axis, new Vector2(u1, 0f));
            SmoothTriangle(c00, c10, c11, color, surface);
            SmoothTriangle(c00, c11, c01, color, surface);

            if (caps is { } cap)
            {
                Triangle(from, p00, p01, -axis, cap, capTint ?? tint);
                Triangle(to, p10, p11, axis, cap, capTint ?? tint);
            }
        }
    }

    /// <summary>
    /// A lumpy ball with smooth shading (boulders, canopies, heads). The jitter
    /// pushes each point in or out by up to that share of the radius.
    /// </summary>
    public void Blob(Vector3 centre, Vector3 radii, int rings, int segments, Surface surface, Color? tint = null, uint seed = 1, float jitter = 0f)
    {
        Color color = tint ?? DefaultTint(surface);
        color.A = Part;
        var points = new Vector3[rings + 1, segments];
        for (int ring = 0; ring <= rings; ring++)
        {
            float polar = Mathf.Pi * ring / rings;
            for (int segment = 0; segment < segments; segment++)
            {
                float azimuth = Mathf.Tau * segment / segments;
                bool pole = ring == 0 || ring == rings;
                float wobble = pole ? 1f : 1f + ((Hash01((uint)ring, (uint)segment, seed) - 0.5f) * 2f * jitter);
                points[ring, segment] = new Vector3(
                    radii.X * Mathf.Sin(polar) * Mathf.Cos(azimuth) * wobble,
                    radii.Y * Mathf.Cos(polar) * wobble,
                    radii.Z * Mathf.Sin(polar) * Mathf.Sin(azimuth) * wobble);
            }
        }

        Vector3 NormalAt(int ring, int segment)
        {
            Vector3 p = points[ring, segment % segments];
            return new Vector3(p.X / (radii.X * radii.X), p.Y / (radii.Y * radii.Y), p.Z / (radii.Z * radii.Z)).Normalized();
        }

        Corner At(int ring, int segment)
        {
            Vector3 p = points[ring, segment % segments];
            Vector3 n = NormalAt(ring, segment);
            Vector3 tangent = new Vector3(-n.Z, 0f, n.X);
            tangent = tangent.LengthSquared() < 1e-6f ? Vector3.Right : tangent.Normalized();
            float size = Math.Max(radii.X, radii.Z);
            var uv = new Vector2(Mathf.Tau * size * segment / segments, Mathf.Pi * radii.Y * ring / rings) * Scale;
            return new Corner(centre + p, n, tangent, uv);
        }

        for (int ring = 0; ring < rings; ring++)
        {
            for (int segment = 0; segment < segments; segment++)
            {
                if (ring > 0)
                {
                    SmoothTriangle(At(ring, segment), At(ring, segment + 1), At(ring + 1, segment), color, surface);
                }

                if (ring < rings - 1)
                {
                    SmoothTriangle(At(ring, segment + 1), At(ring + 1, segment + 1), At(ring + 1, segment), color, surface);
                }
            }
        }
    }

    /// <summary>
    /// A flat card showing the whole of a cut-out texture tile (leaves, boughs),
    /// visible from both sides: u from <paramref name="a"/> to <paramref name="b"/>,
    /// v from there to <paramref name="d"/>.
    /// </summary>
    public void Card(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Surface surface, Color? tint = null, Vector3? normal = null)
    {
        Color color = tint ?? DefaultTint(surface);
        color.A = Part;
        Vector3 ta = Transform * a, tb = Transform * b, tc = Transform * c, td = Transform * d;
        Vector3 n = normal is { } given ? (Transform.Basis * given).Normalized() : (tb - ta).Cross(td - ta).Normalized();
        if (n.Y < 0f && normal is null)
        {
            n = -n;
        }

        Vector3 tangent = (tb - ta).Normalized();
        Raw(ta, n, tangent, color, new Vector2(0f, 0f), surface);
        Raw(tb, n, tangent, color, new Vector2(1f, 0f), surface);
        Raw(tc, n, tangent, color, new Vector2(1f, 1f), surface);
        Raw(ta, n, tangent, color, new Vector2(0f, 0f), surface);
        Raw(tc, n, tangent, color, new Vector2(1f, 1f), surface);
        Raw(td, n, tangent, color, new Vector2(0f, 1f), surface);
    }

    // --- Output ---------------------------------------------------------------------

    public ArrayMesh ToMesh()
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = _vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
        arrays[(int)Mesh.ArrayType.Tangent] = _tangents.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = _colors.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = _uvs.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = _layers.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    private readonly record struct Corner(Vector3 Point, Vector3 Normal, Vector3 Tangent, Vector2 Uv);

    /// <summary>A triangle with a normal per corner, wound so that it faces the way those normals point.</summary>
    private void SmoothTriangle(Corner a, Corner b, Corner c, Color color, Surface surface)
    {
        Vector3 face = (c.Point - a.Point).Cross(b.Point - a.Point);
        if (face.Dot(a.Normal + b.Normal + c.Normal) < 0f)
        {
            (b, c) = (c, b);
        }

        foreach (Corner corner in (ReadOnlySpan<Corner>)[a, b, c])
        {
            Raw(Transform * corner.Point, (Transform.Basis * corner.Normal).Normalized(), (Transform.Basis * corner.Tangent).Normalized(), color, corner.Uv, surface);
        }
    }

    private void Raw(Vector3 point, Vector3 normal, Vector3 tangent, Color color, Vector2 uv, Surface surface) =>
        Add(point, normal, tangent, 1f, color, uv, surface);

    private void Add(Vector3 point, Vector3 normal, Vector3 tangent, float handedness, Color color, Vector2 uv, Surface surface)
    {
        _vertices.Add(point);
        _normals.Add(normal);
        _tangents.Add(tangent.X);
        _tangents.Add(tangent.Y);
        _tangents.Add(tangent.Z);
        _tangents.Add(handedness);
        _colors.Add(color);
        _uvs.Add(uv);
        _layers.Add(new Vector2((float)surface, Tag));
    }

    private static float Hash01(uint x, uint y, uint seed)
    {
        unchecked
        {
            uint h = (x * 374761393u) + (y * 668265263u) + (seed * 2246822519u);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777216f;
        }
    }
}

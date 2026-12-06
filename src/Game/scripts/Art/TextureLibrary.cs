using Godot;

namespace Banished2.Game.Art;

/// <summary>Surface materials of the generated texture array (the layer index a model's faces carry).</summary>
public enum Surface
{
    /// <summary>Smooth and nearly white: takes its colour from the vertex tint.</summary>
    Plain = 0,
    Planks = 1,
    Logs = 2,
    Thatch = 3,
    Shingles = 4,
    Stone = 5,
    Plaster = 6,
    Timber = 7,
    Canvas = 8,
    Bark = 9,
    Dirt = 10,
    Foliage = 11,
    Needles = 12,
    Rock = 13,

    /// <summary>A round spray of leaves with a ragged edge, for canopy cards (alpha cut-out).</summary>
    Leaves = 14,

    /// <summary>Meadow seen from above: tufts of blades, in neutral tones (the terrain shader colours it).</summary>
    Grass = 15,
}

/// <summary>
/// The game's surface textures, generated in code at start-up so the project
/// needs no image files: one tile per <see cref="Surface"/> with colour and a
/// normal map derived from a height field. Every tile repeats seamlessly.
/// </summary>
public static class TextureLibrary
{
    public const int Size = 256;

    private static readonly int Count = Enum.GetValues<Surface>().Length;
    private static Texture2DArray? _albedo;
    private static Texture2DArray? _normal;
    private static ImageTexture? _noise;

    /// <summary>
    /// Four repeating noise fields in one texture, for shaders that would
    /// otherwise compute noise per pixel: R broad and soft (8 cells), G medium
    /// (32 cells), B fine grain (64 cells), A blotches (4 cells).
    /// </summary>
    public static ImageTexture Noise
    {
        get
        {
            if (_noise is null)
            {
                var colour = new Color[Size * Size];
                for (int y = 0; y < Size; y++)
                {
                    for (int x = 0; x < Size; x++)
                    {
                        float u = (x + 0.5f) / Size;
                        float v = (y + 0.5f) / Size;
                        colour[(y * Size) + x] = new Color(Fbm(u, v, 8, 4, 61), Fbm(u, v, 32, 3, 62), Fbm(u, v, 64, 2, 63), Fbm(u, v, 4, 3, 64));
                    }
                }

                _noise = ImageTexture.CreateFromImage(ToImage(colour));
            }

            return _noise;
        }
    }

    /// <summary>Colour (sRGB) of every surface; alpha is opacity (1 except foliage cut-outs).</summary>
    public static Texture2DArray Albedo
    {
        get
        {
            Build();
            return _albedo!;
        }
    }

    /// <summary>Tangent-space normals of every surface.</summary>
    public static Texture2DArray Normal
    {
        get
        {
            Build();
            return _normal!;
        }
    }

    private static void Build()
    {
        if (_albedo is not null)
        {
            return;
        }

        var albedo = new Godot.Collections.Array<Image>();
        var normal = new Godot.Collections.Array<Image>();
        var colour = new Color[Size * Size];
        var height = new float[Size * Size];
        for (int layer = 0; layer < Count; layer++)
        {
            float bump = Paint((Surface)layer, colour, height);
            albedo.Add(ToImage(colour));
            normal.Add(ToNormalImage(height, bump));
        }

        _albedo = new Texture2DArray();
        _albedo.CreateFromImages(albedo);
        _normal = new Texture2DArray();
        _normal.CreateFromImages(normal);
    }

    /// <summary>Fills one tile; returns how strong its relief is.</summary>
    private static float Paint(Surface surface, Color[] colour, float[] height)
    {
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                float u = (x + 0.5f) / Size;
                float v = (y + 0.5f) / Size;
                (Color c, float h) = surface switch
                {
                    Surface.Planks => Planks(u, v),
                    Surface.Logs => Logs(u, v),
                    Surface.Thatch => Thatch(u, v),
                    Surface.Shingles => Shingles(u, v),
                    Surface.Stone => Stone(u, v),
                    Surface.Plaster => Plaster(u, v),
                    Surface.Timber => Timber(u, v),
                    Surface.Canvas => Canvas(u, v),
                    Surface.Bark => Bark(u, v),
                    Surface.Dirt => Dirt(u, v),
                    Surface.Foliage => Foliage(u, v),
                    Surface.Needles => Needles(u, v),
                    Surface.Rock => Rock(u, v),
                    Surface.Leaves => Leaves(u, v),
                    Surface.Grass => Grass(u, v),
                    _ => Plain(u, v),
                };
                colour[(y * Size) + x] = c;
                height[(y * Size) + x] = h;
            }
        }

        return surface switch
        {
            Surface.Plain => 0.6f,
            Surface.Plaster or Surface.Canvas => 1.2f,
            Surface.Stone or Surface.Logs or Surface.Shingles or Surface.Rock => 3.2f,
            _ => 2.4f,
        };
    }

    // --- Surfaces -----------------------------------------------------------------
    // u runs across, v runs up the face (down the slope on roofs).

    private static (Color, float) Plain(float u, float v)
    {
        float n = Fbm(u, v, 8, 3, 1);
        return (Grey(0.92f + (n * 0.08f)), n);
    }

    /// <summary>Vertical boards with grain, gaps and the odd knot.</summary>
    private static (Color, float) Planks(float u, float v)
    {
        const int Boards = 6;
        float bu = u * Boards;
        int board = (int)bu;
        float across = bu - board;
        float shade = 0.82f + (Hash(board, 7, 11) * 0.3f);
        float grain = Fbm(u * 1f + (board * 0.37f), v, 64, 3, 2, stretchY: 0.06f);
        float streak = Fbm(u, v, 32, 2, 3, stretchY: 0.12f);
        float gap = Smooth(0.0f, 0.06f, across) * Smooth(0.0f, 0.06f, 1f - across);
        float knot = Knot(u, v, board);
        var wood = new Color(0.50f, 0.36f, 0.23f);
        var dark = new Color(0.30f, 0.21f, 0.13f);
        Color c = Mix(dark, wood, 0.35f + (grain * 0.5f) + (streak * 0.25f)) * shade;
        c = Mix(c, dark * 0.7f, knot);
        c = Mix(new Color(0.08f, 0.06f, 0.04f), c, gap);
        return (c, (gap * 0.8f) + (grain * 0.2f) - (knot * 0.2f));
    }

    private static float Knot(float u, float v, int board)
    {
        float ku = (board + 0.3f + (Hash(board, 3, 5) * 0.4f)) / 6f;
        float kv = Hash(board, 9, 5);
        if (Hash(board, 1, 6) > 0.45f)
        {
            return 0f;
        }

        float du = Wrap(u - ku) * 6f;
        float dv = Wrap(v - kv) * 2.2f;
        return Smooth(0.12f, 0.03f, MathF.Sqrt((du * du) + (dv * dv)));
    }

    /// <summary>Horizontal round logs with chinking between them.</summary>
    private static (Color, float) Logs(float u, float v)
    {
        const int Rows = 4;
        float lv = v * Rows;
        int row = (int)lv;
        float across = lv - row;
        float round = MathF.Sqrt(MathF.Max(0f, 1f - MathF.Pow((across * 2f) - 1f, 2f)));
        float grain = Fbm(u, v + (row * 0.13f), 64, 3, 4, stretchX: 0.05f);
        float shade = 0.85f + (Hash(row, 4, 12) * 0.25f);
        var wood = new Color(0.47f, 0.34f, 0.22f);
        var dark = new Color(0.27f, 0.19f, 0.12f);
        Color c = Mix(dark, wood, 0.3f + (grain * 0.7f)) * shade * (0.55f + (round * 0.5f));
        float crack = Smooth(0.62f, 0.7f, Fbm(u, v, 48, 2, 5, stretchX: 0.04f));
        c = Mix(c, dark * 0.6f, crack * 0.5f);
        return (c, (round * 0.9f) + (grain * 0.1f));
    }

    /// <summary>Bundled straw in overlapping courses.</summary>
    private static (Color, float) Thatch(float u, float v)
    {
        const int Courses = 4;
        float cv = (v * Courses) + (Fbm(u, 0.5f, 12, 2, 40) * 0.35f);
        int course = (int)cv;
        float down = cv - course;
        float strand = Fbm(u + (course * 0.31f), v, 128, 2, 6, stretchY: 0.03f);
        float clump = Fbm(u, v, 16, 2, 7, stretchY: 0.25f);
        float edge = Smooth(0.0f, 0.18f, down);
        // Weathered straw: grey-brown, with darker damp patches.
        var straw = new Color(0.50f, 0.42f, 0.27f);
        var shadow = new Color(0.22f, 0.17f, 0.10f);
        float damp = Fbm(u, v, 5, 3, 41);
        Color c = Mix(shadow, straw, 0.15f + (strand * 0.6f) + (clump * 0.3f));
        c = Mix(c, new Color(0.30f, 0.27f, 0.21f), Smooth(0.45f, 0.8f, damp) * 0.55f);
        c = Mix(shadow * 0.6f, c, 0.35f + (edge * 0.65f));
        return (c, (strand * 0.5f) + (edge * 0.5f));
    }

    /// <summary>Split wooden shingles in staggered rows, weathered grey-brown.</summary>
    private static (Color, float) Shingles(float u, float v)
    {
        const int Rows = 5;
        const int PerRow = 6;
        float rv = v * Rows;
        int row = (int)rv;
        float down = rv - row;
        float su = (u * PerRow) + (row % 2 * 0.5f) + (Hash(row, 2, 13) * 0.3f);
        int shingle = (int)MathF.Floor(su);
        float across = su - shingle;
        int id = ((shingle % PerRow) + PerRow) % PerRow;
        float tone = Hash(id, row, 14);
        float grain = Fbm(u, v, 64, 2, 8, stretchY: 0.08f);
        float side = Smooth(0.0f, 0.07f, across) * Smooth(0.0f, 0.07f, 1f - across);
        float lip = Smooth(0.0f, 0.16f, down);
        var wood = Mix(new Color(0.30f, 0.23f, 0.17f), new Color(0.42f, 0.30f, 0.20f), tone);
        var grey = new Color(0.36f, 0.34f, 0.31f);
        Color c = Mix(wood, grey, Hash(id, row, 15) * 0.75f) * (0.7f + (grain * 0.4f));
        c = Mix(new Color(0.10f, 0.08f, 0.06f), c, (0.35f + (lip * 0.65f)) * (0.4f + (side * 0.6f)));
        return (c, (lip * 0.6f) + (side * 0.3f) + ((1f - down) * 0.25f) + (grain * 0.1f));
    }

    /// <summary>Rubble masonry: irregular stones in mortar.</summary>
    private static (Color, float) Stone(float u, float v)
    {
        (float f1, float f2, int id) = Voronoi(u, v, 5, 21);
        float mortar = Smooth(0.02f, 0.09f, f2 - f1);
        float tone = Hash(id, 3, 22);
        float speck = Fbm(u, v, 64, 3, 9);
        var stone = Mix(new Color(0.46f, 0.45f, 0.43f), new Color(0.60f, 0.57f, 0.51f), tone);
        Color c = stone * (0.8f + (speck * 0.3f));
        c = Mix(new Color(0.33f, 0.31f, 0.28f), c, mortar);
        return (c, (mortar * 0.8f) + (speck * 0.2f * mortar));
    }

    /// <summary>Lime plaster over wattle: off-white, uneven, a little stained.</summary>
    private static (Color, float) Plaster(float u, float v)
    {
        float blotch = Fbm(u, v, 6, 3, 10);
        float fine = Fbm(u, v, 64, 2, 11);
        float stain = Fbm(u, v, 4, 2, 12, stretchY: 0.5f);
        var lime = new Color(0.80f, 0.75f, 0.64f);
        Color c = lime * (0.82f + (blotch * 0.2f) + (fine * 0.06f));
        c = Mix(c, new Color(0.55f, 0.48f, 0.38f), Smooth(0.55f, 0.9f, stain) * 0.35f);
        return (c, (blotch * 0.6f) + (fine * 0.4f));
    }

    /// <summary>Dark hewn beams.</summary>
    private static (Color, float) Timber(float u, float v)
    {
        float grain = Fbm(u, v, 64, 3, 13, stretchY: 0.05f);
        float streak = Fbm(u, v, 16, 2, 14, stretchY: 0.1f);
        var wood = new Color(0.33f, 0.23f, 0.15f);
        var dark = new Color(0.17f, 0.12f, 0.08f);
        return (Mix(dark, wood, 0.25f + (grain * 0.55f) + (streak * 0.3f)), grain);
    }

    private static (Color, float) Canvas(float u, float v)
    {
        float weave = (MathF.Sin(u * MathF.Tau * 48f) * 0.5f) + (MathF.Sin(v * MathF.Tau * 48f) * 0.5f);
        float fold = Fbm(u, v, 5, 3, 15);
        var cloth = new Color(0.80f, 0.75f, 0.62f);
        return (cloth * (0.82f + (fold * 0.2f) + (weave * 0.03f)), (fold * 0.8f) + (weave * 0.1f));
    }

    private static (Color, float) Bark(float u, float v)
    {
        float ridge = Fbm(u, v, 24, 3, 16, stretchY: 0.18f);
        float fine = Fbm(u, v, 96, 2, 17, stretchY: 0.3f);
        float r = MathF.Abs((ridge * 2f) - 1f);
        var bark = new Color(0.36f, 0.27f, 0.19f);
        var deep = new Color(0.15f, 0.11f, 0.08f);
        return (Mix(deep, bark, 0.2f + (r * 0.6f) + (fine * 0.25f)), r);
    }

    private static (Color, float) Dirt(float u, float v)
    {
        float big = Fbm(u, v, 5, 3, 18);
        float fine = Fbm(u, v, 48, 3, 19);
        (float f1, _, int id) = Voronoi(u, v, 9, 23);
        float pebble = Hash(id, 1, 24) > 0.8f ? Smooth(0.09f, 0.04f, f1) : 0f;
        var earth = new Color(0.42f, 0.33f, 0.22f);
        Color c = earth * (0.75f + (big * 0.3f) + (fine * 0.15f));
        c = Mix(c, new Color(0.55f, 0.53f, 0.49f), pebble);
        return (c, (fine * 0.5f) + (pebble * 0.5f));
    }

    /// <summary>Clumps of leaves with holes between them (alpha cut-out).</summary>
    private static (Color, float) Foliage(float u, float v)
    {
        // Many small leaves; about a third of the cells are gaps between sprays.
        (float f1, float f2, int id) = Voronoi(u, v, 18, 31);
        float spray = Fbm(u, v, 5, 2, 36);
        bool present = Hash(id, 6, 37) < 0.55f + (spray * 0.55f);
        float leaf = present ? Smooth(0.0f, 0.012f, f2 - f1) : 0f;
        float tone = Hash(id, 5, 32);
        float light = Fbm(u, v, 6, 2, 33);
        var green = Mix(new Color(0.11f, 0.22f, 0.07f), new Color(0.25f, 0.38f, 0.11f), tone);
        Color c = green * (0.65f + (light * 0.5f)) * (0.75f + (Smooth(0.0f, 0.03f, f1) * 0.25f));
        c.A = leaf;
        return (c, leaf * (0.4f + (tone * 0.6f)));
    }

    private static (Color, float) Grass(float u, float v)
    {
        // Tufts (cells), each combed one way or the other, with dark ground showing between them.
        (float f1, float f2, int id) = Voronoi(u, v, 13, 51);
        float tone = Hash(id, 5, 52);
        float combed = Hash(id, 7, 53) > 0.5f
            ? Fbm(u, v, 18, 3, 54, 4f, 1f)
            : Fbm(u, v, 18, 3, 55, 1f, 4f);
        float fine = Fbm(u, v, 64, 2, 56);
        float gap = Smooth(0.05f, 0.0f, f2 - f1);
        float light = 0.36f + (combed * 0.42f) + (fine * 0.16f) + (tone * 0.09f) - (gap * 0.12f) - (Smooth(0.0f, 0.09f, f1) * 0.06f);
        Color c = Mix(new Color(1.0f, 0.98f, 0.80f), new Color(0.86f, 1.0f, 0.86f), tone) * light;
        c.A = 1f;
        return (c, (combed * 0.6f) + (fine * 0.2f) - (gap * 0.4f));
    }

    private static (Color, float) Leaves(float u, float v)
    {
        // Overlapping leaves filling a ragged disc: solid in the middle, single leaves at the rim.
        (float f1, float f2, int id) = Voronoi(u, v, 11, 41);
        float du = u - 0.5f;
        float dv = v - 0.5f;
        float r = MathF.Sqrt((du * du) + (dv * dv)) * 2f;
        float rim = 0.62f + (Fbm(u, v, 6, 2, 42) * 0.34f) + (Hash(id, 3, 43) * 0.16f);
        bool present = Hash(id, 6, 44) < 1.25f - r;
        float leaf = present && r < rim ? Smooth(0.0f, 0.02f, f2 - f1) : 0f;
        float tone = Hash(id, 5, 45);
        float light = Fbm(u, v, 5, 2, 46);
        var green = Mix(new Color(0.15f, 0.30f, 0.08f), new Color(0.36f, 0.53f, 0.15f), tone);

        // Each leaf is lighter at its middle (the vein side catches the light).
        Color c = green * (0.7f + (light * 0.45f)) * (1.08f - (Smooth(0.0f, 0.06f, f1) * 0.3f));
        c.A = leaf;
        return (c, leaf * (0.45f + (tone * 0.55f)));
    }

    /// <summary>A conifer bough seen from above: needles fanning from a central twig (alpha cut-out).</summary>
    private static (Color, float) Needles(float u, float v)
    {
        // The twig runs along v at u = 0.5 (v = 0 at the trunk). The bough is a
        // solid fan, widest a third of the way out and pointed at the tip, with
        // a comb of needles along its edge and darker gaps between sprays.
        float side = MathF.Abs(u - 0.5f) * 2f;
        float along = v + (side * 0.3f);
        float comb = MathF.Abs(MathF.Sin(along * MathF.PI * 26f));
        float shape = MathF.Min(Smooth(0.0f, 0.3f, v + 0.05f), Smooth(1.02f, 0.45f, v));
        float ragged = Fbm(u, v, 20, 2, 34);
        float reach = shape * (0.72f + (ragged * 0.2f) + (comb * 0.16f));
        float alpha = side < reach ? 1f : 0f;
        float spray = MathF.Abs(MathF.Sin(along * MathF.PI * 6.5f));
        float tone = Fbm(u, v, 12, 2, 35);
        var green = Mix(new Color(0.06f, 0.17f, 0.09f), new Color(0.15f, 0.32f, 0.16f), (tone * 0.6f) + (comb * 0.4f));
        Color c = green * (0.6f + (spray * 0.45f)) * (1.1f - (side * 0.35f));
        c = Mix(new Color(0.22f, 0.16f, 0.10f), c, Smooth(0.02f, 0.07f, side));
        c.A = alpha;
        return (c, (spray * 0.5f) + ((1f - side) * 0.5f));
    }

    /// <summary>Natural rock: grainy, cracked, with lichen; nearly white so the tint sets the stone.</summary>
    private static (Color, float) Rock(float u, float v)
    {
        float big = Fbm(u, v, 4, 4, 51);
        float grain = Fbm(u, v, 48, 3, 52);
        (float f1, float f2, _) = Voronoi(u + (big * 0.08f), v + (grain * 0.03f), 3, 53);
        float crack = (1f - Smooth(0.0f, 0.02f, f2 - f1)) * Smooth(0.35f, 0.6f, Fbm(u, v, 6, 2, 55));
        float lichen = Smooth(0.62f, 0.85f, Fbm(u, v, 7, 3, 54));
        Color c = Grey(0.55f + (big * 0.35f) + (grain * 0.2f));
        c = Mix(c, new Color(0.50f, 0.56f, 0.36f), lichen * 0.3f);
        c = Mix(c, Grey(0.3f), crack * 0.6f);
        return (c, (big * 0.6f) + (grain * 0.3f) - (crack * 0.4f));
    }

    // --- Tileable noise -----------------------------------------------------------

    /// <summary>
    /// Fractal value noise that repeats on the unit square. <paramref name="cells"/>
    /// is the lattice of the first octave; the stretch factors squash the lattice
    /// along one axis to draw fibres.
    /// </summary>
    private static float Fbm(float u, float v, int cells, int octaves, int seed, float stretchX = 1f, float stretchY = 1f)
    {
        float sum = 0f;
        float weight = 0.5f;
        float total = 0f;
        int px = Math.Max(1, (int)MathF.Round(cells * stretchX));
        int py = Math.Max(1, (int)MathF.Round(cells * stretchY));
        for (int o = 0; o < octaves; o++)
        {
            sum += Value(u * px, v * py, px, py, seed + (o * 17)) * weight;
            total += weight;
            weight *= 0.5f;
            px *= 2;
            py *= 2;
        }

        return sum / total;
    }

    private static float Value(float x, float y, int periodX, int periodY, int seed)
    {
        int ix = (int)MathF.Floor(x);
        int iy = (int)MathF.Floor(y);
        float fx = x - ix;
        float fy = y - iy;
        fx = fx * fx * (3f - (2f * fx));
        fy = fy * fy * (3f - (2f * fy));
        int x0 = Mod(ix, periodX);
        int x1 = Mod(ix + 1, periodX);
        int y0 = Mod(iy, periodY);
        int y1 = Mod(iy + 1, periodY);
        float a = Hash(x0, y0, seed);
        float b = Hash(x1, y0, seed);
        float c = Hash(x0, y1, seed);
        float d = Hash(x1, y1, seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }

    /// <summary>Distances to the nearest and second nearest of a repeating scatter of points, and the nearest one's id.</summary>
    private static (float F1, float F2, int Id) Voronoi(float u, float v, int cells, int seed)
    {
        float x = u * cells;
        float y = v * cells;
        int ix = (int)MathF.Floor(x);
        int iy = (int)MathF.Floor(y);
        float f1 = 9f;
        float f2 = 9f;
        int id = 0;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                int cx = Mod(ix + dx, cells);
                int cy = Mod(iy + dy, cells);
                float px = ix + dx + 0.15f + (Hash(cx, cy, seed) * 0.7f);
                float py = iy + dy + 0.15f + (Hash(cx, cy, seed + 1) * 0.7f);
                float d = MathF.Sqrt(((px - x) * (px - x)) + ((py - y) * (py - y))) / cells;
                if (d < f1)
                {
                    f2 = f1;
                    f1 = d;
                    id = (cy * cells) + cx;
                }
                else if (d < f2)
                {
                    f2 = d;
                }
            }
        }

        return (f1, f2, id);
    }

    private static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = ((uint)x * 374761393u) + ((uint)y * 668265263u) + ((uint)seed * 2246822519u);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777216f;
        }
    }

    private static int Mod(int a, int n) => ((a % n) + n) % n;

    private static float Wrap(float d) => d - MathF.Round(d);

    private static float Smooth(float edge0, float edge1, float x)
    {
        float t = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - (2f * t));
    }

    private static Color Mix(Color a, Color b, float t) => a.Lerp(b, Math.Clamp(t, 0f, 1f));

    private static Color Grey(float value) => new(value, value, value);

    // --- Images -------------------------------------------------------------------

    private static Image ToImage(Color[] colour)
    {
        byte[] bytes = new byte[Size * Size * 4];
        for (int i = 0; i < colour.Length; i++)
        {
            Color c = colour[i];
            bytes[i * 4] = (byte)(Math.Clamp(c.R, 0f, 1f) * 255f);
            bytes[(i * 4) + 1] = (byte)(Math.Clamp(c.G, 0f, 1f) * 255f);
            bytes[(i * 4) + 2] = (byte)(Math.Clamp(c.B, 0f, 1f) * 255f);
            bytes[(i * 4) + 3] = (byte)(Math.Clamp(c.A, 0f, 1f) * 255f);
        }

        Image image = Image.CreateFromData(Size, Size, false, Image.Format.Rgba8, bytes);
        image.GenerateMipmaps();
        return image;
    }

    private static Image ToNormalImage(float[] height, float bump)
    {
        byte[] bytes = new byte[Size * Size * 4];
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                float left = height[(y * Size) + Mod(x - 1, Size)];
                float right = height[(y * Size) + Mod(x + 1, Size)];
                float below = height[(Mod(y - 1, Size) * Size) + x];
                float above = height[(Mod(y + 1, Size) * Size) + x];
                var n = new Vector3((left - right) * bump, (below - above) * bump, 1f);
                n = n.Normalized();
                int i = ((y * Size) + x) * 4;
                bytes[i] = (byte)(((n.X * 0.5f) + 0.5f) * 255f);
                bytes[i + 1] = (byte)(((n.Y * 0.5f) + 0.5f) * 255f);
                bytes[i + 2] = (byte)(((n.Z * 0.5f) + 0.5f) * 255f);
                bytes[i + 3] = 255;
            }
        }

        Image image = Image.CreateFromData(Size, Size, false, Image.Format.Rgba8, bytes);
        image.GenerateMipmaps();
        return image;
    }
}

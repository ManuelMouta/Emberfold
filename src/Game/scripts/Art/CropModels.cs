using Godot;

namespace Banished2.Game.Art;

/// <summary>
/// Crops, one mesh per field cell: three rows of stalks standing on the
/// ridges the terrain shader draws (rows run along X). White, 1 unit tall;
/// the instance scales it by growth and tints it by ripeness.
/// </summary>
public static class CropModels
{
    private const int Rows = 3;
    private const int PerRow = 9;

    public static ArrayMesh Cereal()
    {
        var builder = new ModelBuilder();
        uint seed = 0x9E3779B9u;
        for (int row = 0; row < Rows; row++)
        {
            float z = ((row + 0.5f) / Rows) - 0.5f;
            for (int i = 0; i < PerRow; i++)
            {
                float x = ((i + 0.5f) / PerRow) - 0.5f + ((Next(ref seed) - 0.5f) * 0.08f);
                float height = 0.78f + (Next(ref seed) * 0.22f);
                float yaw = Next(ref seed) * Mathf.Pi;
                float lean = (Next(ref seed) - 0.5f) * 0.12f;
                float shade = 0.78f + (Next(ref seed) * 0.22f);
                var tint = new Color(shade, shade, shade);
                var side = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw)) * 0.05f;
                var facing = new Vector3(-Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
                var foot = new Vector3(x, 0f, z + ((Next(ref seed) - 0.5f) * 0.06f));
                Vector3 waist = foot + new Vector3(lean * 0.6f, height * 0.7f, 0f);
                Vector3 tip = foot + new Vector3(lean, height, 0f);

                // A narrow leaf: thin at the foot, full two thirds up, pointed at the top.
                Blade(builder, foot - (side * 0.25f), foot + (side * 0.25f), waist + side, waist - side, tip, facing, tint);
            }
        }

        return builder.ToMesh();
    }

    /// <summary>
    /// Leafy crops (cabbage, potato, beans, peppers): three rows of low
    /// rosettes of broad leaves. White, 1 unit tall at full size.
    /// </summary>
    public static ArrayMesh Leafy()
    {
        var builder = new ModelBuilder();
        uint seed = 0x51ED27u;
        for (int row = 0; row < Rows; row++)
        {
            float z = ((row + 0.5f) / Rows) - 0.5f;
            for (int i = 0; i < 4; i++)
            {
                var centre = new Vector3(((i + 0.5f) / 4f) - 0.5f + ((Next(ref seed) - 0.5f) * 0.05f), 0f, z);
                Rosette(builder, centre, 0.13f + (Next(ref seed) * 0.04f), 6, ref seed, Color.Color8(255, 255, 255));
            }
        }

        return builder.ToMesh();
    }

    /// <summary>
    /// Fruiting plants (squash, pumpkin, peppers): green leaves with fruit
    /// beside each plant, both coloured here. The instance tint stays near
    /// white for these, so the leaves stay green and the fruit keeps its colour.
    /// </summary>
    public static ArrayMesh Fruiting(Color fruit, Vector3 fruitSize, int plantsPerRow, float leafSize)
    {
        var builder = new ModelBuilder();
        uint seed = 0x6A09E6u;
        var leaves = new Color(0.40f, 0.60f, 0.28f);
        for (int row = 0; row < Rows; row++)
        {
            float z = ((row + 0.5f) / Rows) - 0.5f;
            for (int i = 0; i < plantsPerRow; i++)
            {
                var centre = new Vector3(((i + 0.5f) / plantsPerRow) - 0.5f + ((Next(ref seed) - 0.5f) * 0.1f), 0f, z);
                Rosette(builder, centre, leafSize, 5, ref seed, leaves);
                Vector3 at = centre + new Vector3(leafSize * 0.6f, fruitSize.Y * 0.7f, (Next(ref seed) - 0.5f) * 0.12f);
                builder.Part = 0f;
                builder.Blob(at, fruitSize, 4, 8, Surface.Plain, fruit, seed, 0.06f);
                builder.Part = 1f;
            }
        }

        return builder.ToMesh();
    }

    /// <summary>Broad leaves fanning out from a point, cupped upwards.</summary>
    private static void Rosette(ModelBuilder builder, Vector3 centre, float size, int leaves, ref uint seed, Color tint)
    {
        for (int leaf = 0; leaf < leaves; leaf++)
        {
            float angle = (leaf * Mathf.Tau / leaves) + (Next(ref seed) * 0.5f);
            var out_ = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            var side = new Vector3(-out_.Z, 0f, out_.X);
            float lift = 0.45f + (Next(ref seed) * 0.35f);
            Vector3 root = centre + new Vector3(0f, 0.05f, 0f);
            Vector3 mid = centre + (out_ * size * 0.6f) + new Vector3(0f, lift * size * 2.2f, 0f);
            Vector3 tip = centre + (out_ * size * 1.25f) + new Vector3(0f, lift * size * 1.4f, 0f);
            Color shade = tint * (0.82f + (Next(ref seed) * 0.18f));
            Vector3 up = Vector3.Up + (out_ * 0.4f);
            builder.Quad(root, mid + (side * size * 0.45f), tip, mid - (side * size * 0.45f), up, Surface.Plain, shade);
            builder.Quad(root, mid + (side * size * 0.45f), tip, mid - (side * size * 0.45f), -up, Surface.Plain, shade * 0.75f);
        }
    }

    private static void Blade(ModelBuilder builder, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 tip, Vector3 facing, Color tint)
    {
        Color dark = tint * 0.8f;
        builder.Quad(a, b, c, d, facing, Surface.Plain, dark);
        builder.Quad(a, b, c, d, -facing, Surface.Plain, dark);
        builder.Triangle(d, c, tip, facing, Surface.Plain, tint);
        builder.Triangle(d, c, tip, -facing, Surface.Plain, tint);
    }

    private static float Next(ref uint seed)
    {
        seed ^= seed << 13;
        seed ^= seed >> 17;
        seed ^= seed << 5;
        return (seed & 0xFFFFFF) / (float)0x1000000;
    }
}

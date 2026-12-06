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

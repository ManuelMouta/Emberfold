using System.Runtime.CompilerServices;

namespace Banished2.Sim.Core;

/// <summary>
/// Seeded 2D gradient noise (Perlin style) with fractal helpers.
/// Pure functions of (x, y, seed): no tables, no state, thread-safe.
/// </summary>
public readonly struct Noise2D(uint seed)
{
    private const float Diagonal = 0.70710678f;

    private readonly uint _seed = seed;

    /// <summary>Single octave, approximately in [-1, 1].</summary>
    public float Sample(float x, float y)
    {
        int x0 = FastFloor(x);
        int y0 = FastFloor(y);
        float fx = x - x0;
        float fy = y - y0;

        float u = Fade(fx);
        float v = Fade(fy);

        float n00 = Gradient(x0, y0, fx, fy);
        float n10 = Gradient(x0 + 1, y0, fx - 1f, fy);
        float n01 = Gradient(x0, y0 + 1, fx, fy - 1f);
        float n11 = Gradient(x0 + 1, y0 + 1, fx - 1f, fy - 1f);

        float nx0 = n00 + (u * (n10 - n00));
        float nx1 = n01 + (u * (n11 - n01));
        return (nx0 + (v * (nx1 - nx0))) * 1.41421356f;
    }

    /// <summary>Fractal Brownian motion, normalised to approximately [-1, 1].</summary>
    public float Fbm(float x, float y, int octaves, float lacunarity = 2f, float gain = 0.5f)
    {
        float sum = 0f;
        float amplitude = 1f;
        float total = 0f;
        for (int i = 0; i < octaves; i++)
        {
            sum += Sample(x, y) * amplitude;
            total += amplitude;
            amplitude *= gain;
            x = (x * lacunarity) + 31.7f;
            y = (y * lacunarity) + 17.3f;
        }

        return sum / total;
    }

    /// <summary>Ridged fractal noise in [0, 1]: sharp crests, useful for mountain ranges.</summary>
    public float Ridged(float x, float y, int octaves, float lacunarity = 2f, float gain = 0.5f)
    {
        float sum = 0f;
        float amplitude = 1f;
        float total = 0f;
        for (int i = 0; i < octaves; i++)
        {
            float ridge = 1f - MathF.Abs(Sample(x, y));
            sum += ridge * ridge * amplitude;
            total += amplitude;
            amplitude *= gain;
            x = (x * lacunarity) + 13.1f;
            y = (y * lacunarity) + 47.9f;
        }

        return sum / total;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private float Gradient(int ix, int iy, float dx, float dy)
    {
        return (Hashing.Cell(ix, iy, _seed) & 7u) switch
        {
            0 => dx,
            1 => -dx,
            2 => dy,
            3 => -dy,
            4 => (dx + dy) * Diagonal,
            5 => (dx - dy) * Diagonal,
            6 => (-dx + dy) * Diagonal,
            _ => (-dx - dy) * Diagonal,
        };
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float Fade(float t) => t * t * t * ((t * ((t * 6f) - 15f)) + 10f);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int FastFloor(float value)
    {
        int truncated = (int)value;
        return value < truncated ? truncated - 1 : truncated;
    }
}

/// <summary>Small math helpers shared by generation code.</summary>
public static class MathUtil
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float SmoothStep(float edge0, float edge1, float value)
    {
        float t = Math.Clamp((value - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - (2f * t));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Lerp(float a, float b, float t) => a + ((b - a) * t);
}

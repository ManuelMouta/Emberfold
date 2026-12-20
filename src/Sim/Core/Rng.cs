namespace Emberfold.Sim.Core;

/// <summary>
/// Identifies an independent random stream. Every system owns one stream so
/// that adding random calls to one system never changes the results of another.
/// Values are part of the save format: never renumber, only append.
/// </summary>
public enum RngStream : ulong
{
    MapGen = 1,
    Climate = 2,
    Ecology = 3,
    Agents = 4,
    Jobs = 5,
    Animals = 6,
    Population = 7,
    Mood = 8,
    Health = 9,
    Trade = 10,
    Nomads = 11,
    Disasters = 12,
    Tornado = 13,
    Blight = 14,
    SkillTree = 15,
    Emigration = 16,
}

/// <summary>
/// Deterministic PCG32 (XSH-RR) generator. This is the only source of
/// randomness allowed inside the simulation; <see cref="System.Random"/> and
/// wall-clock time are forbidden because they break reproducibility.
/// </summary>
/// <remarks>
/// It is a mutable struct: keep it in a field and never copy it by value
/// (pass with <c>ref</c>), otherwise two copies will produce the same numbers.
/// </remarks>
public struct Rng
{
    private const ulong Multiplier = 6364136223846793005UL;

    private ulong _state;
    private ulong _increment;

    public Rng(ulong seed, ulong stream = 0)
    {
        _state = 0;
        _increment = (stream << 1) | 1UL;
        NextUInt();
        _state = unchecked(_state + seed);
        NextUInt();
    }

    /// <summary>Creates the generator of a given system for a given world seed.</summary>
    public static Rng ForStream(ulong worldSeed, RngStream stream) =>
        new(Hashing.SplitMix64(worldSeed ^ ((ulong)stream * 0x9E3779B97F4A7C15UL)), (ulong)stream);

    public uint NextUInt()
    {
        ulong old = _state;
        _state = unchecked((old * Multiplier) + _increment);
        uint xorShifted = (uint)(((old >> 18) ^ old) >> 27);
        int rotation = (int)(old >> 59);
        return (xorShifted >> rotation) | (xorShifted << (-rotation & 31));
    }

    /// <summary>Uniform integer in [0, exclusiveMax). Uses multiply-shift (bias below 2^-32 * max).</summary>
    public int NextInt(int exclusiveMax)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(exclusiveMax);
        return (int)(((ulong)NextUInt() * (ulong)exclusiveMax) >> 32);
    }

    /// <summary>Uniform integer in [min, exclusiveMax).</summary>
    public int NextInt(int min, int exclusiveMax) => min + NextInt(exclusiveMax - min);

    /// <summary>Uniform float in [0, 1) with 24 bits of precision.</summary>
    public float NextFloat() => (NextUInt() >> 8) * (1f / 16777216f);

    /// <summary>Uniform float in [min, max).</summary>
    public float NextFloat(float min, float max) => min + ((max - min) * NextFloat());

    /// <summary>Returns true with the given probability (0..1).</summary>
    public bool Chance(float probability) => NextFloat() < probability;

    /// <summary>Approximately normal value (mean 0, standard deviation 1) from the sum of 4 uniforms.</summary>
    public float NextGaussian()
    {
        float sum = NextFloat() + NextFloat() + NextFloat() + NextFloat();
        return (sum - 2f) * 1.7320508f;
    }

    internal readonly void Write(BinaryWriter writer)
    {
        writer.Write(_state);
        writer.Write(_increment);
    }

    internal static Rng Read(BinaryReader reader) =>
        new() { _state = reader.ReadUInt64(), _increment = reader.ReadUInt64() };

    internal readonly void AddTo(ref StateHasher hasher)
    {
        hasher.Add(_state);
        hasher.Add(_increment);
    }
}

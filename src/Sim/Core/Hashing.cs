using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Emberfold.Sim.Core;

/// <summary>Stateless hash functions used for seeding and per-cell pseudo-randomness.</summary>
public static class Hashing
{
    public static ulong SplitMix64(ulong value)
    {
        unchecked
        {
            value += 0x9E3779B97F4A7C15UL;
            value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
            value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
            return value ^ (value >> 31);
        }
    }

    /// <summary>
    /// Hash of a cell coordinate. Stable across runs, so rendering can derive
    /// per-cell variation (rotation, scale, tint) without storing it.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint Cell(int x, int y, uint seed)
    {
        unchecked
        {
            uint h = seed ^ 0x9E3779B9u;
            h ^= (uint)x * 0x85EBCA6Bu;
            h = (h << 13) | (h >> 19);
            h ^= (uint)y * 0xC2B2AE35u;
            h ^= h >> 16;
            h *= 0x85EBCA6Bu;
            h ^= h >> 13;
            h *= 0xC2B2AE35u;
            h ^= h >> 16;
            return h;
        }
    }

    /// <summary>Per-cell value in [0, 1).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Cell01(int x, int y, uint seed) => (Cell(x, y, seed) >> 8) * (1f / 16777216f);
}

/// <summary>
/// Incremental 64-bit hash of simulation state. Used by determinism tests and
/// to verify save files. Not cryptographic.
/// </summary>
public struct StateHasher
{
    private const ulong Prime = 0x100000001B3UL;

    private ulong _hash;

    public static StateHasher Create() => new() { _hash = 0xCBF29CE484222325UL };

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Add(ulong value)
    {
        unchecked
        {
            _hash = (_hash ^ value) * Prime;
            _hash ^= _hash >> 29;
        }
    }

    public void Add(long value) => Add(unchecked((ulong)value));

    public void Add(int value) => Add(unchecked((ulong)value));

    public void Add(float value) => Add(BitConverter.SingleToUInt32Bits(value));

    public void Add<T>(ReadOnlySpan<T> data)
        where T : unmanaged
    {
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(data);
        ReadOnlySpan<ulong> words = MemoryMarshal.Cast<byte, ulong>(bytes);
        foreach (ulong word in words)
        {
            Add(word);
        }

        ReadOnlySpan<byte> tail = bytes[(words.Length * sizeof(ulong))..];
        foreach (byte b in tail)
        {
            Add(b);
        }

        Add((ulong)bytes.Length);
    }

    public readonly ulong Value => Hashing.SplitMix64(_hash);
}

using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Banished2.Sim.Diagnostics;

/// <summary>Systems whose cost is measured each tick.</summary>
public enum SimSystem
{
    Commands = 0,
    Climate = 1,
    Ecology = 2,
    Villagers = 3,
}

/// <summary>
/// Time spent in each system, for the debug panel and benchmarks.
/// </summary>
/// <remarks>
/// This is the one place where the simulation reads the computer's clock.
/// It is diagnostic only: the values never feed back into the game, the state
/// hash or save files, so they cannot break determinism.
/// </remarks>
public sealed class SimTimings
{
    public const int SystemCount = 4;

    private const double SmoothingFactor = 0.02;

    private readonly double[] _averageUs = new double[SystemCount];
    private readonly double[] _peakUs = new double[SystemCount];
    private double _tickAverageUs;
    private double _tickPeakUs;

    public double AverageUs(SimSystem system) => _averageUs[(int)system];

    /// <summary>Highest value since the last <see cref="ResetPeaks"/>.</summary>
    public double PeakUs(SimSystem system) => _peakUs[(int)system];

    public double TickAverageUs => _tickAverageUs;

    public double TickPeakUs => _tickPeakUs;

    public void ResetPeaks()
    {
        Array.Clear(_peakUs);
        _tickPeakUs = 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static long Now() => Stopwatch.GetTimestamp();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Record(SimSystem system, long startTimestamp)
    {
        double us = Stopwatch.GetElapsedTime(startTimestamp).TotalMicroseconds;
        int index = (int)system;
        _averageUs[index] += (us - _averageUs[index]) * SmoothingFactor;
        if (us > _peakUs[index])
        {
            _peakUs[index] = us;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void RecordTick(long startTimestamp)
    {
        double us = Stopwatch.GetElapsedTime(startTimestamp).TotalMicroseconds;
        _tickAverageUs += (us - _tickAverageUs) * SmoothingFactor;
        if (us > _tickPeakUs)
        {
            _tickPeakUs = us;
        }
    }
}

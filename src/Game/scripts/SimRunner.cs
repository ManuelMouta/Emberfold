using System.Diagnostics;
using Emberfold.Sim;

namespace Emberfold.Game;

/// <summary>
/// Drives the fixed-step simulation from a variable frame rate. Real time is
/// accumulated and converted into whole ticks; rendering never changes how
/// the game evolves, only how often it is drawn.
/// </summary>
public sealed class SimRunner(Simulation simulation)
{
    /// <summary>Speed multipliers offered to the player (task 21.5: three levels). Index 0 is pause.</summary>
    public static readonly int[] Speeds = [0, 1, 3, 10];

    /// <summary>If ticking takes longer than this in one frame, the game slows down instead of freezing.</summary>
    private const double FrameBudgetMs = 8.0;

    private double _accumulator;
    private int _speedIndex = 1;
    private int _speedBeforePause = 1;

    public int Speed => Speeds[_speedIndex];

    public bool Paused => _speedIndex == 0;

    public int SpeedIndex => _speedIndex;

    /// <summary>
    /// How far the display is between the last tick and the next one (0..1).
    /// Moving things are drawn at previous + (current - previous) * Alpha,
    /// so motion is smooth at any frame rate and any game speed.
    /// </summary>
    public float Alpha => (float)Math.Clamp(_accumulator, 0.0, 1.0);

    /// <summary>Time spent simulating during the last frame, in milliseconds.</summary>
    public double LastFrameSimMs { get; private set; }

    public int LastFrameTicks { get; private set; }

    /// <summary>True when the last frame could not run all the ticks the chosen speed asked for.</summary>
    public bool Throttled { get; private set; }

    public void SetSpeedIndex(int index)
    {
        _speedIndex = Math.Clamp(index, 0, Speeds.Length - 1);
        if (_speedIndex != 0)
        {
            _speedBeforePause = _speedIndex;
        }
    }

    public void TogglePause() => SetSpeedIndex(Paused ? _speedBeforePause : 0);

    public void Advance(double deltaSeconds)
    {
        LastFrameTicks = 0;
        LastFrameSimMs = 0;
        Throttled = false;
        if (Paused)
        {
            // Orders still take effect (as in the original). Keep the fraction:
            // villagers stay exactly where they were drawn.
            simulation.ApplyCommands();
            return;
        }

        _accumulator += deltaSeconds * Speed * simulation.Clock.TicksPerSecond;
        if (_accumulator < 1.0)
        {
            return;
        }

        long start = Stopwatch.GetTimestamp();
        while (_accumulator >= 1.0)
        {
            simulation.Tick();
            _accumulator -= 1.0;
            LastFrameTicks++;

            if ((LastFrameTicks & 3) == 0 && Stopwatch.GetElapsedTime(start).TotalMilliseconds > FrameBudgetMs)
            {
                // Over budget: drop the backlog so we never enter a spiral of death.
                _accumulator = 0;
                Throttled = true;
                break;
            }
        }

        LastFrameSimMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }
}

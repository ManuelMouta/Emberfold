using Banished2.Sim.Data;

namespace Banished2.Sim.Time;

public enum Season : byte
{
    Spring = 0,
    Summer = 1,
    Autumn = 2,
    Winter = 3,
}

/// <summary>
/// The game calendar, derived entirely from the tick counter. A year has
/// 12 months of equal length and starts in early spring, like the original.
/// </summary>
public sealed class SimClock(TimeConfig config)
{
    public const int MonthsPerYear = 12;

    private readonly int _ticksPerDay = config.TicksPerDay;
    private readonly int _daysPerMonth = config.DaysPerMonth;
    private readonly int _ticksPerMonth = config.TicksPerMonth;
    private readonly int _ticksPerYear = config.TicksPerYear;

    /// <summary>Number of simulation steps since the game started.</summary>
    public long Tick { get; internal set; }

    public int TicksPerSecond { get; } = config.TicksPerSecond;

    public int TicksPerYear => _ticksPerYear;

    public int DaysPerMonth => _daysPerMonth;

    /// <summary>Year number, starting at 1.</summary>
    public int Year => (int)(Tick / _ticksPerYear) + 1;

    /// <summary>Month of the year, 0..11. Month 0 is early spring.</summary>
    public int Month => (int)(Tick % _ticksPerYear / _ticksPerMonth);

    /// <summary>Day of the month, 0-based.</summary>
    public int DayOfMonth => (int)(Tick % _ticksPerMonth / _ticksPerDay);

    public int DayOfYear => (int)(Tick % _ticksPerYear / _ticksPerDay);

    public Season Season => (Season)(Month / 3);

    /// <summary>Position in the year, 0 (start of spring) to 1.</summary>
    public float YearProgress => (float)(Tick % _ticksPerYear) / _ticksPerYear;

    public bool IsStartOfDay => Tick % _ticksPerDay == 0;

    public bool IsStartOfMonth => Tick % _ticksPerMonth == 0;

    public bool IsStartOfYear => Tick % _ticksPerYear == 0;

    internal void Advance() => Tick++;
}

using Banished2.Sim.Core;
using Banished2.Sim.Data;
using Banished2.Sim.Time;

namespace Banished2.Sim.Climate;

public enum WinterSeverity : byte
{
    Mild = 0,
    Normal = 1,
    Harsh = 2,
}

public enum SummerKind : byte
{
    Normal = 0,
    Dry = 1,
    Wet = 2,
}

/// <summary>
/// Weather. Runs once per game day. Every year gets a "personality" (how hard
/// the winter and how dry the summer will be), and the daily temperature
/// follows the monthly mean plus an anomaly that persists for several days,
/// which produces cold snaps and warm spells rather than day-to-day noise.
/// </summary>
public sealed class ClimateSystem
{
    private const float AnomalyPersistence = 0.8f;
    private const float SnowfallChance = 0.30f;
    private const float SnowfallAmount = 0.10f;
    private const float SnowMeltPerDegree = 0.02f;
    private const float DrySummerOffsetC = 2f;
    private const float WetSummerOffsetC = -1.5f;

    // How strongly the winter personality applies in each month (0 = early spring).
    private static readonly float[] WinterWeight = [0.5f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0.5f, 1f, 1f, 1f];

    private readonly ClimateDef _definition;
    private Rng _rng;
    private float _anomaly;

    public ClimateSystem(ClimateDef definition, ulong worldSeed)
    {
        _definition = definition;
        _rng = Rng.ForStream(worldSeed, RngStream.Climate);
    }

    /// <summary>Outdoor temperature today, in Celsius.</summary>
    public float TemperatureC { get; private set; }

    /// <summary>Snow on the ground, 0 (none) to 1 (deep).</summary>
    public float SnowDepth { get; internal set; }

    public WinterSeverity Winter { get; private set; } = WinterSeverity.Normal;

    public SummerKind Summer { get; private set; } = SummerKind.Normal;

    /// <summary>Rolls the personality of the year that is starting.</summary>
    public void StartYear()
    {
        float winterRoll = _rng.NextFloat();
        Winter = winterRoll < _definition.HarshWinterChance
            ? WinterSeverity.Harsh
            : winterRoll < _definition.HarshWinterChance + _definition.MildWinterChance
                ? WinterSeverity.Mild
                : WinterSeverity.Normal;

        float summerRoll = _rng.NextFloat();
        Summer = summerRoll < _definition.DrySummerChance
            ? SummerKind.Dry
            : summerRoll < _definition.DrySummerChance + _definition.WetSummerChance
                ? SummerKind.Wet
                : SummerKind.Normal;
    }

    public void UpdateDay(SimClock clock)
    {
        int month = clock.Month;
        _anomaly = (_anomaly * AnomalyPersistence)
            + (_rng.NextGaussian() * _definition.DailyDeviationC * (1f - AnomalyPersistence) * 2f);

        TemperatureC = SeasonalMean(month, clock.DayOfMonth, clock.DaysPerMonth) + YearOffset(month) + _anomaly;

        if (TemperatureC <= 0f)
        {
            if (_rng.Chance(SnowfallChance))
            {
                SnowDepth = MathF.Min(1f, SnowDepth + SnowfallAmount);
            }
        }
        else
        {
            SnowDepth = MathF.Max(0f, SnowDepth - (TemperatureC * SnowMeltPerDegree));
        }
    }

    /// <summary>Monthly means are mid-month values; days in between are interpolated.</summary>
    private float SeasonalMean(int month, int dayOfMonth, int daysPerMonth)
    {
        float[] means = _definition.MonthlyMeanC;
        float position = (dayOfMonth + 0.5f) / daysPerMonth;
        if (position < 0.5f)
        {
            int previous = (month + SimClock.MonthsPerYear - 1) % SimClock.MonthsPerYear;
            return MathUtil.Lerp(means[previous], means[month], position + 0.5f);
        }

        int next = (month + 1) % SimClock.MonthsPerYear;
        return MathUtil.Lerp(means[month], means[next], position - 0.5f);
    }

    private float YearOffset(int month)
    {
        float winterOffset = Winter switch
        {
            WinterSeverity.Harsh => _definition.HarshWinterOffsetC,
            WinterSeverity.Mild => _definition.MildWinterOffsetC,
            _ => 0f,
        };

        float summerOffset = month is >= 3 and <= 5
            ? Summer switch
            {
                SummerKind.Dry => DrySummerOffsetC,
                SummerKind.Wet => WetSummerOffsetC,
                _ => 0f,
            }
            : 0f;

        return (winterOffset * WinterWeight[month]) + summerOffset;
    }

    internal void Write(BinaryWriter writer)
    {
        _rng.Write(writer);
        writer.Write(_anomaly);
        writer.Write(TemperatureC);
        writer.Write(SnowDepth);
        writer.Write((byte)Winter);
        writer.Write((byte)Summer);
    }

    internal void Read(BinaryReader reader)
    {
        _rng = Rng.Read(reader);
        _anomaly = reader.ReadSingle();
        TemperatureC = reader.ReadSingle();
        SnowDepth = reader.ReadSingle();
        Winter = (WinterSeverity)reader.ReadByte();
        Summer = (SummerKind)reader.ReadByte();
    }

    internal void AddTo(ref StateHasher hasher)
    {
        _rng.AddTo(ref hasher);
        hasher.Add(_anomaly);
        hasher.Add(TemperatureC);
        hasher.Add(SnowDepth);
        hasher.Add((int)Winter);
        hasher.Add((int)Summer);
    }
}

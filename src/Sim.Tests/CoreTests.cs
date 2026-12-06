using Banished2.Sim.Core;
using Banished2.Sim.Data;
using Banished2.Sim.Time;

namespace Banished2.Sim.Tests;

public class RngTests
{
    [Fact]
    public void SameSeedGivesSameSequence()
    {
        var a = new Rng(42);
        var b = new Rng(42);
        for (int i = 0; i < 1000; i++)
        {
            Assert.Equal(a.NextUInt(), b.NextUInt());
        }
    }

    [Fact]
    public void StreamsOfTheSameWorldAreIndependent()
    {
        Rng climate = Rng.ForStream(7, RngStream.Climate);
        Rng ecology = Rng.ForStream(7, RngStream.Ecology);
        int equal = 0;
        for (int i = 0; i < 100; i++)
        {
            equal += climate.NextUInt() == ecology.NextUInt() ? 1 : 0;
        }

        Assert.True(equal < 3);
    }

    [Fact]
    public void ValuesStayInRangeAndAreRoughlyUniform()
    {
        var rng = new Rng(1);
        int[] buckets = new int[10];
        const int Samples = 100_000;
        for (int i = 0; i < Samples; i++)
        {
            float f = rng.NextFloat();
            Assert.InRange(f, 0f, 0.99999994f);
            int n = rng.NextInt(3, 13);
            Assert.InRange(n, 3, 12);
            buckets[n - 3]++;
        }

        Assert.All(buckets, count => Assert.InRange(count, Samples / 10 * 0.9, Samples / 10 * 1.1));
    }
}

public class StateHasherTests
{
    [Fact]
    public void DetectsASingleChangedByte()
    {
        byte[] data = new byte[1001];
        StateHasher first = StateHasher.Create();
        first.Add<byte>(data);

        data[1000] = 1;
        StateHasher second = StateHasher.Create();
        second.Add<byte>(data);

        Assert.NotEqual(first.Value, second.Value);
    }
}

public class SimClockTests
{
    [Fact]
    public void CalendarFollowsTheTickCounter()
    {
        var config = new TimeConfig { TicksPerSecond = 10, TicksPerDay = 100, DaysPerMonth = 30 };
        var clock = new SimClock(config);

        Assert.Equal(1, clock.Year);
        Assert.Equal(0, clock.Month);
        Assert.Equal(Season.Spring, clock.Season);
        Assert.True(clock.IsStartOfYear);

        clock.Tick = (config.TicksPerMonth * 4) + (config.TicksPerDay * 7) + 3;
        Assert.Equal(4, clock.Month);
        Assert.Equal(7, clock.DayOfMonth);
        Assert.Equal(Season.Summer, clock.Season);
        Assert.False(clock.IsStartOfDay);

        clock.Tick = config.TicksPerYear * 2L;
        Assert.Equal(3, clock.Year);
        Assert.Equal(0, clock.Month);
        Assert.True(clock.IsStartOfYear);

        clock.Tick = (config.TicksPerYear * 2L) - 1;
        Assert.Equal(2, clock.Year);
        Assert.Equal(11, clock.Month);
        Assert.Equal(Season.Winter, clock.Season);
    }
}

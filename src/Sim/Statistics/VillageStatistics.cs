using Banished2.Sim.Buildings;
using Banished2.Sim.Core;
using Banished2.Sim.Data;

namespace Banished2.Sim.Statistics;

/// <summary>What the village history records, one value per month.</summary>
public enum StatSeries
{
    Population = 0,
    Food = 1,
    Firewood = 2,
    Tools = 3,

    /// <summary>Average happiness, 0 to 100 (Phase 10).</summary>
    Happiness = 4,

    /// <summary>Average health, in percent of full health (Phase 10).</summary>
    Health = 5,
}

/// <summary>
/// The village's history for the statistics charts (task 7.1): at the start of
/// every month, the population and the food, firewood and tools held anywhere
/// in the village, and (Phase 10) average happiness and health. Kept in the
/// simulation so it survives saving and loading.
/// </summary>
/// <remarks>
/// A fixed-size ring of samples: after <see cref="Capacity"/> months the oldest
/// is dropped. Sampling is once a month and costs one pass over the buildings.
/// </remarks>
public sealed class VillageStatistics
{
    /// <summary>One hundred years of months.</summary>
    public const int Capacity = 1200;

    public const int SeriesCount = 6;

    private readonly int[][] _values = new int[SeriesCount][];
    private int _first;

    public VillageStatistics()
    {
        for (int series = 0; series < SeriesCount; series++)
        {
            _values[series] = new int[Capacity];
        }
    }

    /// <summary>Samples recorded (at most <see cref="Capacity"/>).</summary>
    public int Count { get; private set; }

    /// <summary>Game month (years × 12 + month) of the oldest sample kept.</summary>
    public int FirstMonth { get; private set; }

    /// <summary>The <paramref name="index"/>-th kept sample of a series, oldest first.</summary>
    public int Value(StatSeries series, int index) => _values[(int)series][(_first + index) % Capacity];

    /// <summary>Largest value of a series over the kept samples (0 when empty).</summary>
    public int Max(StatSeries series)
    {
        int max = 0;
        for (int i = 0; i < Count; i++)
        {
            max = Math.Max(max, Value(series, i));
        }

        return max;
    }

    internal void Record(int gameMonth, Villagers.VillagerStore villagers, int maxHealth, BuildingStore buildings)
    {
        int population = villagers.Slots.Count;
        long happiness = 0;
        long health = 0;
        for (int slot = 0; slot < villagers.Slots.HighWater; slot++)
        {
            if (villagers.Slots.IsAlive(slot))
            {
                happiness += villagers.Happiness[slot];
                health += villagers.Health[slot];
            }
        }

        Record(
            gameMonth,
            population,
            population == 0 ? 0 : (int)(happiness / population),
            population == 0 ? 0 : (int)(health * 100 / ((long)population * Math.Max(1, maxHealth))),
            buildings);
    }

    internal void Record(int gameMonth, int population, int happiness, int healthPercent, BuildingStore buildings)
    {

        int food = 0;
        int firewood = 0;
        int tools = 0;
        for (int slot = 0; slot < buildings.Slots.HighWater; slot++)
        {
            if (buildings.Slots.IsAlive(slot) && buildings.IsComplete(slot))
            {
                food += buildings.AmountOfCategory(slot, ResourceCategory.Food);
                firewood += buildings.AmountOfCategory(slot, ResourceCategory.Fuel);
                tools += buildings.AmountOfCategory(slot, ResourceCategory.Tool);
            }
        }

        if (Count == 0)
        {
            FirstMonth = gameMonth;
        }

        int at;
        if (Count < Capacity)
        {
            at = (_first + Count) % Capacity;
            Count++;
        }
        else
        {
            at = _first;
            _first = (_first + 1) % Capacity;
            FirstMonth++;
        }

        _values[(int)StatSeries.Population][at] = population;
        _values[(int)StatSeries.Food][at] = food;
        _values[(int)StatSeries.Firewood][at] = firewood;
        _values[(int)StatSeries.Tools][at] = tools;
        _values[(int)StatSeries.Happiness][at] = happiness;
        _values[(int)StatSeries.Health][at] = healthPercent;
    }

    internal void Write(BinaryWriter writer)
    {
        writer.Write(Count);
        writer.Write(FirstMonth);
        for (int series = 0; series < SeriesCount; series++)
        {
            for (int i = 0; i < Count; i++)
            {
                writer.Write(Value((StatSeries)series, i));
            }
        }
    }

    internal void Read(BinaryReader reader)
    {
        int count = reader.ReadInt32();
        if (count < 0 || count > Capacity)
        {
            throw new InvalidDataException("Bad statistics length.");
        }

        Count = count;
        FirstMonth = reader.ReadInt32();
        _first = 0;
        int saved = SaveFormat.Version >= 21 ? SeriesCount : 4; // happiness and health from version 21
        for (int series = 0; series < SeriesCount; series++)
        {
            for (int i = 0; i < count; i++)
            {
                _values[series][i] = series < saved ? reader.ReadInt32() : 0;
            }
        }
    }

    internal void AddTo(ref StateHasher hasher)
    {
        hasher.Add(Count);
        hasher.Add(FirstMonth);
        for (int series = 0; series < SeriesCount; series++)
        {
            for (int i = 0; i < Count; i++)
            {
                hasher.Add(Value((StatSeries)series, i));
            }
        }
    }
}

using Emberfold.Sim.Buildings;
using Emberfold.Sim.Core;
using Emberfold.Sim.Data;

namespace Emberfold.Sim.Statistics;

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

    /// <summary>Villagers of working age and older, not at school (task 12.2).</summary>
    Adults = 6,

    /// <summary>Pupils with a place at school.</summary>
    Students = 7,

    /// <summary>Children below working age.</summary>
    Children = 8,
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

    public const int SeriesCount = 9;

    private readonly int[][] _values = new int[SeriesCount][];
    private int _first;

    /// <summary>The village's stock of every resource, per sample (task 12.2): [resource][sample].</summary>
    private int[][] _stock = [];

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

    /// <summary>Resources in the inventory history (the count when the first month was recorded).</summary>
    public int StockKinds => _stock.Length;

    /// <summary>The <paramref name="index"/>-th kept sample of the village's stock of a resource, oldest first.</summary>
    public int Stock(int resource, int index) => resource < _stock.Length ? _stock[resource][(_first + index) % Capacity] : 0;

    /// <summary>Largest stock of a resource over the kept samples.</summary>
    public int MaxStock(int resource)
    {
        int max = 0;
        for (int i = 0; i < Count; i++)
        {
            max = Math.Max(max, Stock(resource, i));
        }

        return max;
    }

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

    /// <summary>
    /// The people by stage and the stock of every resource in the village (task
    /// 12.2), for the sample just recorded by <see cref="Record(int, Villagers.VillagerStore, int, BuildingStore)"/>.
    /// </summary>
    internal void RecordDetails(int adults, int students, int children, BuildingStore buildings, int resourceCount)
    {
        if (Count == 0)
        {
            return;
        }

        int at = (_first + Count - 1) % Capacity;
        _values[(int)StatSeries.Adults][at] = adults;
        _values[(int)StatSeries.Students][at] = students;
        _values[(int)StatSeries.Children][at] = children;
        if (_stock.Length != resourceCount)
        {
            _stock = new int[resourceCount][];
            for (int r = 0; r < resourceCount; r++)
            {
                _stock[r] = new int[Capacity];
            }
        }

        for (int r = 0; r < resourceCount; r++)
        {
            _stock[r][at] = 0;
        }

        for (int slot = 0; slot < buildings.Slots.HighWater; slot++)
        {
            if (buildings.Slots.IsAlive(slot) && buildings.IsComplete(slot))
            {
                for (int r = 0; r < resourceCount; r++)
                {
                    _stock[r][at] += buildings.AmountOf(slot, r);
                }
            }
        }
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

        writer.Write(_stock.Length);
        for (int r = 0; r < _stock.Length; r++)
        {
            for (int i = 0; i < Count; i++)
            {
                writer.Write(Stock(r, i));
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
        // Happiness and health from version 21; people by stage and the inventory from 25.
        int saved = SaveFormat.Version >= 25 ? SeriesCount : SaveFormat.Version >= 21 ? 6 : 4;
        for (int series = 0; series < SeriesCount; series++)
        {
            for (int i = 0; i < count; i++)
            {
                _values[series][i] = series < saved ? reader.ReadInt32() : 0;
            }
        }

        int kinds = SaveFormat.Version >= 25 ? reader.ReadInt32() : 0;
        if (kinds < 0 || kinds > 4096)
        {
            throw new InvalidDataException("Bad inventory history.");
        }

        _stock = new int[kinds][];
        for (int r = 0; r < kinds; r++)
        {
            _stock[r] = new int[Capacity];
            for (int i = 0; i < count; i++)
            {
                _stock[r][i] = reader.ReadInt32();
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

        hasher.Add(_stock.Length);
        for (int r = 0; r < _stock.Length; r++)
        {
            for (int i = 0; i < Count; i++)
            {
                hasher.Add(Stock(r, i));
            }
        }
    }
}

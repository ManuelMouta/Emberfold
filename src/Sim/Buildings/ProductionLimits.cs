using Emberfold.Sim.Core;
using Emberfold.Sim.Data;

namespace Emberfold.Sim.Buildings;

/// <summary>
/// The player's production limits (task 21.1), as in the original: one per
/// category of goods. While the stores hold that much, the workplaces that make
/// those goods stop making them and their workers lend a hand elsewhere.
/// </summary>
/// <remarks>
/// Saved state: the limits, in data order. 0 means no limit, which is how a game
/// starts. Only stored goods count; the trading post's are kept for barter and
/// do not. Fields, orchards and pastures are never stopped: a ripe crop or a
/// grown animal would be lost.
/// </remarks>
public sealed class ProductionLimits
{
    public const int Most = 1_000_000;

    private readonly GameData _data;
    private readonly BuildingStore _buildings;
    private readonly int[] _limits;
    private readonly int[] _groupOf;

    // Stored amounts counted once per tick: a decision must not walk every building.
    private readonly int[] _stored;
    private bool _counted;

    public ProductionLimits(GameData data, BuildingStore buildings)
    {
        _data = data;
        _buildings = buildings;
        LimitDef[] groups = data.Config.Limits;
        _limits = new int[groups.Length];
        _stored = new int[groups.Length];
        _groupOf = new int[data.Resources.Count];
        for (int r = 0; r < _groupOf.Length; r++)
        {
            _groupOf[r] = -1;
            for (int g = 0; g < groups.Length && _groupOf[r] < 0; g++)
            {
                if (groups[g].Covers(data.Resources[r]))
                {
                    _groupOf[r] = g;
                }
            }
        }
    }

    public int Count => _limits.Length;

    /// <summary>The limit of a group; 0 when there is none.</summary>
    public int LimitOf(int group) => _limits[group];

    internal void Set(int group, int limit)
    {
        _limits[group] = Math.Clamp(limit, 0, Most);
        _counted = false;
    }

    /// <summary>What the stores hold of a group, counted now (for the interface).</summary>
    public int StoredOf(int group)
    {
        int total = 0;
        for (int slot = 0; slot < _buildings.Slots.HighWater; slot++)
        {
            if (!Counts(slot))
            {
                continue;
            }

            for (int r = 0; r < _groupOf.Length; r++)
            {
                total += _groupOf[r] == group ? _buildings.AmountOf(slot, r) : 0;
            }
        }

        return total;
    }

    /// <summary>Whether a resource's limit is reached, counted now (for the interface).</summary>
    public bool IsReached(int resource)
    {
        int group = _groupOf[resource];
        return group >= 0 && _limits[group] > 0 && StoredOf(group) >= _limits[group];
    }

    /// <summary>Forgets the counted amounts; the next question counts again.</summary>
    internal void BeginTick() => _counted = false;

    /// <summary>
    /// <see cref="IsReached"/> for the villagers' decisions, from amounts counted
    /// once a tick. The interface must not call it: when the count is made is part
    /// of the simulation.
    /// </summary>
    internal bool ReachedThisTick(int resource)
    {
        int group = _groupOf[resource];
        if (group < 0 || _limits[group] == 0)
        {
            return false;
        }

        if (!_counted)
        {
            CountStores();
        }

        return _stored[group] >= _limits[group];
    }

    private void CountStores()
    {
        _counted = true;
        Array.Clear(_stored);
        for (int slot = 0; slot < _buildings.Slots.HighWater; slot++)
        {
            if (!Counts(slot))
            {
                continue;
            }

            for (int r = 0; r < _groupOf.Length; r++)
            {
                if (_groupOf[r] >= 0)
                {
                    _stored[_groupOf[r]] += _buildings.AmountOf(slot, r);
                }
            }
        }
    }

    private bool Counts(int slot) =>
        _buildings.Slots.IsAlive(slot) && _buildings.IsComplete(slot) && _buildings.DefOf(slot) is { IsStorage: true, IsTradingPost: false };

    internal void Write(BinaryWriter writer)
    {
        writer.Write(_limits.Length);
        foreach (int limit in _limits)
        {
            writer.Write(limit);
        }
    }

    internal void Read(BinaryReader reader)
    {
        int count = reader.ReadInt32();
        for (int i = 0; i < count; i++)
        {
            int limit = reader.ReadInt32();
            if (i < _limits.Length)
            {
                _limits[i] = Math.Clamp(limit, 0, Most);
            }
        }
    }

    internal void AddTo(ref StateHasher hasher)
    {
        foreach (int limit in _limits)
        {
            hasher.Add(limit);
        }
    }
}

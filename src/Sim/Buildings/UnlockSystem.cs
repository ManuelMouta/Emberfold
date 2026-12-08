using Banished2.Sim.Core;
using Banished2.Sim.Data;

namespace Banished2.Sim.Buildings;

/// <summary>
/// Which buildings the village can build (task 21.4). A building with no rule is there
/// from the start; the others open once the village has enough people (scaled by the
/// level) and has finished the buildings the rule names. Checked once a day; once open,
/// a building stays open even if the village shrinks again.
/// </summary>
/// <remarks>Saved state: which buildings are open, in data order.</remarks>
public sealed class UnlockSystem
{
    private readonly GameData _data;
    private readonly BuildingStore _buildings;
    private readonly bool[] _open;
    private readonly int[] _finished;
    private readonly int _percent;

    public UnlockSystem(GameData data, BuildingStore buildings, int percent)
    {
        _data = data;
        _buildings = buildings;
        _percent = percent;
        _open = new bool[data.Buildings.Count];
        _finished = new int[data.Buildings.Count];
        for (int i = 0; i < _open.Length; i++)
        {
            _open[i] = data.Buildings[i].Unlock is null;
        }
    }

    public bool IsOpen(int building) => _open[building];

    /// <summary>The people a building needs on this level; 0 when it needs none.</summary>
    public int PeopleFor(BuildingDef def) =>
        def.Unlock is { Population: > 0 } unlock ? ((unlock.Population * _percent) + 99) / 100 : 0;

    /// <summary>Whether the village has finished a building of this kind (for the interface).</summary>
    public bool HasFinished(int building)
    {
        for (int slot = 0; slot < _buildings.Slots.HighWater; slot++)
        {
            if (_buildings.Slots.IsAlive(slot) && _buildings.IsComplete(slot) && _buildings.DefOf(slot).Index == building)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Hand-made test worlds start with everything open.</summary>
    internal void OpenAll() => Array.Fill(_open, true);

    /// <summary>Games saved before the rules: what they have already built stays open.</summary>
    internal void OpenWhatIsBuilt()
    {
        for (int slot = 0; slot < _buildings.Slots.HighWater; slot++)
        {
            if (_buildings.Slots.IsAlive(slot))
            {
                _open[_buildings.DefOf(slot).Index] = true;
            }
        }
    }

    /// <summary>Daily: opens what the village now meets the rules for, with a notice for each.</summary>
    internal void UpdateDay(int people, long tick, EventBuffer? events)
    {
        bool anyShut = false;
        for (int i = 0; i < _open.Length && !anyShut; i++)
        {
            anyShut = !_open[i];
        }

        if (!anyShut)
        {
            return;
        }

        Array.Clear(_finished);
        for (int slot = 0; slot < _buildings.Slots.HighWater; slot++)
        {
            if (_buildings.Slots.IsAlive(slot) && _buildings.IsComplete(slot))
            {
                _finished[_buildings.DefOf(slot).Index]++;
            }
        }

        for (int i = 0; i < _open.Length; i++)
        {
            BuildingDef def = _data.Buildings[i];
            if (_open[i] || def.Unlock is not { } unlock || people < PeopleFor(def))
            {
                continue;
            }

            bool built = true;
            foreach (int needed in unlock.BuiltIndices)
            {
                built &= _finished[needed] > 0;
            }

            if (built)
            {
                _open[i] = true;
                events?.Add(new SimEvent(SimEventType.BuildingUnlocked, tick, i));
            }
        }
    }

    internal void Write(BinaryWriter writer)
    {
        writer.Write(_open.Length);
        foreach (bool open in _open)
        {
            writer.Write(open);
        }
    }

    internal void Read(BinaryReader reader)
    {
        int count = reader.ReadInt32();
        if (count < 0)
        {
            throw new InvalidDataException("Negative building count.");
        }

        for (int i = 0; i < count; i++)
        {
            bool open = reader.ReadBoolean();
            if (i < _open.Length)
            {
                _open[i] = open;
            }
        }
    }

    internal void AddTo(ref StateHasher hasher)
    {
        foreach (bool open in _open)
        {
            hasher.Add(open ? 1 : 0);
        }
    }
}

using Emberfold.Sim.Core;
using Emberfold.Sim.Entities;

namespace Emberfold.Sim.Villagers;

/// <summary>
/// Graves (task 10.4): one per cemetery cell, with the tick its gravestone
/// crumbles and the plot is free again. Kept in slot order, never hashed by
/// cell, so burials are deterministic.
/// </summary>
public sealed class GraveStore
{
    private int[] _cell = [];
    private long[] _until = [];
    private int[] _cemetery = [];
    private int[] _cemeteryGeneration = [];

    public GraveStore()
    {
        Slots = new SlotAllocator(16);
        Slots.Grown += Resize;
        Resize(Slots.Capacity);
    }

    public SlotAllocator Slots { get; }

    public int CellOf(int grave) => _cell[grave];

    public long CrumblesAt(int grave) => _until[grave];

    public int CemeteryOf(int grave) => _cemetery[grave];

    /// <summary>Incremented whenever a grave is dug or crumbles (for the renderer).</summary>
    public int Version { get; private set; }

    public bool IsTaken(int cell)
    {
        for (int grave = 0; grave < Slots.HighWater; grave++)
        {
            if (Slots.IsAlive(grave) && _cell[grave] == cell)
            {
                return true;
            }
        }

        return false;
    }

    public void Add(int cell, long until, EntityId cemetery)
    {
        int grave = Slots.Allocate().Slot;
        _cell[grave] = cell;
        _until[grave] = until;
        _cemetery[grave] = cemetery.Slot;
        _cemeteryGeneration[grave] = cemetery.Generation;
        Version++;
    }

    /// <summary>Gravestones that have crumbled, and graves of cemeteries that are gone, are cleared.</summary>
    public void Crumble(long tick, SlotAllocator buildings)
    {
        for (int grave = 0; grave < Slots.HighWater; grave++)
        {
            if (Slots.IsAlive(grave)
                && (tick >= _until[grave] || !buildings.IsAlive(new EntityId(_cemetery[grave], _cemeteryGeneration[grave]))))
            {
                Slots.Free(grave);
                Version++;
            }
        }
    }

    internal void Write(BinaryWriter writer)
    {
        Slots.Write(writer);
        for (int grave = 0; grave < Slots.HighWater; grave++)
        {
            writer.Write(_cell[grave]);
            writer.Write(_until[grave]);
            writer.Write(_cemetery[grave]);
            writer.Write(_cemeteryGeneration[grave]);
        }
    }

    internal void Read(BinaryReader reader)
    {
        Slots.Read(reader);
        for (int grave = 0; grave < Slots.HighWater; grave++)
        {
            _cell[grave] = reader.ReadInt32();
            _until[grave] = reader.ReadInt64();
            _cemetery[grave] = reader.ReadInt32();
            _cemeteryGeneration[grave] = reader.ReadInt32();
        }

        Version++;
    }

    internal void AddTo(ref StateHasher hasher)
    {
        Slots.AddTo(ref hasher);
        int count = Slots.HighWater;
        hasher.Add<int>(_cell.AsSpan(0, count));
        hasher.Add<long>(_until.AsSpan(0, count));
        hasher.Add<int>(_cemetery.AsSpan(0, count));
        hasher.Add<int>(_cemeteryGeneration.AsSpan(0, count));
    }

    private void Resize(int capacity)
    {
        Array.Resize(ref _cell, capacity);
        Array.Resize(ref _until, capacity);
        Array.Resize(ref _cemetery, capacity);
        Array.Resize(ref _cemeteryGeneration, capacity);
    }
}

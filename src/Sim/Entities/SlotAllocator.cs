using Banished2.Sim.Core;

namespace Banished2.Sim.Entities;

/// <summary>
/// Reference to an entity that stays safe after the entity is gone: the
/// generation changes every time a slot is reused, so an old id never points
/// at a newcomer.
/// </summary>
public readonly record struct EntityId(int Slot, int Generation)
{
    public static readonly EntityId None = new(-1, 0);

    public bool IsNone => Slot < 0;
}

/// <summary>
/// Hands out slots in dense arrays (structure of arrays) and recycles them.
/// The free list and generations are part of the game state: they decide
/// which slot the next entity gets, so they are saved and hashed.
/// </summary>
public sealed class SlotAllocator
{
    private int[] _generation;
    private bool[] _alive;
    private int[] _free;
    private int _freeCount;

    public SlotAllocator(int initialCapacity = 64)
    {
        _generation = new int[initialCapacity];
        _alive = new bool[initialCapacity];
        _free = new int[initialCapacity];
    }

    /// <summary>Raised with the new capacity when the arrays grow; stores resize their own arrays.</summary>
    public event Action<int>? Grown;

    public int Capacity => _alive.Length;

    /// <summary>One past the highest slot ever used. Loops go from 0 to here, in slot order.</summary>
    public int HighWater { get; private set; }

    public int Count { get; private set; }

    public bool IsAlive(int slot) => (uint)slot < (uint)HighWater && _alive[slot];

    public bool IsAlive(EntityId id) => IsAlive(id.Slot) && _generation[id.Slot] == id.Generation;

    public EntityId IdOf(int slot) => new(slot, _generation[slot]);

    public EntityId Allocate()
    {
        int slot;
        if (_freeCount > 0)
        {
            slot = _free[--_freeCount];
        }
        else
        {
            if (HighWater == _alive.Length)
            {
                Grow(_alive.Length * 2);
            }

            slot = HighWater++;
        }

        _alive[slot] = true;
        Count++;
        return new EntityId(slot, _generation[slot]);
    }

    public void Free(int slot)
    {
        if (!IsAlive(slot))
        {
            throw new InvalidOperationException($"Slot {slot} is not alive.");
        }

        _alive[slot] = false;
        _generation[slot]++;
        _free[_freeCount++] = slot;
        Count--;
    }

    internal void Write(BinaryWriter writer)
    {
        writer.Write(HighWater);
        writer.Write(_freeCount);
        for (int i = 0; i < HighWater; i++)
        {
            writer.Write(_generation[i]);
            writer.Write(_alive[i]);
        }

        for (int i = 0; i < _freeCount; i++)
        {
            writer.Write(_free[i]);
        }
    }

    internal void Read(BinaryReader reader)
    {
        int highWater = reader.ReadInt32();
        int freeCount = reader.ReadInt32();
        if (highWater < 0 || freeCount < 0 || freeCount > highWater)
        {
            throw new InvalidDataException("Corrupted entity table.");
        }

        if (highWater > _alive.Length)
        {
            Grow(Math.Max(highWater, _alive.Length * 2));
        }

        HighWater = highWater;
        Count = 0;
        for (int i = 0; i < highWater; i++)
        {
            _generation[i] = reader.ReadInt32();
            _alive[i] = reader.ReadBoolean();
            Count += _alive[i] ? 1 : 0;
        }

        _freeCount = freeCount;
        for (int i = 0; i < freeCount; i++)
        {
            _free[i] = reader.ReadInt32();
        }
    }

    internal void AddTo(ref StateHasher hasher)
    {
        hasher.Add(HighWater);
        hasher.Add(_freeCount);
        hasher.Add<int>(_generation.AsSpan(0, HighWater));
        hasher.Add<bool>(_alive.AsSpan(0, HighWater));
        hasher.Add<int>(_free.AsSpan(0, _freeCount));
    }

    private void Grow(int capacity)
    {
        Array.Resize(ref _generation, capacity);
        Array.Resize(ref _alive, capacity);
        Array.Resize(ref _free, capacity);
        Grown?.Invoke(capacity);
    }
}

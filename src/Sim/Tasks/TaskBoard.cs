using Banished2.Sim.Core;
using Banished2.Sim.Entities;
using Banished2.Sim.World;

namespace Banished2.Sim.Tasks;

/// <summary>Kinds of general work. Values are part of the save format.</summary>
public enum TaskType : byte
{
    None = 0,

    /// <summary>Harvest the natural feature on the task's cell (tree, stone, ore).</summary>
    Gather = 1,
}

/// <summary>
/// General work waiting for a labourer: one task per cell, created by player
/// commands. A villager reserves a task before walking to it, so two never
/// go for the same tree. Tasks are iterated in slot order, never in hash
/// order, to keep decisions deterministic.
/// </summary>
public sealed class TaskBoard
{
    private readonly WorldGrid _grid;
    private TaskType[] _type = [];
    private int[] _cell = [];
    private long[] _created = [];
    private int[] _reservedBy = [];
    private byte[] _priority = [];

    public TaskBoard(WorldGrid grid)
    {
        _grid = grid;
        TaskAtCell = new int[grid.CellCount];
        Slots = new SlotAllocator(64);
        Slots.Grown += Resize;
        Resize(Slots.Capacity);
    }

    public SlotAllocator Slots { get; }

    /// <summary>Task slot + 1 for every cell, 0 where there is no task. Also tells the renderer what is marked.</summary>
    public int[] TaskAtCell { get; }

    public TaskType TypeOf(int slot) => _type[slot];

    public int CellOf(int slot) => _cell[slot];

    public long CreatedTick(int slot) => _created[slot];

    /// <summary>Villager slot holding the task, or -1.</summary>
    public int ReservedBy(int slot) => _reservedBy[slot];

    public bool IsMarked(int cellIndex) => TaskAtCell[cellIndex] != 0;

    /// <summary>Higher is more urgent: clearing a construction site comes before ordinary gathering.</summary>
    public int PriorityOf(int slot) => _priority[slot];

    /// <summary>Open tasks with a priority above 0. Derived (not saved): lets searches skip a pass.</summary>
    public int UrgentCount { get; private set; }

    /// <summary>Creates a task unless the cell already has one (an existing task can only be made more urgent).</summary>
    public bool Create(TaskType type, int cellIndex, long tick, int priority = 0)
    {
        if (TaskAtCell[cellIndex] != 0)
        {
            int existing = TaskAtCell[cellIndex] - 1;
            if (priority > 0 && _priority[existing] == 0)
            {
                UrgentCount++;
            }

            _priority[existing] = (byte)Math.Max(_priority[existing], priority);
            return false;
        }

        if (priority > 0)
        {
            UrgentCount++;
        }

        int slot = Slots.Allocate().Slot;
        _type[slot] = type;
        _cell[slot] = cellIndex;
        _created[slot] = tick;
        _reservedBy[slot] = -1;
        _priority[slot] = (byte)priority;
        TaskAtCell[cellIndex] = slot + 1;
        TouchChunk(cellIndex);
        return true;
    }

    /// <summary>Removes a task, finished or cancelled. A villager holding it notices on arrival.</summary>
    public void Remove(int slot)
    {
        int cell = _cell[slot];
        TaskAtCell[cell] = 0;
        if (_priority[slot] > 0)
        {
            UrgentCount--;
        }

        _priority[slot] = 0;
        _type[slot] = TaskType.None;
        _reservedBy[slot] = -1;
        Slots.Free(slot);
        TouchChunk(cell);
    }

    public void RemoveAt(int cellIndex)
    {
        int slot = TaskAtCell[cellIndex] - 1;
        if (slot >= 0)
        {
            Remove(slot);
        }
    }

    public void Reserve(int slot, int villagerSlot) => _reservedBy[slot] = villagerSlot;

    public void Release(int slot, int villagerSlot)
    {
        if (Slots.IsAlive(slot) && _reservedBy[slot] == villagerSlot)
        {
            _reservedBy[slot] = -1;
        }
    }

    internal void Write(BinaryWriter writer)
    {
        Slots.Write(writer);
        for (int slot = 0; slot < Slots.HighWater; slot++)
        {
            writer.Write((byte)_type[slot]);
            writer.Write(_cell[slot]);
            writer.Write(_created[slot]);
            writer.Write(_reservedBy[slot]);
            writer.Write(_priority[slot]);
        }
    }

    internal void Read(BinaryReader reader)
    {
        Slots.Read(reader);
        Array.Clear(TaskAtCell);
        UrgentCount = 0;
        for (int slot = 0; slot < Slots.HighWater; slot++)
        {
            _type[slot] = (TaskType)reader.ReadByte();
            _cell[slot] = reader.ReadInt32();
            _created[slot] = reader.ReadInt64();
            _reservedBy[slot] = reader.ReadInt32();
            _priority[slot] = reader.ReadByte();
            if (Slots.IsAlive(slot))
            {
                if ((uint)_cell[slot] >= (uint)TaskAtCell.Length)
                {
                    throw new InvalidDataException("Corrupted task table.");
                }

                TaskAtCell[_cell[slot]] = slot + 1;
                UrgentCount += _priority[slot] > 0 ? 1 : 0;
            }
        }
    }

    internal void AddTo(ref StateHasher hasher)
    {
        Slots.AddTo(ref hasher);
        int count = Slots.HighWater;
        hasher.Add<TaskType>(_type.AsSpan(0, count));
        hasher.Add<int>(_cell.AsSpan(0, count));
        hasher.Add<long>(_created.AsSpan(0, count));
        hasher.Add<int>(_reservedBy.AsSpan(0, count));
        hasher.Add<byte>(_priority.AsSpan(0, count));
    }

    // The renderer tints marked features: tell it which chunk changed.
    private void TouchChunk(int cellIndex) =>
        _grid.FeatureVersion[_grid.ChunkOfCell(cellIndex % _grid.Width, cellIndex / _grid.Width)]++;

    private void Resize(int capacity)
    {
        Array.Resize(ref _type, capacity);
        Array.Resize(ref _cell, capacity);
        Array.Resize(ref _created, capacity);
        Array.Resize(ref _reservedBy, capacity);
        Array.Resize(ref _priority, capacity);
    }
}

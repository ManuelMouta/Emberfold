using System.Runtime.InteropServices;
using Banished2.Sim.World;

namespace Banished2.Sim;

/// <summary>
/// A player action. Commands are the only way the interface may change the
/// simulation; they are applied at the start of the next tick, in the order
/// they were issued. This keeps the game reproducible and lets tests drive it
/// exactly like a player would.
/// </summary>
public abstract record SimCommand
{
    internal abstract void Apply(Simulation simulation);
}

/// <summary>Removes every natural feature inside a rectangle of cells (inclusive bounds).</summary>
public sealed record ClearFeaturesCommand(int MinX, int MinY, int MaxX, int MaxY) : SimCommand
{
    internal override void Apply(Simulation simulation)
    {
        WorldGrid grid = simulation.Grid;
        int minX = Math.Max(MinX, 0);
        int minY = Math.Max(MinY, 0);
        int maxX = Math.Min(MaxX, grid.Width - 1);
        int maxY = Math.Min(MaxY, grid.Height - 1);
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                if (grid.Feature[grid.Index(x, y)] != (byte)FeatureKind.None)
                {
                    grid.ClearFeature(x, y);
                }
            }
        }
    }
}

public sealed class CommandQueue
{
    private readonly List<SimCommand> _pending = [];

    public int Count => _pending.Count;

    public void Enqueue(SimCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _pending.Add(command);
    }

    internal void ApplyAll(Simulation simulation)
    {
        if (_pending.Count == 0)
        {
            return;
        }

        foreach (SimCommand command in _pending)
        {
            command.Apply(simulation);
        }

        _pending.Clear();
    }
}

public enum SimEventType : ushort
{
    YearStarted = 1,
    MonthStarted = 2,
}

/// <summary>Something that happened in the simulation and that the interface may want to show.</summary>
public readonly record struct SimEvent(SimEventType Type, long Tick, int A = 0, int B = 0);

/// <summary>
/// Events produced by the simulation, waiting for the interface to read them.
/// The reader calls <see cref="Clear"/> after handling them. If nobody reads
/// (headless runs), the oldest events are dropped so memory stays bounded.
/// </summary>
public sealed class EventBuffer
{
    private const int Capacity = 4096;

    private readonly List<SimEvent> _events = [];

    public ReadOnlySpan<SimEvent> Pending => CollectionsMarshal.AsSpan(_events);

    public long DroppedCount { get; private set; }

    public void Clear() => _events.Clear();

    internal void Add(SimEvent simEvent)
    {
        if (_events.Count >= Capacity)
        {
            DroppedCount += _events.Count;
            _events.Clear();
        }

        _events.Add(simEvent);
    }
}

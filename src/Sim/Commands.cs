using System.Runtime.InteropServices;
using Emberfold.Sim.World;

namespace Emberfold.Sim;

/// <summary>
/// Stable numeric id of every command type. Part of the save format (the
/// command log): never renumber, only append.
/// </summary>
public enum CommandType : ushort
{
    ClearFeatures = 1,
    MarkGather = 2,
    CancelGather = 3,
    PlaceBuilding = 4,
    Demolish = 5,
    SetPaused = 6,
    SetProfession = 7,
    SetWorkers = 8,
    SetFallow = 9,
    ChooseCrop = 10,
    SetTradeTarget = 11,
    Trade = 12,
    DismissMerchant = 13,
    PlaceOrder = 14,
    AcceptNomads = 15,
    RefuseNomads = 16,
    SetAutoFallow = 17,
    SetProductionLimit = 18,
    BuySkill = 19,
}

/// <summary>
/// A player action. Commands are the only way the interface may change the
/// simulation; they are applied at the start of the next tick, in the order
/// they were issued. This keeps the game reproducible and lets tests drive it
/// exactly like a player would.
/// </summary>
/// <remarks>
/// Every command must be serialisable: applied commands are recorded in the
/// command log, which is stored in save files so a game can be replayed.
/// </remarks>
public abstract record SimCommand
{
    public abstract CommandType Type { get; }

    internal abstract void Apply(Simulation simulation);

    internal abstract void WriteBody(BinaryWriter writer);

    internal void Write(BinaryWriter writer)
    {
        writer.Write((ushort)Type);
        WriteBody(writer);
    }

    internal static SimCommand Read(BinaryReader reader)
    {
        var type = (CommandType)reader.ReadUInt16();
        return type switch
        {
            CommandType.ClearFeatures => ClearFeaturesCommand.ReadBody(reader),
            CommandType.MarkGather => MarkGatherCommand.ReadBody(reader),
            CommandType.CancelGather => CancelGatherCommand.ReadBody(reader),
            CommandType.PlaceBuilding => PlaceBuildingCommand.ReadBody(reader),
            CommandType.Demolish => DemolishCommand.ReadBody(reader),
            CommandType.SetPaused => SetPausedCommand.ReadBody(reader),
            CommandType.SetProfession => SetProfessionCommand.ReadBody(reader),
            CommandType.SetWorkers => SetWorkersCommand.ReadBody(reader),
            CommandType.SetFallow => SetFallowCommand.ReadBody(reader),
            CommandType.ChooseCrop => ChooseCropCommand.ReadBody(reader),
            CommandType.SetTradeTarget => SetTradeTargetCommand.ReadBody(reader),
            CommandType.Trade => TradeCommand.ReadBody(reader),
            CommandType.DismissMerchant => DismissMerchantCommand.ReadBody(reader),
            CommandType.PlaceOrder => PlaceOrderCommand.ReadBody(reader),
            CommandType.AcceptNomads => new Villagers.AcceptNomadsCommand(),
            CommandType.RefuseNomads => new Villagers.RefuseNomadsCommand(),
            CommandType.SetAutoFallow => SetAutoFallowCommand.ReadBody(reader),
            CommandType.SetProductionLimit => SetProductionLimitCommand.ReadBody(reader),
            CommandType.BuySkill => BuySkillCommand.ReadBody(reader),
            _ => throw new InvalidDataException($"Unknown command type {(ushort)type}."),
        };
    }
}

/// <summary>Removes every natural feature inside a rectangle of cells (inclusive bounds). Development tool.</summary>
public sealed record ClearFeaturesCommand(int MinX, int MinY, int MaxX, int MaxY) : SimCommand
{
    public override CommandType Type => CommandType.ClearFeatures;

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
                int index = grid.Index(x, y);
                if (grid.Feature[index] != (byte)FeatureKind.None)
                {
                    grid.ClearFeature(x, y);
                    simulation.Tasks.RemoveAt(index);
                }
            }
        }
    }

    internal override void WriteBody(BinaryWriter writer)
    {
        writer.Write(MinX);
        writer.Write(MinY);
        writer.Write(MaxX);
        writer.Write(MaxY);
    }

    internal static ClearFeaturesCommand ReadBody(BinaryReader reader) =>
        new(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
}

/// <summary>A command together with the tick at whose start it was applied.</summary>
public readonly record struct LoggedCommand(long Tick, SimCommand Command);

public sealed class CommandQueue
{
    private readonly List<SimCommand> _pending = [];
    private readonly List<LoggedCommand> _log = [];

    public int Count => _pending.Count;

    /// <summary>Every command applied since the game started, in order.</summary>
    public IReadOnlyList<LoggedCommand> Log => _log;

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

        // Recorded with the tick counter before it advances: replaying means
        // enqueuing each command when the clock shows this same value.
        long tick = simulation.Clock.Tick;
        foreach (SimCommand command in _pending)
        {
            // Each order sees the game as it is now, whether it comes alone or in a batch.
            simulation.Villagers.ForgetTickCaches();
            _log.Add(new LoggedCommand(tick, command));
            command.Apply(simulation);
        }

        simulation.Villagers.ForgetTickCaches();
        _pending.Clear();
    }

    internal void WriteLog(BinaryWriter writer)
    {
        writer.Write(_log.Count);
        foreach (LoggedCommand entry in _log)
        {
            writer.Write(entry.Tick);
            entry.Command.Write(writer);
        }
    }

    internal void ReadLog(BinaryReader reader)
    {
        _log.Clear();
        int count = reader.ReadInt32();
        if (count < 0)
        {
            throw new InvalidDataException("Negative command count.");
        }

        for (int i = 0; i < count; i++)
        {
            long tick = reader.ReadInt64();
            _log.Add(new LoggedCommand(tick, SimCommand.Read(reader)));
        }
    }

    /// <summary>
    /// Commands issued but not applied yet are saved too: an order given just
    /// before saving must not be lost.
    /// </summary>
    internal void WritePending(BinaryWriter writer)
    {
        writer.Write(_pending.Count);
        foreach (SimCommand command in _pending)
        {
            command.Write(writer);
        }
    }

    internal void ReadPending(BinaryReader reader)
    {
        _pending.Clear();
        int count = reader.ReadInt32();
        if (count < 0)
        {
            throw new InvalidDataException("Negative command count.");
        }

        for (int i = 0; i < count; i++)
        {
            _pending.Add(SimCommand.Read(reader));
        }
    }

    internal void AddPendingTo(ref Core.StateHasher hasher)
    {
        using var buffer = new MemoryStream();
        using (var writer = new BinaryWriter(buffer, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            WritePending(writer);
        }

        hasher.Add<byte>(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
    }
}

public enum SimEventType : ushort
{
    YearStarted = 1,
    MonthStarted = 2,
    GatherMarked = 3,
    BuildingPlaced = 4,
    PlacementRejected = 5,

    /// <summary>A: building slot (or -1 when it became a road), B: building definition index.</summary>
    BuildingCompleted = 6,
    BuildingRemoved = 7,

    /// <summary>A: first name index &lt;&lt; 16 | family name index, B: <see cref="Villagers.DeathCause"/>.</summary>
    VillagerDied = 8,

    /// <summary>A: first name index &lt;&lt; 16 | family name index, B: mother's slot.</summary>
    VillagerBorn = 9,

    /// <summary>A: crop index of the seeds found, B: the gatherer's slot.</summary>
    SeedsFound = 10,

    /// <summary>A: orchard tree index of the saplings found, B: the gatherer's slot.</summary>
    SaplingsFound = 11,

    /// <summary>A: animal index of the stray a hunter brought home, B: the hunter's slot.</summary>
    LivestockFound = 12,

    /// <summary>A merchant moored at a trading post (task 11.2). A: merchant kind, B: the post's slot.</summary>
    MerchantArrived = 14,

    /// <summary>A merchant sailed away. A: merchant kind, B: the post's slot.</summary>
    MerchantLeft = 15,

    /// <summary>Nomads are waiting at the town hall (task 12.3). A: how many.</summary>
    NomadsArrived = 16,

    /// <summary>Nomads waited in vain and went away. A: how many.</summary>
    NomadsLeft = 17,

    /// <summary>Nomads were taken in. A: how many.</summary>
    NomadsJoined = 18,

    /// <summary>A building caught fire (task 13.1). A: building slot, B: definition index.</summary>
    FireStarted = 19,

    /// <summary>A building burnt down. A: its former slot, B: definition index.</summary>
    BuildingBurnt = 20,

    /// <summary>A fire was put out. A: building slot, B: definition index.</summary>
    FireOut = 21,

    /// <summary>A tornado touched down (task 13.2). A: cell where it entered the map.</summary>
    TornadoStarted = 22,

    /// <summary>The tornado left the map or died away. A: buildings it destroyed, B: villagers it killed.</summary>
    TornadoEnded = 23,

    /// <summary>A field or orchard is infested (task 13.3). A: building slot, B: crop or tree index.</summary>
    Blight = 24,

    /// <summary>The animals of a pasture fell sick. A: building slot, B: animal index.</summary>
    LivestockSick = 25,

    /// <summary>An achievement was won (task 14.3). A: achievement index.</summary>
    AchievementWon = 26,

    /// <summary>Food spoiled this month (task 14.4). A: units lost across the village.</summary>
    FoodSpoiled = 27,

    /// <summary>The village put a site on the ruin of a building a disaster destroyed (task 17.2). A: building slot, B: building index.</summary>
    RuinRebuilt = 28,

    /// <summary>The yearly soil warning (task 18.3). A: fields that should rest, B: fallow fields that have recovered.</summary>
    SoilWarning = 29,

    /// <summary>A building can now be built (task 21.4). A: definition index.</summary>
    BuildingUnlocked = 30,

    /// <summary>The village grew enough for a skill token (task 21.8). A: tokens free.</summary>
    SkillTokenEarned = 31,

    /// <summary>The last villager died and the village is lost (task 32.1). A: <see cref="Villagers.DeathCause"/> of that death, B: the legacy score.</summary>
    VillageEnded = 32,

    /// <summary>A household left the village unhappy (task 32.4). A: first name index &lt;&lt; 16 | family name index of the one who decided, B: people who left.</summary>
    VillagerLeft = 33,

    /// <summary>A building fell down from neglect (task 32.6). A: its former slot, B: definition index.</summary>
    BuildingCollapsed = 34,

    /// <summary>A building has worn below the warning condition (task 32.6). A: slot, B: definition index.</summary>
    BuildingWorn = 35,

    /// <summary>A builder put a building right again (task 32.6). A: slot, B: definition index.</summary>
    BuildingRepaired = 36,

    /// <summary>An illness broke out (Phase 10). A: disease index, B: the first patient's slot.</summary>
    Outbreak = 13,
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

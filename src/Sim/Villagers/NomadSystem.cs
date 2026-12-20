using Emberfold.Sim.Buildings;
using Emberfold.Sim.Core;
using Emberfold.Sim.Data;

namespace Emberfold.Sim.Villagers;

/// <summary>
/// Nomads (task 12.3): once the village has a town hall, a group comes now and
/// then and waits at its door. Taken in, they join the village: content, but
/// unschooled, with little skill, no tools or coats, and often an illness.
/// Turned away, or left waiting too long, they go; after refusals the next
/// group is smaller.
/// </summary>
public sealed class NomadSystem
{
    private readonly GameData _data;
    private readonly BuildingStore _buildings;
    private readonly VillagerSystem _villagers;
    private Rng _rng;
    private long _nextArrival;
    private int _waiting;
    private long _waitingUntil;
    private int _refusals;

    public NomadSystem(GameData data, BuildingStore buildings, VillagerSystem villagers, ulong worldSeed)
    {
        _data = data;
        _buildings = buildings;
        _villagers = villagers;
        _rng = Rng.ForStream(worldSeed, RngStream.Nomads);
    }

    private NomadConfig Config => _data.Config.Nomads;

    /// <summary>Nomads waiting at the town hall (0: none).</summary>
    public int Waiting => _waiting;

    /// <summary>Tick the waiting group gives up and leaves.</summary>
    public long WaitingUntil => _waitingUntil;

    /// <summary>Tick the next group is expected (0 before there is a town hall).</summary>
    public long NextArrival => _nextArrival;

    /// <summary>A finished town hall, or -1.</summary>
    public int TownHall()
    {
        for (int b = 0; b < _buildings.Slots.HighWater; b++)
        {
            if (_buildings.Slots.IsAlive(b) && _buildings.IsComplete(b) && _buildings.DefOf(b).IsTownHall)
            {
                return b;
            }
        }

        return -1;
    }

    /// <summary>Once a day: a group arrives when its time has come, or leaves when tired of waiting.</summary>
    internal void UpdateDay(long tick, int ticksPerDay, EventBuffer events)
    {
        if (TownHall() < 0)
        {
            return;
        }

        if (_nextArrival == 0)
        {
            _nextArrival = tick + ((long)Config.FirstDays * ticksPerDay);
        }

        if (_waiting > 0 && tick >= _waitingUntil)
        {
            events.Add(new SimEvent(SimEventType.NomadsLeft, tick, _waiting));
            _waiting = 0;
            ScheduleNext(tick, ticksPerDay);
        }
        else if (_waiting == 0 && tick >= _nextArrival)
        {
            int percent = _rng.NextInt(Config.SizeMinPercent, Config.SizeMaxPercent + 1);
            long size = (long)_villagers.Store.Slots.Count * percent / 100;
            for (int i = 0; i < _refusals; i++)
            {
                size = size * Config.AfterRefusalPercent / 100;
            }

            _waiting = (int)Math.Max(2, size);
            _waitingUntil = tick + ((long)Config.WaitDays * ticksPerDay);
            events.Add(new SimEvent(SimEventType.NomadsArrived, tick, _waiting));
        }
    }

    /// <summary>Takes the waiting group in: families of adults and children at the town hall's door.</summary>
    internal void Accept(long tick, int ticksPerDay, EventBuffer events)
    {
        int hall = TownHall();
        if (_waiting == 0 || hall < 0)
        {
            return;
        }

        // They wait at the door: the cell in front of the hall's middle, south side.
        (int x, int y, int w, int h) = _buildings.RectOf(hall);
        int cell = _buildings.NearestFreeCell(hall, ((y + h + 2) * _villagers.GridWidth) + x + (w / 2));
        if (cell < 0)
        {
            return;
        }

        NomadConfig config = Config;
        int left = _waiting;
        int sick = _rng.NextInt(100) < config.IllnessPercent ? _rng.NextInt(left) : -1;
        int index = 0;
        while (left > 0)
        {
            // A couple with up to two children, while there are people left; a lone adult otherwise.
            int family = _villagers.NewFamily();
            int name = _villagers.PickFamilyName();
            int man = Newcomer(name, cell, tick, family, Sex.Male, _rng.NextInt(18, 31), index++ == sick);
            left--;
            if (left > 0)
            {
                int woman = Newcomer(name, cell, tick, family, Sex.Female, _rng.NextInt(18, 31), index++ == sick);
                _villagers.Marry(woman, man);
                left--;
                int children = Math.Min(left, _rng.NextInt(3));
                for (int c = 0; c < children; c++)
                {
                    Newcomer(name, cell, tick, family, _rng.NextInt(2) == 0 ? Sex.Male : Sex.Female, _rng.NextInt(1, 9), index++ == sick);
                    left--;
                }
            }
        }

        events.Add(new SimEvent(SimEventType.NomadsJoined, tick, _waiting));
        Joined?.Invoke(_waiting);
        _waiting = 0;
        _refusals = 0;
        ScheduleNext(tick, ticksPerDay);
    }

    private int Newcomer(int familyName, int cell, long tick, int family, Sex sex, int age, bool sick)
    {
        int slot = _villagers.SpawnPerson(familyName, cell, tick, family, sex, age).Slot;
        _villagers.ArriveAsNomad(slot, Config.Skill, Config.Happiness);
        if (sick)
        {
            _villagers.InfectNewcomer(slot, tick);
        }

        return slot;
    }

    /// <summary>Turns the waiting group away: the next comes later, and smaller.</summary>
    internal void Refuse(long tick, int ticksPerDay)
    {
        if (_waiting == 0)
        {
            return;
        }

        _waiting = 0;
        _refusals++;
        ScheduleNext(tick, ticksPerDay);
    }

    private void ScheduleNext(long tick, int ticksPerDay) =>
        _nextArrival = tick + ((long)_rng.NextInt(Config.EveryDaysMin, Config.EveryDaysMax + 1) * ticksPerDay * WaitPercent(_villagers.AverageHappiness()) / 100);

    /// <summary>
    /// How long the wait for the next group is, in percent of the usual (task 32.4): a content village
    /// draws nomads sooner, a miserable one later. A straight line between the two ends in the data.
    /// </summary>
    internal int WaitPercent(int averageHappiness)
    {
        EmigrationConfig c = _data.Config.Emigration;
        if (averageHappiness >= c.NomadsHappyAt)
        {
            return c.NomadsHappyPercent;
        }

        if (averageHappiness <= c.NomadsSadAt)
        {
            return c.NomadsSadPercent;
        }

        return c.NomadsSadPercent + ((c.NomadsHappyPercent - c.NomadsSadPercent) * (averageHappiness - c.NomadsSadAt) / (c.NomadsHappyAt - c.NomadsSadAt));
    }

    /// <summary>Told how many people joined (the achievements count them).</summary>
    internal Action<int>? Joined { get; set; }

    internal void Write(BinaryWriter writer)
    {
        _rng.Write(writer);
        writer.Write(_nextArrival);
        writer.Write(_waiting);
        writer.Write(_waitingUntil);
        writer.Write(_refusals);
    }

    internal void Read(BinaryReader reader)
    {
        _rng = Rng.Read(reader);
        _nextArrival = reader.ReadInt64();
        _waiting = reader.ReadInt32();
        _waitingUntil = reader.ReadInt64();
        _refusals = reader.ReadInt32();
    }

    internal void AddTo(ref StateHasher hasher)
    {
        _rng.AddTo(ref hasher);
        hasher.Add(_nextArrival);
        hasher.Add(_waiting);
        hasher.Add(_waitingUntil);
        hasher.Add(_refusals);
    }
}

/// <summary>Takes in the nomads waiting at the town hall (task 12.3).</summary>
public sealed record AcceptNomadsCommand : SimCommand
{
    public override CommandType Type => CommandType.AcceptNomads;

    internal override void Apply(Simulation simulation) =>
        simulation.Nomads.Accept(simulation.Clock.Tick, simulation.Data.Config.Time.TicksPerDay, simulation.Events);

    internal override void WriteBody(BinaryWriter writer)
    {
    }
}

/// <summary>Turns away the nomads waiting at the town hall (task 12.3).</summary>
public sealed record RefuseNomadsCommand : SimCommand
{
    public override CommandType Type => CommandType.RefuseNomads;

    internal override void Apply(Simulation simulation) =>
        simulation.Nomads.Refuse(simulation.Clock.Tick, simulation.Data.Config.Time.TicksPerDay);

    internal override void WriteBody(BinaryWriter writer)
    {
    }
}

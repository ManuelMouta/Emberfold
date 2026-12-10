using Emberfold.Sim.Data;
using Emberfold.Sim.Entities;

namespace Emberfold.Sim.Villagers;

/// <summary>
/// The buildings that cheer the village (task 10.4): wells, taverns and
/// cemeteries near home, staffed chapels for everyone they have seats for,
/// ale from storage, and graves that shorten a family's grief.
/// </summary>
public sealed partial class VillagerSystem
{
    /// <summary>Which buildings have at least one worker; worked out at most once a tick (derived, never saved).</summary>
    private bool[] _staffed = [];
    private long _staffedTick = -1;
    private int _chapelSeats;

    public GraveStore Graves { get; } = new();

    /// <summary>Per category: the tick it was last checked, and whether any storage held some then (derived, never saved).</summary>
    private readonly long[] _stockedTick = [-1, -1, -1, -1, -1, -1, -1, -1];
    private readonly bool[] _stocked = new bool[8];

    /// <summary>
    /// Whether any finished storage holds goods of a category, checked at most
    /// once a tick. A cheap gate before the walk-ranked search, which every
    /// adult's decision would otherwise run for ale, herbs and coats.
    /// </summary>
    private bool StockedAnywhere(ResourceCategory category)
    {
        int c = (int)category;
        if (_stockedTick[c] == _now)
        {
            return _stocked[c];
        }

        _stockedTick[c] = _now;
        _stocked[c] = false;
        for (int b = 0; b < _buildings.Slots.HighWater && !_stocked[c]; b++)
        {
            _stocked[c] = _buildings.Slots.IsAlive(b) && _buildings.IsComplete(b) && _buildings.DefOf(b).IsStorage
                && _buildings.AmountOfCategory(b, category) > 0;
        }

        return _stocked[c];
    }

    /// <summary>Seats in staffed chapels, for the village as a whole.</summary>
    public int ChapelSeats
    {
        get
        {
            CountStaff();
            return _chapelSeats;
        }
    }

    /// <summary>Whether a building has a worker assigned (services give their happiness only then).</summary>
    public bool IsStaffed(int building)
    {
        CountStaff();
        return building < _staffed.Length && _staffed[building];
    }

    private void CountStaff()
    {
        if (_staffedTick == _now)
        {
            return;
        }

        _staffedTick = _now;
        if (_staffed.Length < _buildings.Slots.HighWater)
        {
            _staffed = new bool[Math.Max(_buildings.Slots.HighWater, _staffed.Length * 2)];
        }

        Array.Clear(_staffed);
        VillagerStore store = Store;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            int workplace = store.Slots.IsAlive(slot) ? WorkplaceOf(slot) : -1;
            if (workplace >= 0 && workplace < _staffed.Length)
            {
                _staffed[workplace] = true;
            }
        }

        _chapelSeats = 0;
        for (int b = 0; b < _buildings.Slots.HighWater; b++)
        {
            if (_buildings.Slots.IsAlive(b) && _buildings.IsComplete(b) && _buildings.DefOf(b).Seats > 0 && _staffed[b])
            {
                _chapelSeats += _buildings.DefOf(b).Seats;
            }
        }
    }

    /// <summary>
    /// Happiness from the surroundings of a home: wells, staffed taverns and
    /// cemeteries in reach (each kind counted once), minus an eyesore.
    /// </summary>
    private int AroundHome(int house)
    {
        CountStaff();
        (int hx, int hy, int hw, int hh) = _buildings.RectOf(house);
        ulong counted = 0;
        int happiness = 0;
        bool eyesore = false;
        for (int b = 0; b < _buildings.Slots.HighWater; b++)
        {
            if (!_buildings.Slots.IsAlive(b) || !_buildings.IsComplete(b))
            {
                continue;
            }

            BuildingDef def = _buildings.DefOf(b);
            int radius = def.Extraction is not null ? Mood.EyesoreRadius : def.HappinessNearby != 0 ? def.HappinessRadius : -1;
            if (radius < 0)
            {
                continue;
            }

            (int x, int y, int w, int h) = _buildings.RectOf(b);
            int dx = Math.Max(0, Math.Max(x - (hx + hw), hx - (x + w)));
            int dy = Math.Max(0, Math.Max(y - (hy + hh), hy - (y + h)));
            if (Math.Max(dx, dy) > radius)
            {
                continue;
            }

            if (def.Extraction is not null)
            {
                eyesore = true;
                continue;
            }

            ulong bit = 1UL << (def.Index & 63);
            if ((counted & bit) == 0 && (def.Workers == 0 || _staffed[b]))
            {
                counted |= bit;
                happiness += def.HappinessNearby;
            }
        }

        return happiness + (eyesore ? Mood.Eyesore : 0);
    }

    /// <summary>A share of the chapel's happiness: all of it when the seats are enough for everyone.</summary>
    private int ChapelHappiness()
    {
        int people = Math.Max(1, Store.Slots.Count);
        return Mood.Chapel * Math.Min(people, ChapelSeats) / people;
    }

    /// <summary>A villager whose last ale has worn off fetches another from storage.</summary>
    private bool PlanDrink(int slot, int cell, long tick)
    {
        if (tick < Store.AleUntil[slot] || !StockedAnywhere(ResourceCategory.Drink))
        {
            return false;
        }

        int storage = FindStockOfCategory(cell, ResourceCategory.Drink);
        int access = storage < 0 ? -1 : _buildings.AccessCell(storage, cell);
        if (access < 0)
        {
            return false;
        }

        Store.Enqueue(slot, ActionType.MoveTo, access, 0);
        Store.Enqueue(slot, ActionType.Drink, storage, _buildings.Slots.IdOf(storage).Generation);
        return true;
    }

    private void Drink(int slot, int storage, int generation, long tick)
    {
        if (!_buildings.Slots.IsAlive(new EntityId(storage, generation)))
        {
            return;
        }

        for (int r = 0; r < _data.Resources.Count; r++)
        {
            if (_data.Resources[r].Category == ResourceCategory.Drink && _buildings.Withdraw(storage, r, 1) == 1)
            {
                Store.AleUntil[slot] = tick + ((long)Mood.AleDays * _data.Config.Time.TicksPerDay);
                return;
            }
        }
    }

    /// <summary>Cleric: keeps the chapel for a while, then decides again.</summary>
    private bool PlanServe(int slot, int cell, int chapel)
    {
        int access = _buildings.AccessCell(chapel, cell);
        if (access < 0)
        {
            return false;
        }

        Store.Enqueue(slot, ActionType.MoveTo, access, 0);
        Store.Enqueue(slot, ActionType.Serve, chapel, _buildings.Slots.IdOf(chapel).Generation, _config.ServeTicks);
        return true;
    }

    private void Serve(int slot, int front)
    {
        VillagerStore store = Store;
        if (!_buildings.Slots.IsAlive(new EntityId(store.ActionTarget[front], store.ActionArg[front])))
        {
            store.PopFront(slot);
            return;
        }

        WorkUnits(slot); // wears the tool and trains the skill like any work
        if (--store.ActionData1[front] <= 0)
        {
            store.PopFront(slot);
        }
    }

    /// <summary>
    /// Buries the dead in the first free plot of a cemetery (in slot and cell
    /// order). False when there is no room anywhere.
    /// </summary>
    private bool Bury(long tick)
    {
        for (int b = 0; b < _buildings.Slots.HighWater; b++)
        {
            if (!_buildings.Slots.IsAlive(b) || !_buildings.IsComplete(b) || !_buildings.DefOf(b).IsCemetery)
            {
                continue;
            }

            (int x, int y, int w, int h) = _buildings.RectOf(b);

            // The outer ring is the wall and the gate; graves go inside.
            for (int cy = y + 1; cy < y + h - 1; cy++)
            {
                for (int cx = x + 1; cx < x + w - 1; cx++)
                {
                    int cell = _grid.Index(cx, cy);
                    if (Graves.IsTaken(cell))
                    {
                        continue;
                    }

                    int ticksPerYear = (int)TicksPerYear;
                    int years = _moodRng.NextInt(Mood.GraveYearsMin * ticksPerYear, (Mood.GraveYearsMax * ticksPerYear) + 1);
                    Graves.Add(cell, tick + years, _buildings.Slots.IdOf(b));
                    return true;
                }
            }
        }

        return false;
    }

    private void WriteServices(BinaryWriter writer) => Graves.Write(writer);

    private void ReadServices(BinaryReader reader)
    {
        if (SaveFormat.Version >= 18)
        {
            Graves.Read(reader);
        }
    }

    private void AddServicesTo(ref Core.StateHasher hasher) => Graves.AddTo(ref hasher);
}

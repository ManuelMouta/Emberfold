using Banished2.Sim.Data;

namespace Banished2.Sim.Villagers;

/// <summary>
/// A growing village expects more (task 21.6). Each expectation in config.jsonc starts
/// to count once the village has enough people (scaled by the level: later on Easy),
/// and every adult whose expectation is not met loses some happiness. Nothing here is
/// state: a village that shrinks expects less again at once.
/// </summary>
public sealed partial class VillagerSystem
{
    private int _demandPercent = 100;
    private long _demandsTick = -1;
    private bool _chapelForAll;
    private bool _schoolForAll;
    private bool _hospital;
    private bool _herbs;

    private DemandsConfig Demands => _data.Config.Demands;

    public int DemandCount => Demands.List.Length;

    public DemandDef Demand(int demand) => Demands.List[demand];

    /// <summary>People from which an expectation counts on this level.</summary>
    public int DemandFrom(int demand) => ((Demands.List[demand].From * _demandPercent) + 99) / 100;

    public bool DemandActive(int demand) => Store.Slots.Count >= DemandFrom(demand);

    /// <summary>Whether an expectation counts for this villager at all (adults only).</summary>
    public bool HasDemands(int slot) => AgeOf(slot) >= Population.AdultAge;

    /// <summary>Whether this villager has what the expectation asks for (whether or not it counts yet).</summary>
    public bool DemandMet(int slot, int demand)
    {
        DemandDef def = Demands.List[demand];
        switch (def.Kind)
        {
            case DemandKind.Diet:
                return DietGroupsOf(slot) >= def.Amount;
            case DemandKind.Coat:
                return Store.Coat[slot] >= 0 || _coldDegrees <= 0; // only missed when it is cold
            case DemandKind.Ale:
                return _now < Store.AleUntil[slot];
            case DemandKind.Near:
                int home = HomeOf(slot);
                return home >= 0 && Near(home, def.BuildingIndex);
            default:
                CheckVillageDemands();
                return def.Kind switch
                {
                    DemandKind.Chapel => _chapelForAll,
                    DemandKind.School => _schoolForAll,
                    DemandKind.Hospital => _hospital,
                    _ => _herbs,
                };
        }
    }

    /// <summary>Happiness lost for the expectations that count and are not met.</summary>
    private int DemandPenalty(int slot)
    {
        if (!HasDemands(slot))
        {
            return 0;
        }

        int penalty = 0;
        int people = Store.Slots.Count;
        for (int d = 0; d < Demands.List.Length; d++)
        {
            if (people >= DemandFrom(d) && !DemandMet(slot, d))
            {
                penalty += Demands.Penalty;
            }
        }

        return penalty * (100 - Bonus(SkillEffect.Contentment)) / 100;
    }

    /// <summary>Adults who have what an expectation asks for, and adults in all (for the interface).</summary>
    public (int Met, int Adults) DemandMetBy(int demand)
    {
        int met = 0;
        int adults = 0;
        for (int slot = 0; slot < Store.Slots.HighWater; slot++)
        {
            if (Store.Slots.IsAlive(slot) && HasDemands(slot))
            {
                adults++;
                met += DemandMet(slot, demand) ? 1 : 0;
            }
        }

        return (met, adults);
    }

    /// <summary>
    /// Conception chance of a mother, in percent of a content one's: 100 from content down,
    /// falling to <see cref="DemandsConfig.BirthsAtZeroPercent"/> at happiness 0.
    /// </summary>
    internal int BirthPercent(int happiness)
    {
        int content = Math.Max(1, Mood.ContentFrom);
        if (happiness >= content)
        {
            return 100;
        }

        int least = Demands.BirthsAtZeroPercent;
        return least + ((100 - least) * Math.Max(0, happiness) / content);
    }

    /// <summary>The expectations that are the village's as a whole, worked out once a tick.</summary>
    private void CheckVillageDemands()
    {
        if (_demandsTick == _now)
        {
            return;
        }

        _demandsTick = _now;
        _chapelForAll = ChapelSeats >= Store.Slots.Count;
        _herbs = StockedAnywhere(ResourceCategory.Medicine);
        _hospital = false;
        for (int b = 0; b < _buildings.Slots.HighWater && !_hospital; b++)
        {
            _hospital = _buildings.Slots.IsAlive(b) && _buildings.IsComplete(b) && _buildings.DefOf(b).Beds > 0 && IsStaffed(b);
        }

        _schoolForAll = true;
        for (int slot = 0; slot < Store.Slots.HighWater && _schoolForAll; slot++)
        {
            int age = Store.Slots.IsAlive(slot) ? AgeOf(slot) : -1;
            _schoolForAll = age < Population.AdultAge || age >= Education.StudyUntilAge || IsPupil(slot);
        }
    }

    /// <summary>A finished building of a kind (staffed, when it has workers) within its happiness radius of a house.</summary>
    private bool Near(int house, int building)
    {
        BuildingDef wanted = _data.Buildings[building];
        (int hx, int hy, int hw, int hh) = _buildings.RectOf(house);
        for (int b = 0; b < _buildings.Slots.HighWater; b++)
        {
            if (!_buildings.Slots.IsAlive(b) || !_buildings.IsComplete(b) || _buildings.DefOf(b).Index != building
                || (wanted.Workers > 0 && !IsStaffed(b)))
            {
                continue;
            }

            (int x, int y, int w, int h) = _buildings.RectOf(b);
            int dx = Math.Max(0, Math.Max(x - (hx + hw), hx - (x + w)));
            int dy = Math.Max(0, Math.Max(y - (hy + hh), hy - (y + h)));
            if (Math.Max(dx, dy) <= wanted.HappinessRadius)
            {
                return true;
            }
        }

        return false;
    }
}

using Emberfold.Sim.Core;
using Emberfold.Sim.Data;
using Emberfold.Sim.Disasters;

namespace Emberfold.Sim.Buildings;

/// <summary>
/// Wear and tear (task 32.6). Every finished building with a <c>wearPerYear</c> loses condition a
/// little each day. A worn building costs: houses burn more fuel and workplaces work more slowly
/// (see <see cref="WorkPercent"/> and <see cref="FuelExtraPercent"/>); builders put it right with a
/// little of the repair material (see the villagers' <c>PlanRepair</c>); one that is left alone
/// until it is nearly gone falls down into a ruin, which the ruins system then offers to rebuild.
/// </summary>
/// <remarks>The condition itself is saved in the <see cref="BuildingStore"/>; this system holds no state.</remarks>
public sealed class WearSystem
{
    private readonly GameData _data;
    private readonly BuildingStore _buildings;
    private readonly int[] _perDay;

    public WearSystem(GameData data, BuildingStore buildings)
    {
        _data = data;
        _buildings = buildings;
        _perDay = new int[data.Buildings.Count];
        int daysPerYear = Math.Max(1, data.Config.Time.TicksPerYear / data.Config.Time.TicksPerDay);
        for (int i = 0; i < _perDay.Length; i++)
        {
            _perDay[i] = data.Buildings[i].WearPerYear * (BuildingStore.FullCondition / 100) / daysPerYear;
        }
    }

    private WearConfig Config => _data.Config.Wear;

    /// <summary>
    /// The speed of work in a workplace, in percent: 100 down to <see cref="WearConfig.PoorBelow"/>, then falling
    /// in a straight line to <see cref="WearConfig.WorkPercentAtZero"/> when nothing is left of it.
    /// </summary>
    public int WorkPercent(int slot) => ScaleWithWear(slot, 100, Config.WorkPercentAtZero);

    /// <summary>The extra fuel a house burns, in percent: none down to <see cref="WearConfig.PoorBelow"/>, then more and more.</summary>
    public int FuelExtraPercent(int slot) => ScaleWithWear(slot, 0, Config.FuelExtraAtZero);

    private int ScaleWithWear(int slot, int good, int atZero)
    {
        WearConfig config = Config;
        if (_data.Buildings[_buildings.DefOf(slot).Index].WearPerYear == 0)
        {
            return good;
        }

        int poorBelow = config.PoorBelow * (BuildingStore.FullCondition / 100);
        int condition = _buildings.ConditionOf(slot);
        if (condition >= poorBelow || poorBelow <= 0)
        {
            return good;
        }

        return atZero + (int)((long)(good - atZero) * condition / poorBelow);
    }

    /// <summary>Condition above which a building is not yet worth a trip by the builders, and the one below which they go.</summary>
    internal int RepairBelowRaw => Config.RepairBelow * (BuildingStore.FullCondition / 100);

    /// <summary>Once a day: everything wears a little; warnings on the way down; the neglected fall.</summary>
    internal void UpdateDay(long tick, EventBuffer events, RuinsSystem ruins, ConstructionSystem construction)
    {
        WearConfig config = Config;
        int unit = BuildingStore.FullCondition / 100;
        int warnBelow = config.WarnBelow * unit;
        int collapseAt = config.CollapseAt * unit;
        for (int slot = 0; slot < _buildings.Slots.HighWater; slot++)
        {
            if (!_buildings.Slots.IsAlive(slot) || !_buildings.IsComplete(slot))
            {
                continue;
            }

            BuildingDef def = _buildings.DefOf(slot);
            int wear = _perDay[def.Index];
            if (wear == 0)
            {
                continue;
            }

            int before = _buildings.ConditionOf(slot);
            int after = Math.Max(0, before - wear);
            _buildings.SetCondition(slot, after);
            if (after <= collapseAt)
            {
                ruins.Record(slot);
                construction.Collapse(slot, tick);
                events.Add(new SimEvent(SimEventType.BuildingCollapsed, tick, slot, def.Index));
            }
            else if (before >= warnBelow && after < warnBelow)
            {
                events.Add(new SimEvent(SimEventType.BuildingWorn, tick, slot, def.Index));
            }
        }
    }
}

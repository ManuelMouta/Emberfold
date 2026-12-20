using Emberfold.Sim.Data;
using Emberfold.Sim.Entities;

namespace Emberfold.Sim.Villagers;

/// <summary>
/// Repairs (task 32.6): a builder with nothing to build puts a worn building right. The plan is the
/// one for delivering materials to a site: fetch the repair material from a store, walk to the
/// building, work on it for a while. The builder's promise (kept in the building and in the
/// villager, both saved) stops two of them going to the same building, and at most
/// <c>wear.maxRepairs</c> go at once so the builders are never all taken from the building sites.
/// </summary>
public sealed partial class VillagerSystem
{
    private WearConfig Upkeep => _data.Config.Wear;

    /// <summary>Set by the simulation: the wear of buildings, for the effects on work.</summary>
    internal Buildings.WearSystem? Wear { get; set; }

    /// <summary>Percent of normal speed a workplace's work goes at, from the condition of the building (100 when not worn).</summary>
    private int WearPercent(int workplace) => Wear?.WorkPercent(workplace) ?? 100;

    /// <summary>Builder: the nearest worn building that needs repair and whose material is in store.</summary>
    private bool PlanRepair(int slot, int cell)
    {
        WearConfig wear = Upkeep;
        int below = Wear!.RepairBelowRaw;
        int best = -1;
        int bestCost = int.MaxValue;
        int bestStorage = -1;
        int underway = 0;
        for (int b = 0; b < _buildings.Slots.HighWater; b++)
        {
            if (!_buildings.Slots.IsAlive(b) || !_buildings.IsComplete(b))
            {
                continue;
            }

            BuildingDef def = _buildings.DefOf(b);
            if (def.Repair is not { } repair)
            {
                continue;
            }

            if (_buildings.RepairerOf(b) >= 0)
            {
                underway++;
                continue;
            }

            if (_buildings.ConditionOf(b) >= below)
            {
                continue;
            }

            int access = _buildings.AccessCell(b, cell);
            if (access < 0)
            {
                continue;
            }

            int cost = _coarse.Estimate(cell, access);
            if (cost >= bestCost)
            {
                continue;
            }

            // The material must be in a store this builder can reach, and carried in one trip.
            int storage = _buildings.TotalStock(repair.ResourceIndex) >= repair.Amount ? FindStock(cell, repair.ResourceIndex) : -1;
            if (storage < 0 || _buildings.AmountOf(storage, repair.ResourceIndex) < repair.Amount
                || repair.Amount * _data.Resources[repair.ResourceIndex].Weight > CarryOf(slot))
            {
                continue;
            }

            bestCost = cost;
            best = b;
            bestStorage = storage;
        }

        if (best < 0 || underway >= wear.MaxRepairs)
        {
            return false;
        }

        VillagerStore store = Store;
        RepairDef material = _buildings.DefOf(best).Repair!;
        int generation = _buildings.Slots.IdOf(best).Generation;
        _buildings.ClaimRepair(best, slot);
        store.RepairTarget[slot] = best;
        int storageAccess = _buildings.AccessCell(bestStorage, cell);
        store.Enqueue(slot, ActionType.MoveTo, storageAccess, 0);
        store.Enqueue(slot, ActionType.Withdraw, bestStorage, _buildings.Slots.IdOf(bestStorage).Generation, material.ResourceIndex, material.Amount);
        store.Enqueue(slot, ActionType.MoveTo, _buildings.AccessCell(best, storageAccess), 0);
        store.Enqueue(slot, ActionType.Repair, best, generation, wear.RepairTicks);
        return true;
    }

    /// <summary>One tick of the repair; at the end the material is used up and the building is as good as new.</summary>
    private void DoRepair(int slot, int front, long tick)
    {
        VillagerStore store = Store;
        int building = store.ActionTarget[front];
        if (!_buildings.Slots.IsAlive(new EntityId(building, store.ActionArg[front])) || !_buildings.IsComplete(building) || _buildings.RepairerOf(building) != slot)
        {
            store.PopFront(slot);
            ReleaseRepair(slot);
            return;
        }

        RepairDef repair = _buildings.DefOf(building).Repair!;
        if (store.CarryResource[slot] != repair.ResourceIndex || store.CarryAmount[slot] < repair.Amount)
        {
            store.PopFront(slot); // the material was lost on the way; what is carried goes back to a store as usual
            ReleaseRepair(slot);
            return;
        }

        int units = WorkUnits(slot, Bonus(SkillEffect.BuildSpeed));
        if (units == 0)
        {
            return;
        }

        store.ActionData1[front] -= units;
        if (store.ActionData1[front] > 0)
        {
            return;
        }

        store.CarryAmount[slot] -= repair.Amount;
        if (store.CarryAmount[slot] == 0)
        {
            store.CarryResource[slot] = -1;
        }

        _buildings.SetCondition(building, Buildings.BuildingStore.FullCondition);
        Events.Add(new SimEvent(SimEventType.BuildingRepaired, tick, building, _buildings.DefOf(building).Index));
        store.PopFront(slot);
        ReleaseRepair(slot);
    }

    /// <summary>Gives back the promise to repair a building (the repair is done, dropped or its builder is gone).</summary>
    private void ReleaseRepair(int slot)
    {
        VillagerStore store = Store;
        int target = store.RepairTarget[slot];
        if (target >= 0)
        {
            if (target < _buildings.Slots.HighWater && _buildings.Slots.IsAlive(target) && _buildings.RepairerOf(target) == slot)
            {
                _buildings.ReleaseRepair(target);
            }

            store.RepairTarget[slot] = -1;
        }
    }
}

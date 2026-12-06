using Banished2.Sim.Buildings;
using Banished2.Sim.Climate;
using Banished2.Sim.Data;
using Banished2.Sim.Entities;
using Banished2.Sim.Farming;

namespace Banished2.Sim.Villagers;

/// <summary>
/// Farmers: they sow their field cell by cell in spring and reap it cell by
/// cell once it is ripe, and carry the harvest to storage. Out of season they
/// do labourers' work, as in the original.
/// </summary>
public sealed partial class VillagerSystem
{
    private const int MonthsPerYear = 12;

    /// <summary>Set by the simulation once both exist.</summary>
    internal ClimateSystem? Climate { get; set; }

    private FarmingConfig Farming => _data.Config.Farming;

    /// <summary>Set by the simulation once both exist.</summary>
    internal SeedBank? Seeds { get; set; }

    private int HarvestOf(int field) => Farming.Crops[_buildings.CropOf(field)].ResourceIndex;

    private int MonthOf(long tick)
    {
        TimeConfig time = _data.Config.Time;
        return (int)(tick / time.TicksPerDay / time.DaysPerMonth % MonthsPerYear);
    }

    private bool PlanFarm(int slot, int cell, int field, long tick)
    {
        FarmingConfig farming = Farming;
        CropStage stage = _buildings.CropStageOf(field);
        int harvest = HarvestOf(field);
        int load = CarryOf(slot) / _data.Resources[harvest].Weight;
        bool busy = stage is CropStage.Sowing or CropStage.Ripe;
        bool full = _buildings.FreeWeight(field) < load;
        if (PlanHaulOut(slot, cell, field, harvest, evenPartLoad: !busy || full))
        {
            return true;
        }

        int generation = _buildings.Slots.IdOf(field).Generation;
        if (stage == CropStage.Sowing
            && FarmingSystem.InSowingSeason(farming, MonthOf(tick))
            && _temperatureC >= farming.PlantMinTemperatureC)
        {
            int number = _buildings.CropPlanted(field) + CoworkersAt(slot, field, ActionType.Sow);
            if (number < _buildings.Area(field))
            {
                Store.Enqueue(slot, ActionType.MoveTo, _buildings.FieldCell(field, number), 0);
                Store.Enqueue(slot, ActionType.Sow, field, generation, farming.SowTicksPerCell);
                return true;
            }
        }

        if (stage == CropStage.Ripe && !full)
        {
            int number = _buildings.CropHarvested(field) + CoworkersAt(slot, field, ActionType.Reap);
            if (number < _buildings.CropPlanted(field))
            {
                Store.Enqueue(slot, ActionType.MoveTo, _buildings.FieldCell(field, number), 0);
                Store.Enqueue(slot, ActionType.Reap, field, generation, farming.ReapTicksPerCell);
                return true;
            }
        }

        return false;
    }

    /// <summary>Co-workers whose plan ends with this kind of work on this building.</summary>
    private int CoworkersAt(int slot, int building, ActionType kind)
    {
        VillagerStore store = Store;
        int count = 0;
        for (int other = 0; other < store.Slots.HighWater; other++)
        {
            if (other != slot
                && store.Slots.IsAlive(other)
                && store.Workplace[other] == building
                && store.LastKind(other) == kind)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>One tick of sowing; the cell counts once the work is done.</summary>
    private void Sow(int slot, int front, long tick)
    {
        VillagerStore store = Store;
        int field = store.ActionTarget[front];
        if (!_buildings.Slots.IsAlive(new EntityId(field, store.ActionArg[front]))
            || WorkplaceOf(slot) != field
            || _buildings.CropStageOf(field) != CropStage.Sowing
            || _buildings.CropPlanted(field) >= _buildings.Area(field))
        {
            store.PopFront(slot);
            return;
        }

        int units = WorkUnits(slot);
        if (units == 0)
        {
            return;
        }

        store.ActionData1[front] -= units;
        if (store.ActionData1[front] > 0)
        {
            return;
        }

        store.PopFront(slot);
        int planted = _buildings.CropPlanted(field) + 1;
        CropStage stage = planted >= _buildings.Area(field) ? CropStage.Growing : CropStage.Sowing;
        _buildings.SetCrop(field, stage, _buildings.CropGrowth(field), planted, _buildings.CropHarvested(field), _buildings.CropHealth(field));
    }

    /// <summary>One tick of reaping; at the end the cell's yield goes into the field and the soil pays for it.</summary>
    private void Reap(int slot, int front, long tick)
    {
        VillagerStore store = Store;
        int field = store.ActionTarget[front];
        if (!_buildings.Slots.IsAlive(new EntityId(field, store.ActionArg[front]))
            || WorkplaceOf(slot) != field
            || _buildings.CropStageOf(field) != CropStage.Ripe
            || _buildings.CropHarvested(field) >= _buildings.CropPlanted(field))
        {
            store.PopFront(slot);
            return;
        }

        int units = WorkUnits(slot);
        if (units == 0)
        {
            return;
        }

        store.ActionData1[front] -= units;
        if (store.ActionData1[front] > 0)
        {
            return;
        }

        store.PopFront(slot);
        FarmingConfig farming = Farming;
        int harvested = _buildings.CropHarvested(field);
        int cell = _buildings.FieldCell(field, harvested);
        int fertility = _grid.Fertility[cell];
        CropDef kind = farming.Crops[_buildings.CropOf(field)];
        int crop = FarmingSystem.CellYield(farming, kind, fertility, _buildings.CropHealth(field), Climate?.Summer ?? SummerKind.Normal);
        int stored = _buildings.Deposit(field, kind.ResourceIndex, crop);
        if (stored < crop && store.CarryAmount[slot] == 0)
        {
            store.CarryResource[slot] = kind.ResourceIndex;
            store.CarryAmount[slot] = crop - stored;
        }

        _grid.SetFertility(cell, Math.Max(farming.MinFertility, fertility - farming.HarvestFertilityCost));
        harvested++;
        CropStage stage = harvested >= _buildings.CropPlanted(field) ? CropStage.Done : CropStage.Ripe;
        _buildings.SetCrop(field, stage, _buildings.CropGrowth(field), _buildings.CropPlanted(field), harvested, _buildings.CropHealth(field));
    }

    // --- Orchards (task 8.2) ----------------------------------------------------------

    private bool PlanOrchard(int slot, int cell, int orchard, long tick)
    {
        OrchardConfig config = _data.Config.Orchard;
        if (config.Trees.Length == 0)
        {
            return false;
        }

        int fruit = config.Trees[_buildings.CropOf(orchard)].ResourceIndex;
        CropStage stage = _buildings.CropStageOf(orchard);
        int load = CarryOf(slot) / _data.Resources[fruit].Weight;
        bool full = _buildings.FreeWeight(orchard) < load;
        if (PlanHaulOut(slot, cell, orchard, fruit, evenPartLoad: stage != CropStage.Ripe || full))
        {
            return true;
        }

        int generation = _buildings.Slots.IdOf(orchard).Generation;
        (_, _, int width, int height) = _buildings.RectOf(orchard);
        int trees = OrchardSystem.TreeCount(config, width, height);
        int planting = _buildings.CropPlanted(orchard) + CoworkersAt(slot, orchard, ActionType.PlantFruitTree);
        if (planting < trees && MonthOf(tick) <= 8 && _temperatureC >= Farming.PlantMinTemperatureC)
        {
            Store.Enqueue(slot, ActionType.MoveTo, OrchardSystem.TreeCell(_buildings, config, orchard, planting), 0);
            Store.Enqueue(slot, ActionType.PlantFruitTree, orchard, generation, config.PlantTicksPerTree);
            return true;
        }

        if (stage == CropStage.Ripe && !full)
        {
            int picking = _buildings.CropHarvested(orchard) + CoworkersAt(slot, orchard, ActionType.PickFruit);
            if (picking < _buildings.CropPlanted(orchard))
            {
                Store.Enqueue(slot, ActionType.MoveTo, OrchardSystem.TreeCell(_buildings, config, orchard, picking), 0);
                Store.Enqueue(slot, ActionType.PickFruit, orchard, generation, config.PickTicksPerTree);
                return true;
            }
        }

        return false;
    }

    /// <summary>True when the work of the front action is done (and it was popped); false while it goes on.</summary>
    private bool WorkDone(int slot, int front)
    {
        int units = WorkUnits(slot);
        if (units == 0)
        {
            return false;
        }

        Store.ActionData1[front] -= units;
        if (Store.ActionData1[front] > 0)
        {
            return false;
        }

        Store.PopFront(slot);
        return true;
    }

    private void PlantFruitTree(int slot, int front)
    {
        VillagerStore store = Store;
        int orchard = store.ActionTarget[front];
        if (!_buildings.Slots.IsAlive(new EntityId(orchard, store.ActionArg[front])) || WorkplaceOf(slot) != orchard)
        {
            store.PopFront(slot);
            return;
        }

        (_, _, int width, int height) = _buildings.RectOf(orchard);
        int planted = _buildings.CropPlanted(orchard);
        if (planted >= OrchardSystem.TreeCount(_data.Config.Orchard, width, height))
        {
            store.PopFront(slot);
            return;
        }

        if (WorkDone(slot, front))
        {
            _buildings.SetCrop(orchard, _buildings.CropStageOf(orchard), _buildings.CropGrowth(orchard), planted + 1, _buildings.CropHarvested(orchard), _buildings.CropHealth(orchard));
        }
    }

    private void PickFruit(int slot, int front)
    {
        VillagerStore store = Store;
        int orchard = store.ActionTarget[front];
        if (!_buildings.Slots.IsAlive(new EntityId(orchard, store.ActionArg[front]))
            || WorkplaceOf(slot) != orchard
            || _buildings.CropStageOf(orchard) != CropStage.Ripe
            || _buildings.CropHarvested(orchard) >= _buildings.CropPlanted(orchard))
        {
            store.PopFront(slot);
            return;
        }

        if (!WorkDone(slot, front))
        {
            return;
        }

        OrchardConfig config = _data.Config.Orchard;
        FruitTreeDef tree = config.Trees[_buildings.CropOf(orchard)];
        int fruit = OrchardSystem.TreeYield(config, tree, _buildings.OrchardAgeDays(orchard), _buildings.CropHealth(orchard), Climate?.Summer ?? SummerKind.Normal, Farming);
        int stored = _buildings.Deposit(orchard, tree.ResourceIndex, fruit);
        if (stored < fruit && store.CarryAmount[slot] == 0)
        {
            store.CarryResource[slot] = tree.ResourceIndex;
            store.CarryAmount[slot] = fruit - stored;
        }

        int harvested = _buildings.CropHarvested(orchard) + 1;
        CropStage stage = harvested >= _buildings.CropPlanted(orchard) ? CropStage.Done : CropStage.Ripe;
        _buildings.SetCrop(orchard, stage, _buildings.CropGrowth(orchard), _buildings.CropPlanted(orchard), harvested, _buildings.CropHealth(orchard));
    }
}

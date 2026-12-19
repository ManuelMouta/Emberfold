using Emberfold.Sim.Data;
using Emberfold.Sim.Entities;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Villagers;

/// <summary>
/// Herbalist and herbs (task 10.2): herbalists walk to a grown tree in their
/// circle, gather herbs under it (fewer where the forest is thin) and bring
/// them to the hut; villagers in poor health take one from storage.
/// </summary>
public sealed partial class VillagerSystem
{
    /// <summary>Grown trees (mature or old) in a herbalist's circle.</summary>
    public int GrownTreesAround(int hut)
    {
        (int bx, int by, int width, int height) = _buildings.RectOf(hut);
        int cx = bx + (width / 2);
        int cy = by + (height / 2);
        int radius = (int)(_buildings.DefOf(hut).WorkDiameter / 2);
        int trees = 0;
        for (int y = Math.Max(0, cy - radius); y <= Math.Min(_grid.Height - 1, cy + radius); y++)
        {
            int dy = y - cy;
            int row = y * _grid.Width;
            for (int x = Math.Max(0, cx - radius); x <= Math.Min(_grid.Width - 1, cx + radius); x++)
            {
                int dx = x - cx;
                int cell = row + x;
                if ((dx * dx) + (dy * dy) <= radius * radius
                    && Features.IsTree((FeatureKind)_grid.Feature[cell])
                    && Features.StageOf(_grid.FeatureData[cell]) >= TreeStage.Mature)
                {
                    trees++;
                }
            }
        }

        return trees;
    }

    private bool PlanHerbs(int slot, int cell, int hut, HerbalismDef herbalism)
    {
        int weight = _data.Resources[herbalism.ResourceIndex].Weight;
        bool room = !Enough(herbalism.ResourceIndex) && HasDestination(herbalism.ResourceIndex, cell, _now)
            && _buildings.FreeWeight(hut) >= herbalism.PerTrip * weight;
        if (PlanHaulOut(slot, cell, hut, herbalism.ResourceIndex, evenPartLoad: !room))
        {
            return true;
        }

        int access = _buildings.AccessCell(hut, cell);
        if (!room || access < 0)
        {
            return false;
        }

        // A grown tree somewhere in the circle: a few random tries, else by the hut.
        (int bx, int by, int width, int height) = _buildings.RectOf(hut);
        int radius = (int)(_buildings.DefOf(hut).WorkDiameter / 2);
        int target = access;
        for (int attempt = 0; attempt < 8; attempt++)
        {
            int x = bx + (width / 2) + _rng.NextInt(-radius, radius + 1);
            int y = by + (height / 2) + _rng.NextInt(-radius, radius + 1);
            if (!_grid.InBounds(x, y))
            {
                continue;
            }

            int tree = _grid.Index(x, y);
            if (Features.IsTree((FeatureKind)_grid.Feature[tree])
                && Features.StageOf(_grid.FeatureData[tree]) >= TreeStage.Mature
                && NextToTree(tree, cell) is int spot && spot >= 0)
            {
                target = spot;
                break;
            }
        }

        int generation = _buildings.Slots.IdOf(hut).Generation;
        Store.Enqueue(slot, ActionType.MoveTo, target, 0);
        Store.Enqueue(slot, ActionType.Herb, hut, generation, herbalism.WorkTicks, hut);
        Store.Enqueue(slot, ActionType.MoveTo, access, 0);
        Store.Enqueue(slot, ActionType.Deposit, hut, generation);
        return true;
    }

    /// <summary>A walkable cell next to a tree, reachable from where the villager stands, or -1.</summary>
    private int NextToTree(int tree, int from)
    {
        int x = tree % _grid.Width;
        int y = tree / _grid.Width;
        foreach ((int dx, int dy) in (ReadOnlySpan<(int, int)>)[(0, 1), (1, 0), (0, -1), (-1, 0)])
        {
            if (!_grid.InBounds(x + dx, y + dy))
            {
                continue;
            }

            int spot = _grid.Index(x + dx, y + dy);
            if (_nav.CostAt(spot) != Navigation.NavMap.Blocked && _nav.Reachable(from, spot))
            {
                return spot;
            }
        }

        return -1;
    }

    /// <summary>One tick of gathering herbs; at the end the villager carries the herbs found.</summary>
    private void GatherHerbs(int slot, int front)
    {
        VillagerStore store = Store;
        int hut = store.ActionTarget[front];
        if (!_buildings.Slots.IsAlive(new EntityId(hut, store.ActionArg[front])) || WorkplaceOf(slot) != hut
            || _buildings.DefOf(hut).Herbalism is not { } herbalism)
        {
            store.ClearPlan(slot);
            return;
        }

        int units = WorkUnits(slot);
        store.ActionData1[front] -= units;
        if (store.ActionData1[front] > 0)
        {
            return;
        }

        store.PopFront(slot);
        int found = herbalism.PerTrip * Math.Min(herbalism.ReferenceTrees, GrownTreesAround(hut)) / herbalism.ReferenceTrees;
        found = Boosted(found, SkillEffect.Herbs, _now);
        if (found > 0)
        {
            store.CarryResource[slot] = herbalism.ResourceIndex;
            store.CarryAmount[slot] = found;
        }
    }

    /// <summary>A villager in poor health takes a herb from storage.</summary>
    private bool PlanTakeHerb(int slot, int cell)
    {
        NeedsConfig needs = Needs;
        if (Store.Health[slot] * 100 >= needs.MaxHealth * needs.HerbBelowPercent
            || (Store.LastHerb[slot] != int.MinValue && Day(_now) - Store.LastHerb[slot] < needs.HerbEveryDays)
            || !StockedAnywhere(ResourceCategory.Medicine))
        {
            return false;
        }

        int storage = FindStockOfCategory(cell, ResourceCategory.Medicine);
        int access = storage < 0 ? -1 : _buildings.AccessCell(storage, cell);
        if (access < 0)
        {
            return false;
        }

        Store.Enqueue(slot, ActionType.MoveTo, access, 0);
        Store.Enqueue(slot, ActionType.TakeHerb, storage, _buildings.Slots.IdOf(storage).Generation);
        return true;
    }

    private void TakeHerb(int slot, int storage, int generation)
    {
        if (!_buildings.Slots.IsAlive(new EntityId(storage, generation)))
        {
            return;
        }

        for (int r = 0; r < _data.Resources.Count; r++)
        {
            if (_data.Resources[r].Category == ResourceCategory.Medicine && _buildings.Withdraw(storage, r, 1) == 1)
            {
                NeedsConfig needs = Needs;
                Store.Health[slot] = Math.Min(needs.MaxHealth, Store.Health[slot] + needs.HerbHeal);
                Store.LastHerb[slot] = Day(_now);
                return;
            }
        }
    }
}

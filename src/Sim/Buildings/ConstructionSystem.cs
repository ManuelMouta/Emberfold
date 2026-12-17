using Emberfold.Sim.Data;
using Emberfold.Sim.Navigation;
using Emberfold.Sim.Tasks;
using Emberfold.Sim.Villagers;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Buildings;

/// <summary>
/// Moves construction sites through their life: clearing the ground, waiting
/// for materials and builders, finishing. The work itself (carrying, building)
/// is done by villagers; this system checks the conditions and applies the
/// results, such as blocking the cells of a finished house or turning a
/// finished road into part of the map.
/// </summary>
public sealed class ConstructionSystem(GameData data, WorldGrid grid, NavMap nav, BuildingStore buildings, TaskBoard tasks, VillagerStore villagers, EventBuffer events)
{
    /// <summary>Clearing a site comes before ordinary gathering.</summary>
    public const int ClearingPriority = 1;

    /// <summary>Called when a site is placed: everything growing or lying on it is marked for removal.</summary>
    public void OnPlaced(int slot, long tick)
    {
        (int x, int y, int width, int height) = buildings.RectOf(slot);
        for (int cy = y; cy < y + height; cy++)
        {
            for (int cx = x; cx < x + width; cx++)
            {
                int index = grid.Index(cx, cy);
                var kind = (FeatureKind)grid.Feature[index];
                if (kind == FeatureKind.None)
                {
                    continue;
                }

                if (data.Feature(kind) is null)
                {
                    // Not something labourers gather (a berry bush): simply removed.
                    grid.ClearFeature(cx, cy);
                }
                else
                {
                    tasks.Create(TaskType.Gather, index, tick, ClearingPriority);
                }
            }
        }

        Advance(slot, tick);
    }

    public void Tick(long tick)
    {
        for (int slot = 0; slot < buildings.Slots.HighWater; slot++)
        {
            if (buildings.Slots.IsAlive(slot) && buildings.StateOf(slot) != BuildState.Complete)
            {
                Advance(slot, tick);
            }
        }
    }

    /// <summary>Adds builder work to a site; finishes it when the work is done.</summary>
    public void Work(int slot, int ticks, long tick)
    {
        buildings.AddLabor(slot, ticks);
        if (buildings.LaborDone(slot) >= buildings.LaborRequiredTicks(slot))
        {
            Complete(slot, tick);
        }
    }

    /// <summary>
    /// Removes a building or site. Materials delivered to an unfinished site
    /// come back in full; a finished building returns part of its cost, and a
    /// storage building's goods move to other storage. Returns are put straight
    /// into the nearest storage with room (nobody carries them).
    /// </summary>
    public void Demolish(int slot, long tick) => Remove(slot, tick, keepGoods: true);

    /// <summary>A building burnt down or blown away (Phase 13): everything in it is lost.</summary>
    internal void Destroy(int slot, long tick) => Remove(slot, tick, keepGoods: false);

    private void Remove(int slot, long tick, bool keepGoods)
    {
        if (!keepGoods)
        {
            buildings.Remove(slot);
            events.Add(new SimEvent(SimEventType.BuildingRemoved, tick, slot));
            return;
        }

        BuildingDef def = buildings.DefOf(slot);
        (int x, int y, _, _) = buildings.RectOf(slot);
        int near = grid.Index(x, y);
        if (def.LeavesPit)
        {
            // Its own ground is about to disappear: hand the goods out from beside it.
            int beside = buildings.NearestFreeCell(slot, near);
            near = beside >= 0 ? beside : near;
        }

        int cells = buildings.CellsOf(slot);
        bool complete = buildings.IsComplete(slot);
        int refundPercent = data.Config.Construction.DemolishRefundPercent;

        // Count first, remove, then hand out: the building must not receive its own goods back.
        int[] returned = new int[data.Resources.Count];
        for (int r = 0; r < returned.Length; r++)
        {
            returned[r] = buildings.AmountOf(slot, r); // stored goods, or materials delivered to a site
            if (complete)
            {
                returned[r] += buildings.Material(def.RequiredAmount(r, cells)) * refundPercent / 100;
            }
        }

        // Clearing orders on the site stay: the player can cancel them separately.
        buildings.Remove(slot);
        for (int r = 0; r < returned.Length; r++)
        {
            if (returned[r] > 0)
            {
                buildings.DistributeToStorage(r, returned[r], near);
            }
        }

        events.Add(new SimEvent(SimEventType.BuildingRemoved, tick, slot));
    }

    private void Advance(int slot, long tick)
    {
        if (buildings.StateOf(slot) == BuildState.Clearing)
        {
            if (!IsSiteClear(slot))
            {
                return;
            }

            buildings.SetState(slot, BuildState.Building);
        }

        // Sites that need neither materials nor work (stockpiles, fields) finish as soon as they are clear.
        if (buildings.StateOf(slot) == BuildState.Building
            && buildings.LaborRequiredTicks(slot) == 0
            && buildings.AllMaterialsDelivered(slot))
        {
            Complete(slot, tick);
        }
    }

    private bool IsSiteClear(int slot)
    {
        (int x, int y, int width, int height) = buildings.RectOf(slot);
        for (int cy = y; cy < y + height; cy++)
        {
            for (int cx = x; cx < x + width; cx++)
            {
                if (grid.Feature[grid.Index(cx, cy)] != (byte)FeatureKind.None)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private void Complete(int slot, long tick)
    {
        BuildingDef def = buildings.DefOf(slot);
        (int x, int y, int width, int height) = buildings.RectOf(slot);
        buildings.ClearMaterials(slot);

        if (def.BecomesRoad != RoadKind.None)
        {
            for (int cy = y; cy < y + height; cy++)
            {
                for (int cx = x; cx < x + width; cx++)
                {
                    // A dirt road over a better one keeps the better one.
                    var current = (RoadKind)grid.Road[grid.Index(cx, cy)];
                    if (current is RoadKind.None or RoadKind.Dirt || def.BecomesRoad is RoadKind.WoodenBridge or RoadKind.Tunnel)
                    {
                        grid.SetRoad(cx, cy, def.BecomesRoad);
                    }
                }
            }

            // A bridge or tunnel joins two sides: reachability changes.
            if (def.BecomesRoad is RoadKind.WoodenBridge or RoadKind.Tunnel)
            {
                nav.InvalidateRegions();
            }

            buildings.Remove(slot);
            events.Add(new SimEvent(SimEventType.BuildingCompleted, tick, -1, def.Index));
            return;
        }

        buildings.SetState(slot, BuildState.Complete);
        buildings.ApplyBlocking(slot, true);
        if (!def.Walkable)
        {
            EvictVillagers(slot, x, y, width, height);
        }

        events.Add(new SimEvent(SimEventType.BuildingCompleted, tick, slot, def.Index));
    }

    /// <summary>
    /// Villagers standing on the cells of a building that has just become solid
    /// are moved to the nearest free cell around it, and their current walk
    /// is re-planned. Without this they would be trapped inside.
    /// </summary>
    private void EvictVillagers(int building, int x, int y, int width, int height)
    {
        for (int slot = 0; slot < villagers.Slots.HighWater; slot++)
        {
            if (!villagers.Slots.IsAlive(slot))
            {
                continue;
            }

            bool inside = Inside(villagers.FromCell[slot]) || Inside(villagers.ToCell[slot]);
            if (!inside)
            {
                continue;
            }

            int exit = buildings.NearestFreeCell(building, villagers.FromCell[slot]);
            if (exit < 0)
            {
                continue;
            }

            villagers.FromCell[slot] = exit;
            villagers.ToCell[slot] = exit;
            villagers.Progress[slot] = 0;
            villagers.PathLength[slot] = 0;
            villagers.PathIndex[slot] = 0;
        }

        bool Inside(int cell)
        {
            int cx = cell % grid.Width;
            int cy = cell / grid.Width;
            return cx >= x && cx < x + width && cy >= y && cy < y + height;
        }
    }
}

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

    /// <summary>A neglected building falls down (task 32.6): what it held is saved, but it returns no materials.</summary>
    internal void Collapse(int slot, long tick) => Remove(slot, tick, keepGoods: true, refund: false);

    private void Remove(int slot, long tick, bool keepGoods, bool refund = true)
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
            if (complete && refund)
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
        if (def.Walkable)
        {
            buildings.ApplyBlocking(slot, true);
        }
        else
        {
            // Asked before the ground turns solid: afterwards the site's own region is gone.
            bool[] wereThere = VillagersInRegion(nav.RegionOf(grid.Index(x, y)));
            buildings.ApplyBlocking(slot, true);
            EvictVillagers(slot, x, y, width, height, wereThere);
        }

        events.Add(new SimEvent(SimEventType.BuildingCompleted, tick, slot, def.Index));
    }

    /// <summary>
    /// A closed-off piece of ground smaller than this is a pocket between buildings,
    /// not a part of the map somebody may rightly be left in.
    /// </summary>
    private const int PocketCells = 256;

    private bool[] VillagersInRegion(int region)
    {
        var there = new bool[villagers.Slots.HighWater];
        for (int slot = 0; slot < there.Length; slot++)
        {
            there[slot] = villagers.Slots.IsAlive(slot) && region != 0 && nav.RegionOf(villagers.FromCell[slot]) == region;
        }

        return there;
    }

    /// <summary>
    /// Villagers standing on the cells of a building that has just become solid
    /// are moved to a free cell around it, and so is anyone it has just shut in a
    /// pocket (task 30.3). Their current walk is re-planned. Without this they
    /// would be trapped, and starve next to a full barn.
    /// </summary>
    private void EvictVillagers(int building, int x, int y, int width, int height, bool[] wereThere)
    {
        int open = LargestRegionAround(x, y, width, height);
        for (int slot = 0; slot < wereThere.Length; slot++)
        {
            if (!villagers.Slots.IsAlive(slot))
            {
                continue;
            }

            int from = villagers.FromCell[slot];
            bool standsInside = Inside(from);
            int region = standsInside ? 0 : nav.RegionOf(from);
            bool pocket = region != 0 && region != open && nav.RegionSize(region) < PocketCells;
            if (!standsInside && !Inside(villagers.ToCell[slot]) && !(pocket && wereThere[slot]))
            {
                continue;
            }

            // Out on their own side when that is real ground, otherwise out into the open.
            int target = region != 0 && !pocket ? region : open;
            int exit = target == 0 ? -1 : buildings.CellInRegion(building, from, target);
            if (exit < 0)
            {
                exit = buildings.NearestFreeCell(building, from);
            }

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

    /// <summary>The biggest region touching the ring of cells around a footprint; 0 if every one is blocked.</summary>
    private int LargestRegionAround(int x, int y, int width, int height)
    {
        int best = 0;
        int bestSize = 0;
        for (int cy = y - 1; cy <= y + height; cy++)
        {
            for (int cx = x - 1; cx <= x + width; cx++)
            {
                bool onRing = cx == x - 1 || cx == x + width || cy == y - 1 || cy == y + height;
                if (!onRing || !grid.InBounds(cx, cy))
                {
                    continue;
                }

                int region = nav.RegionOf(grid.Index(cx, cy));
                if (region != 0 && nav.RegionSize(region) > bestSize)
                {
                    best = region;
                    bestSize = nav.RegionSize(region);
                }
            }
        }

        return best;
    }
}

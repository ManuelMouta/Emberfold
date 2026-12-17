using Emberfold.Sim.Data;
using Emberfold.Sim.Navigation;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Villagers;

/// <summary>
/// Foresters ("plant and fell" mode of the original): on alternate days a
/// forester prefers to fell the closest grown tree in the lodge's circle or
/// to plant a sapling on the closest free cell, falling back to the other.
/// Felled logs go to storage. Trees marked for labourers are left to them.
/// </summary>
public sealed partial class VillagerSystem
{
    private bool PlanForestry(int slot, int cell, int lodge, ForestryDef forestry, long tick)
    {
        bool fellFirst = ((tick / _data.Config.Time.TicksPerDay) + slot) % 2 == 0;
        return fellFirst
            ? PlanFell(slot, cell, lodge) || PlanPlant(slot, cell, lodge, forestry)
            : PlanPlant(slot, cell, lodge, forestry) || PlanFell(slot, cell, lodge);
    }

    private bool PlanFell(int slot, int cell, int lodge)
    {
        int tree = ClosestInCircle(slot, cell, lodge, ActionType.Fell, plant: false);
        if (tree < 0 || Enough(_data.Feature((FeatureKind)_grid.Feature[tree])!.ResourceIndex)
            || !HasDestination(_data.Feature((FeatureKind)_grid.Feature[tree])!.ResourceIndex, cell, _now))
        {
            return false;
        }

        FeatureDef feature = _data.Feature((FeatureKind)_grid.Feature[tree])!;
        Store.Enqueue(slot, ActionType.MoveTo, tree, 0);
        Store.Enqueue(slot, ActionType.Work, 0, feature.WorkTicks);
        Store.Enqueue(slot, ActionType.Fell, tree, 0);
        return true;
    }

    private bool PlanPlant(int slot, int cell, int lodge, ForestryDef forestry)
    {
        if (TreesInCircle(lodge) >= forestry.TargetTrees)
        {
            return false;
        }

        int spot = ClosestInCircle(slot, cell, lodge, ActionType.Plant, plant: true);
        if (spot < 0)
        {
            return false;
        }

        Store.Enqueue(slot, ActionType.MoveTo, spot, 0);
        Store.Enqueue(slot, ActionType.Work, 0, forestry.PlantTicks);
        Store.Enqueue(slot, ActionType.Plant, spot, (spot % 3) == 0 ? (int)FeatureKind.Conifer : (int)FeatureKind.Broadleaf);
        return true;
    }

    /// <summary>
    /// Closest cell in the lodge's circle that suits the job, reachable and
    /// not already some co-worker's target: a grown, unmarked tree to fell, or
    /// a free grass cell (not next to a building) to plant.
    /// </summary>
    private int ClosestInCircle(int slot, int cell, int lodge, ActionType job, bool plant)
    {
        (int bx, int by, int width, int height) = _buildings.RectOf(lodge);
        int centerX = bx + (width / 2);
        int centerY = by + (height / 2);
        int radius = (int)(_buildings.DefOf(lodge).WorkDiameter / 2);
        int x = cell % _grid.Width;
        int y = cell / _grid.Width;
        int best = -1;
        int bestDistance = int.MaxValue;
        for (int cy = Math.Max(1, centerY - radius); cy <= Math.Min(_grid.Height - 2, centerY + radius); cy++)
        {
            int dy = cy - centerY;
            for (int cx = Math.Max(1, centerX - radius); cx <= Math.Min(_grid.Width - 2, centerX + radius); cx++)
            {
                int dx = cx - centerX;
                if ((dx * dx) + (dy * dy) > radius * radius)
                {
                    continue;
                }

                int candidate = (cy * _grid.Width) + cx;
                if (!(plant ? CanPlant(candidate) : CanFell(candidate)))
                {
                    continue;
                }

                int distance = CoarseGraph.Octile(x, y, cx, cy);
                if (distance < bestDistance && _nav.Reachable(cell, candidate) && !CoworkerTargets(slot, lodge, job, candidate))
                {
                    bestDistance = distance;
                    best = candidate;
                }
            }
        }

        return best;
    }

    private bool CanFell(int cell)
    {
        var kind = (FeatureKind)_grid.Feature[cell];
        return Features.IsTree(kind) && Features.StageOf(_grid.FeatureData[cell]) >= TreeStage.Mature && !_tasks.IsMarked(cell);
    }

    private bool CanPlant(int cell)
    {
        if (_grid.Terrain[cell] != (byte)TerrainType.Grass || _grid.Feature[cell] != 0 || _grid.Road[cell] != 0)
        {
            return false;
        }

        // Keep a free ring around buildings, so no door is ever planted shut.
        int width = _grid.Width;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (_buildings.Occupancy[cell + (dy * width) + dx] != 0)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private int TreesInCircle(int lodge)
    {
        (int bx, int by, int width, int height) = _buildings.RectOf(lodge);
        int centerX = bx + (width / 2);
        int centerY = by + (height / 2);
        int radius = (int)(_buildings.DefOf(lodge).WorkDiameter / 2);
        int trees = 0;
        for (int cy = Math.Max(0, centerY - radius); cy <= Math.Min(_grid.Height - 1, centerY + radius); cy++)
        {
            int dy = cy - centerY;
            for (int cx = Math.Max(0, centerX - radius); cx <= Math.Min(_grid.Width - 1, centerX + radius); cx++)
            {
                int dx = cx - centerX;
                trees += (dx * dx) + (dy * dy) <= radius * radius && Features.IsTree((FeatureKind)_grid.Feature[(cy * _grid.Width) + cx]) ? 1 : 0;
            }
        }

        return trees;
    }

    private bool CoworkerTargets(int slot, int building, ActionType kind, int cell)
    {
        VillagerStore store = Store;
        for (int other = 0; other < store.Slots.HighWater; other++)
        {
            if (other != slot
                && store.Slots.IsAlive(other)
                && store.Workplace[other] == building
                && store.LastKind(other) == kind
                && store.ActionTarget[store.LastIndex(other)] == cell)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Fells the tree the forester stands on; the logs go into its hands.</summary>
    private void Fell(int slot, int cell, long tick)
    {
        VillagerStore store = Store;
        store.NextDecisionTick[slot] = tick;
        var kind = (FeatureKind)_grid.Feature[cell];
        FeatureDef? feature = _data.Feature(kind);
        if (store.FromCell[slot] != cell || feature is null || !CanFell(cell) || store.CarryAmount[slot] > 0)
        {
            return;
        }

        int units = Math.Min(feature.YieldByStage[(int)Features.StageOf(_grid.FeatureData[cell])], CarryOf(slot) / _data.Resources[feature.ResourceIndex].Weight);
        _grid.ClearFeature(cell % _grid.Width, cell / _grid.Width);
        if (units > 0)
        {
            store.CarryResource[slot] = feature.ResourceIndex;
            store.CarryAmount[slot] = units;
        }
    }

    private void PlantTree(int slot, int cell, int kind)
    {
        if (Store.FromCell[slot] == cell && CanPlant(cell))
        {
            _grid.SetFeature(cell % _grid.Width, cell / _grid.Width, (FeatureKind)kind, 1);
        }
    }
}

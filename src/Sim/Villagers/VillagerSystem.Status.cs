using Emberfold.Sim.Buildings;
using Emberfold.Sim.Data;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Villagers;

/// <summary>Why a building is not doing what it was built for (task 24.3). Not saved.</summary>
public enum StopReason : byte
{
    None = 0,

    // Building sites.
    Paused,
    NoBuilders,
    NoMaterials,

    // Finished workplaces.
    TurnedOff,
    NoWorkers,
    AtLimit,
    DepositSpent,
    NoInputs,
    NoRoom,
    OutOfReach,

    // Part of the year's or the land's ordinary run: explained in the panel, never flagged on the map.
    Snow,
    NoBerries,
    NoDeer,
}

/// <summary>A reason and, when it is about goods, which.</summary>
public readonly record struct BuildingStop(StopReason Reason, int Resource = -1)
{
    /// <summary>Whether the map should flag it: something the player can put right.</summary>
    public bool NeedsAttention => Reason is > StopReason.None and < StopReason.Snow;
}

/// <summary>
/// Read-only answers for the interface. Nothing here plans, draws a random
/// number or fills a cache the rules read: asking must never change a game.
/// </summary>
public sealed partial class VillagerSystem
{
    /// <summary>Counts the people assigned to each building into <paramref name="counts"/>, which must cover every building slot.</summary>
    public void CountWorkers(Span<int> counts)
    {
        counts.Clear();
        for (int slot = 0; slot < Store.Slots.HighWater; slot++)
        {
            int workplace = Store.Slots.IsAlive(slot) ? WorkplaceOf(slot) : -1;
            if (workplace >= 0)
            {
                counts[workplace]++;
            }
        }
    }

    /// <summary>
    /// Why the building stands still, the most basic reason first.
    /// <paramref name="workers"/> is how many are assigned to it.
    /// <paramref name="ordinary"/> also looks for the seasonal and terrain
    /// reasons, which take a scan of the work area.
    /// </summary>
    public BuildingStop StopOf(int building, int workers, bool ordinary = false)
    {
        if (!_buildings.Slots.IsAlive(building))
        {
            return default;
        }

        if (!_buildings.IsComplete(building))
        {
            return SiteStop(building);
        }

        if (!_buildings.IsWorkplace(building))
        {
            return default;
        }

        if (_buildings.WorkerLimit(building) == 0)
        {
            return new BuildingStop(StopReason.TurnedOff);
        }

        if (workers == 0)
        {
            return new BuildingStop(NobodyCanReach(building) ? StopReason.OutOfReach : StopReason.NoWorkers);
        }

        if (StoppedByLimit(building))
        {
            return new BuildingStop(StopReason.AtLimit);
        }

        BuildingDef def = _buildings.DefOf(building);
        if (def.Extraction is { } extraction && _buildings.ReserveOf(building) < extraction.Outputs[_buildings.CropOf(building)].ReserveCost)
        {
            return new BuildingStop(StopReason.DepositSpent);
        }

        if (_buildings.RecipeOf(building) is { } recipe)
        {
            foreach (ResourceAmount input in recipe.ResolvedInputs)
            {
                if (_buildings.AmountOf(building, input.ResourceIndex) < input.Amount && _buildings.TotalStock(input.ResourceIndex) < input.Amount)
                {
                    return new BuildingStop(StopReason.NoInputs, input.ResourceIndex);
                }
            }
        }

        int stuck = OutputWithNowhereToGo(building, def);
        if (stuck >= 0)
        {
            return new BuildingStop(StopReason.NoRoom, stuck);
        }

        return ordinary ? OrdinaryStop(building, def) : default;
    }

    /// <summary>Whether there are people of working age and not one of them can walk to the building (task 30.5).</summary>
    private bool NobodyCanReach(int building)
    {
        bool anyone = false;
        for (int slot = 0; slot < Store.Slots.HighWater; slot++)
        {
            if (!Store.Slots.IsAlive(slot))
            {
                continue;
            }

            int age = AgeOf(slot);
            if (age < Population.AdultAge || age >= Population.RetireAge)
            {
                continue;
            }

            if (_buildings.AccessCell(building, Store.FromCell[slot]) >= 0)
            {
                return false;
            }

            anyone = true;
        }

        return anyone;
    }

    private BuildingStop SiteStop(int site)
    {
        if (_buildings.IsPaused(site))
        {
            return new BuildingStop(StopReason.Paused);
        }

        for (int resource = 0; resource < _data.Resources.Count; resource++)
        {
            if (_buildings.MissingAmount(site, resource) > 0 && _buildings.TotalStock(resource) == 0)
            {
                return new BuildingStop(StopReason.NoMaterials, resource);
            }
        }

        return _buildings.StateOf(site) == BuildState.Building
            && _buildings.AllMaterialsDelivered(site)
            && _buildings.LaborDone(site) < _buildings.LaborRequiredTicks(site)
            && Store.CountWith(Profession.Builder) == 0
            ? new BuildingStop(StopReason.NoBuilders)
            : default;
    }

    /// <summary>The first thing the workplace makes that no storage (nor site) would take, once it can make no more without that; -1 if none.</summary>
    private int OutputWithNowhereToGo(int building, BuildingDef def)
    {
        if (def.IsMarket || def.IsTradingPost)
        {
            return -1;
        }

        Span<int> goods = stackalloc int[4];
        int count = CurrentGoods(building, def, goods);

        // Gathered by hand: nobody picks these up with nowhere to take them (task 24.1).
        bool byHand = false;
        if (def.Forestry is not null && _data.Feature(FeatureKind.Conifer) is { } conifer)
        {
            goods[count++] = conifer.ResourceIndex;
            byHand = true;
        }
        else if (def.Profession == Profession.Gatherer && _data.Feature(FeatureKind.BerryBush) is { } bush)
        {
            goods[count++] = bush.ResourceIndex;
            byHand = true;
        }
        else if (def.Herbalism is not null)
        {
            byHand = true;
        }

        for (int i = 0; i < count; i++)
        {
            int resource = goods[i];
            if (resource < 0 || _buildings.HasRoomFor(resource) || _buildings.AnySiteMissing(resource))
            {
                continue;
            }

            // Whoever stores what they make can go on until their own space is full.
            int weight = _data.Resources[resource].Weight;
            if (byHand || (_buildings.AmountOf(building, resource) > 0 && _buildings.FreeWeight(building) < weight * 10))
            {
                return resource;
            }
        }

        return -1;
    }

    private BuildingStop OrdinaryStop(int building, BuildingDef def)
    {
        (int bx, int by, int width, int height) = _buildings.RectOf(building);
        int centerX = bx + (width / 2);
        int centerY = by + (height / 2);
        int radius = (int)(def.WorkDiameter / 2);

        if (def.Profession == Profession.Gatherer)
        {
            if (_snowPercent >= _config.SnowStopsForagingPercent)
            {
                return new BuildingStop(StopReason.Snow);
            }

            for (int y = Math.Max(0, centerY - radius); y <= Math.Min(_grid.Height - 1, centerY + radius); y++)
            {
                for (int x = Math.Max(0, centerX - radius); x <= Math.Min(_grid.Width - 1, centerX + radius); x++)
                {
                    int cell = (y * _grid.Width) + x;
                    if (((x - centerX) * (x - centerX)) + ((y - centerY) * (y - centerY)) <= radius * radius
                        && _grid.Feature[cell] == (byte)FeatureKind.BerryBush && _grid.FeatureData[cell] > 0)
                    {
                        return default;
                    }
                }
            }

            return new BuildingStop(StopReason.NoBerries);
        }

        if (def.Hunt is not null && Deer is { } deer)
        {
            for (int d = 0; d < deer.Slots.HighWater; d++)
            {
                if (!deer.Slots.IsAlive(d))
                {
                    continue;
                }

                int dx = (deer.Cell[d] % _grid.Width) - centerX;
                int dy = (deer.Cell[d] / _grid.Width) - centerY;
                if ((dx * dx) + (dy * dy) <= radius * radius)
                {
                    return default;
                }
            }

            return new BuildingStop(StopReason.NoDeer);
        }

        return default;
    }
}

using Emberfold.Sim.Data;
using Emberfold.Sim.Navigation;

namespace Emberfold.Sim.Villagers;

/// <summary>
/// Markets (task 11.1): vendors bring every kind of consumer good from the
/// storehouses with a handcart, a little of each up to a target, so one stop
/// at the market has all the food groups; villagers whose circle it covers
/// take from it first. Goods only ever go from storage to market.
/// </summary>
public sealed partial class VillagerSystem
{
    /// <summary>The closest market whose circle covers the cell and that holds the category, or -1.</summary>
    private int MarketInReach(int cell, ResourceCategory category)
    {
        int x = cell % _grid.Width;
        int y = cell / _grid.Width;
        int best = -1;
        int bestDistance = int.MaxValue;
        for (int b = 0; b < _buildings.Slots.HighWater; b++)
        {
            if (!_buildings.Slots.IsAlive(b) || !_buildings.IsComplete(b) || !_buildings.DefOf(b).IsMarket
                || _buildings.AmountOfCategory(b, category) == 0)
            {
                continue;
            }

            if (_buildings.AccessCell(b, cell) < 0)
            {
                continue; // across the water, however close it looks
            }

            (int bx, int by, int w, int h) = _buildings.RectOf(b);
            int dx = x - (bx + (w / 2));
            int dy = y - (by + (h / 2));
            int radius = (int)(_buildings.DefOf(b).WorkDiameter / 2);
            int distance = (dx * dx) + (dy * dy);
            if (distance <= radius * radius && distance < bestDistance)
            {
                best = b;
                bestDistance = distance;
            }
        }

        return best;
    }

    /// <summary>Whether some finished storehouse (not a market) holds the resource: a cheap check before the walk-ranked search.</summary>
    private bool InStorehouses(int resource)
    {
        for (int b = 0; b < _buildings.Slots.HighWater; b++)
        {
            if (_buildings.Slots.IsAlive(b) && _buildings.IsComplete(b) && _buildings.DefOf(b).IsStorage
                && !_buildings.DefOf(b).IsMarket && _buildings.AmountOf(b, resource) > 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a market sells goods of this category (what villagers consume).</summary>
    private static bool Sold(ResourceCategory category) => category is not ResourceCategory.Material;

    /// <summary>
    /// Vendor: the good the market is shortest of (by weight, against the
    /// target) that some storehouse holds; a cartload of it from the closest one.
    /// </summary>
    private bool PlanVend(int slot, int cell, int market)
    {
        int target = _data.Config.Market.WeightPerGood;
        int best = -1;
        int bestShort = 0;
        for (int r = 0; r < _data.Resources.Count; r++)
        {
            ResourceDef resource = _data.Resources[r];
            if (!Sold(resource.Category) || !_buildings.Accepts(market, r))
            {
                continue;
            }

            int have = (_buildings.AmountOf(market, r) + _buildings.ReservedAmount(market, r)) * resource.Weight;
            int shortfall = target - have;
            if (shortfall > bestShort && InStorehouses(r))
            {
                best = r;
                bestShort = shortfall;
            }
        }

        if (best < 0)
        {
            return false;
        }

        int storage = FindStock(cell, best);
        if (storage < 0)
        {
            return false; // what the market is short of is out of reach
        }

        int weight = _data.Resources[best].Weight;
        int amount = Math.Min(
            Math.Min(bestShort / weight, CarryOf(slot) / weight),
            Math.Min(_buildings.AmountOf(storage, best), _buildings.FreeWeight(market) / weight));
        int storageAccess = _buildings.AccessCell(storage, cell);
        int marketAccess = storageAccess < 0 ? -1 : _buildings.AccessCell(market, storageAccess);
        if (amount <= 0 || marketAccess < 0)
        {
            return false;
        }

        // Promised to the market, as goods for a house are (see PlanRestock).
        VillagerStore store = Store;
        int generation = _buildings.Slots.IdOf(market).Generation;
        _buildings.Reserve(market, best, amount);
        store.SiteSlot[slot] = market;
        store.SiteGeneration[slot] = generation;
        store.SiteResource[slot] = best;
        store.SiteAmount[slot] = amount;
        store.Enqueue(slot, ActionType.MoveTo, storageAccess, 0);
        store.Enqueue(slot, ActionType.Withdraw, storage, _buildings.Slots.IdOf(storage).Generation, best, amount);
        store.Enqueue(slot, ActionType.MoveTo, marketAccess, 0);
        store.Enqueue(slot, ActionType.Deposit, market, generation);
        return true;
    }
}

/// <summary>Traders at a trading post (task 11.2).</summary>
public sealed partial class VillagerSystem
{
    /// <summary>The trading posts and their merchants (set by the simulation).</summary>
    public Trade.TradeSystem? Trade { get; set; }

    /// <summary>
    /// Trader: goods above the post's targets (bought from merchants, or a
    /// lowered target) go to storage first; then a cartload of the good furthest
    /// below its target comes from the storehouses.
    /// </summary>
    private bool PlanTrade(int slot, int cell, int post)
    {
        if (Trade is null)
        {
            return false;
        }

        VillagerStore store = Store;
        int access = _buildings.AccessCell(post, cell);
        if (access < 0)
        {
            return false;
        }

        int generation = _buildings.Slots.IdOf(post).Generation;
        for (int r = 0; r < _data.Resources.Count; r++)
        {
            int extra = _buildings.AmountOf(post, r) - Trade.TargetOf(post, r);
            if (extra <= 0)
            {
                continue;
            }

            int storage = FindStorage(access, r);
            int storageAccess = storage < 0 ? -1 : _buildings.AccessCell(storage, access);
            int amount = Math.Min(extra, CarryOf(slot) / _data.Resources[r].Weight);
            if (storageAccess < 0 || amount <= 0)
            {
                continue;
            }

            store.Enqueue(slot, ActionType.MoveTo, access, 0);
            store.Enqueue(slot, ActionType.Withdraw, post, generation, r, amount);
            store.Enqueue(slot, ActionType.MoveTo, storageAccess, 0);
            store.Enqueue(slot, ActionType.Deposit, storage, _buildings.Slots.IdOf(storage).Generation);
            return true;
        }

        int best = -1;
        int bestShort = 0;
        for (int r = 0; r < _data.Resources.Count; r++)
        {
            int shortfall = (Trade.TargetOf(post, r) - _buildings.AmountOf(post, r) - _buildings.ReservedAmount(post, r)) * _data.Resources[r].Weight;
            if (shortfall > bestShort && InStorehouses(r))
            {
                best = r;
                bestShort = shortfall;
            }
        }

        if (best < 0)
        {
            return false;
        }

        int source = FindStock(cell, best);
        if (source < 0)
        {
            return false; // what the post is short of is out of reach
        }

        int weight = _data.Resources[best].Weight;
        int load = Math.Min(
            Math.Min(bestShort / weight, CarryOf(slot) / weight),
            Math.Min(_buildings.AmountOf(source, best), _buildings.FreeWeight(post) / weight));
        int sourceAccess = _buildings.AccessCell(source, cell);
        int postAccess = sourceAccess < 0 ? -1 : _buildings.AccessCell(post, sourceAccess);
        if (load <= 0 || postAccess < 0)
        {
            return false;
        }

        _buildings.Reserve(post, best, load);
        store.SiteSlot[slot] = post;
        store.SiteGeneration[slot] = generation;
        store.SiteResource[slot] = best;
        store.SiteAmount[slot] = load;
        store.Enqueue(slot, ActionType.MoveTo, sourceAccess, 0);
        store.Enqueue(slot, ActionType.Withdraw, source, _buildings.Slots.IdOf(source).Generation, best, load);
        store.Enqueue(slot, ActionType.MoveTo, postAccess, 0);
        store.Enqueue(slot, ActionType.Deposit, post, generation);
        return true;
    }
}

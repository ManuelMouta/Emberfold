using Emberfold.Sim.Disasters;
using Emberfold.Sim.Entities;

namespace Emberfold.Sim.Villagers;

/// <summary>Fighting fires (task 13.1): the healthy run to a fire near them with buckets of water.</summary>
public sealed partial class VillagerSystem
{
    /// <summary>Ticks between looks for villagers to send to the fires.</summary>
    private const int RecruitEveryTicks = 25;

    private int[] _fighters = new int[8];
    private bool[] _hasWater = new bool[8];

    public FireSystem? Fire { get; set; }

    /// <summary>
    /// Every so often while something burns: those whose fire is out stop,
    /// and healthy adults within reach of a fire with water near it (and
    /// fewer than the most fighters) drop what they do and come.
    /// </summary>
    private void RecruitFirefighters(long tick)
    {
        FireSystem? fire = Fire;
        if (fire is null || fire.Count == 0 || tick % RecruitEveryTicks != 0)
        {
            return;
        }

        int fires = fire.Count;
        if (_fighters.Length < fires)
        {
            _fighters = new int[fires * 2];
            _hasWater = new bool[fires * 2];
        }

        VillagerStore store = Store;
        for (int i = 0; i < fires; i++)
        {
            _fighters[i] = 0;
            int slot = fire.SlotAt(i);
            (int x, int y, _, _) = _buildings.RectOf(slot);
            _hasWater[i] = fire.WaterFor(slot, _grid.Index(x, y)) >= 0;
        }

        for (int v = 0; v < store.Slots.HighWater; v++)
        {
            if (store.Slots.IsAlive(v) && store.FireTarget[v] >= 0)
            {
                int index = fire.IndexOf(store.FireTarget[v]);
                if (index < 0)
                {
                    store.FireTarget[v] = -1;
                }
                else
                {
                    _fighters[index]++;
                }
            }
        }

        Data.FireConfig config = _data.Config.Fire;
        Data.NeedsConfig needs = Needs;
        for (int v = 0; v < store.Slots.HighWater; v++)
        {
            if (!store.Slots.IsAlive(v) || store.FireTarget[v] >= 0 || store.Disease[v] != 0 || AgeOf(v) < Population.AdultAge
                || store.Warmth[v] <= needs.FreezingAt || store.Fullness[v] <= needs.StarvingAt)
            {
                continue;
            }

            int cell = store.FromCell[v];
            int x = cell % _grid.Width;
            int y = cell / _grid.Width;
            int best = -1;
            int bestDistance = config.FightRadius + 1;
            for (int i = 0; i < fires; i++)
            {
                if (!_hasWater[i] || _fighters[i] >= config.MaxFighters)
                {
                    continue;
                }

                (int fx, int fy, int width, int height) = _buildings.RectOf(fire.SlotAt(i));
                int distance = Math.Max(Math.Abs(fx + (width / 2) - x), Math.Abs(fy + (height / 2) - y));
                if (distance < bestDistance)
                {
                    best = i;
                    bestDistance = distance;
                }
            }

            if (best >= 0)
            {
                store.FireTarget[v] = fire.SlotAt(best);
                _fighters[best]++;
                DropPlanForNeeds(v, tick);
            }
        }
    }

    /// <summary>To the water near the fire, fill a bucket, run back and throw it.</summary>
    private bool PlanFightFire(int slot, int cell)
    {
        VillagerStore store = Store;
        int target = store.FireTarget[slot];
        FireSystem? fire = Fire;
        int water = fire is not null && fire.IsBurning(target) ? fire.WaterFor(target, cell) : -1;
        int access = water < 0 ? -1 : _buildings.AccessCell(target, water);
        if (access < 0 || !_nav.Reachable(cell, water) || !_nav.Reachable(water, access))
        {
            store.FireTarget[slot] = -1;
            return false;
        }

        Data.FireConfig config = _data.Config.Fire;
        store.Enqueue(slot, ActionType.MoveTo, water, 0);
        store.Enqueue(slot, ActionType.FetchWater, water, 0, config.FetchTicks);
        store.Enqueue(slot, ActionType.MoveTo, access, 0);
        store.Enqueue(slot, ActionType.Douse, target, _buildings.Slots.IdOf(target).Generation, config.DouseTicks);
        return true;
    }

    private void Douse(int slot, int front, long tick)
    {
        VillagerStore store = Store;
        int target = store.ActionTarget[front];
        if (!_buildings.Slots.IsAlive(new EntityId(target, store.ActionArg[front])) || Fire is null || !Fire.IsBurning(target))
        {
            store.PopFront(slot);
            return;
        }

        if (--store.ActionData1[front] <= 0)
        {
            Fire.Douse(target, tick, Events);
            store.PopFront(slot);
        }
    }
}

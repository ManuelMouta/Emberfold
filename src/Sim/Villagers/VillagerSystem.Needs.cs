using Emberfold.Sim.Core;
using Emberfold.Sim.Data;
using Emberfold.Sim.Entities;

namespace Emberfold.Sim.Villagers;

/// <summary>
/// Hunger, cold, health and homes. Villagers eat at home (or, when the house
/// is empty, at the nearest storage), warm up by their own fire, keep their
/// house stocked with food and firewood, and die of starvation or cold.
/// </summary>
/// <remarks>
/// Hunger: below the threshold (or earlier, when choosing what to do, if the
/// food is far) a villager drops whatever it is doing, keeping what it
/// carries, and goes to eat. Cold has two thresholds: below the first a
/// villager warms up the next time it chooses what to do; below the second it
/// drops its work. Houses burn firewood only when someone lives there and it
/// is cold outside.
/// </remarks>
public sealed partial class VillagerSystem
{
    private int[] _residents = [];
    private int[] _familyHome = [];
    private int[] _familySize = [];
    private int _nextFamily;
    private int _coldDegrees;
    private int _temperatureC;
    private int _snowPercent;
    private int _snowSlowdown;
    private long _foodCheckTick = -1;
    private bool _foodInStorage;

    /// <summary>Set by the simulation once both exist.</summary>
    internal EventBuffer Events { get; set; } = null!;

    /// <summary>Whole degrees below the cold threshold right now (0 when it is not cold).</summary>
    public int ColdDegrees => _coldDegrees;

    private NeedsConfig Needs => _data.Config.Needs;

    /// <summary>A new household id; members of a household share a house.</summary>
    public int NewFamily() => _nextFamily++;

    /// <summary>Households created so far (some may have died out).</summary>
    public int FamilyCount => _nextFamily;

    /// <summary>The villager's house slot if it still stands, or -1.</summary>
    public int HomeOf(int slot)
    {
        int home = Store.Home[slot];
        return home >= 0 && _buildings.Slots.IsAlive(new EntityId(home, Store.HomeGeneration[slot])) && _buildings.IsHouse(home)
            ? home
            : -1;
    }

    /// <summary>People living in a house.</summary>
    public int ResidentsOf(int house)
    {
        int count = 0;
        for (int slot = 0; slot < Store.Slots.HighWater; slot++)
        {
            count += Store.Slots.IsAlive(slot) && HomeOf(slot) == house ? 1 : 0;
        }

        return count;
    }

    private void InitNeeds(int slot)
    {
        NeedsConfig needs = Needs;

        // Staggered so the first settlers do not all go to eat at once.
        Store.Fullness[slot] = needs.MaxFullness - ((slot * 131) % Math.Max(1, (needs.MaxFullness - needs.HungryAt) / 2));
        Store.Warmth[slot] = needs.MaxWarmth;
        Store.Health[slot] = needs.MaxHealth;
        Store.Happiness[slot] = Mood.Start;
        int today = Day(_now);
        for (int g = 0; g < VillagerStore.FoodGroups; g++)
        {
            Store.LastAte[(slot * VillagerStore.FoodGroups) + g] = today; // newcomers start well fed
        }
    }

    /// <summary>
    /// Starving with food in hand (fetching it for home, carrying a harvest):
    /// eat a meal of it on the spot. What is left still goes where it was going.
    /// </summary>
    private bool EatWhatIsCarried(int slot)
    {
        VillagerStore store = Store;
        int resource = store.CarryResource[slot];
        if (store.CarryAmount[slot] <= 0 || resource < 0 || _data.Resources[resource].Category != ResourceCategory.Food)
        {
            return false;
        }

        NeedsConfig needs = Needs;
        int eaten = Math.Min(needs.MealSize, store.CarryAmount[slot]);
        store.CarryAmount[slot] -= eaten;
        store.Fullness[slot] = Math.Min(needs.MaxFullness, eaten * needs.MealTicks / needs.MealSize);
        FoodGroup group = _data.Resources[resource].Group;
        if (group != FoodGroup.None)
        {
            store.LastAte[(slot * VillagerStore.FoodGroups) + (int)group - 1] = Day(_now);
        }

        if (store.CarryAmount[slot] == 0)
        {
            store.CarryResource[slot] = -1;
        }

        return true;
    }

    // --- Coats (task 9.1) ---------------------------------------------------------

    /// <summary>
    /// Warmth lost this tick outdoors in the cold: less in a coat, which wears
    /// out as it is used; a worn-out coat is thrown away.
    /// </summary>
    private int ColdFelt(int slot)
    {
        VillagerStore store = Store;
        int coat = store.Coat[slot];
        if (coat < 0)
        {
            return _coldDegrees;
        }

        if (--store.CoatWear[slot] <= 0)
        {
            store.Coat[slot] = -1;
            store.CoatWear[slot] = 0;
        }

        // Task 21.8: the warm coats (those that let through under half the cold) can let through less.
        int through = _data.Resources[coat].CoatColdPercent;
        through -= through < 50 ? Bonus(SkillEffect.WarmCoats) : 0;
        return Math.Max(1, _coldDegrees * through / 100);
    }

    /// <summary>No coat and there are coats in a storage: go and put one on (like a tool, but everyone needs one).</summary>
    private bool PlanTakeCoat(int slot, int cell)
    {
        if (!StockedAnywhere(ResourceCategory.Clothing))
        {
            return false;
        }

        int storage = FindStockOfCategory(cell, ResourceCategory.Clothing);
        int access = storage < 0 ? -1 : _buildings.AccessCell(storage, cell);
        if (access < 0)
        {
            return false;
        }

        Store.Enqueue(slot, ActionType.MoveTo, access, 0);
        Store.Enqueue(slot, ActionType.TakeCoat, storage, _buildings.Slots.IdOf(storage).Generation);
        return true;
    }

    /// <summary>Puts on the warmest coat in the storage.</summary>
    private void TakeCoat(int slot, int storage, int generation)
    {
        if (!_buildings.Slots.IsAlive(new EntityId(storage, generation)))
        {
            return;
        }

        int best = -1;
        for (int r = 0; r < _data.Resources.Count; r++)
        {
            ResourceDef resource = _data.Resources[r];
            if (resource.Category == ResourceCategory.Clothing && _buildings.AmountOf(storage, r) > 0
                && (best < 0 || resource.CoatColdPercent < _data.Resources[best].CoatColdPercent))
            {
                best = r;
            }
        }

        if (best >= 0 && _buildings.Withdraw(storage, best, 1) == 1)
        {
            Store.Coat[slot] = best;
            Store.CoatWear[slot] = _data.Resources[best].CoatDurabilityTicks * (100 + Bonus(SkillEffect.CoatLife)) / 100;
        }
    }

    // --- Diet (task 8.6) ---------------------------------------------------------

    /// <summary>Set when loading a save from before the diet: everyone counts as having eaten everything today.</summary>
    private bool _dietPending;

    private int Day(long tick) => (int)(tick / _data.Config.Time.TicksPerDay);

    private void FillDiet()
    {
        _dietPending = false;
        int today = Day(_now);
        int[] lastAte = Store.LastAte;
        for (int i = 0; i < lastAte.Length; i++)
        {
            lastAte[i] = lastAte[i] == int.MinValue ? today : lastAte[i];
        }
    }

    /// <summary>Food groups eaten within the diet window (0-4).</summary>
    public int DietGroupsOf(int slot)
    {
        int since = Day(_now) - Needs.DietWindowDays;
        int groups = 0;
        int first = slot * VillagerStore.FoodGroups;
        for (int g = 0; g < VillagerStore.FoodGroups; g++)
        {
            groups += Store.LastAte[first + g] >= since ? 1 : 0;
        }

        // A herb taken lately stands in for one missing group (task 10.2).
        return groups < VillagerStore.FoodGroups && Store.LastHerb[slot] >= since ? groups + 1 : groups;
    }

    /// <summary>Highest health a villager can reach on their current diet.</summary>
    public int HealthCapOf(int slot)
    {
        NeedsConfig needs = Needs;
        return needs.MaxHealth * Math.Min(100, needs.DietBasePercent + (DietGroupsOf(slot) * needs.DietPercentPerGroup)) / 100;
    }

    /// <summary>When a food group was last eaten (day), or int.MaxValue for food without a group.</summary>
    private int LastAteGroup(int slot, int resource)
    {
        FoodGroup group = _data.Resources[resource].Group;
        return group == FoodGroup.None ? int.MaxValue : Store.LastAte[(slot * VillagerStore.FoodGroups) + (int)group - 1];
    }

    /// <summary>
    /// The food to eat from a building: the one whose group was eaten longest
    /// ago, then the most plentiful (as in the original, people seek variety).
    /// </summary>
    private int ChooseFood(int slot, int building)
    {
        int best = -1;
        int bestDay = int.MaxValue;
        int bestAmount = 0;
        for (int r = 0; r < _data.Resources.Count; r++)
        {
            int amount = _buildings.AmountOf(building, r);
            if (amount <= 0 || _data.Resources[r].Category != ResourceCategory.Food)
            {
                continue;
            }

            int day = LastAteGroup(slot, r);
            if (day < bestDay || (day == bestDay && amount > bestAmount))
            {
                best = r;
                bestDay = day;
                bestAmount = amount;
            }
        }

        return best;
    }

    /// <summary>
    /// The food to bring home from a storage: the group the house has least
    /// of (counting what is on its way), then the most plentiful in storage.
    /// </summary>
    private int ChooseFoodToFetch(int storage, int home)
    {
        Span<int> atHome = stackalloc int[VillagerStore.FoodGroups + 1];
        for (int r = 0; r < _data.Resources.Count; r++)
        {
            ResourceDef resource = _data.Resources[r];
            if (resource.Category == ResourceCategory.Food)
            {
                atHome[(int)resource.Group] += _buildings.AmountOf(home, r) + _buildings.ReservedAmount(home, r);
            }
        }

        int best = -1;
        int bestHome = int.MaxValue;
        int bestAmount = 0;
        for (int r = 0; r < _data.Resources.Count; r++)
        {
            int amount = _buildings.AmountOf(storage, r);
            if (amount <= 0 || _data.Resources[r].Category != ResourceCategory.Food)
            {
                continue;
            }

            int home_ = atHome[(int)_data.Resources[r].Group];
            if (home_ < bestHome || (home_ == bestHome && amount > bestAmount))
            {
                best = r;
                bestHome = home_;
                bestAmount = amount;
            }
        }

        return best;
    }

    private void SetWeather(float temperatureC)
    {
        _temperatureC = (int)MathF.Floor(temperatureC);
        _coldDegrees = Math.Max(0, Needs.ColdBelowC - _temperatureC);
        _snowPercent = Climate is null ? 0 : (int)(Climate.SnowDepth * 100f);
        _snowSlowdown = _snowPercent * _config.SnowSlowdownPercent / 100;
    }

    // --- Body --------------------------------------------------------------------

    private int _appetitePercent = 100;
    private int _outbreakPercent = 100;

    /// <summary>The difficulty's rules for appetite and illness (task 16.1); nothing here is saved.</summary>
    internal void SetDifficulty(DifficultyDef difficulty)
    {
        _appetitePercent = difficulty.AppetitePercent;
        _outbreakPercent = difficulty.OutbreakPercent;
        _demandPercent = difficulty.DemandPercent;
        _emigrationPercent = difficulty.EmigrationPercent;
    }

    /// <summary>
    /// The difficulty's appetite as whole ticks: +1 on that share of ticks over
    /// 100% (a hungrier village), -1 on the share under it. Spread over the
    /// villagers by slot, so nothing depends on a global tick.
    /// </summary>
    private int HungerExtra(int slot, long tick)
    {
        int turn = (int)((tick + slot) % 100);
        int appetite = _appetitePercent * (100 - Bonus(SkillEffect.Appetite)) / 100;
        return appetite > 100 ? (turn < appetite - 100 ? 1 : 0) : (turn < 100 - appetite ? -1 : 0);
    }

    /// <summary>Hunger, cold and health for one tick; false when the villager died.</summary>
    private bool UpdateNeeds(int slot, long tick)
    {
        VillagerStore store = Store;
        NeedsConfig needs = Needs;

        // In a hospital bed patients are fed and kept warm (task 10.3).
        bool inBed = store.FrontKind(slot) == ActionType.Treat;
        if (inBed || store.Fullness[slot] > 0)
        {
            store.Fullness[slot] = Math.Max(0, store.Fullness[slot] - (inBed ? 0 : 1 + HungerExtra(slot, tick)));
        }
        else if (!EatWhatIsCarried(slot))
        {
            store.Health[slot] -= needs.StarvationDamage;
        }

        if (_coldDegrees > 0 && !inBed)
        {
            if (store.FrontKind(slot) != ActionType.WarmUp)
            {
                if (store.Warmth[slot] > 0)
                {
                    store.Warmth[slot] = Math.Max(0, store.Warmth[slot] - ColdFelt(slot));
                }
                else
                {
                    store.Health[slot] -= needs.FreezingDamage;
                }
            }
        }
        else if (store.Warmth[slot] < needs.MaxWarmth)
        {
            store.Warmth[slot] = Math.Min(needs.MaxWarmth, store.Warmth[slot] + needs.WarmthRecoveryPerTick);
        }

        if (store.Health[slot] <= 0)
        {
            // Hunger and cold first: an illness alone costs one heart, so a patient
            // at no health was starving or freezing too (tests must see that).
            Kill(slot, tick, store.Fullness[slot] == 0 ? DeathCause.Starvation
                : store.Warmth[slot] == 0 ? DeathCause.Cold
                : store.Disease[slot] != 0 ? DeathCause.Disease
                : DeathCause.Cold);
            return false;
        }

        // Fed and warm, health drifts towards what the diet allows (up or down).
        if (store.Fullness[slot] > 0
            && store.Warmth[slot] > 0
            && store.Disease[slot] == 0
            && (tick + slot) % needs.RecoveryEveryTicks == 0)
        {
            int cap = HealthCapOf(slot);
            store.Health[slot] += store.Health[slot] < cap ? 1 : store.Health[slot] > cap ? -1 : 0;
        }

        return true;
    }

    /// <summary>
    /// Time to eat: below the hunger threshold, or close enough to it that
    /// the walk to the food (plus half the usual margin) would use up the rest.
    /// Without the walk, villagers working far away starve on the way back.
    /// </summary>
    private bool IsHungry(int slot, int cell)
    {
        int fullness = Store.Fullness[slot];
        NeedsConfig needs = Needs;
        if (fullness < needs.HungryAt)
        {
            return true;
        }

        if (fullness >= needs.MaxFullness - (needs.MealTicks / 2))
        {
            return false; // most of a meal now would be wasted
        }

        // Only far villagers go early: the walk plus half the usual margin must still fit.
        int source = FoodSource(slot, cell);
        int access = source < 0 ? -1 : _buildings.AccessCell(source, cell);
        return access >= 0 && fullness < WalkTicks(slot, cell, access) + (needs.HungryAt / 2);
    }

    /// <summary>
    /// Where the villager would eat: home when it has food, unless a storage
    /// with food is closer (a villager far from home stops at the nearest
    /// barn, as in the original). -1 when there is no food anywhere.
    /// </summary>
    private int FoodSource(int slot, int cell)
    {
        int storage = FindStockOfCategory(cell, ResourceCategory.Food);
        int home = HomeOf(slot);
        if (home < 0 || _buildings.AmountOfCategory(home, ResourceCategory.Food) == 0)
        {
            return storage;
        }

        if (storage < 0)
        {
            return home;
        }

        int homeAccess = _buildings.AccessCell(home, cell);
        int storageAccess = _buildings.AccessCell(storage, cell);
        if (homeAccess < 0 || storageAccess < 0)
        {
            return homeAccess < 0 ? storage : home;
        }

        return _coarse.Estimate(cell, storageAccess) < _coarse.Estimate(cell, homeAccess) ? storage : home;
    }

    /// <summary>
    /// Time to warm up: below the cold threshold, or with too little warmth
    /// left to walk home in this weather and still arrive above freezing.
    /// </summary>
    private bool IsCold(int slot, int cell)
    {
        if (_coldDegrees == 0)
        {
            return false;
        }

        NeedsConfig needs = Needs;
        int warmth = Store.Warmth[slot];
        if (warmth < needs.ColdAt)
        {
            return true;
        }

        int home = HomeOf(slot);
        int access = home < 0 ? -1 : _buildings.AccessCell(home, cell);
        return access >= 0 && warmth < needs.FreezingAt + ((long)WalkTicks(slot, cell, access) * _coldDegrees);
    }

    /// <summary>Estimated ticks to walk between two cells.</summary>
    private int WalkTicks(int slot, int from, int to)
    {
        int cost = _coarse.Estimate(from, to);
        return cost == int.MaxValue ? 0 : (int)Math.Min(int.MaxValue / 4, (long)cost * _config.TicksPerCell * (100 + _snowSlowdown) / 100 / SpeedOf(slot));
    }

    /// <summary>A hungry villager carrying food (taking it home, say) eats some of it on the spot.</summary>
    private void EatFromHand(int slot)
    {
        VillagerStore store = Store;
        NeedsConfig needs = Needs;
        int resource = store.CarryResource[slot];
        if (store.Fullness[slot] >= needs.HungryAt
            || store.CarryAmount[slot] == 0
            || _data.Resources[resource].Category != ResourceCategory.Food)
        {
            return;
        }

        int eaten = Math.Min(needs.MealSize, store.CarryAmount[slot]);
        store.CarryAmount[slot] -= eaten;
        if (store.CarryAmount[slot] == 0)
        {
            store.CarryResource[slot] = -1;
        }

        store.Fullness[slot] = Math.Min(needs.MaxFullness, store.Fullness[slot] + (eaten * needs.MealTicks / needs.MealSize));
    }

    /// <summary>
    /// Starving or freezing: drop the current plan, but only when the next
    /// decision would then do something about that need. Otherwise it would make
    /// the same plan again, every tick, and the villager would stand still until
    /// it died (task 18.1). So this follows the order of <see cref="Decide"/> and
    /// asks the same questions as the plans themselves.
    /// </summary>
    private bool MustDropPlanForNeeds(int slot, long tick)
    {
        VillagerStore store = Store;
        ActionType last = store.LastKind(slot);
        if (last == ActionType.Treat)
        {
            return false; // in a hospital bed, fed and warm there
        }

        if (last == ActionType.WarmUp)
        {
            return MustEatOnTheWayHome(slot, tick);
        }

        // Freezing (counting the walk home, which in deep snow can take long):
        // go and warm up, or fetch firewood for a cold house. This comes before
        // hunger, even on the way to a meal: the cold kills faster.
        NeedsConfig needs = Needs;
        bool starving = store.Fullness[slot] < needs.StarvingAt && store.Warmth[slot] > needs.FreezingAt;
        int home = HomeOf(slot);
        bool cold = _coldDegrees > 0 && store.Warmth[slot] < needs.ColdAt && !starving;
        int refuge = home >= 0 || !cold ? home : FindShelter(slot, store.FromCell[slot]); // the homeless go to a fire that is not theirs
        if (cold && refuge >= 0
            && store.Warmth[slot] < needs.FreezingAt + ((long)WalkHomeTicks(slot, refuge) * _coldDegrees))
        {
            // Already taking something to a house with no fire: finish the trip.
            if (home >= 0 && store.SiteSlot[slot] == home && !CanWarmUpAtHome(slot))
            {
                return false;
            }

            if (CanPlanWarmUp(slot, CellAfterDrop(slot)))
            {
                return true;
            }

            // Nothing to be done about the cold: a meal still counts.
        }

        if (last == ActionType.Eat || store.Fullness[slot] >= needs.HungryAt || !FoodWithinReach(slot, tick))
        {
            return false;
        }

        int cell = CellAfterDrop(slot);
        if (starving && CanPlanEat(slot, cell))
        {
            return true;
        }

        // The cold comes first for the next decision (unless nearly starved): a
        // villager already fetching firewood is not stopped for a meal it would
        // not get.
        if (IsCold(slot, cell))
        {
            if (IsFetchingFuel(slot, home))
            {
                return false;
            }

            if (CanPlanWarmUp(slot, cell))
            {
                return true;
            }
        }

        return !starving && CanPlanEat(slot, cell);
    }

    /// <summary>
    /// Nearly starved while walking home to warm up, and not freezing yet, with
    /// a meal closer than home's: eat there first. The walk used to go on past a
    /// full barn to a house too far to reach alive (finding F-013). With the
    /// meal at home the walk goes on, and the villager eats by the fire.
    /// </summary>
    private bool MustEatOnTheWayHome(int slot, long tick)
    {
        VillagerStore store = Store;
        NeedsConfig needs = Needs;
        return store.FrontKind(slot) == ActionType.MoveTo
            && store.Fullness[slot] < needs.StarvingAt && store.Warmth[slot] > needs.FreezingAt
            && FoodWithinReach(slot, tick)
            && FindMeal(slot, CellAfterDrop(slot), out int source, out _) && source != HomeOf(slot);
    }

    /// <summary>Bringing firewood (or coal) home.</summary>
    private bool IsFetchingFuel(int slot, int home)
    {
        VillagerStore store = Store;
        return home >= 0 && store.SiteSlot[slot] == home && store.SiteResource[slot] >= 0
            && _data.Resources[store.SiteResource[slot]].Category == ResourceCategory.Fuel;
    }

    /// <summary>
    /// A quick estimate of the walk home, for checks made every tick: the
    /// straight distance to the house, with a third added for detours.
    /// </summary>
    private int WalkHomeTicks(int slot, int home)
    {
        (int x, int y, int width, int height) = _buildings.RectOf(home);
        int cell = Store.FromCell[slot];
        int cx = cell % _grid.Width;
        int cy = cell / _grid.Width;
        int cells = Math.Max(Math.Abs(Math.Clamp(cx, x, x + width - 1) - cx), Math.Abs(Math.Clamp(cy, y, y + height - 1) - cy));
        return cells * _config.TicksPerCell * 4 / 3 * (100 + _snowSlowdown) / 100 * Speed / SpeedOf(slot);
    }

    /// <summary>Drops the plan where the villager stands (snapping to the nearer cell of its step).</summary>
    private void DropPlanForNeeds(int slot, long tick)
    {
        VillagerStore store = Store;
        store.FromCell[slot] = CellAfterDrop(slot);
        store.ToCell[slot] = store.FromCell[slot];
        store.Progress[slot] = 0;
        Abandon(slot, tick);
        store.NextDecisionTick[slot] = tick;
    }

    /// <summary>The nearer cell of the step the villager is taking.</summary>
    private int CellAfterDrop(int slot)
    {
        VillagerStore store = Store;
        return store.FromCell[slot] != store.ToCell[slot] && store.Progress[slot] * 2 >= store.StepCost[slot]
            ? store.ToCell[slot]
            : store.FromCell[slot];
    }

    private bool FoodWithinReach(int slot, long tick)
    {
        int home = HomeOf(slot);
        if (home >= 0 && _buildings.AmountOfCategory(home, ResourceCategory.Food) > 0)
        {
            return true;
        }

        // Same answer for everyone in a tick: worked out once, when first asked.
        if (_foodCheckTick != tick)
        {
            _foodCheckTick = tick;
            _foodInStorage = false;
            for (int building = 0; building < _buildings.Slots.HighWater && !_foodInStorage; building++)
            {
                _foodInStorage = _buildings.Slots.IsAlive(building)
                    && _buildings.IsComplete(building)
                    && _buildings.DefOf(building).IsStorage
                    && _buildings.AmountOfCategory(building, ResourceCategory.Food) > 0;
            }
        }

        return _foodInStorage;
    }

    private bool CanWarmUpAtHome(int slot)
    {
        int home = HomeOf(slot);
        if (home < 0)
        {
            return FindShelter(slot, Store.FromCell[slot]) >= 0;
        }

        return _buildings.HeatOf(home) > 0 || _buildings.AmountOfCategory(home, ResourceCategory.Fuel) > 0;
    }

    /// <summary>
    /// Where someone with no house of their own can warm up: the nearest finished house with a
    /// lit fire or firewood in it, reachable from <paramref name="cell"/>, or -1. They used to
    /// stand still in the cold until they died, with firewood in every store (finding F-027).
    /// </summary>
    private int FindShelter(int slot, int cell)
    {
        int best = -1;
        int bestCost = int.MaxValue;
        for (int house = 0; house < _buildings.Slots.HighWater; house++)
        {
            if (!_buildings.Slots.IsAlive(house) || !_buildings.IsHouse(house) || !_buildings.IsComplete(house)
                || (_buildings.HeatOf(house) <= 0 && _buildings.AmountOfCategory(house, ResourceCategory.Fuel) == 0))
            {
                continue;
            }

            int access = _buildings.AccessCell(house, cell);
            if (access < 0)
            {
                continue;
            }

            // A lit fire is worth more than the same walk to firewood that must be lit.
            int cost = _coarse.Estimate(cell, access) + (_buildings.HeatOf(house) > 0 ? 0 : 50);
            if (cost < bestCost)
            {
                (best, bestCost) = (house, cost);
            }
        }

        return best;
    }

    // --- Plans -------------------------------------------------------------------

    /// <summary>A meal at home, or at the nearest storage when the house has no food.</summary>
    private bool PlanEat(int slot, int cell)
    {
        if (!FindMeal(slot, cell, out int source, out int access))
        {
            return false;
        }

        Store.Enqueue(slot, ActionType.MoveTo, access, 0);
        Store.Enqueue(slot, ActionType.Eat, source, _buildings.Slots.IdOf(source).Generation);
        return true;
    }

    private bool CanPlanEat(int slot, int cell) => FindMeal(slot, cell, out _, out _);

    private bool FindMeal(int slot, int cell, out int source, out int access)
    {
        source = FoodSource(slot, cell);
        access = source < 0 ? -1 : _buildings.AccessCell(source, cell);
        return access >= 0;
    }

    /// <summary>Warm up by the home fire; with no firewood at home, fetch some first.</summary>
    private bool PlanWarmUp(int slot, int cell)
    {
        int home = HomeOf(slot);
        if (home < 0)
        {
            int shelter = FindShelter(slot, cell);
            int shelterAccess = shelter < 0 ? -1 : _buildings.AccessCell(shelter, cell);
            if (shelterAccess < 0)
            {
                return false;
            }

            Store.Enqueue(slot, ActionType.MoveTo, shelterAccess, 0);
            Store.Enqueue(slot, ActionType.WarmUp, shelter, _buildings.Slots.IdOf(shelter).Generation);
            return true;
        }

        if (!CanWarmUpAtHome(slot))
        {
            NeedsConfig needs = Needs;
            return PlanRestock(slot, cell, home, ResourceCategory.Fuel, needs.HomeFirewoodLow, needs.HomeFirewoodFetch);
        }

        int access = _buildings.AccessCell(home, cell);
        if (access < 0)
        {
            return false;
        }

        Store.Enqueue(slot, ActionType.MoveTo, access, 0);
        Store.Enqueue(slot, ActionType.WarmUp, home, _buildings.Slots.IdOf(home).Generation);
        return true;
    }

    /// <summary>Whether <see cref="Decide"/> would get a plan against the cold (small children never fetch firewood).</summary>
    private bool CanPlanWarmUp(int slot, int cell)
    {
        int home = HomeOf(slot);
        if (home < 0)
        {
            return FindShelter(slot, cell) >= 0;
        }

        if (CanWarmUpAtHome(slot))
        {
            return _buildings.AccessCell(home, cell) >= 0;
        }

        // The stock check is cached for the tick: cheap when there is no firewood at all.
        NeedsConfig needs = Needs;
        return AgeOf(slot) >= Population.ChildWorkAge && StockedAnywhere(ResourceCategory.Fuel)
            && FindRestock(slot, cell, home, ResourceCategory.Fuel, needs.HomeFirewoodLow, needs.HomeFirewoodFetch, out _);
    }

    /// <summary>Brings food or firewood home when the house runs low.</summary>
    private bool PlanRestock(int slot, int cell)
    {
        int home = HomeOf(slot);
        if (home < 0)
        {
            return false;
        }

        NeedsConfig needs = Needs;
        int residents = Math.Max(1, _residents[home]);
        return PlanRestock(slot, cell, home, ResourceCategory.Food, residents * needs.HomeFoodLowPerResident, residents * needs.HomeFoodFetchPerResident)
            || PlanRestock(slot, cell, home, ResourceCategory.Fuel, needs.HomeFirewoodLow, needs.HomeFirewoodFetch);
    }

    /// <summary>A trip from a storage to a house: what to take and where to walk.</summary>
    private readonly record struct Haul(int Storage, int Resource, int Amount, int StorageAccess, int HomeAccess);

    private bool PlanRestock(int slot, int cell, int home, ResourceCategory category, int low, int fetch)
    {
        if (!FindRestock(slot, cell, home, category, low, fetch, out Haul haul))
        {
            return false;
        }

        VillagerStore store = Store;
        int homeGeneration = _buildings.Slots.IdOf(home).Generation;
        _buildings.Reserve(home, haul.Resource, haul.Amount);
        store.SiteSlot[slot] = home;
        store.SiteGeneration[slot] = homeGeneration;
        store.SiteResource[slot] = haul.Resource;
        store.SiteAmount[slot] = haul.Amount;

        store.Enqueue(slot, ActionType.MoveTo, haul.StorageAccess, 0);
        store.Enqueue(slot, ActionType.Withdraw, haul.Storage, _buildings.Slots.IdOf(haul.Storage).Generation, haul.Resource, haul.Amount);
        store.Enqueue(slot, ActionType.MoveTo, haul.HomeAccess, 0);
        store.Enqueue(slot, ActionType.Deposit, home, homeGeneration);
        return true;
    }

    private bool FindRestock(int slot, int cell, int home, ResourceCategory category, int low, int fetch, out Haul haul)
    {
        haul = default;

        // What is on its way counts, so a household sends one person at a time.
        int have = _buildings.AmountOfCategory(home, category) + _buildings.ReservedOfCategory(home, category);
        if (have >= low)
        {
            return false;
        }

        int storage = FindStockOfCategory(cell, category);
        if (storage < 0)
        {
            return false;
        }

        int resource = category switch
        {
            ResourceCategory.Food => ChooseFoodToFetch(storage, home),
            ResourceCategory.Fuel => _buildings.PreferredFuel(storage),
            _ => _buildings.MostPlentiful(storage, category),
        };
        int weight = _data.Resources[resource].Weight;
        int amount = Math.Min(
            Math.Min(fetch - have, CarryOf(slot) / weight),
            Math.Min(_buildings.AmountOf(storage, resource), _buildings.FreeWeight(home) / weight));
        if (amount <= 0)
        {
            return false;
        }

        int storageAccess = _buildings.AccessCell(storage, cell);
        int homeAccess = storageAccess < 0 ? -1 : _buildings.AccessCell(home, storageAccess);
        if (homeAccess < 0)
        {
            return false;
        }

        haul = new Haul(storage, resource, amount, storageAccess, homeAccess);
        return true;
    }

    /// <summary>Closest finished storage (by estimated walk) holding something of a category.</summary>
    private int FindStockOfCategory(int cell, ResourceCategory category)
    {
        // Within a market's circle villagers take what they consume from it (task 11.1).
        int market = MarketInReach(cell, category);
        if (market >= 0)
        {
            return market;
        }

        int candidates = 0;
        for (int building = 0; building < _buildings.Slots.HighWater; building++)
        {
            if (_buildings.Slots.IsAlive(building)
                && _buildings.IsComplete(building)
                && _buildings.DefOf(building).IsStorage
                && _buildings.AmountOfCategory(building, category) > 0)
            {
                AddBuildingCandidate(ref candidates, building, cell);
            }
        }

        return ClosestByWalk(candidates, cell);
    }

    // --- Actions -----------------------------------------------------------------

    private void Eat(int slot, int building, int generation)
    {
        if (!_buildings.Slots.IsAlive(new EntityId(building, generation)))
        {
            return;
        }

        NeedsConfig needs = Needs;
        VillagerStore store = Store;
        int today = Day(_now);
        int eaten = 0;
        while (eaten < needs.MealSize)
        {
            int resource = ChooseFood(slot, building);
            if (resource < 0)
            {
                break;
            }

            eaten += _buildings.Withdraw(building, resource, needs.MealSize - eaten);
            FoodGroup group = _data.Resources[resource].Group;
            if (group != FoodGroup.None)
            {
                store.LastAte[(slot * VillagerStore.FoodGroups) + (int)group - 1] = today;
            }
        }

        store.Fullness[slot] = Math.Min(needs.MaxFullness, store.Fullness[slot] + (eaten * needs.MealTicks / needs.MealSize));
    }

    /// <summary>One tick by the fire; true when done (warm, or the fire is out).</summary>
    private bool WarmUp(int slot, int house, int generation)
    {
        if (!_buildings.Slots.IsAlive(new EntityId(house, generation)) || !_buildings.IsHouse(house))
        {
            return true;
        }

        if (_buildings.HeatOf(house) <= 0 && !BurnFuel(house))
        {
            return true;
        }

        NeedsConfig needs = Needs;
        VillagerStore store = Store;

        // By the fire with nothing in the stomach: a meal from the house's own food,
        // without leaving the fire. Warming up is never cut short for a meal, so one
        // who came home both freezing and starving starved by the fire (task 15.2,
        // found by the bot sweep: medium, seed 4).
        if (store.Fullness[slot] < needs.StarvingAt)
        {
            Eat(slot, house, generation);
        }

        store.Warmth[slot] = Math.Min(needs.MaxWarmth, store.Warmth[slot] + needs.WarmUpPerTick);
        return store.Warmth[slot] >= needs.MaxWarmth;
    }

    // --- Death -------------------------------------------------------------------

    /// <summary>
    /// Removes a villager and releases everything it held: its task, the
    /// goods promised to a site or house, and what it carried (put into the
    /// nearest storage with room, or lost).
    /// </summary>
    /// <summary>A death that is no one's doing in the village (a tornado, task 13.2).</summary>
    internal void KillBy(int slot, long tick, DeathCause cause) => Kill(slot, tick, cause);

    private void Kill(int slot, long tick, DeathCause cause)
    {
        VillagerStore store = Store;
        Abandon(slot, tick);
        if (store.CarryAmount[slot] > 0)
        {
            _buildings.DistributeToStorage(store.CarryResource[slot], store.CarryAmount[slot], store.FromCell[slot]);
            store.CarryAmount[slot] = 0;
            store.CarryResource[slot] = -1;
        }

        // The slot is reused, so the event carries the name, not the slot.
        int name = (store.FirstName[slot] << 16) | store.FamilyName[slot];
        Events.Add(new SimEvent(SimEventType.VillagerDied, tick, name, (int)cause));
        End?.NoteDeath((int)cause);
        Grieve(store.Family[slot], slot, tick, buried: Bury(tick));
        store.Remove(slot);
    }

    // --- Houses ------------------------------------------------------------------

    /// <summary>
    /// Homeless households move into a house: first one where their family
    /// already lives (if there is room), otherwise the first empty house in
    /// slot order. Run once a day.
    /// </summary>
    /// <param name="singles">
    /// False on the first pass: a lone unmarried adult waits, so that families
    /// and then new couples (see FormCouples) get the empty houses first.
    /// </param>
    private void AssignHomes(bool singles)
    {
        VillagerStore store = Store;
        if (_familyHome.Length < _nextFamily)
        {
            _familyHome = new int[Math.Max(_nextFamily, _familyHome.Length * 2)];
            _familySize = new int[_familyHome.Length];
        }

        Array.Fill(_familyHome, -1, 0, _nextFamily);
        Array.Clear(_familySize, 0, _nextFamily);
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            if (store.Slots.IsAlive(slot))
            {
                _familySize[store.Family[slot]]++;
                int home = HomeOf(slot);
                if (home >= 0)
                {
                    _familyHome[store.Family[slot]] = home;
                }
                else
                {
                    store.Home[slot] = -1;
                }
            }
        }

        int nextFree = 0;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            if (!store.Slots.IsAlive(slot) || store.Home[slot] >= 0)
            {
                continue;
            }

            int family = store.Family[slot];
            if (!singles && _familySize[family] == 1 && SpouseOf(slot) < 0)
            {
                continue;
            }

            int house = _familyHome[family];
            if (house < 0 || _residents[house] >= _buildings.DefOf(house).HousingCapacity)
            {
                house = -1;
                for (; nextFree < _buildings.Slots.HighWater; nextFree++)
                {
                    if (_buildings.Slots.IsAlive(nextFree) && _buildings.IsHouse(nextFree) && _residents[nextFree] == 0
                        && !_buildings.DefOf(nextFree).IsBoardingHouse)
                    {
                        house = nextFree;
                        break;
                    }
                }

                // No house of their own: a room in a boarding house, if one has room for another family.
                house = house >= 0 ? house : BoardingHouseWithRoom(_familySize[family]);
                if (house < 0)
                {
                    continue; // no empty house: stays homeless, but family members may still join theirs
                }
            }

            store.Home[slot] = house;
            store.HomeGeneration[slot] = _buildings.Slots.IdOf(house).Generation;
            _residents[house]++;
            _familyHome[family] = house;
        }
    }

    /// <summary>A boarding house with room for another family of this size, or -1.</summary>
    private int BoardingHouseWithRoom(int people)
    {
        for (int house = 0; house < _buildings.Slots.HighWater; house++)
        {
            if (!_buildings.Slots.IsAlive(house) || !_buildings.IsHouse(house) || !_buildings.DefOf(house).IsBoardingHouse
                || _residents[house] + people > _buildings.DefOf(house).HousingCapacity)
            {
                continue;
            }

            // Households: distinct families living there.
            int households = 0;
            for (int family = 0; family < _nextFamily; family++)
            {
                households += _familyHome[family] == house ? 1 : 0;
            }

            if (households < _buildings.DefOf(house).Households)
            {
                return house;
            }
        }

        return -1;
    }

    /// <summary>
    /// Families in a boarding house move to a house of their own as soon as one
    /// stands empty (before new couples can take it). Run once a day.
    /// </summary>
    private void MoveOutOfBoardingHouses()
    {
        VillagerStore store = Store;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            int home = store.Slots.IsAlive(slot) ? HomeOf(slot) : -1;
            if (home < 0 || !_buildings.DefOf(home).IsBoardingHouse)
            {
                continue;
            }

            // Single people stay: a house goes to a family or to a new couple.
            int family = store.Family[slot];
            if (SpouseOf(slot) < 0 && !HasRelative(slot))
            {
                continue;
            }

            int house = -1;
            for (int candidate = 0; candidate < _buildings.Slots.HighWater && house < 0; candidate++)
            {
                house = _buildings.Slots.IsAlive(candidate) && _buildings.IsHouse(candidate) && _residents[candidate] == 0
                    && !_buildings.DefOf(candidate).IsBoardingHouse ? candidate : -1;
            }

            if (house < 0)
            {
                return; // no empty house anywhere
            }

            // The whole family moves together.
            int generation = _buildings.Slots.IdOf(house).Generation;
            for (int member = 0; member < store.Slots.HighWater; member++)
            {
                if (store.Slots.IsAlive(member) && store.Family[member] == family && HomeOf(member) == home)
                {
                    store.Home[member] = house;
                    store.HomeGeneration[member] = generation;
                    _residents[home]--;
                    _residents[house]++;
                }
            }
        }
    }

    /// <summary>Whether someone else alive belongs to this villager's family.</summary>
    private bool HasRelative(int slot)
    {
        VillagerStore store = Store;
        for (int other = 0; other < store.Slots.HighWater; other++)
        {
            if (other != slot && store.Slots.IsAlive(other) && store.Family[other] == store.Family[slot])
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Residents per house, counted afresh at the start of every tick (never
    /// carried over, so a loaded game sees exactly the same numbers).
    /// </summary>
    private void CountResidents()
    {
        if (_residents.Length < _buildings.Slots.HighWater)
        {
            _residents = new int[Math.Max(_buildings.Slots.HighWater, _residents.Length * 2)];
        }

        Array.Clear(_residents);
        VillagerStore store = Store;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            if (store.Slots.IsAlive(slot))
            {
                int home = HomeOf(slot);
                if (home >= 0)
                {
                    _residents[home]++;
                }
            }
        }
    }

    /// <summary>Lived-in houses burn heat while it is cold, and firewood to keep the fire going.</summary>
    private void HeatHouses()
    {
        if (_coldDegrees == 0)
        {
            return;
        }

        for (int house = 0; house < _buildings.Slots.HighWater; house++)
        {
            if (!_buildings.Slots.IsAlive(house) || _residents[house] == 0 || !_buildings.IsHouse(house))
            {
                continue;
            }

            int heat = _buildings.HeatOf(house) - _coldDegrees;
            _buildings.SetHeat(house, Math.Max(0, heat));
            if (heat <= 0)
            {
                BurnFuel(house);
            }
        }
    }

    /// <summary>Puts one piece of fuel on the fire; false when the house has none.</summary>
    private bool BurnFuel(int house)
    {
        int fuel = _buildings.PreferredFuel(house); // firewood first, coal only when it runs out
        if (fuel < 0)
        {
            return false;
        }

        _buildings.Withdraw(house, fuel, 1);
        // A stone house keeps the warmth longer: each log lasts in proportion.
        int use = _buildings.DefOf(house).FuelUsePercent * (100 - Bonus(SkillEffect.HouseFuel)) / 100;
        if (Wear is not null)
        {
            // Task 32.6: a worn house lets the heat out, so each log lasts less.
            use = use * (100 + Wear.FuelExtraPercent(house)) / 100;
        }

        _buildings.SetHeat(house, _buildings.HeatOf(house) + (Needs.FirewoodEnergy * 100 / Math.Max(1, use)));
        return true;
    }

    private void WriteNeeds(BinaryWriter writer) => writer.Write(_nextFamily);

    private void ReadNeeds(BinaryReader reader) => _nextFamily = reader.ReadInt32();

    private void AddNeedsTo(ref StateHasher hasher) => hasher.Add(_nextFamily);
}

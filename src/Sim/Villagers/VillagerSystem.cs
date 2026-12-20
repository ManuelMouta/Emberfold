using Emberfold.Sim.Buildings;
using Emberfold.Sim.Core;
using Emberfold.Sim.Data;
using Emberfold.Sim.Entities;
using Emberfold.Sim.Navigation;
using Emberfold.Sim.Tasks;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Villagers;

/// <summary>What a villager is doing, for the interface.</summary>
public enum Activity
{
    Idle,
    WalkingToWork,
    Working,
    Carrying,
    WaitingForPath,
    FetchingMaterials,
    DeliveringMaterials,
    Building,
    GoingToEat,
    Eating,
    WarmingUp,
    StockingHome,
    FetchingTool,
    Hunting,
    Sowing,
    Reaping,
    Fishing,
    Herding,
    Digging,
    Resting,
    Drinking,
    GatheringHerbs,
    TakingHerbs,
    Ill,
    InHospital,
    Studying,
    FightingFire,
}

/// <summary>
/// The behaviour of villagers: labourers harvest marked features, carry goods
/// to storage and bring materials to construction sites; builders build, and
/// do labourers' work when no site needs them (as in the original).
/// </summary>
/// <remarks>
/// <para>
/// Each villager follows a short plan of atomic actions. When the plan is
/// empty the villager decides on a new one. Everything that can change in the
/// meantime (the tree died, the site was demolished, the stockpile is full,
/// the path got blocked) is checked again when the action runs, and the plan
/// is dropped cleanly if it no longer makes sense.
/// </para>
/// <para>
/// Movement uses integer progress: a step onto a cell costs that cell's
/// movement cost times <see cref="VillagerConfig.TicksPerCell"/>, and a
/// villager advances by <see cref="NavMap.BaseCost"/> per tick, so open
/// ground takes exactly TicksPerCell ticks per cell.
/// </para>
/// </remarks>
public sealed partial class VillagerSystem
{
    private const int DiagonalNumerator = 181;
    private const int FixedShift = 7;
    /// <summary>Professions whose target is a number, not workplaces: labourer and builder.</summary>
    private const int ProfessionCount = 2;

    private readonly GameData _data;
    private readonly VillagerConfig _config;
    private readonly WorldGrid _grid;
    private readonly NavMap _nav;
    private readonly CoarseGraph _coarse;
    private readonly PathService _paths;
    private readonly BuildingStore _buildings;
    private readonly TaskBoard _tasks;
    private readonly List<int> _pathScratch = new(1024);
    private readonly int[] _candidateTask;
    private readonly int[] _candidateDistance;
    private readonly int[] _professionTargets = new int[ProfessionCount];
    private Rng _rng;

    public VillagerSystem(
        GameData data,
        WorldGrid grid,
        NavMap nav,
        CoarseGraph coarse,
        BuildingStore buildings,
        TaskBoard tasks,
        ulong worldSeed)
    {
        _data = data;
        _config = data.Config.Villagers;
        _grid = grid;
        _nav = nav;
        _coarse = coarse;
        _buildings = buildings;
        _tasks = tasks;
        _paths = new PathService(nav, _config.PathExpansionBudgetPerTick);
        _candidateTask = new int[_config.CandidatesToRank];
        _candidateDistance = new int[_config.CandidatesToRank];
        _rng = Rng.ForStream(worldSeed, RngStream.Agents);
        _populationRng = Rng.ForStream(worldSeed, RngStream.Population);
        _moodRng = Rng.ForStream(worldSeed, RngStream.Mood);
        _healthRng = Rng.ForStream(worldSeed, RngStream.Health);
        _emigrationRng = Rng.ForStream(worldSeed, RngStream.Emigration);
        _professionTargets[(int)Profession.Builder] = data.Config.Construction.StartingBuilders;
    }

    public VillagerStore Store { get; } = new();

    public PathService Paths => _paths;

    /// <summary>Set by the simulation once both systems exist.</summary>
    internal ConstructionSystem Construction { get; set; } = null!;

    private int Speed => NavMap.BaseCost;

    /// <summary>
    /// Creates a villager standing on a cell, with a name picked at random, in
    /// household <paramref name="family"/> (or a new one of its own when -1).
    /// </summary>
    public EntityId Spawn(int familyName, int cell, long tick, int family = -1)
    {
        // A grown-up of either sex, alternating, aged 20.
        _now = Math.Max(_now, tick);
        Sex sex = Store.Slots.Count % 2 == 0 ? Villagers.Sex.Female : Villagers.Sex.Male;
        return SpawnPerson(familyName, cell, tick, family, sex, DefaultAge);
    }

    private const int DefaultAge = 20;

    public int PickFamilyName() => _rng.NextInt(_data.Names.FamilyNames.Length);

    /// <summary>Width of the map, for callers that turn coordinates into cells.</summary>
    public int GridWidth => _grid.Width;

    /// <summary>A nomad taken in (task 12.3): little skill, no tool or coat, no schooling, content.</summary>
    internal void ArriveAsNomad(int slot, int skill, int happiness)
    {
        SetAllSkills(slot, skill);
        Store.ToolWear[slot] = 0;
        Store.Coat[slot] = -1;
        Store.CoatWear[slot] = 0;
        Store.SchoolTicks[slot] = 0;
        Store.Happiness[slot] = happiness;
    }

    public string NameOf(int slot) =>
        $"{_data.Names.FirstNames[Store.FirstName[slot]]} {_data.Names.FamilyNames[Store.FamilyName[slot]]}";

    /// <summary>How many villagers the player wants in a profession.</summary>
    public int ProfessionTarget(Profession profession)
    {
        if (profession == Profession.Builder)
        {
            return _professionTargets[(int)profession];
        }

        int total = 0;
        for (int building = 0; building < _buildings.Slots.HighWater; building++)
        {
            total += IsWorkplaceOf(building, profession) ? _buildings.WorkerLimit(building) : 0;
        }

        return total;
    }

    /// <summary>
    /// Sets how many villagers should have a profession, then reassigns. Like
    /// the original's profession panel: the player sets numbers, not people.
    /// </summary>
    public void SetProfessionTarget(Profession profession, int count)
    {
        if (profession == Profession.Laborer)
        {
            return; // labourers are whoever is left
        }

        if (profession != Profession.Builder)
        {
            SetWorkplaceProfessionTarget(profession, count);
            return;
        }

        _professionTargets[(int)profession] = Math.Max(0, count);
        Rebalance();
    }

    /// <summary>
    /// Moves villagers between professions until the targets are met (or
    /// there are not enough people). Picks in slot order, so it is deterministic.
    /// </summary>
    public void Rebalance()
    {
        for (int p = 1; p < ProfessionCount; p++)
        {
            var profession = (Profession)p;
            int current = Store.CountWith(profession);
            int target = _professionTargets[p];

            // The retired give up their profession; then the latest leave while there are too many.
            for (int slot = Store.Slots.HighWater - 1; slot >= 0; slot--)
            {
                if (Store.Slots.IsAlive(slot) && Store.Profession[slot] == profession && (current > target || !IsWorkingAdult(slot)))
                {
                    Store.Profession[slot] = Profession.Laborer;
                    current--;
                }
            }

            // The most skilled free labourers take it up.
            while (current < target && MostSkilledLaborer(profession) is int best and >= 0)
            {
                Store.Profession[best] = profession;
                current++;
            }
        }
    }

    /// <summary>Position in world units (cell centres at +0.5) at the end of the last tick.</summary>
    public (float X, float Y) Position(int slot)
    {
        int from = Store.FromCell[slot];
        int to = Store.ToCell[slot];
        float t = from == to ? 0f : Math.Clamp((float)Store.Progress[slot] / Store.StepCost[slot], 0f, 1f);
        float fx = (from % _grid.Width) + 0.5f;
        float fy = (from / _grid.Width) + 0.5f;
        float tx = (to % _grid.Width) + 0.5f;
        float ty = (to / _grid.Width) + 0.5f;
        return (fx + ((tx - fx) * t), fy + ((ty - fy) * t));
    }

    public Activity ActivityOf(int slot)
    {
        ActionType front = Store.FrontKind(slot);
        ActionType last = Store.LastKind(slot);
        return front switch
        {
            ActionType.None => Activity.Idle,
            ActionType.Construct or ActionType.Repair => Activity.Building,
            ActionType.Eat => Activity.Eating,
            ActionType.WarmUp => Activity.WarmingUp,
            ActionType.TakeTool => Activity.FetchingTool,
            ActionType.TakeCoat => Activity.FetchingTool,
            ActionType.Hunt => Activity.Hunting,
            ActionType.Sow => Activity.Sowing,
            ActionType.Reap => Activity.Reaping,
            ActionType.Fish => Activity.Fishing,
            ActionType.PlantFruitTree => Activity.Sowing,
            ActionType.PickFruit => Activity.Reaping,
            ActionType.Tend => Activity.Herding,
            ActionType.Slaughter => Activity.Herding,
            ActionType.Extract => Activity.Digging,
            ActionType.Treat => Activity.InHospital,
            ActionType.Study => Activity.Studying,
            ActionType.FetchWater or ActionType.Douse => Activity.FightingFire,
            ActionType.MoveTo when last is ActionType.FetchWater or ActionType.Douse => Activity.FightingFire,
            ActionType.MoveTo when last == ActionType.Study => Activity.Studying,
            ActionType.Rest when Store.Disease[slot] != 0 => Activity.Ill,
            ActionType.MoveTo when last == ActionType.Treat || (last == ActionType.Rest && Store.Disease[slot] != 0) => Activity.Ill,
            ActionType.Rest => Activity.Resting,
            ActionType.Drink => Activity.Drinking,
            ActionType.Herb => Activity.GatheringHerbs,
            ActionType.TakeHerb => Activity.TakingHerbs,
            ActionType.MoveTo when last == ActionType.TakeHerb => Activity.TakingHerbs,
            ActionType.MoveTo when last == ActionType.Drink => Activity.Drinking,
            ActionType.MoveTo when Store.PathLength[slot] == 0 => Activity.WaitingForPath,
            ActionType.MoveTo when last == ActionType.Eat => Activity.GoingToEat,
            ActionType.MoveTo when last == ActionType.WarmUp => Activity.WarmingUp,
            ActionType.MoveTo when last == ActionType.TakeTool => Activity.FetchingTool,
            ActionType.MoveTo when last == ActionType.Hunt => Activity.Hunting,
            _ when last == ActionType.Deposit && Store.SiteSlot[slot] >= 0 => Activity.StockingHome,
            ActionType.MoveTo when last is ActionType.Construct or ActionType.Repair => Activity.WalkingToWork,
            ActionType.MoveTo when last == ActionType.DeliverToSite =>
                Store.NextKind(slot) == ActionType.Withdraw ? Activity.FetchingMaterials : Activity.DeliveringMaterials,
            ActionType.MoveTo => Store.NextKind(slot) == ActionType.Deposit ? Activity.Carrying : Activity.WalkingToWork,
            ActionType.Deposit => Activity.Carrying,
            ActionType.Withdraw or ActionType.DeliverToSite => Activity.DeliveringMaterials,
            _ => Activity.Working,
        };
    }

    /// <summary>Called by save loading: start the render interpolation from the current position.</summary>
    public void SnapPreviousPositions()
    {
        for (int slot = 0; slot < Store.Slots.HighWater; slot++)
        {
            if (Store.Slots.IsAlive(slot))
            {
                (Store.PreviousX[slot], Store.PreviousY[slot]) = Position(slot);
            }
        }
    }

    /// <summary>
    /// Forgets every answer worked out "once a tick". They are not saved, so a loaded
    /// game works them out again; unless the live game does too before anything acts on
    /// them outside the villagers' tick (orders, the day's systems), the two games
    /// diverge (task 30.2). Called at the start of a tick and around every order.
    /// </summary>
    internal void ForgetTickCaches()
    {
        _pupilsTick = -1;
        _staffedTick = -1;
        _demandsTick = -1;
        Array.Fill(_stockedTick, -1);
        _foodCheckTick = -1;
        _busyTick = -1;
        _roomTick = -1;
        Limits?.BeginTick();
    }

    public void Tick(long tick, bool startOfDay, float temperatureC)
    {
        _now = tick;
        _paths.BeginTick();
        Limits?.BeginTick();
        SetWeather(temperatureC);
        if (startOfDay)
        {
            Births(tick);
            FadeSkills(tick);
            Rebalance();
            AssignWorkers();
        }

        CountResidents();
        if (startOfDay)
        {
            // Boarders to an empty house, homeless families, then new couples, then single people.
            MoveOutOfBoardingHouses();
            Graves.Crumble(tick, _buildings.Slots);
            AssignHomes(singles: false);
            FormCouples();
            AssignHomes(singles: true);
            if (tick % TicksPerMonth == 0)
            {
                MonthOfLife(tick);
                MaybeOutbreak(tick);
                MaybeEmigrate(tick);
                CountResidents();
            }
        }

        HeatHouses();
        RecruitFirefighters(tick);

        VillagerStore store = Store;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            if (!store.Slots.IsAlive(slot))
            {
                continue;
            }

            (store.PreviousX[slot], store.PreviousY[slot]) = Position(slot);

            if (!UpdateNeeds(slot, tick))
            {
                continue; // died
            }

            if (!UpdateDisease(slot, tick))
            {
                continue; // died of it
            }

            UpdateHappiness(slot, tick);

            EatFromHand(slot);
            if (store.ActionCount[slot] > 0 && MustDropPlanForNeeds(slot, tick))
            {
                DropPlanForNeeds(slot, tick);
            }

            if (store.ActionCount[slot] == 0)
            {
                if (tick < store.NextDecisionTick[slot])
                {
                    continue;
                }

                Decide(slot, tick);
                if (store.ActionCount[slot] == 0)
                {
                    continue;
                }
            }

            Execute(slot, tick);
        }
    }

    // --- Decisions -------------------------------------------------------------

    private void Decide(int slot, long tick)
    {
        VillagerStore store = Store;
        int cell = store.FromCell[slot];
        NeedsConfig needs = Needs;

        // Small children warm up only by a lit fire at home: they never go out for firewood.
        if (AgeOf(slot) < Population.ChildWorkAge)
        {
            // Nearly starved and not yet freezing: eat first, as the grown-ups do. Without this the
            // walk home to the fire was dropped for a nearer meal (MustEatOnTheWayHome) and made again
            // at once, every tick, with the child standing still (finding F-029).
            if ((store.Fullness[slot] < needs.StarvingAt && store.Warmth[slot] > needs.FreezingAt && PlanEat(slot, cell))
                || (IsCold(slot, cell) && CanWarmUpAtHome(slot) && PlanWarmUp(slot, cell))
                || (IsHungry(slot, cell) && PlanEat(slot, cell)))
            {
                return;
            }
        }

        // Nearly starved and not yet freezing: eat first, or a long walk for
        // firewood (which the cold would choose) ends in death by hunger.
        else if (store.Fullness[slot] < needs.StarvingAt && store.Warmth[slot] > needs.FreezingAt && PlanEat(slot, cell))
        {
            return;
        }

        // Cold first: it kills faster than hunger (and home has food too).
        else if ((IsCold(slot, cell) && PlanWarmUp(slot, cell)) || (IsHungry(slot, cell) && PlanEat(slot, cell)))
        {
            return;
        }

        if (store.CarryAmount[slot] > 0)
        {
            // Nowhere to store it: hand it to a site that needs it, or (builders)
            // keep building with it in hand. Everything else needs empty hands.
            if (PlanDeposit(slot, cell) || PlanDeliverCarried(slot, cell)
                || (store.Profession[slot] == Profession.Builder && PlanConstruction(slot, cell)))
            {
                return;
            }

            // Task 24.1: nothing will take it. Set it down and carry on with the day.
            SetDownLoad(slot);
        }

        // Healthy adults near a fire fight it (task 13.1): sickness, cold and hunger come first.
        if (store.FireTarget[slot] >= 0 && store.Disease[slot] == 0 && PlanFightFire(slot, cell))
        {
            return;
        }

        // The sick stop working: to hospital, or home to rest (task 10.3).
        if (store.Disease[slot] != 0 && PlanBeIll(slot, cell))
        {
            return;
        }

        // Babies only eat and keep warm; the retired only look after the house;
        // children help with light gathering near home.
        int age = AgeOf(slot);
        PopulationConfig population = Population;
        if (age < population.ChildWorkAge)
        {
            if (!PlanGoHome(slot, cell))
            {
                store.NextDecisionTick[slot] = tick + _config.IdleRecheckTicks;
            }

            return;
        }

        if (store.Coat[slot] < 0 && PlanTakeCoat(slot, cell))
        {
            return;
        }

        if (PlanTakeHerb(slot, cell))
        {
            return;
        }

        // Adults have a drink of ale now and then, when there is any (task 10.4).
        if (age >= population.AdultAge && PlanDrink(slot, cell, tick))
        {
            return;
        }

        if (PlanRestock(slot, cell))
        {
            return;
        }

        if (age >= population.RetireAge || age < population.AdultAge)
        {
            if (age < population.AdultAge && PlanGather(slot, cell, tick, NearHome(slot), population.ChildRange))
            {
                return;
            }

            if (!PlanGoHome(slot, cell))
            {
                store.NextDecisionTick[slot] = tick + _config.IdleRecheckTicks;
            }

            return;
        }

        // Pupils go to lessons instead of work (task 12.1).
        if (IsPupil(slot) && PlanSchool(slot, cell))
        {
            return;
        }

        if (store.ToolWear[slot] == 0 && PlanTakeTool(slot, cell))
        {
            return;
        }

        // Unhappy villagers sometimes stand about before going back to work (task 10.1).
        if (PlanPause(slot))
        {
            return;
        }

        int workplace = WorkplaceOf(slot);
        if (workplace >= 0 && PlanWorkplace(slot, cell, workplace, tick))
        {
            return;
        }

        if (store.Profession[slot] == Profession.Builder && PlanConstruction(slot, cell))
        {
            return;
        }

        // A builder with nothing to build or deliver puts worn buildings right (task 32.6).
        if (PlanDelivery(slot, cell) || (store.Profession[slot] == Profession.Builder && Wear is not null && PlanRepair(slot, cell))
            || PlanClearAbandoned(slot, cell, tick) || PlanGather(slot, cell, tick))
        {
            return;
        }

        store.NextDecisionTick[slot] = tick + _config.IdleRecheckTicks;
    }

    private bool PlanDeposit(int slot, int cell)
    {
        VillagerStore store = Store;
        int storage = FindStorage(cell, store.CarryResource[slot]);
        if (storage < 0)
        {
            return false;
        }

        int access = _buildings.AccessCell(storage, cell);
        store.Enqueue(slot, ActionType.MoveTo, access, 0);
        store.Enqueue(slot, ActionType.Deposit, storage, _buildings.Slots.IdOf(storage).Generation);
        return true;
    }

    /// <summary>Takes what the villager carries straight to the closest site still missing it.</summary>
    private bool PlanDeliverCarried(int slot, int cell)
    {
        VillagerStore store = Store;
        int resource = store.CarryResource[slot];
        int best = -1;
        int bestCost = int.MaxValue;
        for (int site = 0; site < _buildings.Slots.HighWater; site++)
        {
            if (!_buildings.Slots.IsAlive(site)
                || _buildings.StateOf(site) == BuildState.Complete
                || _buildings.IsPaused(site)
                || _buildings.MissingAmount(site, resource) <= 0)
            {
                continue;
            }

            int access = _buildings.AccessCell(site, cell);
            int cost = access < 0 ? int.MaxValue : _coarse.Estimate(cell, access);
            if (cost < bestCost)
            {
                bestCost = cost;
                best = site;
            }
        }

        if (best < 0)
        {
            return false;
        }

        int amount = Math.Min(store.CarryAmount[slot], _buildings.MissingAmount(best, resource));
        int generation = _buildings.Slots.IdOf(best).Generation;
        _buildings.Reserve(best, resource, amount);
        store.SiteSlot[slot] = best;
        store.SiteGeneration[slot] = generation;
        store.SiteResource[slot] = resource;
        store.SiteAmount[slot] = amount;
        store.Enqueue(slot, ActionType.MoveTo, _buildings.AccessCell(best, cell), 0);
        store.Enqueue(slot, ActionType.DeliverToSite, best, generation);
        return true;
    }

    /// <summary>Builder: the closest site with all its materials and work left to do.</summary>
    private bool PlanConstruction(int slot, int cell)
    {
        int best = -1;
        int bestCost = int.MaxValue;
        for (int site = 0; site < _buildings.Slots.HighWater; site++)
        {
            if (!_buildings.Slots.IsAlive(site)
                || _buildings.StateOf(site) != BuildState.Building
                || _buildings.IsPaused(site)
                || !_buildings.AllMaterialsDelivered(site)
                || _buildings.LaborDone(site) >= _buildings.LaborRequiredTicks(site))
            {
                continue;
            }

            int access = _buildings.AccessCell(site, cell);
            if (access < 0)
            {
                continue;
            }

            int cost = _coarse.Estimate(cell, access);
            if (cost < bestCost)
            {
                bestCost = cost;
                best = site;
            }
        }

        if (best < 0)
        {
            return false;
        }

        VillagerStore store = Store;
        store.Enqueue(slot, ActionType.MoveTo, _buildings.AccessCell(best, cell), 0);
        store.Enqueue(slot, ActionType.Construct, best, _buildings.Slots.IdOf(best).Generation, _data.Config.Construction.BuilderSessionTicks);
        return true;
    }

    /// <summary>
    /// Labourer: fetch materials a site is missing from the storage that has
    /// them. The amount is promised to the site at once, so two villagers never
    /// bring the same logs.
    /// </summary>
    private bool PlanDelivery(int slot, int cell)
    {
        int bestSite = -1;
        int bestResource = -1;
        int bestCost = int.MaxValue;
        for (int site = 0; site < _buildings.Slots.HighWater; site++)
        {
            if (!_buildings.Slots.IsAlive(site) || _buildings.StateOf(site) == BuildState.Complete || _buildings.IsPaused(site))
            {
                continue;
            }

            int access = _buildings.AccessCell(site, cell);
            if (access < 0)
            {
                continue;
            }

            int cost = _coarse.Estimate(cell, access);
            if (cost >= bestCost)
            {
                continue;
            }

            // A site whose materials are all out of reach must not stand in the way of the next one.
            int resource = MissingResourceInStock(site, cell);
            if (resource >= 0)
            {
                bestCost = cost;
                bestSite = site;
                bestResource = resource;
            }
        }

        if (bestSite < 0)
        {
            return false;
        }

        int storage = FindStock(cell, bestResource);
        if (storage < 0)
        {
            return false;
        }

        int weight = _data.Resources[bestResource].Weight;
        int amount = Math.Min(
            Math.Min(_buildings.MissingAmount(bestSite, bestResource), CarryOf(slot) / weight),
            _buildings.AmountOf(storage, bestResource));

        VillagerStore store = Store;
        int siteGeneration = _buildings.Slots.IdOf(bestSite).Generation;
        _buildings.Reserve(bestSite, bestResource, amount);
        store.SiteSlot[slot] = bestSite;
        store.SiteGeneration[slot] = siteGeneration;
        store.SiteResource[slot] = bestResource;
        store.SiteAmount[slot] = amount;

        int storageAccess = _buildings.AccessCell(storage, cell);
        store.Enqueue(slot, ActionType.MoveTo, storageAccess, 0);
        store.Enqueue(slot, ActionType.Withdraw, storage, _buildings.Slots.IdOf(storage).Generation, bestResource, amount);
        store.Enqueue(slot, ActionType.MoveTo, _buildings.AccessCell(bestSite, storageAccess), 0);
        store.Enqueue(slot, ActionType.DeliverToSite, bestSite, siteGeneration);
        return true;
    }

    /// <summary>First resource (by index) the site still needs and that some storage within walking reach has.</summary>
    private int MissingResourceInStock(int site, int cell)
    {
        for (int resource = 0; resource < _data.Resources.Count; resource++)
        {
            if (_buildings.MissingAmount(site, resource) > 0 && _buildings.TotalStock(resource) > 0 && FindStock(cell, resource) >= 0)
            {
                return resource;
            }
        }

        return -1;
    }

    /// <summary>Those who do not work (babies, the retired) wait by their own door, not out in the cold.</summary>
    private bool PlanGoHome(int slot, int cell)
    {
        int home = HomeOf(slot);
        int door = home < 0 ? -1 : _buildings.AccessCell(home, cell);
        if (door < 0 || door == cell)
        {
            return false;
        }

        Store.Enqueue(slot, ActionType.MoveTo, door, 0);
        return true;
    }

    /// <summary>The cell a child's work is measured from: its home, or where it stands when homeless.</summary>
    private int NearHome(int slot)
    {
        int home = HomeOf(slot);
        int door = home < 0 ? -1 : _buildings.AccessCell(home, Store.FromCell[slot]);
        return door >= 0 ? door : Store.FromCell[slot];
    }

    private bool PlanGather(int slot, int cell, long tick, int anchor = -1, int range = 0)
    {
        int task = _tasks.UrgentCount > 0 ? FindTask(cell, tick, ConstructionSystem.ClearingPriority, anchor, range) : -1;
        if (task < 0)
        {
            task = FindTask(cell, tick, 0, anchor, range);
        }

        if (task < 0)
        {
            return false;
        }

        VillagerStore store = Store;
        int taskCell = _tasks.CellOf(task);
        FeatureDef feature = _data.Feature((FeatureKind)_grid.Feature[taskCell])!;
        _tasks.Reserve(task, slot);
        store.TaskSlot[slot] = task;
        store.Enqueue(slot, ActionType.MoveTo, taskCell, 0);
        store.Enqueue(slot, ActionType.Work, 0, feature.WorkTicks);
        store.Enqueue(slot, ActionType.Harvest, task, _tasks.Slots.IdOf(task).Generation);
        return true;
    }

    /// <summary>
    /// Best open task of at least <paramref name="minPriority"/> for a villager
    /// standing on <paramref name="cell"/>: the closest few by straight line
    /// (within each task's search radius, which grows while the task waits)
    /// are re-ranked by estimated walking distance. Ties go to the lower slot.
    /// </summary>
    private int FindTask(int cell, long tick, int minPriority, int anchor = -1, int range = 0)
    {
        int x = cell % _grid.Width;
        int y = cell / _grid.Width;
        int candidates = 0;
        int ticksPerDay = _data.Config.Time.TicksPerDay;

        for (int task = 0; task < _tasks.Slots.HighWater; task++)
        {
            if (!_tasks.Slots.IsAlive(task) || _tasks.ReservedBy(task) >= 0 || _tasks.PriorityOf(task) < minPriority)
            {
                continue;
            }

            int taskCell = _tasks.CellOf(task);
            if (!IsHarvestable(taskCell))
            {
                // The tree died of old age (or similar) since it was marked.
                _tasks.Remove(task);
                continue;
            }

            int distance = CoarseGraph.Octile(x, y, taskCell % _grid.Width, taskCell / _grid.Width);
            long ageDays = (tick - _tasks.CreatedTick(task)) / ticksPerDay;
            long radius = _config.TaskSearchRadius + (ageDays * _config.TaskRadiusGrowthPerDay);
            if (distance > radius || !_nav.Reachable(cell, taskCell))
            {
                continue;
            }

            if (range > 0 && anchor >= 0
                && CoarseGraph.Octile(anchor % _grid.Width, anchor / _grid.Width, taskCell % _grid.Width, taskCell / _grid.Width) > range)
            {
                continue; // too far from home for a child
            }

            // Task 24.1: no gathering what nothing would take. Clearing a site goes on
            // regardless, or the first stockpile's own ground could never be cleared.
            if (_tasks.PriorityOf(task) < ConstructionSystem.ClearingPriority
                && !HasDestination(_data.Feature((FeatureKind)_grid.Feature[taskCell])!.ResourceIndex, cell, tick))
            {
                continue;
            }

            InsertCandidate(ref candidates, task, distance);
        }

        int best = -1;
        int bestCost = int.MaxValue;
        for (int i = 0; i < candidates; i++)
        {
            int cost = _coarse.Estimate(cell, _tasks.CellOf(_candidateTask[i]));
            if (cost < bestCost || (cost == bestCost && _candidateTask[i] < best))
            {
                bestCost = cost;
                best = _candidateTask[i];
            }
        }

        return best;
    }

    private void InsertCandidate(ref int count, int task, int distance)
    {
        int capacity = _candidateTask.Length;
        if (count == capacity && distance >= _candidateDistance[capacity - 1])
        {
            return;
        }

        int i = count < capacity ? count++ : capacity - 1;
        while (i > 0 && _candidateDistance[i - 1] > distance)
        {
            _candidateTask[i] = _candidateTask[i - 1];
            _candidateDistance[i] = _candidateDistance[i - 1];
            i--;
        }

        _candidateTask[i] = task;
        _candidateDistance[i] = distance;
    }

    /// <summary>
    /// Closest finished storage (by estimated walk) that takes deliveries of
    /// the resource and has room. When none can, storage that normally only
    /// gives goods out (the settlers' cart) takes them: otherwise everyone
    /// could end up holding goods with empty hands needed to clear the site
    /// of the first stockpile.
    /// </summary>
    private int FindStorage(int cell, int resource)
    {
        int storage = FindStorage(cell, resource, lastResort: false);
        return storage >= 0 ? storage : FindStorage(cell, resource, lastResort: true);
    }

    private int FindStorage(int cell, int resource, bool lastResort)
    {
        int weight = _data.Resources[resource].Weight;
        int candidates = 0;
        for (int building = 0; building < _buildings.Slots.HighWater; building++)
        {
            if (_buildings.Slots.IsAlive(building)
                && _buildings.IsComplete(building)
                && _buildings.DefOf(building).IsStorage
                && !_buildings.DefOf(building).IsMarket // only vendors fill markets
                && _buildings.DefOf(building).ReceivesDeliveries != lastResort
                && _buildings.Accepts(building, resource)
                && _buildings.FreeWeight(building) >= weight)
            {
                AddBuildingCandidate(ref candidates, building, cell);
            }
        }

        return ClosestByWalk(candidates, cell);
    }

    /// <summary>Closest finished storage (by estimated walk) holding some of the resource; the cart counts.</summary>
    private int FindStock(int cell, int resource)
    {
        int candidates = 0;
        for (int building = 0; building < _buildings.Slots.HighWater; building++)
        {
            if (_buildings.Slots.IsAlive(building)
                && _buildings.IsComplete(building)
                && _buildings.DefOf(building).IsStorage
                && !_buildings.DefOf(building).IsMarket // a market's goods are for consumers only
                && _buildings.AmountOf(building, resource) > 0)
            {
                AddBuildingCandidate(ref candidates, building, cell);
            }
        }

        return ClosestByWalk(candidates, cell);
    }

    /// <summary>
    /// Keeps the closest few buildings by straight line; only those get a
    /// (more expensive) walking estimate. With a dozen stockpiles this halves
    /// the cost of a decision.
    /// </summary>
    private void AddBuildingCandidate(ref int count, int building, int cell)
    {
        (int x, int y, int width, int height) = _buildings.RectOf(building);
        int cx = cell % _grid.Width;
        int cy = cell / _grid.Width;
        int distance = CoarseGraph.Octile(cx, cy, Math.Clamp(cx, x, x + width - 1), Math.Clamp(cy, y, y + height - 1));
        if (count == _candidateTask.Length && distance >= _candidateDistance[count - 1])
        {
            return; // farther than all of them: not worth asking whether it can be reached
        }

        // One that cannot be walked to must not take the place of one that can.
        if (_buildings.AccessCell(building, cell) < 0)
        {
            return;
        }

        InsertCandidate(ref count, building, distance);
    }

    private int ClosestByWalk(int candidates, int cell)
    {
        int best = -1;
        int bestCost = int.MaxValue;
        for (int i = 0; i < candidates; i++)
        {
            int building = _candidateTask[i];
            int access = _buildings.AccessCell(building, cell);
            if (access < 0)
            {
                continue;
            }

            int cost = _coarse.Estimate(cell, access);
            if (cost < bestCost || (cost == bestCost && building < best))
            {
                bestCost = cost;
                best = building;
            }
        }

        return best;
    }

    private bool IsHarvestable(int cell)
    {
        var kind = (FeatureKind)_grid.Feature[cell];
        return kind != FeatureKind.None && _data.Feature(kind) is not null;
    }

    // --- Execution -------------------------------------------------------------

    private void Execute(int slot, long tick)
    {
        VillagerStore store = Store;
        int front = store.FrontIndex(slot);
        switch (store.ActionKind[front])
        {
            case ActionType.MoveTo:
                Move(slot, store.ActionTarget[front], tick);
                break;

            case ActionType.Work:
                store.ActionArg[front] -= WorkUnits(slot, store.NextKind(slot) == ActionType.Forage ? Bonus(SkillEffect.HarvestSpeed) : 0);
                if (store.ActionArg[front] <= 0)
                {
                    store.PopFront(slot);
                }

                break;

            case ActionType.Harvest:
                Harvest(slot, store.ActionTarget[front], store.ActionArg[front], tick);
                store.PopFront(slot);
                break;

            case ActionType.Deposit:
                Deposit(slot, store.ActionTarget[front], store.ActionArg[front]);
                store.PopFront(slot);
                break;

            case ActionType.Withdraw:
                if (Withdraw(slot, store.ActionTarget[front], store.ActionArg[front], store.ActionData1[front], store.ActionData2[front]))
                {
                    store.PopFront(slot);
                }
                else
                {
                    Abandon(slot, tick);
                }

                break;

            case ActionType.DeliverToSite:
                DeliverToSite(slot, store.ActionTarget[front], store.ActionArg[front]);
                store.PopFront(slot);
                break;

            case ActionType.Construct:
                Construct(slot, front, tick);
                break;

            case ActionType.Repair:
                DoRepair(slot, front, tick);
                break;

            case ActionType.Rest:
                Rest(slot, front);
                break;

            case ActionType.Serve:
                Serve(slot, front);
                break;

            case ActionType.Study:
                Study(slot, front);
                break;

            case ActionType.FetchWater:
                if (--store.ActionData1[front] <= 0)
                {
                    store.PopFront(slot);
                }

                break;

            case ActionType.Douse:
                Douse(slot, front, tick);
                break;

            case ActionType.Treat:
                Treat(slot, front);
                break;

            case ActionType.Herb:
                GatherHerbs(slot, front);
                break;

            case ActionType.TakeHerb:
                TakeHerb(slot, store.ActionTarget[front], store.ActionArg[front]);
                store.PopFront(slot);
                break;

            case ActionType.Drink:
                Drink(slot, store.ActionTarget[front], store.ActionArg[front], tick);
                store.PopFront(slot);
                break;

            case ActionType.Eat:
                Eat(slot, store.ActionTarget[front], store.ActionArg[front]);
                store.PopFront(slot);
                break;

            case ActionType.TakeTool:
                TakeTool(slot, store.ActionTarget[front], store.ActionArg[front]);
                store.PopFront(slot);
                break;

            case ActionType.TakeCoat:
                TakeCoat(slot, store.ActionTarget[front], store.ActionArg[front]);
                store.PopFront(slot);
                break;

            case ActionType.Craft:
                Craft(slot, front, tick);
                break;

            case ActionType.Hunt:
                Hunt(slot, front, tick);
                break;

            case ActionType.Fish:
                FishTrip(slot, front);
                break;

            case ActionType.PlantFruitTree:
                PlantFruitTree(slot, front);
                break;

            case ActionType.PickFruit:
                PickFruit(slot, front);
                break;

            case ActionType.Tend:
                Tend(slot, front);
                break;

            case ActionType.Slaughter:
                Slaughter(slot, front);
                break;

            case ActionType.Extract:
                Extract(slot, front, tick);
                break;

            case ActionType.Fell:
                Fell(slot, store.ActionTarget[front], tick);
                store.PopFront(slot);
                break;

            case ActionType.Plant:
                PlantTree(slot, store.ActionTarget[front], store.ActionArg[front]);
                store.PopFront(slot);
                break;

            case ActionType.Sow:
                Sow(slot, front, tick);
                break;

            case ActionType.Reap:
                Reap(slot, front, tick);
                break;

            case ActionType.Forage:
                Forage(slot, store.ActionTarget[front], store.ActionArg[front], tick);
                store.PopFront(slot);
                break;

            case ActionType.WarmUp:
                if (WarmUp(slot, store.ActionTarget[front], store.ActionArg[front]))
                {
                    store.PopFront(slot);
                }

                break;

            default:
                store.ClearPlan(slot);
                break;
        }
    }

    private void Move(int slot, int target, long tick)
    {
        VillagerStore store = Store;

        if (store.PathLength[slot] == 0)
        {
            int start = store.FromCell[slot];
            if (start == target)
            {
                store.PopFront(slot);
                return;
            }

            PathResult result = _paths.TryFind(start, target, _pathScratch);
            if (result == PathResult.Deferred)
            {
                return;
            }

            if (result == PathResult.Unreachable)
            {
                Abandon(slot, tick);
                return;
            }

            store.SetPath(slot, _pathScratch);
            store.PathIndex[slot] = 0;
            if (!BeginStep(slot))
            {
                return;
            }
        }

        store.Progress[slot] += SpeedOf(slot);
        while (store.Progress[slot] >= store.StepCost[slot])
        {
            store.Progress[slot] -= store.StepCost[slot];
            store.FromCell[slot] = store.ToCell[slot];

            if (store.PathIndex[slot] >= store.PathLength[slot] - 1)
            {
                // Arrived.
                store.Progress[slot] = 0;
                store.PathLength[slot] = 0;
                store.PathIndex[slot] = 0;
                store.PopFront(slot);
                return;
            }

            if (!BeginStep(slot))
            {
                return;
            }
        }
    }

    /// <summary>
    /// Starts the step to the next cell of the path. If that cell has become
    /// impassable (a building appeared), the path is dropped and recomputed.
    /// </summary>
    private bool BeginStep(int slot)
    {
        VillagerStore store = Store;
        int from = store.FromCell[slot];
        int index = store.PathIndex[slot] + 1;
        int next = store.Path[slot][index];
        int cost = _nav.CostAt(next);
        if (cost == NavMap.Blocked)
        {
            store.PathLength[slot] = 0;
            store.Progress[slot] = 0;
            store.ToCell[slot] = from;
            return false;
        }

        int stepCost = cost * _config.TicksPerCell * (100 + _snowSlowdown) / 100;
        if (store.FireTarget[slot] >= 0)
        {
            stepCost = Math.Max(1, stepCost * 100 / _data.Config.Fire.RunPercent); // firefighters run
        }
        bool diagonal = (next % _grid.Width) != (from % _grid.Width) && (next / _grid.Width) != (from / _grid.Width);
        if (diagonal)
        {
            stepCost = (stepCost * DiagonalNumerator) >> FixedShift;
        }

        store.PathIndex[slot] = index;
        store.ToCell[slot] = next;
        store.StepCost[slot] = stepCost;
        return true;
    }

    private void Harvest(int slot, int task, int generation, long tick)
    {
        VillagerStore store = Store;
        store.TaskSlot[slot] = -1;
        if (!_tasks.Slots.IsAlive(new EntityId(task, generation)))
        {
            return; // cancelled meanwhile
        }

        int cell = _tasks.CellOf(task);
        var kind = (FeatureKind)_grid.Feature[cell];
        FeatureDef? feature = _data.Feature(kind);
        if (feature is null || store.FromCell[slot] != cell)
        {
            // The feature died or changed while the villager was on the way.
            _tasks.Remove(task);
            return;
        }

        int x = cell % _grid.Width;
        int y = cell / _grid.Width;
        int weight = _data.Resources[feature.ResourceIndex].Weight;
        int canCarry = CarryOf(slot) / weight;

        int units;
        bool exhausted;
        if (feature.YieldFromData)
        {
            int left = _grid.FeatureData[cell];
            units = Math.Min(left, canCarry);
            exhausted = units >= left;
            if (!exhausted)
            {
                _grid.SetFeature(x, y, kind, (byte)(left - units));
            }
        }
        else
        {
            units = Math.Min(feature.YieldByStage[(int)Features.StageOf(_grid.FeatureData[cell])], canCarry);
            exhausted = true;
        }

        if (exhausted)
        {
            _grid.ClearFeature(x, y);
            _tasks.Remove(task);
        }
        else
        {
            _tasks.Release(task, slot);
        }

        if (units > 0)
        {
            store.CarryResource[slot] = feature.ResourceIndex;
            store.CarryAmount[slot] = units;
        }

        store.NextDecisionTick[slot] = tick;
    }

    private void Deposit(int slot, int building, int generation)
    {
        VillagerStore store = Store;
        if (!_buildings.Slots.IsAlive(new EntityId(building, generation)) || store.CarryAmount[slot] == 0)
        {
            return;
        }

        int stored = _buildings.Deposit(building, store.CarryResource[slot], store.CarryAmount[slot]);
        store.CarryAmount[slot] -= stored;

        // Goods promised to this house have arrived (what did not fit goes to storage).
        if (store.SiteSlot[slot] == building && store.SiteGeneration[slot] == generation)
        {
            _buildings.Unreserve(building, store.SiteResource[slot], store.SiteAmount[slot]);
            ClearSitePromise(slot);
        }

        if (store.CarryAmount[slot] == 0)
        {
            store.CarryResource[slot] = -1;
        }
    }

    /// <summary>Takes promised materials from storage; false when there is nothing left to take.</summary>
    private bool Withdraw(int slot, int building, int generation, int resource, int amount)
    {
        VillagerStore store = Store;
        if (!_buildings.Slots.IsAlive(new EntityId(building, generation)))
        {
            return false;
        }

        int taken = _buildings.Withdraw(building, resource, amount);
        if (taken == 0)
        {
            return false;
        }

        // Someone else took part of it: promise the site only what we carry.
        if (taken < store.SiteAmount[slot] && SiteStillValid(slot))
        {
            _buildings.Unreserve(store.SiteSlot[slot], resource, store.SiteAmount[slot] - taken);
            store.SiteAmount[slot] = taken;
        }

        // A cold villager may set out for firewood with its hands full.
        PutAwayWhatIsCarried(slot, building);
        store.CarryResource[slot] = resource;
        store.CarryAmount[slot] = taken;
        return true;
    }

    /// <summary>
    /// Empties the hands before taking something else: into the storage the
    /// villager stands at, or the closest one with room (with none at all it is
    /// lost, as when a villager dies).
    /// </summary>
    private void PutAwayWhatIsCarried(int slot, int storage)
    {
        VillagerStore store = Store;
        int resource = store.CarryResource[slot];
        int amount = store.CarryAmount[slot];
        if (amount <= 0)
        {
            return;
        }

        if (_buildings.DefOf(storage).ReceivesDeliveries && _buildings.Accepts(storage, resource))
        {
            amount -= _buildings.Deposit(storage, resource, amount);
        }

        _buildings.DistributeToStorage(resource, amount, store.FromCell[slot]);
        store.CarryAmount[slot] = 0;
        store.CarryResource[slot] = -1;
    }

    private void DeliverToSite(int slot, int site, int generation)
    {
        VillagerStore store = Store;
        if (_buildings.Slots.IsAlive(new EntityId(site, generation)) && store.CarryAmount[slot] > 0)
        {
            int resource = store.CarryResource[slot];
            int amount = Math.Min(store.CarryAmount[slot], store.SiteAmount[slot]);
            _buildings.Unreserve(site, resource, store.SiteAmount[slot]);
            _buildings.Deliver(site, resource, amount);
            store.CarryAmount[slot] -= amount;
            if (store.CarryAmount[slot] == 0)
            {
                store.CarryResource[slot] = -1;
            }
        }

        // If the site is gone the goods stay in hand and go to storage next.
        ClearSitePromise(slot);
    }

    private void Construct(int slot, int front, long tick)
    {
        VillagerStore store = Store;
        int site = store.ActionTarget[front];
        if (!_buildings.Slots.IsAlive(new EntityId(site, store.ActionArg[front]))
            || _buildings.StateOf(site) != BuildState.Building
            || _buildings.IsPaused(site))
        {
            store.PopFront(slot);
            return;
        }

        int units = Math.Min(WorkUnits(slot, Bonus(SkillEffect.BuildSpeed)), _buildings.LaborRequiredTicks(site) - _buildings.LaborDone(site));
        if (units > 0)
        {
            Construction.Work(site, units, tick);
        }

        if (--store.ActionData1[front] <= 0 || !_buildings.Slots.IsAlive(site) || _buildings.IsComplete(site))
        {
            store.PopFront(slot);
        }
    }

    private bool SiteStillValid(int slot) =>
        Store.SiteSlot[slot] >= 0 && _buildings.Slots.IsAlive(new EntityId(Store.SiteSlot[slot], Store.SiteGeneration[slot]));

    private void ClearSitePromise(int slot)
    {
        VillagerStore store = Store;
        store.SiteSlot[slot] = -1;
        store.SiteResource[slot] = -1;
        store.SiteAmount[slot] = 0;
    }

    /// <summary>Drops the current plan (something became impossible) and releases what it held.</summary>
    private void Abandon(int slot, long tick)
    {
        VillagerStore store = Store;
        int task = store.TaskSlot[slot];
        if (task >= 0)
        {
            _tasks.Release(task, slot);
            store.TaskSlot[slot] = -1;
        }

        if (SiteStillValid(slot))
        {
            _buildings.Unreserve(store.SiteSlot[slot], store.SiteResource[slot], store.SiteAmount[slot]);
        }

        ClearSitePromise(slot);
        ReleaseRepair(slot);
        store.ClearPlan(slot);
        store.NextDecisionTick[slot] = tick + _config.IdleRecheckTicks;
    }

    internal void Write(BinaryWriter writer)
    {
        _rng.Write(writer);
        foreach (int target in _professionTargets)
        {
            writer.Write(target);
        }

        WriteNeeds(writer);
        WritePopulation(writer);
        WriteMood(writer);
        WriteServices(writer);
        WriteDisease(writer);
        WriteEmigration(writer);
        Store.Write(writer);
    }

    internal void Read(BinaryReader reader)
    {
        _rng = Rng.Read(reader);
        for (int i = 0; i < _professionTargets.Length; i++)
        {
            _professionTargets[i] = reader.ReadInt32();
        }

        ReadNeeds(reader);
        ReadPopulation(reader);
        ReadMood(reader);
        ReadServices(reader);
        ReadDisease(reader);
        ReadEmigration(reader);
        Store.Read(reader);
        SnapPreviousPositions();
        _dietPending = SaveFormat.Version < 11;
    }

    internal void AddTo(ref StateHasher hasher)
    {
        _rng.AddTo(ref hasher);
        hasher.Add<int>(_professionTargets);
        AddNeedsTo(ref hasher);
        AddPopulationTo(ref hasher);
        AddMoodTo(ref hasher);
        AddServicesTo(ref hasher);
        AddDiseaseTo(ref hasher);
        AddEmigrationTo(ref hasher);
        Store.AddTo(ref hasher);
    }
}

using Banished2.Sim.Buildings;
using Banished2.Sim.Core;
using Banished2.Sim.Data;
using Banished2.Sim.Entities;
using Banished2.Sim.Navigation;
using Banished2.Sim.Tasks;
using Banished2.Sim.World;

namespace Banished2.Sim.Villagers;

/// <summary>What a villager is doing, for the interface.</summary>
public enum Activity
{
    Idle,
    WalkingToWork,
    Working,
    Carrying,
    WaitingForPath,
}

/// <summary>
/// The behaviour of villagers. Phase 2: every villager is a labourer who
/// harvests marked trees, rocks and ore and carries the goods to storage.
/// </summary>
/// <remarks>
/// <para>
/// Each villager follows a short plan of atomic actions (walk, work,
/// harvest, deposit). When the plan is empty the villager decides on a new
/// one. Everything that can change in the meantime (the tree died, the
/// stockpile is full, the path got blocked) is checked again when the action
/// runs, and the plan is dropped cleanly if it no longer makes sense.
/// </para>
/// <para>
/// Movement uses integer progress: a step onto a cell costs that cell's
/// movement cost times <see cref="VillagerConfig.TicksPerCell"/>, and a
/// villager advances by <see cref="NavMap.BaseCost"/> per tick, so open
/// ground takes exactly TicksPerCell ticks per cell.
/// </para>
/// </remarks>
public sealed class VillagerSystem
{
    private const int DiagonalNumerator = 181;
    private const int FixedShift = 7;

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
    }

    public VillagerStore Store { get; } = new();

    public PathService Paths => _paths;

    private int Speed => NavMap.BaseCost;

    /// <summary>Creates a villager standing on a cell, with a name picked at random.</summary>
    public EntityId Spawn(int familyName, int cell, long tick)
    {
        int firstName = _rng.NextInt(_data.Names.FirstNames.Length);
        EntityId id = Store.Add(firstName, familyName, cell, tick);
        Store.NextDecisionTick[id.Slot] = tick + (id.Slot % _config.IdleRecheckTicks);
        (Store.PreviousX[id.Slot], Store.PreviousY[id.Slot]) = Position(id.Slot);
        return id;
    }

    public int PickFamilyName() => _rng.NextInt(_data.Names.FamilyNames.Length);

    public string NameOf(int slot) =>
        $"{_data.Names.FirstNames[Store.FirstName[slot]]} {_data.Names.FamilyNames[Store.FamilyName[slot]]}";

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
        return front switch
        {
            ActionType.None => Activity.Idle,
            ActionType.MoveTo when Store.PathLength[slot] == 0 => Activity.WaitingForPath,
            ActionType.MoveTo => Store.NextKind(slot) == ActionType.Deposit ? Activity.Carrying : Activity.WalkingToWork,
            ActionType.Deposit => Activity.Carrying,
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

    public void Tick(long tick)
    {
        _paths.BeginTick();
        VillagerStore store = Store;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            if (!store.Slots.IsAlive(slot))
            {
                continue;
            }

            (store.PreviousX[slot], store.PreviousY[slot]) = Position(slot);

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

        if (store.CarryAmount[slot] > 0)
        {
            int storage = FindStorage(cell, store.CarryResource[slot]);
            if (storage >= 0)
            {
                int access = _buildings.AccessCell(storage, cell);
                EntityId id = _buildings.Slots.IdOf(storage);
                store.Enqueue(slot, ActionType.MoveTo, access, 0);
                store.Enqueue(slot, ActionType.Deposit, storage, id.Generation);
                return;
            }

            store.NextDecisionTick[slot] = tick + _config.IdleRecheckTicks;
            return;
        }

        int task = FindTask(cell, tick);
        if (task >= 0)
        {
            int taskCell = _tasks.CellOf(task);
            FeatureDef feature = _data.Feature((FeatureKind)_grid.Feature[taskCell])!;
            _tasks.Reserve(task, slot);
            store.TaskSlot[slot] = task;
            store.Enqueue(slot, ActionType.MoveTo, taskCell, 0);
            store.Enqueue(slot, ActionType.Work, 0, feature.WorkTicks);
            store.Enqueue(slot, ActionType.Harvest, task, _tasks.Slots.IdOf(task).Generation);
            return;
        }

        store.NextDecisionTick[slot] = tick + _config.IdleRecheckTicks;
    }

    /// <summary>
    /// Best open task for a villager standing on <paramref name="cell"/>: the
    /// closest few by straight line (within each task's search radius, which
    /// grows while the task waits) are re-ranked by estimated walking distance.
    /// Ties go to the lower slot, so the choice is deterministic.
    /// </summary>
    private int FindTask(int cell, long tick)
    {
        int x = cell % _grid.Width;
        int y = cell / _grid.Width;
        int candidates = 0;
        int ticksPerDay = _data.Config.Time.TicksPerDay;

        for (int task = 0; task < _tasks.Slots.HighWater; task++)
        {
            if (!_tasks.Slots.IsAlive(task) || _tasks.ReservedBy(task) >= 0)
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

    /// <summary>Closest storage (by estimated walk) that accepts the resource and has room for one unit.</summary>
    private int FindStorage(int cell, int resource)
    {
        int weight = _data.Resources[resource].Weight;
        int best = -1;
        int bestCost = int.MaxValue;
        for (int building = 0; building < _buildings.Slots.HighWater; building++)
        {
            if (!_buildings.Slots.IsAlive(building)
                || !_buildings.DefOf(building).IsStorage
                || !_buildings.DefOf(building).ReceivesDeliveries
                || !_buildings.Accepts(building, resource)
                || _buildings.FreeWeight(building) < weight)
            {
                continue;
            }

            int access = _buildings.AccessCell(building, cell);
            if (access < 0)
            {
                continue;
            }

            int cost = _coarse.Estimate(cell, access);
            if (cost < bestCost)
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
                if (--store.ActionArg[front] <= 0)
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

        store.Progress[slot] += Speed;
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

        int stepCost = cost * _config.TicksPerCell;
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
        int canCarry = _config.CarryCapacity / weight;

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
        if (store.CarryAmount[slot] == 0)
        {
            store.CarryResource[slot] = -1;
        }
    }

    /// <summary>Drops the current plan (target unreachable) and releases the task.</summary>
    private void Abandon(int slot, long tick)
    {
        VillagerStore store = Store;
        int task = store.TaskSlot[slot];
        if (task >= 0)
        {
            _tasks.Release(task, slot);
            store.TaskSlot[slot] = -1;
        }

        store.ClearPlan(slot);
        store.NextDecisionTick[slot] = tick + _config.IdleRecheckTicks;
    }

    internal void Write(BinaryWriter writer)
    {
        _rng.Write(writer);
        Store.Write(writer);
    }

    internal void Read(BinaryReader reader)
    {
        _rng = Rng.Read(reader);
        Store.Read(reader);
        SnapPreviousPositions();
    }

    internal void AddTo(ref StateHasher hasher)
    {
        _rng.AddTo(ref hasher);
        Store.AddTo(ref hasher);
    }
}

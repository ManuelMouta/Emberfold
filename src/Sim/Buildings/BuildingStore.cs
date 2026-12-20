using System.Runtime.InteropServices;
using Emberfold.Sim.Core;
using Emberfold.Sim.Data;
using Emberfold.Sim.Entities;
using Emberfold.Sim.Navigation;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Buildings;

/// <summary>Why a building cannot be placed. Shown by the interface while the player drags.</summary>
public enum PlacementResult
{
    Ok = 0,
    OutOfMap,
    BadSize,
    NotBuildable,
    Water,
    Mountain,
    Occupied,
    FeatureInTheWay,
    TooSteep,
    Road,
    NeedsWater,
    NeedsLandAtEnds,
    NeedsShore,
    NeedsMountain,
    Pit,
    NeedsRock,
    NeedsBigRiver,

    /// <summary>The village does not meet the building's rule yet (task 21.4).</summary>
    Locked,
}

/// <summary>Life of a building. Values are part of the save format.</summary>
public enum BuildState : byte
{
    /// <summary>Placed: trees and rocks on the site are being removed.</summary>
    Clearing = 0,

    /// <summary>Clear: materials are being delivered and builders are working.</summary>
    Building = 1,

    Complete = 2,
}

/// <summary>
/// Every building on the map, as arrays indexed by slot, plus the occupancy
/// layer (which building covers each cell). Storage buildings keep their
/// inventory here; construction sites use the same inventory slots for the
/// materials delivered so far.
/// </summary>
/// <summary>Where a field is in its year. Values are part of the save format.</summary>
public enum CropStage : byte
{
    /// <summary>Waiting for the sowing season.</summary>
    Waiting = 0,
    Sowing = 1,
    Growing = 2,
    Ripe = 3,

    /// <summary>Harvested, killed by frost, or resting (fallow) until next year.</summary>
    Done = 4,
}

public sealed class BuildingStore
{
    private readonly GameData _data;
    private readonly WorldGrid _grid;
    private readonly NavMap _nav;
    private readonly int _resourceCount;
    private int[] _def = [];
    private int[] _x = [];
    private int[] _y = [];
    private int[] _width = [];
    private int[] _height = [];
    private byte[] _rotation = [];
    private BuildState[] _state = [];
    private bool[] _paused = [];
    private int[] _laborDone = [];
    private int[] _capacity = [];
    private int[] _storedWeight = [];
    private int[] _inventory = [];
    private int[] _reserved = [];
    private int[] _heat = [];
    private int[] _workerLimit = [];
    private long[] _readyAt = [];
    private CropStage[] _cropStage = [];
    private int[] _cropGrowth = [];
    private int[] _cropPlanted = [];
    private int[] _cropHarvested = [];
    private int[] _cropHealth = [];
    private bool[] _fallow = [];
    private bool[] _autoFallow = [];
    private int[] _condition = [];
    private int[] _repairBy = [];
    private byte[] _crop = [];
    private byte[] _nextCrop = [];
    private int[] _orchardAge = [];
    private int[] _animals = [];
    private int[] _breeding = [];
    private int[] _products = [];
    private int[] _reserve = [];

    public BuildingStore(GameData data, WorldGrid grid, NavMap nav)
    {
        _data = data;
        _grid = grid;
        _nav = nav;
        _resourceCount = data.Resources.Count;
        Occupancy = new int[grid.CellCount];
        Slots = new SlotAllocator(16);
        Slots.Grown += Resize;
        Resize(Slots.Capacity);
    }

    public SlotAllocator Slots { get; }

    /// <summary>Building slot + 1 for every cell, 0 where there is no building.</summary>
    public int[] Occupancy { get; }

    /// <summary>Incremented whenever a building is added, removed or changes state (for the renderer).</summary>
    public int Version { get; private set; }

    public BuildingDef DefOf(int slot) => _data.Buildings[_def[slot]];

    public (int X, int Y, int Width, int Height) RectOf(int slot) => (_x[slot], _y[slot], _width[slot], _height[slot]);

    public int CellsOf(int slot) => _width[slot] * _height[slot];

    /// <summary>Quarter turns (0-3) applied to the building's model.</summary>
    public int RotationOf(int slot) => _rotation[slot];

    public BuildState StateOf(int slot) => _state[slot];

    public bool IsComplete(int slot) => _state[slot] == BuildState.Complete;

    public bool IsPaused(int slot) => _paused[slot];

    public int StoredWeight(int slot) => _storedWeight[slot];

    internal Progress.SkillTree? Tree { get; set; }

    /// <summary>What the building holds, in weight (task 21.8: barns can hold more).</summary>
    public int Capacity(int slot) =>
        Tree is { } tree && DefOf(slot) is { StorageCapacity: > 0, Buildable: true, IsMarket: false, IsTradingPost: false } ? tree.Raise(_capacity[slot], SkillEffect.BarnCapacity) : _capacity[slot];

    public int FreeWeight(int slot) => Capacity(slot) - _storedWeight[slot];

    public int AmountOf(int slot, int resource) => _inventory[(slot * _resourceCount) + resource];

    // --- Construction -----------------------------------------------------------

    public int RequiredAmount(int slot, int resource) => Material(DefOf(slot).RequiredAmount(resource, CellsOf(slot)));

    /// <summary>A material cost after the skill tree's saving (task 21.8), never rounded down to less than the saving allows.</summary>
    public int Material(int amount) => Tree is { } tree ? (int)(((long)amount * (100 - tree.Of(SkillEffect.Materials))) + 99) / 100 : amount;

    /// <summary>Materials of a resource delivered to a construction site.</summary>
    public int DeliveredAmount(int slot, int resource) => _inventory[(slot * _resourceCount) + resource];

    /// <summary>Materials of a resource on their way to a construction site.</summary>
    public int ReservedAmount(int slot, int resource) => _reserved[(slot * _resourceCount) + resource];

    /// <summary>Materials still to be fetched for a site (not delivered and not on the way).</summary>
    public int MissingAmount(int slot, int resource) =>
        RequiredAmount(slot, resource) - DeliveredAmount(slot, resource) - ReservedAmount(slot, resource);

    public bool AllMaterialsDelivered(int slot)
    {
        BuildingDef def = DefOf(slot);
        int cells = CellsOf(slot);
        for (int r = 0; r < _resourceCount; r++)
        {
            if (DeliveredAmount(slot, r) < Material(def.RequiredAmount(r, cells)))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Builder work done so far, in ticks.</summary>
    public int LaborDone(int slot) => _laborDone[slot];

    public int LaborRequiredTicks(int slot) =>
        DefOf(slot).RequiredLabor(CellsOf(slot)) * _data.Config.Construction.LaborTicksPerUnit;

    /// <summary>0 to 1: materials and builder work together, for progress bars.</summary>
    public float Progress(int slot)
    {
        if (_state[slot] == BuildState.Complete)
        {
            return 1f;
        }

        BuildDef(slot, out int requiredMaterials, out int delivered);
        int labor = LaborRequiredTicks(slot);
        float materials = requiredMaterials == 0 ? 1f : (float)delivered / requiredMaterials;
        float work = labor == 0 ? 1f : (float)_laborDone[slot] / labor;
        return (materials + work) * 0.5f;
    }

    internal void Reserve(int slot, int resource, int amount) => _reserved[(slot * _resourceCount) + resource] += amount;

    internal void Unreserve(int slot, int resource, int amount)
    {
        int index = (slot * _resourceCount) + resource;
        _reserved[index] = Math.Max(0, _reserved[index] - amount);
    }

    internal void Deliver(int slot, int resource, int amount) => _inventory[(slot * _resourceCount) + resource] += amount;

    internal void AddLabor(int slot, int ticks) => _laborDone[slot] += ticks;

    internal void SetState(int slot, BuildState state)
    {
        _state[slot] = state;
        Version++;
    }

    internal void SetPaused(int slot, bool paused)
    {
        _paused[slot] = paused;
        Version++;
    }

    /// <summary>Materials are consumed when the building is finished.</summary>
    internal void ClearMaterials(int slot)
    {
        Array.Clear(_inventory, slot * _resourceCount, _resourceCount);
        Array.Clear(_reserved, slot * _resourceCount, _resourceCount);
        _storedWeight[slot] = 0;
    }

    // --- Houses -------------------------------------------------------------------

    /// <summary>Heat left in a house's fire, in degree-ticks below the cold threshold.</summary>
    public int HeatOf(int slot) => _heat[slot];

    internal void SetHeat(int slot, int heat) => _heat[slot] = heat;

    // --- Workplaces ---------------------------------------------------------------

    /// <summary>How many workers the player wants in a workplace (at most its definition's maximum).</summary>
    public int WorkerLimit(int slot) => _workerLimit[slot];

    internal void SetWorkerLimit(int slot, int count) => _workerLimit[slot] = Math.Clamp(count, 0, MaxWorkers(slot));

    /// <summary>Most workers the building can take: fixed, or by area for fields (one per CellsPerWorker cells).</summary>
    public int MaxWorkers(int slot)
    {
        BuildingDef def = DefOf(slot);
        if (def.CellsPerWorker <= 0)
        {
            return def.Workers;
        }

        int area = _width[slot] * _height[slot];
        return Math.Clamp((area + def.CellsPerWorker - 1) / def.CellsPerWorker, 1, def.Workers);
    }

    // --- Fields -------------------------------------------------------------------

    public CropStage CropStageOf(int slot) => _cropStage[slot];

    /// <summary>Degree-days the crop has had since it was sown.</summary>
    public int CropGrowth(int slot) => _cropGrowth[slot];

    /// <summary>Cells sown this year (in cell order).</summary>
    public int CropPlanted(int slot) => _cropPlanted[slot];

    /// <summary>Cells harvested this year (in cell order).</summary>
    public int CropHarvested(int slot) => _cropHarvested[slot];

    /// <summary>Crop health, 0-100; frost lowers it.</summary>
    public int CropHealth(int slot) => _cropHealth[slot];

    /// <summary>True when the player left the field to rest this year.</summary>
    public bool IsFallow(int slot) => _fallow[slot];

    internal void SetFallow(int slot, bool fallow) => _fallow[slot] = fallow;

    /// <summary>True when the field rests and is sown again by itself, as its soil wears and recovers (task 20.3).</summary>
    public bool IsAutoFallow(int slot) => _autoFallow[slot];

    /// <summary>The condition of a new building (task 32.6): a hundredth of a percent is 100.</summary>
    public const int FullCondition = 1_000_000;

    /// <summary>The building's condition, 0 to <see cref="FullCondition"/>.</summary>
    public int ConditionOf(int slot) => _condition[slot];

    /// <summary>The condition in whole percent.</summary>
    public int ConditionPercent(int slot) => _condition[slot] / (FullCondition / 100);

    internal void SetCondition(int slot, int condition) => _condition[slot] = Math.Clamp(condition, 0, FullCondition);

    /// <summary>The builder who has promised to repair the building, or -1.</summary>
    public int RepairerOf(int slot) => _repairBy[slot] - 1;

    internal void ClaimRepair(int slot, int villager) => _repairBy[slot] = villager + 1;

    internal void ReleaseRepair(int slot) => _repairBy[slot] = 0;

    internal void SetAutoFallow(int slot, bool auto) => _autoFallow[slot] = auto;

    /// <summary>Crop index (into <see cref="FarmingConfig.Crops"/>) of what the field grows this year.</summary>
    public int CropOf(int slot) => _crop[slot];

    /// <summary>Crop the field will sow next (the player's choice; the same as <see cref="CropOf"/> unless changed mid-season).</summary>
    public int NextCropOf(int slot) => _nextCrop[slot];

    /// <summary>
    /// Chooses what a field sows. It takes effect at once while nothing is
    /// sown yet this year, otherwise from the next year.
    /// </summary>
    internal void ChooseCrop(int slot, int crop)
    {
        _nextCrop[slot] = (byte)crop;
        if (_cropPlanted[slot] == 0 && _animals[slot] == 0)
        {
            _crop[slot] = (byte)crop;
        }
    }

    /// <summary>The recipe a workplace makes now (the chosen one when it has several), or null.</summary>
    public RecipeDef? RecipeOf(int slot)
    {
        RecipeDef[] recipes = DefOf(slot).Recipes;
        return recipes.Length == 0 ? null : recipes[Math.Min(_crop[slot], recipes.Length - 1)];
    }

    /// <summary>
    /// The fuel a house burns or fetches next: the lowest burn order present
    /// (firewood before coal), then the most plentiful. -1 when there is none.
    /// </summary>
    public int PreferredFuel(int slot)
    {
        int best = -1;
        int bestOrder = int.MaxValue;
        int bestAmount = 0;
        for (int r = 0; r < _resourceCount; r++)
        {
            ResourceDef resource = _data.Resources[r];
            int amount = _inventory[(slot * _resourceCount) + r];
            if (resource.Category == ResourceCategory.Fuel && amount > 0
                && (resource.BurnOrder < bestOrder || (resource.BurnOrder == bestOrder && amount > bestAmount)))
            {
                best = r;
                bestOrder = resource.BurnOrder;
                bestAmount = amount;
            }
        }

        return best;
    }

    /// <summary>What is left of a quarry's or mine's deposit, in deposit units.</summary>
    public int ReserveOf(int slot) => _reserve[slot];

    internal void SetReserve(int slot, int reserve) => _reserve[slot] = reserve;

    /// <summary>Animals in a pasture.</summary>
    public int AnimalsIn(int slot) => _animals[slot];

    /// <summary>Breeding progress of a pasture, in ten-thousandths of an animal.</summary>
    public int BreedingOf(int slot) => _breeding[slot];

    /// <summary>Eggs or wool waiting in a pasture, in thirtieths of a unit (a month's share per day).</summary>
    public int ProductsOf(int slot) => _products[slot];

    internal void SetLivestock(int slot, int animals, int breeding, int products)
    {
        _animals[slot] = animals;
        _breeding[slot] = breeding;
        _products[slot] = products;
    }

    /// <summary>Days since an orchard's trees were first planted (0 while none are).</summary>
    public int OrchardAgeDays(int slot) => _orchardAge[slot];

    internal void SetOrchardAge(int slot, int days) => _orchardAge[slot] = days;

    /// <summary>The turn of the year: the chosen crop becomes this year's.</summary>
    internal void StartCropYear(int slot) => _crop[slot] = _nextCrop[slot];

    internal void SetCrop(int slot, CropStage stage, int growth, int planted, int harvested, int health)
    {
        _cropStage[slot] = stage;
        _cropGrowth[slot] = growth;
        _cropPlanted[slot] = planted;
        _cropHarvested[slot] = harvested;
        _cropHealth[slot] = health;
    }

    /// <summary>The cell of a field with the given number, counting row by row.</summary>
    public int FieldCell(int slot, int number) =>
        _grid.Index(_x[slot] + (number % _width[slot]), _y[slot] + (number / _width[slot]));

    public int Area(int slot) => _width[slot] * _height[slot];

    /// <summary>Index of a map cell (for code that lays things out inside a footprint).</summary>
    public int FieldCellAt(int x, int y) => _grid.Index(x, y);

    /// <summary>Tick from which the workplace may act again (hunting cabins after a kill).</summary>
    public long ReadyAt(int slot) => _readyAt[slot];

    internal void SetReadyAt(int slot, long tick) => _readyAt[slot] = tick;

    public bool IsWorkplace(int slot) => DefOf(slot).IsWorkplace && _state[slot] == BuildState.Complete;

    public bool IsHouse(int slot) => DefOf(slot).IsHouse && _state[slot] == BuildState.Complete;

    /// <summary>Units of every resource of a category in a building.</summary>
    public int AmountOfCategory(int slot, ResourceCategory category)
    {
        int total = 0;
        for (int r = 0; r < _resourceCount; r++)
        {
            if (_data.Resources[r].Category == category)
            {
                total += _inventory[(slot * _resourceCount) + r];
            }
        }

        return total;
    }

    /// <summary>Units of a category promised to a building but not yet brought.</summary>
    public int ReservedOfCategory(int slot, ResourceCategory category)
    {
        int total = 0;
        for (int r = 0; r < _resourceCount; r++)
        {
            if (_data.Resources[r].Category == category)
            {
                total += _reserved[(slot * _resourceCount) + r];
            }
        }

        return total;
    }

    /// <summary>The resource of a category a building has most of, or -1 (ties go to the lower index).</summary>
    public int MostPlentiful(int slot, ResourceCategory category)
    {
        int best = -1;
        int bestAmount = 0;
        for (int r = 0; r < _resourceCount; r++)
        {
            int amount = _inventory[(slot * _resourceCount) + r];
            if (_data.Resources[r].Category == category && amount > bestAmount)
            {
                bestAmount = amount;
                best = r;
            }
        }

        return best;
    }

    // --- Storage ------------------------------------------------------------------

    /// <summary>Total of a resource in every finished storage building.</summary>
    public int TotalStock(int resource)
    {
        int total = 0;
        for (int slot = 0; slot < Slots.HighWater; slot++)
        {
            if (Slots.IsAlive(slot) && _state[slot] == BuildState.Complete && DefOf(slot).IsStorage)
            {
                total += _inventory[(slot * _resourceCount) + resource];
            }
        }

        return total;
    }

    public int BuildingAt(int cellIndex) => Occupancy[cellIndex] - 1;

    public bool Accepts(int slot, int resource) =>
        DefOf(slot).AcceptsCategory(_data.Resources[resource].Category);

    /// <summary>
    /// Whether some finished storage that villagers deliver to (the settlers'
    /// cart included, markets not) has room for one unit of the resource.
    /// </summary>
    public bool HasRoomFor(int resource)
    {
        int weight = _data.Resources[resource].Weight;
        for (int slot = 0; slot < Slots.HighWater; slot++)
        {
            if (Slots.IsAlive(slot) && _state[slot] == BuildState.Complete && DefOf(slot).IsStorage
                && !DefOf(slot).IsMarket && Accepts(slot, resource) && FreeWeight(slot) >= weight)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether an unpaused, unfinished site still misses the resource.</summary>
    /// <summary>As <see cref="HasRoomFor(int)"/>, counting only storage that can be walked to from <paramref name="fromCell"/>.</summary>
    public bool HasRoomFor(int resource, int fromCell)
    {
        int weight = _data.Resources[resource].Weight;
        for (int slot = 0; slot < Slots.HighWater; slot++)
        {
            if (Slots.IsAlive(slot) && _state[slot] == BuildState.Complete && DefOf(slot) is { IsStorage: true, IsMarket: false }
                && Accepts(slot, resource) && FreeWeight(slot) >= weight && AccessCell(slot, fromCell) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>As <see cref="AnySiteMissing(int)"/>, counting only sites that can be walked to from <paramref name="fromCell"/>.</summary>
    public bool AnySiteMissing(int resource, int fromCell)
    {
        for (int slot = 0; slot < Slots.HighWater; slot++)
        {
            if (Slots.IsAlive(slot) && _state[slot] != BuildState.Complete && !_paused[slot] && MissingAmount(slot, resource) > 0
                && AccessCell(slot, fromCell) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    public bool AnySiteMissing(int resource)
    {
        for (int slot = 0; slot < Slots.HighWater; slot++)
        {
            if (Slots.IsAlive(slot) && _state[slot] != BuildState.Complete && !_paused[slot] && MissingAmount(slot, resource) > 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Stores as many units as fit; returns how many were stored.</summary>
    public int Deposit(int slot, int resource, int amount)
    {
        int weight = _data.Resources[resource].Weight;
        int fits = Math.Min(amount, FreeWeight(slot) / weight);
        if (fits <= 0)
        {
            return 0;
        }

        _inventory[(slot * _resourceCount) + resource] += fits;
        _storedWeight[slot] += fits * weight;
        return fits;
    }

    /// <summary>Takes up to <paramref name="amount"/> units; returns how many were taken.</summary>
    public int Withdraw(int slot, int resource, int amount)
    {
        int index = (slot * _resourceCount) + resource;
        int taken = Math.Min(amount, _inventory[index]);
        _inventory[index] -= taken;
        _storedWeight[slot] -= taken * _data.Resources[resource].Weight;
        return taken;
    }

    /// <summary>
    /// Puts goods into the closest storage buildings with room (straight-line
    /// distance), without anyone carrying them. Used for refunds when a site is
    /// cancelled or demolished. Returns what did not fit anywhere (lost).
    /// </summary>
    internal int DistributeToStorage(int resource, int amount, int nearCell)
    {
        // Storage on this side of the water first, then the settlers' cart if it is on
        // this side. Only with neither do the goods go where nobody can fetch them yet,
        // which is still better than losing them (task 30.1).
        int region = _nav.RegionOf(nearCell);
        if (region != 0)
        {
            amount = DistributeTo(resource, amount, nearCell, reachable: true, receiving: true);
            amount = DistributeTo(resource, amount, nearCell, reachable: true, receiving: false);
        }

        return DistributeTo(resource, amount, nearCell, reachable: false, receiving: true);
    }

    private int DistributeTo(int resource, int amount, int nearCell, bool reachable, bool receiving)
    {
        int nearX = nearCell % _grid.Width;
        int nearY = nearCell / _grid.Width;
        int weight = _data.Resources[resource].Weight;
        while (amount > 0)
        {
            int best = -1;
            int bestDistance = int.MaxValue;
            for (int slot = 0; slot < Slots.HighWater; slot++)
            {
                if (!Slots.IsAlive(slot) || _state[slot] != BuildState.Complete || !DefOf(slot).IsStorage || DefOf(slot).IsMarket
                    || DefOf(slot).ReceivesDeliveries != receiving || !Accepts(slot, resource) || FreeWeight(slot) < weight)
                {
                    continue;
                }

                int distance = CoarseGraph.Octile(nearX, nearY, _x[slot], _y[slot]);
                if (distance < bestDistance && (!reachable || AccessCell(slot, nearCell) >= 0))
                {
                    bestDistance = distance;
                    best = slot;
                }
            }

            if (best < 0)
            {
                return amount;
            }

            amount -= Deposit(best, resource, amount);
        }

        return 0;
    }

    // --- Placement ----------------------------------------------------------------

    /// <summary>
    /// Checks whether a building fits. Pure function of the map: the interface
    /// calls it for the placement preview, and the command calls it again.
    /// Trees and rocks are allowed: they are cleared before building starts.
    /// </summary>
    public PlacementResult CheckPlacement(BuildingDef def, int x, int y, int width, int height, bool allowUnbuildable = false)
    {
        if (!def.Buildable && !allowUnbuildable)
        {
            return PlacementResult.NotBuildable;
        }

        if (!SizeAllowed(def, width, height))
        {
            return PlacementResult.BadSize;
        }

        // Subtracting on the right: x + width could overflow and pass.
        if (x < 0 || y < 0 || x > _grid.Width - width || y > _grid.Height - height)
        {
            return PlacementResult.OutOfMap;
        }

        return def.Shape switch
        {
            PlacementShape.Bridge => CheckCrossing(x, y, width, height, TerrainType.Water),
            PlacementShape.Tunnel => CheckCrossing(x, y, width, height, TerrainType.Mountain),
            _ => CheckLand(def, x, y, width, height),
        };
    }

    private static bool SizeAllowed(BuildingDef def, int width, int height)
    {
        if (def.Shape != PlacementShape.Area)
        {
            int length = Math.Max(width, height);
            return Math.Min(width, height) == 1 && length >= def.MinSize && length <= def.MaxSize;
        }

        return def.Resizable
            ? width >= def.MinSize && height >= def.MinSize && width <= def.MaxSize && height <= def.MaxSize
            : (width == def.Width && height == def.Height) || (width == def.Height && height == def.Width);
    }

    private PlacementResult CheckLand(BuildingDef def, int x, int y, int width, int height)
    {
        float lowest = float.MaxValue;
        float highest = float.MinValue;
        for (int cy = y; cy < y + height; cy++)
        {
            for (int cx = x; cx < x + width; cx++)
            {
                int index = _grid.Index(cx, cy);
                switch ((TerrainType)_grid.Terrain[index])
                {
                    case TerrainType.Water:
                        return PlacementResult.Water;
                    case TerrainType.Mountain:
                        return PlacementResult.Mountain;
                    case TerrainType.Pit:
                        return PlacementResult.Pit;
                }

                if (Occupancy[index] != 0)
                {
                    return PlacementResult.Occupied;
                }

                // A road may cross over an existing road; nothing else may.
                if (_grid.Road[index] != 0 && def.BecomesRoad == RoadKind.None)
                {
                    return PlacementResult.Road;
                }

                lowest = Math.Min(lowest, _grid.Elevation[index]);
                highest = Math.Max(highest, _grid.Elevation[index]);
            }
        }

        float maxSlope = _data.Config.Construction.MaxSlope * (def.Walkable ? 2f : 1f);
        if (highest - lowest > maxSlope)
        {
            return PlacementResult.TooSteep;
        }

        if (def.NeedsShore && WaterAlongside(x, y, width, height) < Math.Min(width, height))
        {
            return PlacementResult.NeedsShore;
        }

        if (def.NeedsBigRiver && BigRiverAlongside(x, y, width, height) < Math.Min(width, height))
        {
            return PlacementResult.NeedsBigRiver;
        }

        return def.NeedsMountain && MountainAlongside(x, y, width, height) < Math.Min(width, height)
            ? PlacementResult.NeedsMountain
            : PlacementResult.Ok;
    }

    /// <summary>Water cells touching the outside of a rectangle (its four sides, not the corners).</summary>
    public int WaterAlongside(int x, int y, int width, int height)
    {
        int water = 0;
        for (int i = 0; i < width; i++)
        {
            water += IsWater(x + i, y - 1) + IsWater(x + i, y + height);
        }

        for (int i = 0; i < height; i++)
        {
            water += IsWater(x - 1, y + i) + IsWater(x + width, y + i);
        }

        return water;
    }

    /// <summary>Per cell: water of a big river (joined to the map's edge, large enough for boats). Worked out once: water never changes.</summary>
    private bool[]? _bigRiver;

    /// <summary>Big-river water cells touching the outside of a rectangle (its four sides, not the corners).</summary>
    public int BigRiverAlongside(int x, int y, int width, int height)
    {
        bool[] river = BigRiver();
        int count = 0;
        for (int i = 0; i < width; i++)
        {
            count += IsBigRiver(river, x + i, y - 1) + IsBigRiver(river, x + i, y + height);
        }

        for (int i = 0; i < height; i++)
        {
            count += IsBigRiver(river, x - 1, y + i) + IsBigRiver(river, x + width, y + i);
        }

        return count;
    }

    /// <summary>Whether boats reach this water cell (the trading post's test).</summary>
    public bool IsBigRiver(int x, int y) => IsBigRiver(BigRiver(), x, y) == 1;

    private int IsBigRiver(bool[] river, int x, int y) => _grid.InBounds(x, y) && river[_grid.Index(x, y)] ? 1 : 0;

    /// <summary>
    /// Water boats can reach: regions (4-connected) that touch the map's edge
    /// and have enough cells, and within those only the cells next to a channel
    /// wide enough all the way from the edge (task 14.1). Narrow tributaries,
    /// and lakes reached only through them, do not count.
    /// </summary>
    private bool[] BigRiver()
    {
        if (_bigRiver is not null)
        {
            return _bigRiver;
        }

        int width = _grid.Width;
        int height = _grid.Height;
        int cells = _grid.CellCount;
        bool[] wide = WideChannelFromEdge(_data.Config.Trade.BigRiverHalfWidth);
        var river = new bool[cells];
        int[] region = new int[cells];
        var queue = new int[cells];
        var members = new List<int>();
        int next = 0;
        for (int start = 0; start < cells; start++)
        {
            if (region[start] != 0 || _grid.Terrain[start] != (byte)TerrainType.Water)
            {
                continue;
            }

            next++;
            members.Clear();
            bool edge = false;
            int head = 0;
            int tail = 0;
            queue[tail++] = start;
            region[start] = next;
            while (head < tail)
            {
                int cell = queue[head++];
                members.Add(cell);
                int cx = cell % width;
                int cy = cell / width;
                edge |= cx == 0 || cy == 0 || cx == width - 1 || cy == height - 1;
                foreach ((int dx, int dy) in (ReadOnlySpan<(int, int)>)[(1, 0), (-1, 0), (0, 1), (0, -1)])
                {
                    int nx = cx + dx;
                    int ny = cy + dy;
                    if (_grid.InBounds(nx, ny))
                    {
                        int n = _grid.Index(nx, ny);
                        if (region[n] == 0 && _grid.Terrain[n] == (byte)TerrainType.Water)
                        {
                            region[n] = next;
                            queue[tail++] = n;
                        }
                    }
                }
            }

            if (edge && members.Count >= _data.Config.Trade.BigRiverCells)
            {
                foreach (int cell in members)
                {
                    river[cell] = wide[cell];
                }
            }
        }

        _bigRiver = river;
        return river;
    }

    /// <summary>
    /// Cells within <paramref name="half"/> of a "core" cell: one whose square
    /// of side 2·half+1 is all water (outside the map counts as water), where
    /// the cores join up (8-connected) with a core on the map's edge.
    /// </summary>
    private bool[] WideChannelFromEdge(int half)
    {
        int width = _grid.Width;
        int height = _grid.Height;
        int cells = _grid.CellCount;
        int stride = width + 1;

        // Summed-area table of land cells: a square is all water when it holds no land.
        int[] land = new int[stride * (height + 1)];
        for (int y = 0; y < height; y++)
        {
            int rowSum = 0;
            for (int x = 0; x < width; x++)
            {
                rowSum += _grid.Terrain[(y * width) + x] == (byte)TerrainType.Water ? 0 : 1;
                land[((y + 1) * stride) + x + 1] = land[(y * stride) + x + 1] + rowSum;
            }
        }

        var core = new bool[cells];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                core[(y * width) + x] = SquareSum(land, x, y, half) == 0;
            }
        }

        // Cores reached from the edge.
        var reached = new bool[cells];
        var queue = new int[cells];
        int tail = 0;
        for (int i = 0; i < cells; i++)
        {
            int x = i % width;
            int y = i / width;
            if (core[i] && (x == 0 || y == 0 || x == width - 1 || y == height - 1))
            {
                reached[i] = true;
                queue[tail++] = i;
            }
        }

        for (int head = 0; head < tail; head++)
        {
            int cell = queue[head];
            int cx = cell % width;
            int cy = cell / width;
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = cx + dx;
                    int ny = cy + dy;
                    if (_grid.InBounds(nx, ny))
                    {
                        int n = _grid.Index(nx, ny);
                        if (core[n] && !reached[n])
                        {
                            reached[n] = true;
                            queue[tail++] = n;
                        }
                    }
                }
            }
        }

        // Grow the reached cores back out to the channel's banks.
        int[] reachedSum = new int[stride * (height + 1)];
        for (int y = 0; y < height; y++)
        {
            int rowSum = 0;
            for (int x = 0; x < width; x++)
            {
                rowSum += reached[(y * width) + x] ? 1 : 0;
                reachedSum[((y + 1) * stride) + x + 1] = reachedSum[(y * stride) + x + 1] + rowSum;
            }
        }

        var wide = new bool[cells];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                wide[(y * width) + x] = SquareSum(reachedSum, x, y, half) > 0;
            }
        }

        return wide;

        int SquareSum(int[] sums, int x, int y, int r)
        {
            int x0 = Math.Max(0, x - r);
            int y0 = Math.Max(0, y - r);
            int x1 = Math.Min(width, x + r + 1);
            int y1 = Math.Min(height, y + r + 1);
            return sums[(y1 * stride) + x1] - sums[(y0 * stride) + x1] - sums[(y1 * stride) + x0] + sums[(y0 * stride) + x0];
        }
    }

    /// <summary>Mountain cells touching the outside of a rectangle (its four sides, not the corners).</summary>
    public int MountainAlongside(int x, int y, int width, int height)
    {
        int mountain = 0;
        for (int i = 0; i < width; i++)
        {
            mountain += IsMountain(x + i, y - 1) + IsMountain(x + i, y + height);
        }

        for (int i = 0; i < height; i++)
        {
            mountain += IsMountain(x - 1, y + i) + IsMountain(x + width, y + i);
        }

        return mountain;
    }

    private int IsMountain(int x, int y) =>
        _grid.InBounds(x, y) && _grid.Terrain[_grid.Index(x, y)] == (byte)TerrainType.Mountain ? 1 : 0;

    private int IsWater(int x, int y) =>
        _grid.InBounds(x, y) && _grid.Terrain[_grid.Index(x, y)] == (byte)TerrainType.Water ? 1 : 0;

    /// <summary>A bridge over water or a tunnel through rock: land at both ends, only that terrain between.</summary>
    private PlacementResult CheckCrossing(int x, int y, int width, int height, TerrainType crossed)
    {
        int length = Math.Max(width, height);
        for (int i = 0; i < length; i++)
        {
            int cx = width > 1 ? x + i : x;
            int cy = width > 1 ? y : y + i;
            int index = _grid.Index(cx, cy);
            var terrain = (TerrainType)_grid.Terrain[index];
            bool end = i == 0 || i == length - 1;

            if (Occupancy[index] != 0 || (_grid.Road[index] != 0 && !end))
            {
                return PlacementResult.Occupied;
            }

            if (end ? terrain is TerrainType.Water or TerrainType.Mountain or TerrainType.Pit : terrain != crossed)
            {
                return end ? PlacementResult.NeedsLandAtEnds
                    : crossed == TerrainType.Water ? PlacementResult.NeedsWater : PlacementResult.NeedsRock;
            }
        }

        return PlacementResult.Ok;
    }

    // --- Adding and removing --------------------------------------------------------

    /// <summary>
    /// Adds a building. The caller must have checked the placement. When
    /// <paramref name="complete"/> is false it starts as a construction site.
    /// </summary>
    public EntityId Add(BuildingDef def, int x, int y, int width, int height, int rotation = 0, bool complete = true)
    {
        EntityId id = Slots.Allocate();
        int slot = id.Slot;
        _def[slot] = def.Index;
        _x[slot] = x;
        _y[slot] = y;
        _width[slot] = width;
        _height[slot] = height;
        _rotation[slot] = (byte)(rotation & 3);
        _state[slot] = complete ? BuildState.Complete : BuildState.Clearing;
        _paused[slot] = false;
        _laborDone[slot] = 0;
        _heat[slot] = 0;
        _capacity[slot] = def.StorageCapacity + ((def.StorageCapacityPerCell + def.WorkStoragePerCell) * width * height) + def.HomeStorageCapacity + def.WorkStorageCapacity;
        _workerLimit[slot] = def.StartingWorkers > 0 ? Math.Min(def.StartingWorkers, MaxWorkers(slot)) : MaxWorkers(slot);
        _readyAt[slot] = 0;
        _cropStage[slot] = CropStage.Waiting;
        _cropGrowth[slot] = 0;
        _cropPlanted[slot] = 0;
        _cropHarvested[slot] = 0;
        _cropHealth[slot] = 100;
        _fallow[slot] = false;
        _autoFallow[slot] = false;
        _condition[slot] = FullCondition;
        _repairBy[slot] = 0;
        _crop[slot] = 0;
        _nextCrop[slot] = 0;
        _orchardAge[slot] = 0;
        _animals[slot] = 0;
        _reserve[slot] = def.Extraction?.Reserve ?? 0;
        _breeding[slot] = 0;
        _products[slot] = 0;
        _storedWeight[slot] = 0;
        Array.Clear(_inventory, slot * _resourceCount, _resourceCount);
        Array.Clear(_reserved, slot * _resourceCount, _resourceCount);

        for (int cy = y; cy < y + height; cy++)
        {
            for (int cx = x; cx < x + width; cx++)
            {
                Occupancy[_grid.Index(cx, cy)] = slot + 1;
            }
        }

        if (complete)
        {
            ApplyBlocking(slot, true);
        }

        Version++;
        return id;
    }

    public void Remove(int slot)
    {
        ApplyBlocking(slot, false);
        if (DefOf(slot).LeavesPit && _state[slot] == BuildState.Complete)
        {
            // A quarry or mine leaves a pit: the ground is gone for good (as in the original).
            for (int cy = _y[slot]; cy < _y[slot] + _height[slot]; cy++)
            {
                for (int cx = _x[slot]; cx < _x[slot] + _width[slot]; cx++)
                {
                    _grid.SetTerrain(cx, cy, TerrainType.Pit);
                }
            }

            _nav.InvalidateRegions();
        }

        for (int cy = _y[slot]; cy < _y[slot] + _height[slot]; cy++)
        {
            for (int cx = _x[slot]; cx < _x[slot] + _width[slot]; cx++)
            {
                Occupancy[_grid.Index(cx, cy)] = 0;
            }
        }

        Slots.Free(slot);
        Version++;
    }

    /// <summary>A finished building that is not walkable blocks movement through its cells.</summary>
    internal void ApplyBlocking(int slot, bool blocked)
    {
        if (DefOf(slot).Walkable || DefOf(slot).BecomesRoad != RoadKind.None)
        {
            return;
        }

        for (int cy = _y[slot]; cy < _y[slot] + _height[slot]; cy++)
        {
            for (int cx = _x[slot]; cx < _x[slot] + _width[slot]; cx++)
            {
                _nav.SetBlockedByBuilding(_grid.Index(cx, cy), blocked);
            }
        }
    }

    /// <summary>
    /// The cell a villager standing on <paramref name="fromCell"/> uses to reach
    /// the building: the closest one it can walk to, inside a walkable building
    /// or on the ring around it. -1 when it can walk to none, so "is there a door"
    /// and "can I get there" are the same question (task 30.1). From a cell that is
    /// itself impassable there is nothing to compare with, and the closest free
    /// cell is returned.
    /// </summary>
    public int AccessCell(int slot, int fromCell) => ClosestCell(slot, fromCell, _nav.RegionOf(fromCell));

    /// <summary>
    /// The free cell of the building closest to <paramref name="nearCell"/>, whoever
    /// can get there or not: for placing things by a building, never for walking to it.
    /// </summary>
    public int NearestFreeCell(int slot, int nearCell) => ClosestCell(slot, nearCell, 0);

    /// <summary>The cell of the building in a given region of the map that is closest to <paramref name="nearCell"/>; -1 if it has none there.</summary>
    internal int CellInRegion(int slot, int nearCell, int region) => ClosestCell(slot, nearCell, region);

    /// <param name="region">Only cells of this region count; 0: any cell that is not blocked.</param>
    private int ClosestCell(int slot, int fromCell, int region)
    {
        int fromX = fromCell % _grid.Width;
        int fromY = fromCell / _grid.Width;
        int x0 = _x[slot];
        int y0 = _y[slot];
        int x1 = x0 + _width[slot] - 1;
        int y1 = y0 + _height[slot] - 1;

        if (DefOf(slot).Walkable)
        {
            int inside = _grid.Index(Math.Clamp(fromX, x0, x1), Math.Clamp(fromY, y0, y1));
            if (Usable(inside, region))
            {
                return inside;
            }
        }

        int best = -1;
        int bestDistance = int.MaxValue;
        for (int y = y0 - 1; y <= y1 + 1; y++)
        {
            for (int x = x0 - 1; x <= x1 + 1; x++)
            {
                bool onRing = x == x0 - 1 || x == x1 + 1 || y == y0 - 1 || y == y1 + 1;
                if (!onRing || !_grid.InBounds(x, y))
                {
                    continue;
                }

                int index = _grid.Index(x, y);
                if (!Usable(index, region))
                {
                    continue;
                }

                int distance = Math.Max(Math.Abs(x - fromX), Math.Abs(y - fromY));
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = index;
                }
            }
        }

        return best;
    }

    private bool Usable(int cell, int region) =>
        region == 0 ? _nav.CostAt(cell) != NavMap.Blocked : _nav.RegionOf(cell) == region;

    // --- Saving -------------------------------------------------------------------------

    /// <summary>Re-applies building blocking to the navigation map (after loading).</summary>
    internal void RestoreNavigation()
    {
        for (int slot = 0; slot < Slots.HighWater; slot++)
        {
            if (Slots.IsAlive(slot) && _state[slot] == BuildState.Complete)
            {
                ApplyBlocking(slot, true);
            }
        }
    }

    internal void Write(BinaryWriter writer)
    {
        Slots.Write(writer);
        for (int slot = 0; slot < Slots.HighWater; slot++)
        {
            writer.Write(_def[slot]);
            writer.Write(_x[slot]);
            writer.Write(_y[slot]);
            writer.Write(_width[slot]);
            writer.Write(_height[slot]);
            writer.Write(_rotation[slot]);
            writer.Write((byte)_state[slot]);
            writer.Write(_paused[slot]);
            writer.Write(_laborDone[slot]);
            writer.Write(_heat[slot]);
            writer.Write(_workerLimit[slot]);
            writer.Write(_readyAt[slot]);
            writer.Write((byte)_cropStage[slot]);
            writer.Write(_cropGrowth[slot]);
            writer.Write(_cropPlanted[slot]);
            writer.Write(_cropHarvested[slot]);
            writer.Write(_cropHealth[slot]);
            writer.Write(_fallow[slot]);
            writer.Write(_autoFallow[slot]);
            writer.Write(_condition[slot]);
            writer.Write(_repairBy[slot]);
            writer.Write(_crop[slot]);
            writer.Write(_nextCrop[slot]);
            writer.Write(_orchardAge[slot]);
            writer.Write(_animals[slot]);
            writer.Write(_breeding[slot]);
            writer.Write(_products[slot]);
            writer.Write(_reserve[slot]);
            writer.Write(_capacity[slot]);
            writer.Write(_storedWeight[slot]);
            for (int r = 0; r < _resourceCount; r++)
            {
                writer.Write(_inventory[(slot * _resourceCount) + r]);
                writer.Write(_reserved[(slot * _resourceCount) + r]);
            }
        }

        // One block copy instead of 262 144 separate writes.
        writer.Write(MemoryMarshal.AsBytes(Occupancy.AsSpan()));
    }

    internal void Read(BinaryReader reader)
    {
        Slots.Read(reader);
        for (int slot = 0; slot < Slots.HighWater; slot++)
        {
            _def[slot] = reader.ReadInt32();
            if ((uint)_def[slot] >= (uint)_data.Buildings.Count)
            {
                throw new InvalidDataException("The save refers to a building type that no longer exists.");
            }

            _x[slot] = reader.ReadInt32();
            _y[slot] = reader.ReadInt32();
            _width[slot] = reader.ReadInt32();
            _height[slot] = reader.ReadInt32();
            _rotation[slot] = reader.ReadByte();
            _state[slot] = (BuildState)reader.ReadByte();
            _paused[slot] = reader.ReadBoolean();
            _laborDone[slot] = reader.ReadInt32();
            _heat[slot] = reader.ReadInt32();
            _workerLimit[slot] = reader.ReadInt32();
            _readyAt[slot] = reader.ReadInt64();
            _cropStage[slot] = (CropStage)reader.ReadByte();
            _cropGrowth[slot] = reader.ReadInt32();
            _cropPlanted[slot] = reader.ReadInt32();
            _cropHarvested[slot] = reader.ReadInt32();
            _cropHealth[slot] = reader.ReadInt32();
            _fallow[slot] = reader.ReadBoolean();
            _autoFallow[slot] = SaveFormat.Version >= 33 && reader.ReadBoolean();
            (_condition[slot], _repairBy[slot]) = SaveFormat.Version >= 40 ? (reader.ReadInt32(), reader.ReadInt32()) : (FullCondition, 0);
            (_crop[slot], _nextCrop[slot]) = SaveFormat.Version >= 10 ? (reader.ReadByte(), reader.ReadByte()) : ((byte)0, (byte)0); // before v10 every field grew wheat
            _orchardAge[slot] = SaveFormat.Version >= 12 ? reader.ReadInt32() : 0;
            (_animals[slot], _breeding[slot], _products[slot]) = SaveFormat.Version >= 13 ? (reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32()) : (0, 0, 0);
            _reserve[slot] = SaveFormat.Version >= 14 ? reader.ReadInt32() : DefOf(slot).Extraction?.Reserve ?? 0;
            _capacity[slot] = reader.ReadInt32();
            _storedWeight[slot] = reader.ReadInt32();
            // Older saves know fewer resources (new ones are appended): those stay at zero.
            for (int r = 0; r < SaveFormat.ResourceCount; r++)
            {
                _inventory[(slot * _resourceCount) + r] = reader.ReadInt32();
                _reserved[(slot * _resourceCount) + r] = reader.ReadInt32();
            }
        }

        reader.BaseStream.ReadExactly(MemoryMarshal.AsBytes(Occupancy.AsSpan()));
        RestoreNavigation();
        Version++;
    }

    internal void AddTo(ref StateHasher hasher)
    {
        Slots.AddTo(ref hasher);
        int count = Slots.HighWater;
        hasher.Add<int>(_def.AsSpan(0, count));
        hasher.Add<int>(_x.AsSpan(0, count));
        hasher.Add<int>(_y.AsSpan(0, count));
        hasher.Add<int>(_width.AsSpan(0, count));
        hasher.Add<int>(_height.AsSpan(0, count));
        hasher.Add<byte>(_rotation.AsSpan(0, count));
        hasher.Add<BuildState>(_state.AsSpan(0, count));
        hasher.Add<bool>(_paused.AsSpan(0, count));
        hasher.Add<int>(_laborDone.AsSpan(0, count));
        hasher.Add<int>(_heat.AsSpan(0, count));
        hasher.Add<int>(_workerLimit.AsSpan(0, count));
        hasher.Add<long>(_readyAt.AsSpan(0, count));
        hasher.Add<CropStage>(_cropStage.AsSpan(0, count));
        hasher.Add<int>(_cropGrowth.AsSpan(0, count));
        hasher.Add<int>(_cropPlanted.AsSpan(0, count));
        hasher.Add<int>(_cropHarvested.AsSpan(0, count));
        hasher.Add<int>(_cropHealth.AsSpan(0, count));
        hasher.Add<bool>(_fallow.AsSpan(0, count));
        hasher.Add<bool>(_autoFallow.AsSpan(0, count));
        hasher.Add<int>(_condition.AsSpan(0, count));
        hasher.Add<int>(_repairBy.AsSpan(0, count));
        hasher.Add<byte>(_crop.AsSpan(0, count));
        hasher.Add<byte>(_nextCrop.AsSpan(0, count));
        hasher.Add<int>(_orchardAge.AsSpan(0, count));
        hasher.Add<int>(_animals.AsSpan(0, count));
        hasher.Add<int>(_breeding.AsSpan(0, count));
        hasher.Add<int>(_products.AsSpan(0, count));
        hasher.Add<int>(_reserve.AsSpan(0, count));
        hasher.Add<int>(_capacity.AsSpan(0, count));
        hasher.Add<int>(_storedWeight.AsSpan(0, count));
        hasher.Add<int>(_inventory.AsSpan(0, count * _resourceCount));
        hasher.Add<int>(_reserved.AsSpan(0, count * _resourceCount));
        hasher.Add<int>(Occupancy);
    }

    private void BuildDef(int slot, out int requiredMaterials, out int delivered)
    {
        requiredMaterials = 0;
        delivered = 0;
        BuildingDef def = DefOf(slot);
        int cells = CellsOf(slot);
        for (int r = 0; r < _resourceCount; r++)
        {
            int required = Material(def.RequiredAmount(r, cells));
            requiredMaterials += required;
            delivered += Math.Min(required, DeliveredAmount(slot, r));
        }
    }

    private void Resize(int capacity)
    {
        Array.Resize(ref _def, capacity);
        Array.Resize(ref _x, capacity);
        Array.Resize(ref _y, capacity);
        Array.Resize(ref _width, capacity);
        Array.Resize(ref _height, capacity);
        Array.Resize(ref _rotation, capacity);
        Array.Resize(ref _state, capacity);
        Array.Resize(ref _paused, capacity);
        Array.Resize(ref _laborDone, capacity);
        Array.Resize(ref _capacity, capacity);
        Array.Resize(ref _storedWeight, capacity);
        Array.Resize(ref _inventory, capacity * _resourceCount);
        Array.Resize(ref _reserved, capacity * _resourceCount);
        Array.Resize(ref _heat, capacity);
        Array.Resize(ref _workerLimit, capacity);
        Array.Resize(ref _readyAt, capacity);
        Array.Resize(ref _cropStage, capacity);
        Array.Resize(ref _cropGrowth, capacity);
        Array.Resize(ref _cropPlanted, capacity);
        Array.Resize(ref _cropHarvested, capacity);
        Array.Resize(ref _cropHealth, capacity);
        Array.Resize(ref _fallow, capacity);
        Array.Resize(ref _autoFallow, capacity);
        Array.Resize(ref _condition, capacity);
        Array.Resize(ref _repairBy, capacity);
        Array.Resize(ref _crop, capacity);
        Array.Resize(ref _nextCrop, capacity);
        Array.Resize(ref _orchardAge, capacity);
        Array.Resize(ref _animals, capacity);
        Array.Resize(ref _breeding, capacity);
        Array.Resize(ref _products, capacity);
        Array.Resize(ref _reserve, capacity);
    }
}

using Emberfold.Sim.Data;
using Emberfold.Sim.Entities;
using Emberfold.Sim.Navigation;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Villagers;

/// <summary>
/// Workplaces, production and tools. A finished workplace wants as many
/// workers as its limit (the player can lower it); labourers are assigned in
/// slot order and take the building's profession. Workers of a workplace
/// with a recipe fetch its inputs, make the outputs and carry them to
/// storage. Everyone takes a tool from storage when they have none; tools
/// wear out with work, and without one work goes slower.
/// </summary>
public sealed partial class VillagerSystem
{
    private int[] _assigned = [];

    /// <summary>Set by the simulation once both exist.</summary>
    internal Animals.DeerSystem? Deer { get; set; }

    internal Fishing.FishSystem? Fish { get; set; }

    /// <summary>The villager's workplace if it still stands and matches its profession, or -1.</summary>
    public int WorkplaceOf(int slot)
    {
        int building = Store.Workplace[slot];
        return building >= 0
            && _buildings.Slots.IsAlive(new EntityId(building, Store.WorkplaceGeneration[slot]))
            && _buildings.IsWorkplace(building)
            && _buildings.DefOf(building).Profession == Store.Profession[slot]
            ? building
            : -1;
    }

    /// <summary>People working at a building.</summary>
    public int WorkersAt(int building)
    {
        int count = 0;
        for (int slot = 0; slot < Store.Slots.HighWater; slot++)
        {
            count += Store.Slots.IsAlive(slot) && WorkplaceOf(slot) == building ? 1 : 0;
        }

        return count;
    }

    /// <summary>Most workers a profession can have: the sum of the limits of finished workplaces.</summary>
    public int ProfessionCapacity(Profession profession)
    {
        int total = 0;
        for (int building = 0; building < _buildings.Slots.HighWater; building++)
        {
            if (_buildings.Slots.IsAlive(building) && _buildings.IsWorkplace(building) && _buildings.DefOf(building).Profession == profession)
            {
                total += _buildings.MaxWorkers(building);
            }
        }

        return total;
    }

    /// <summary>Sets how many people should work at a building, then reassigns.</summary>
    public void SetWorkerLimit(int building, int count)
    {
        _buildings.SetWorkerLimit(building, count);
        AssignWorkers();
    }

    /// <summary>
    /// Profession panel for workplace professions: spreads the wanted number
    /// over the workplaces of that profession (first ones first), then reassigns.
    /// </summary>
    private void SetWorkplaceProfessionTarget(Profession profession, int count)
    {
        int total = 0;
        for (int building = 0; building < _buildings.Slots.HighWater; building++)
        {
            if (IsWorkplaceOf(building, profession))
            {
                total += _buildings.WorkerLimit(building);
            }
        }

        for (int building = 0; building < _buildings.Slots.HighWater && total < count; building++)
        {
            if (IsWorkplaceOf(building, profession))
            {
                int room = Math.Min(_buildings.MaxWorkers(building) - _buildings.WorkerLimit(building), count - total);
                _buildings.SetWorkerLimit(building, _buildings.WorkerLimit(building) + room);
                total += room;
            }
        }

        for (int building = _buildings.Slots.HighWater - 1; building >= 0 && total > count; building--)
        {
            if (IsWorkplaceOf(building, profession))
            {
                int drop = Math.Min(_buildings.WorkerLimit(building), total - count);
                _buildings.SetWorkerLimit(building, _buildings.WorkerLimit(building) - drop);
                total -= drop;
            }
        }

        AssignWorkers();
    }

    private bool IsWorkplaceOf(int building, Profession profession) =>
        _buildings.Slots.IsAlive(building) && _buildings.IsWorkplace(building) && _buildings.DefOf(building).Profession == profession;

    /// <summary>
    /// Matches workers to workplaces: drops workers of buildings that are
    /// gone or over their limit (latest first), then fills each workplace in
    /// slot order with the free labourers most skilled in its profession.
    /// Run daily and after changes.
    /// </summary>
    private void AssignWorkers()
    {
        VillagerStore store = Store;
        if (_assigned.Length < _buildings.Slots.HighWater)
        {
            _assigned = new int[Math.Max(_buildings.Slots.HighWater, _assigned.Length * 2)];
        }

        Array.Clear(_assigned);
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            if (!store.Slots.IsAlive(slot) || store.Workplace[slot] < 0)
            {
                continue;
            }

            int workplace = WorkplaceOf(slot);
            if (workplace < 0 || !IsWorkingAdult(slot) || _buildings.AccessCell(workplace, store.FromCell[slot]) < 0)
            {
                LeaveWorkplace(slot);
            }
            else
            {
                _assigned[workplace]++;
            }
        }

        for (int slot = store.Slots.HighWater - 1; slot >= 0; slot--)
        {
            if (store.Slots.IsAlive(slot) && store.Workplace[slot] >= 0)
            {
                int workplace = store.Workplace[slot];
                if (_assigned[workplace] > _buildings.WorkerLimit(workplace))
                {
                    _assigned[workplace]--;
                    LeaveWorkplace(slot);
                }
            }
        }

        for (int building = 0; building < _buildings.Slots.HighWater; building++)
        {
            if (!_buildings.Slots.IsAlive(building) || !_buildings.IsWorkplace(building))
            {
                continue;
            }

            Profession profession = _buildings.DefOf(building).Profession;
            int generation = _buildings.Slots.IdOf(building).Generation;
            while (_assigned[building] < _buildings.WorkerLimit(building))
            {
                int worker = MostSkilledLaborer(profession, building);
                if (worker < 0)
                {
                    break; // nobody left who can get here; the next workplace may be on their side
                }

                store.Profession[worker] = profession;
                store.Workplace[worker] = building;
                store.WorkplaceGeneration[worker] = generation;
                _assigned[building]++;
            }
        }
    }

    private void LeaveWorkplace(int slot)
    {
        Store.Workplace[slot] = -1;
        Store.Profession[slot] = Profession.Laborer;
    }

    // --- Tools -------------------------------------------------------------------

    /// <summary>
    /// Whole units of work done this tick (0, 1 or 2). Each tick adds the
    /// villager's productivity (skill; halved without a tool) in hundredths of
    /// a unit and carries the rest over, so 60% and 130% workers are exact
    /// over time. The tool wears with every tick of work.
    /// </summary>
    private int WorkUnits(int slot, int faster = 0, int workplace = -1)
    {
        VillagerStore store = Store;
        int percent = ProductivityPercent(slot) * MoodPercent(slot) / 100;

        // Task 32.6: a worn workplace works more slowly.
        if (workplace >= 0)
        {
            percent = percent * WearPercent(workplace) / 100;
        }

        // Task 21.8: the skill tree's speed bonuses, for this job and for all work.
        percent = percent * (100 + faster + Bonus(SkillEffect.WorkSpeed)) / 100;
        if (store.ToolWear[slot] > 0)
        {
            store.ToolWear[slot]--;
        }
        else
        {
            percent /= _config.NoToolWorkEvery;
        }

        int credit = store.WorkCredit[slot] + percent;
        store.WorkCredit[slot] = credit % 100;
        int units = credit / 100;
        if (units > 0)
        {
            Practise(slot, units);
        }

        return units;
    }

    private bool PlanTakeTool(int slot, int cell)
    {
        int storage = FindStockOfCategory(cell, ResourceCategory.Tool);
        if (storage < 0)
        {
            return false;
        }

        Store.Enqueue(slot, ActionType.MoveTo, _buildings.AccessCell(storage, cell), 0);
        Store.Enqueue(slot, ActionType.TakeTool, storage, _buildings.Slots.IdOf(storage).Generation);
        return true;
    }

    private void TakeTool(int slot, int storage, int generation)
    {
        if (!_buildings.Slots.IsAlive(new EntityId(storage, generation)))
        {
            return;
        }

        // The longest-lasting tool in store (steel before iron, task 9.4).
        int tool = -1;
        int best = 0;
        for (int r = 0; r < _data.Resources.Count; r++)
        {
            ResourceDef resource = _data.Resources[r];
            int durability = resource.ToolDurabilityTicks > 0 ? resource.ToolDurabilityTicks : _config.ToolDurabilityTicks;
            if (resource.Category == ResourceCategory.Tool && _buildings.AmountOf(storage, r) > 0 && durability > best)
            {
                tool = r;
                best = durability;
            }
        }

        if (tool >= 0 && _buildings.Withdraw(storage, tool, 1) == 1)
        {
            Store.ToolWear[slot] = best * (100 + Bonus(SkillEffect.ToolLife)) / 100;
        }
    }

    // --- Production --------------------------------------------------------------

    /// <summary>The village's skill tree (task 21.8).</summary>
    internal Progress.SkillTree? Tree { get; set; }

    private int Bonus(SkillEffect effect) => Tree?.Of(effect) ?? 0;

    /// <summary>An amount raised by an effect, the fraction spread over time.</summary>
    private int Boosted(int amount, SkillEffect effect, long salt) =>
        Bonus(effect) == 0 ? amount : Progress.SkillTree.Spread(amount, 100 + Bonus(effect), salt);

    /// <summary>The player's production limits (task 21.1).</summary>
    internal Buildings.ProductionLimits? Limits { get; set; }

    /// <summary>Told of each death, so the end of the village knows what killed the last one (task 32.1).</summary>
    internal Progress.VillageEnd? End { get; set; }

    /// <summary>Whether a production limit has this workplace stopped (for the interface).</summary>
    public bool StoppedByLimit(int workplace)
    {
        if (Limits is not { } limits || !_buildings.Slots.IsAlive(workplace) || !_buildings.IsComplete(workplace))
        {
            return false;
        }

        BuildingDef def = _buildings.DefOf(workplace);
        if (_buildings.RecipeOf(workplace) is { } recipe)
        {
            bool all = recipe.ResolvedOutputs.Length > 0;
            foreach (ResourceAmount output in recipe.ResolvedOutputs)
            {
                all &= limits.IsReached(output.ResourceIndex);
            }

            return all;
        }

        if (def.Extraction is { } extraction)
        {
            return limits.IsReached(extraction.Outputs[_buildings.CropOf(workplace)].ResourceIndex);
        }

        if (def.Fishing is { } fishing)
        {
            return limits.IsReached(fishing.ResourceIndex);
        }

        if (def.Hunt is { } hunt)
        {
            return limits.IsReached(hunt.ResourceIndex);
        }

        if (def.Herbalism is { } herbalism)
        {
            return limits.IsReached(herbalism.ResourceIndex);
        }

        if (def.Forestry is not null)
        {
            return limits.IsReached(_data.Feature(FeatureKind.Conifer)!.ResourceIndex);
        }

        return def.Profession == Profession.Gatherer && _data.Feature(FeatureKind.BerryBush) is { } bush && limits.IsReached(bush.ResourceIndex);
    }

    /// <summary>No more of this is wanted: the workplace stops making it.</summary>
    private bool Enough(int resource) => Limits?.ReachedThisTick(resource) == true;

    /// <summary>A recipe stops only when nothing it makes is wanted.</summary>
    private bool Enough(RecipeDef recipe)
    {
        foreach (ResourceAmount output in recipe.ResolvedOutputs)
        {
            if (!Enough(output.ResourceIndex))
            {
                return false;
            }
        }

        return recipe.ResolvedOutputs.Length > 0;
    }

    private bool PlanWorkplace(int slot, int cell, int workplace, long tick)
    {
        BuildingDef def = _buildings.DefOf(workplace);
        if (PlanHaulLeftovers(slot, cell, workplace, def))
        {
            return true;
        }

        if (def.IsMarket)
        {
            return PlanVend(slot, cell, workplace);
        }

        if (def.IsTradingPost)
        {
            return PlanTrade(slot, cell, workplace);
        }

        if (def.Seats > 0 || def.Beds > 0 || def.Pupils > 0)
        {
            return PlanServe(slot, cell, workplace);
        }

        if (_buildings.RecipeOf(workplace) is { } recipe)
        {
            return PlanCraft(slot, cell, workplace, recipe);
        }

        if (def.IsField)
        {
            return PlanFarm(slot, cell, workplace, tick);
        }

        if (def.IsOrchard)
        {
            return PlanOrchard(slot, cell, workplace, tick);
        }

        if (def.IsPasture)
        {
            return PlanPasture(slot, cell, workplace, tick);
        }

        if (def.Forestry is { } forestry)
        {
            return PlanForestry(slot, cell, workplace, forestry, tick);
        }

        if (def.Hunt is { } hunt)
        {
            return PlanHunt(slot, cell, workplace, hunt, tick);
        }

        if (def.Fishing is { } fishing)
        {
            return PlanFish(slot, cell, workplace, fishing);
        }

        if (def.Herbalism is { } herbalism)
        {
            return PlanHerbs(slot, cell, workplace, herbalism);
        }

        if (def.Extraction is { } extraction)
        {
            return PlanExtract(slot, cell, workplace, extraction);
        }

        return def.Profession == Profession.Gatherer && PlanForage(slot, cell, workplace);
    }

    /// <summary>
    /// Goods the workplace no longer makes or uses (last year's crop, the
    /// meat of the old herd after a change of kind): carried off to storage,
    /// even a part load, so they do not sit where nobody can eat or use them.
    /// </summary>
    private bool PlanHaulLeftovers(int slot, int cell, int workplace, BuildingDef def)
    {
        if (def.IsMarket || def.IsTradingPost)
        {
            return false; // a market's goods never go back; a post's are handled by its traders
        }

        Span<int> current = stackalloc int[4];
        int count = CurrentGoods(workplace, def, current);
        for (int resource = 0; resource < _data.Resources.Count; resource++)
        {
            if (_buildings.AmountOf(workplace, resource) <= 0 || current[..count].Contains(resource) || IsRecipeInput(_buildings.RecipeOf(workplace), resource))
            {
                continue;
            }

            if (PlanHaulOut(slot, cell, workplace, resource, evenPartLoad: true))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>What the workplace makes now (its own plans carry these off at the right moment).</summary>
    private int CurrentGoods(int workplace, BuildingDef def, Span<int> goods)
    {
        int count = 0;
        if (_buildings.RecipeOf(workplace) is { } recipe)
        {
            foreach (ResourceAmount output in recipe.ResolvedOutputs)
            {
                if (count < goods.Length)
                {
                    goods[count++] = output.ResourceIndex;
                }
            }
        }
        else if (def.IsField)
        {
            goods[count++] = HarvestOf(workplace);
        }
        else if (def.IsOrchard && _data.Config.Orchard.Trees.Length > 0)
        {
            goods[count++] = _data.Config.Orchard.Trees[_buildings.CropOf(workplace)].ResourceIndex;
        }
        else if (def.IsPasture && _data.Config.Livestock.Animals.Length > 0)
        {
            AnimalDef animal = _data.Config.Livestock.Animals[_buildings.CropOf(workplace)];
            goods[count++] = animal.MeatIndex;
            goods[count++] = animal.HideIndex;
            goods[count++] = animal.ProductIndex;
        }
        else if (def.Fishing is { } fishing)
        {
            goods[count++] = fishing.ResourceIndex;
        }
        else if (def.Extraction is { } extraction)
        {
            goods[count++] = extraction.Outputs[_buildings.CropOf(workplace)].ResourceIndex;
        }
        else if (def.Herbalism is { } herbalism)
        {
            goods[count++] = herbalism.ResourceIndex;
        }
        else if (def.Hunt is { } hunt)
        {
            goods[count++] = hunt.ResourceIndex;
            if (hunt.HideIndex >= 0)
            {
                goods[count++] = hunt.HideIndex;
            }
        }

        return count;
    }

    private static bool IsRecipeInput(RecipeDef? recipe, int resource)
    {
        if (recipe is null)
        {
            return false;
        }

        foreach (ResourceAmount input in recipe.ResolvedInputs)
        {
            if (input.ResourceIndex == resource)
            {
                return true;
            }
        }

        return false;
    }

    // --- Gathering ---------------------------------------------------------------

    /// <summary>
    /// Gatherer: the closest bush in the hut's circle with enough berries for
    /// a good load and that no co-worker is heading for; pick, then carry the
    /// berries to storage (the next decision).
    /// </summary>
    private bool PlanForage(int slot, int cell, int workplace)
    {
        FeatureDef? bush = _data.Feature(FeatureKind.BerryBush);
        if (bush is null || bush.GatherTicksPerUnit <= 0 || _snowPercent >= _config.SnowStopsForagingPercent || Enough(bush.ResourceIndex)
            || !HasDestination(bush.ResourceIndex, cell, _now))
        {
            return false;
        }

        int load = CarryOf(slot) / _data.Resources[bush.ResourceIndex].Weight;
        int enough = Math.Max(1, load / 5);
        (int bx, int by, int width, int height) = _buildings.RectOf(workplace);
        int centerX = bx + (width / 2);
        int centerY = by + (height / 2);
        int radius = (int)(_buildings.DefOf(workplace).WorkDiameter / 2);
        int x = cell % _grid.Width;
        int y = cell / _grid.Width;

        int best = -1;
        int bestDistance = int.MaxValue;
        for (int cy = Math.Max(0, centerY - radius); cy <= Math.Min(_grid.Height - 1, centerY + radius); cy++)
        {
            int dy = cy - centerY;
            for (int cx = Math.Max(0, centerX - radius); cx <= Math.Min(_grid.Width - 1, centerX + radius); cx++)
            {
                int dx = cx - centerX;
                int candidate = (cy * _grid.Width) + cx;
                if ((dx * dx) + (dy * dy) > radius * radius
                    || _grid.Feature[candidate] != (byte)FeatureKind.BerryBush
                    || _grid.FeatureData[candidate] < enough)
                {
                    continue;
                }

                int distance = CoarseGraph.Octile(x, y, cx, cy);
                if (distance < bestDistance && _nav.Reachable(cell, candidate) && !CoworkerForaging(slot, workplace, candidate))
                {
                    bestDistance = distance;
                    best = candidate;
                }
            }
        }

        if (best < 0)
        {
            return false;
        }

        int amount = Math.Min(load, _grid.FeatureData[best]);
        Store.Enqueue(slot, ActionType.MoveTo, best, 0);
        Store.Enqueue(slot, ActionType.Work, 0, amount * bush.GatherTicksPerUnit);
        Store.Enqueue(slot, ActionType.Forage, best, amount);
        return true;
    }

    private bool CoworkerForaging(int slot, int workplace, int cell)
    {
        VillagerStore store = Store;
        for (int other = 0; other < store.Slots.HighWater; other++)
        {
            if (other != slot
                && store.Slots.IsAlive(other)
                && store.Workplace[other] == workplace
                && store.LastKind(other) == ActionType.Forage
                && store.ActionTarget[store.LastIndex(other)] == cell)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Picks berries from the bush the villager stands on; the bush stays and regrows.</summary>
    private void Forage(int slot, int cell, int most, long tick)
    {
        VillagerStore store = Store;
        store.NextDecisionTick[slot] = tick;
        var kind = (FeatureKind)_grid.Feature[cell];
        FeatureDef? feature = _data.Feature(kind);
        if (store.FromCell[slot] != cell || feature is null || feature.GatherTicksPerUnit <= 0 || store.CarryAmount[slot] > 0
            || _snowPercent >= _config.SnowStopsForagingPercent)
        {
            return;
        }

        int taken = Math.Min(most, (int)_grid.FeatureData[cell]);
        if (taken <= 0)
        {
            return;
        }

        _grid.SetFeature(cell % _grid.Width, cell / _grid.Width, kind, (byte)(_grid.FeatureData[cell] - taken));
        store.CarryResource[slot] = feature.ResourceIndex;
        store.CarryAmount[slot] = store.Profession[slot] == Profession.Gatherer ? Boosted(taken, SkillEffect.ForageHunt, tick) : taken;

        // Gatherers also bring roots and mushrooms from around the bushes (task 8.6).
        if (store.Profession[slot] == Profession.Gatherer && feature.AlsoYieldIndices.Length > 0 && _rng.NextInt(100) < feature.AlsoYieldPercent)
        {
            int extra = feature.AlsoYieldIndices[_rng.NextInt(feature.AlsoYieldIndices.Length)];
            store.CarryResource[slot] = extra;
            store.CarryAmount[slot] = Math.Min(taken, CarryOf(slot) / _data.Resources[extra].Weight);
        }

        // ...and saplings of fruit and nut trees for orchards (task 8.2).
        if (store.Profession[slot] == Profession.Gatherer && Seeds is not null && _rng.NextInt(10000) < _data.Config.Orchard.SaplingFindPer10000)
        {
            int tree = Seeds.UnknownTree(_data.Config.Orchard.Trees.Length, _rng.NextUInt());
            if (tree >= 0)
            {
                Seeds.LearnTree(tree);
                Events?.Add(new SimEvent(SimEventType.SaplingsFound, tick, tree, slot));
            }
        }

        // Now and then a gatherer turns up seeds of a crop the village does not know (task 8.1).
        if (store.Profession[slot] == Profession.Gatherer && Seeds is not null && _rng.NextInt(10000) < Farming.SeedFindPer10000)
        {
            int crop = Seeds.Unknown(Farming.Crops.Length, _rng.NextUInt());
            if (crop >= 0)
            {
                Seeds.Learn(crop);
                Events?.Add(new SimEvent(SimEventType.SeedsFound, tick, crop, slot));
            }
        }
    }

    /// <summary>
    /// One step of a crafter's routine: carry out finished goods when there
    /// is a full load (or no room to make more), make one batch when the
    /// inputs are there, otherwise fetch a missing input.
    /// </summary>
    private bool PlanCraft(int slot, int cell, int workplace, RecipeDef recipe)
    {
        VillagerStore store = Store;
        int generation = _buildings.Slots.IdOf(workplace).Generation;
        int access = _buildings.AccessCell(workplace, cell);
        if (access < 0)
        {
            return false;
        }

        bool wanted = !Enough(recipe);
        bool canCraft = wanted && HasInputs(workplace, recipe) && HasRoomForOutputs(workplace, recipe);
        foreach (ResourceAmount output in recipe.ResolvedOutputs)
        {
            if (PlanHaulOut(slot, cell, workplace, output.ResourceIndex, evenPartLoad: !canCraft))
            {
                return true;
            }
        }

        if (canCraft)
        {
            store.Enqueue(slot, ActionType.MoveTo, access, 0);
            store.Enqueue(slot, ActionType.Craft, workplace, generation, recipe.WorkTicks);
            return true;
        }

        if (!wanted)
        {
            return false; // no inputs are fetched for what will not be made
        }

        // Room is shared between the inputs, keeping space for one batch of outputs.
        int share = (_buildings.FreeWeight(workplace) - OutputWeight(recipe)) / Math.Max(1, recipe.ResolvedInputs.Length);
        foreach (ResourceAmount input in recipe.ResolvedInputs)
        {
            if (_buildings.AmountOf(workplace, input.ResourceIndex) >= input.Amount)
            {
                continue;
            }

            int storage = FindStock(cell, input.ResourceIndex);
            if (storage < 0)
            {
                continue;
            }

            int weight = _data.Resources[input.ResourceIndex].Weight;
            int amount = Math.Min(
                Math.Min(CarryOf(slot) / weight, _buildings.AmountOf(storage, input.ResourceIndex)),
                share / weight);
            if (amount < input.Amount)
            {
                continue;
            }

            int storageAccess = _buildings.AccessCell(storage, cell);
            store.Enqueue(slot, ActionType.MoveTo, storageAccess, 0);
            store.Enqueue(slot, ActionType.Withdraw, storage, _buildings.Slots.IdOf(storage).Generation, input.ResourceIndex, amount);
            store.Enqueue(slot, ActionType.MoveTo, _buildings.AccessCell(workplace, storageAccess), 0);
            store.Enqueue(slot, ActionType.Deposit, workplace, generation);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Carries goods made at a workplace towards storage: a full load, or
    /// whatever is there when <paramref name="evenPartLoad"/> (nothing else to do).
    /// </summary>
    private bool PlanHaulOut(int slot, int cell, int workplace, int resource, bool evenPartLoad)
    {
        int amount = _buildings.AmountOf(workplace, resource);
        int load = CarryOf(slot) / _data.Resources[resource].Weight;
        int access = _buildings.AccessCell(workplace, cell);
        if (access < 0 || amount == 0 || (amount < load && !evenPartLoad) || FindStorage(cell, resource) < 0)
        {
            return false;
        }

        Store.Enqueue(slot, ActionType.MoveTo, access, 0);
        Store.Enqueue(slot, ActionType.Withdraw, workplace, _buildings.Slots.IdOf(workplace).Generation, resource, Math.Min(amount, load));
        return true;
    }

    private long _busyTick = -1;
    private bool[] _busy = [];

    /// <summary>
    /// Food nobody would come for, in a workplace with no workers, and food or
    /// firewood in a house with no residents: free hands carry it to storage
    /// (finding F-020). Other goods wait where they are: they are what the
    /// workplace will work with when someone arrives.
    /// </summary>
    private bool PlanClearAbandoned(int slot, int cell, long tick)
    {
        if (_busyTick != tick)
        {
            _busyTick = tick;
            if (_busy.Length < _buildings.Slots.HighWater)
            {
                _busy = new bool[Math.Max(_buildings.Slots.HighWater, _busy.Length * 2)];
            }

            Array.Clear(_busy);
            for (int v = 0; v < Store.Slots.HighWater; v++)
            {
                int workplace = Store.Slots.IsAlive(v) ? WorkplaceOf(v) : -1;
                if (workplace >= 0)
                {
                    _busy[workplace] = true;
                }
            }
        }

        int x = cell % _grid.Width;
        int y = cell / _grid.Width;
        int best = -1;
        int bestDistance = int.MaxValue;
        for (int building = 0; building < _buildings.Slots.HighWater; building++)
        {
            if (!_buildings.Slots.IsAlive(building) || !_buildings.IsComplete(building) || _buildings.StoredWeight(building) == 0 || !IsAbandoned(building)
                || !HasStrandedGoods(building))
            {
                continue;
            }

            (int bx, int by, _, _) = _buildings.RectOf(building);
            int distance = Math.Max(Math.Abs(bx - x), Math.Abs(by - y));
            if (distance < bestDistance)
            {
                best = building;
                bestDistance = distance;
            }
        }

        if (best < 0)
        {
            return false;
        }

        for (int resource = 0; resource < _data.Resources.Count; resource++)
        {
            if (IsStranded(best, resource) && PlanHaulOut(slot, cell, best, resource, evenPartLoad: true))
            {
                return true;
            }
        }

        return false;
    }

    private bool HasStrandedGoods(int building) =>
        _buildings.AmountOfCategory(building, ResourceCategory.Food) > 0
        || (_buildings.IsHouse(building) && _buildings.AmountOfCategory(building, ResourceCategory.Fuel) > 0);

    private bool IsStranded(int building, int resource)
    {
        ResourceCategory category = _data.Resources[resource].Category;
        return _buildings.AmountOf(building, resource) > 0
            && (category == ResourceCategory.Food || (category == ResourceCategory.Fuel && _buildings.IsHouse(building)));
    }

    private bool IsAbandoned(int building)
    {
        BuildingDef def = _buildings.DefOf(building);
        if (_buildings.IsHouse(building))
        {
            return _residents[building] == 0;
        }

        // Markets keep their goods, a post's are the traders' business, and storage is where things go.
        return _buildings.IsWorkplace(building) && !def.IsStorage && !def.IsMarket && !def.IsTradingPost && !_busy[building];
    }

    // --- Hunting -----------------------------------------------------------------

    /// <summary>
    /// Hunter: carry meat from the cabin to storage; when the cabin may kill
    /// again, stalk the closest deer in its circle that no co-worker is after.
    /// </summary>
    private bool PlanHunt(int slot, int cell, int cabin, HuntDef hunt, long tick)
    {
        bool ready = !Enough(hunt.ResourceIndex) && tick >= _buildings.ReadyAt(cabin);
        if (PlanHaulOut(slot, cell, cabin, hunt.ResourceIndex, evenPartLoad: !ready)
            || (hunt.HideIndex >= 0 && PlanHaulOut(slot, cell, cabin, hunt.HideIndex, evenPartLoad: !ready)))
        {
            return true;
        }

        if (!ready || Deer is null)
        {
            return false;
        }

        (int bx, int by, int width, int height) = _buildings.RectOf(cabin);
        int centerX = bx + (width / 2);
        int centerY = by + (height / 2);
        int radius = (int)(_buildings.DefOf(cabin).WorkDiameter / 2);
        int x = cell % _grid.Width;
        int y = cell / _grid.Width;
        int best = -1;
        int bestDistance = int.MaxValue;
        for (int deer = 0; deer < Deer.Slots.HighWater; deer++)
        {
            if (!Deer.Slots.IsAlive(deer))
            {
                continue;
            }

            int deerCell = Deer.Cell[deer];
            int dx = (deerCell % _grid.Width) - centerX;
            int dy = (deerCell / _grid.Width) - centerY;
            if ((dx * dx) + (dy * dy) > radius * radius)
            {
                continue;
            }

            int distance = CoarseGraph.Octile(x, y, deerCell % _grid.Width, deerCell / _grid.Width);
            if (distance < bestDistance && _nav.Reachable(cell, deerCell) && !CoworkerHunting(slot, cabin, deer))
            {
                bestDistance = distance;
                best = deer;
            }
        }

        if (best < 0)
        {
            return false;
        }

        Store.Enqueue(slot, ActionType.MoveTo, Deer.Cell[best], 0);
        Store.Enqueue(slot, ActionType.Hunt, best, Deer.Slots.IdOf(best).Generation, hunt.WorkTicks, cabin);
        return true;
    }

    private bool CoworkerHunting(int slot, int cabin, int deer)
    {
        VillagerStore store = Store;
        for (int other = 0; other < store.Slots.HighWater; other++)
        {
            if (other != slot
                && store.Slots.IsAlive(other)
                && store.Workplace[other] == cabin
                && store.LastKind(other) == ActionType.Hunt
                && store.ActionTarget[store.LastIndex(other)] == deer)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// One tick of stalking. The deer may have wandered off (start again) or
    /// another hunter of the cabin may have killed meanwhile (stop). At the end
    /// the deer dies and its meat goes into the cabin.
    /// </summary>
    private void Hunt(int slot, int front, long tick)
    {
        VillagerStore store = Store;
        int deer = store.ActionTarget[front];
        int cabin = store.ActionData2[front];
        const int Reach = 3;
        int cell = store.FromCell[slot];
        if (Deer is null
            || !Deer.Slots.IsAlive(new EntityId(deer, store.ActionArg[front]))
            || WorkplaceOf(slot) != cabin
            || tick < _buildings.ReadyAt(cabin)
            || Math.Max(
                Math.Abs((Deer.Cell[deer] % _grid.Width) - (cell % _grid.Width)),
                Math.Abs((Deer.Cell[deer] / _grid.Width) - (cell / _grid.Width))) > Reach)
        {
            store.PopFront(slot);
            return;
        }

        int units = WorkUnits(slot);
        if (units == 0)
        {
            return;
        }

        store.ActionData1[front] -= units;
        if (store.ActionData1[front] > 0)
        {
            return;
        }

        store.PopFront(slot);
        HuntDef hunt = _buildings.DefOf(cabin).Hunt!;
        Deer.Remove(deer);
        _buildings.Deposit(cabin, hunt.ResourceIndex, Boosted(hunt.Amount, SkillEffect.ForageHunt, tick));
        if (hunt.HideIndex >= 0)
        {
            _buildings.Deposit(cabin, hunt.HideIndex, hunt.HideAmount);
        }

        // Now and then the hunter also brings home a stray animal of a kind the village lacks (task 8.4).
        LivestockConfig livestock = _data.Config.Livestock;
        if (Seeds is not null && livestock.Animals.Length > 0 && _rng.NextInt(100) < livestock.StrayPercentPerKill)
        {
            int animal = Seeds.UnknownAnimal(livestock.Animals.Length, _rng.NextUInt());
            if (animal >= 0)
            {
                Seeds.LearnAnimal(animal);
                Events?.Add(new SimEvent(SimEventType.LivestockFound, tick, animal, slot));
            }
        }
        _buildings.SetReadyAt(cabin, tick + hunt.CooldownTicks);
    }

    private bool HasInputs(int workplace, RecipeDef recipe)
    {
        foreach (ResourceAmount input in recipe.ResolvedInputs)
        {
            if (_buildings.AmountOf(workplace, input.ResourceIndex) < input.Amount)
            {
                return false;
            }
        }

        return true;
    }

    private bool HasRoomForOutputs(int workplace, RecipeDef recipe) =>
        _buildings.FreeWeight(workplace) + InputWeight(recipe) >= OutputWeight(recipe);

    private int OutputWeight(RecipeDef recipe)
    {
        int weight = 0;
        foreach (ResourceAmount output in recipe.ResolvedOutputs)
        {
            weight += output.Amount * _data.Resources[output.ResourceIndex].Weight;
        }

        return weight;
    }

    private int InputWeight(RecipeDef recipe)
    {
        int weight = 0;
        foreach (ResourceAmount input in recipe.ResolvedInputs)
        {
            weight += input.Amount * _data.Resources[input.ResourceIndex].Weight;
        }

        return weight;
    }

    // --- Quarries and mines (task 9.3) --------------------------------------------

    /// <summary>
    /// Stonecutter or miner: carry the stone, ore or coal off when there is a
    /// load (or no room for another cycle), otherwise dig a cycle while the
    /// deposit lasts.
    /// </summary>
    private bool PlanExtract(int slot, int cell, int site, ExtractionDef extraction)
    {
        ExtractionOutputDef output = extraction.Outputs[_buildings.CropOf(site)];
        int weight = _data.Resources[output.ResourceIndex].Weight;
        bool canDig = !Enough(output.ResourceIndex) && _buildings.ReserveOf(site) >= output.ReserveCost && _buildings.FreeWeight(site) >= output.AmountPerCycle * weight;
        if (PlanHaulOut(slot, cell, site, output.ResourceIndex, evenPartLoad: !canDig))
        {
            return true;
        }

        int access = _buildings.AccessCell(site, cell);
        if (!canDig || access < 0)
        {
            return false;
        }

        Store.Enqueue(slot, ActionType.MoveTo, access, 0);
        Store.Enqueue(slot, ActionType.Extract, site, _buildings.Slots.IdOf(site).Generation, extraction.WorkTicks);
        return true;
    }

    /// <summary>One tick of digging; at the end the deposit gives a cycle's worth, and now and then someone dies.</summary>
    private void Extract(int slot, int front, long tick)
    {
        VillagerStore store = Store;
        int site = store.ActionTarget[front];
        if (!_buildings.Slots.IsAlive(new EntityId(site, store.ActionArg[front])) || WorkplaceOf(slot) != site)
        {
            store.PopFront(slot);
            return;
        }

        int units = WorkUnits(slot, Bonus(SkillEffect.Digging), site);
        if (units == 0)
        {
            return;
        }

        store.ActionData1[front] -= units;
        if (store.ActionData1[front] > 0)
        {
            return;
        }

        store.PopFront(slot);
        ExtractionDef extraction = _buildings.DefOf(site).Extraction!;
        ExtractionOutputDef output = extraction.Outputs[_buildings.CropOf(site)];
        if (_buildings.ReserveOf(site) < output.ReserveCost)
        {
            return; // worked out meanwhile
        }

        // Task 21.8: a deposit that lasts longer loses less for each cycle.
        int used = Bonus(SkillEffect.Deposits) == 0 ? output.ReserveCost
            : Progress.SkillTree.Spread(output.ReserveCost, 10000 / (100 + Bonus(SkillEffect.Deposits)), tick);
        _buildings.SetReserve(site, _buildings.ReserveOf(site) - used);
        _buildings.Deposit(site, output.ResourceIndex, output.AmountPerCycle);
        if (_rng.NextInt(10000) < extraction.AccidentPer10000)
        {
            Kill(slot, tick, DeathCause.Accident);
        }
    }

    // --- Fishing ---------------------------------------------------------------

    /// <summary>
    /// Fisher: carry the catch off when the dock fills up (or a part load when
    /// there is nothing to catch), otherwise go out on a trip from the dock.
    /// </summary>
    private bool PlanFish(int slot, int cell, int dock, FishingDef fishing)
    {
        int weight = _data.Resources[fishing.ResourceIndex].Weight;
        bool room = !Enough(fishing.ResourceIndex) && _buildings.FreeWeight(dock) >= fishing.CatchPerTrip * weight;
        if (PlanHaulOut(slot, cell, dock, fishing.ResourceIndex, evenPartLoad: !room))
        {
            return true;
        }

        int access = _buildings.AccessCell(dock, cell);
        if (!room || access < 0 || Fish is null)
        {
            return false;
        }

        Store.Enqueue(slot, ActionType.MoveTo, access, 0);
        Store.Enqueue(slot, ActionType.Fish, dock, _buildings.Slots.IdOf(dock).Generation, fishing.WorkTicks);
        return true;
    }

    /// <summary>One tick of a fishing trip; at the end the catch goes into the dock.</summary>
    private void FishTrip(int slot, int front)
    {
        VillagerStore store = Store;
        int dock = store.ActionTarget[front];
        if (!_buildings.Slots.IsAlive(new EntityId(dock, store.ActionArg[front])) || WorkplaceOf(slot) != dock || Fish is null)
        {
            store.PopFront(slot);
            return;
        }

        int units = WorkUnits(slot, 0, dock);
        if (units == 0)
        {
            return;
        }

        store.ActionData1[front] -= units;
        if (store.ActionData1[front] > 0)
        {
            return;
        }

        store.PopFront(slot);
        BuildingDef def = _buildings.DefOf(dock);
        FishingDef fishing = def.Fishing!;
        (int bx, int by, int width, int height) = _buildings.RectOf(dock);
        int caught = Fish.Catch(_grid, bx + (width / 2), by + (height / 2), (int)(def.WorkDiameter / 2), fishing);
        int room = _buildings.FreeWeight(dock) / _data.Resources[fishing.ResourceIndex].Weight;
        if (caught > 0 && room > 0)
        {
            _buildings.Deposit(dock, fishing.ResourceIndex, Math.Min(caught, room));
        }
    }

    /// <summary>One tick of work on a batch; at the end the inputs become outputs.</summary>
    private void Craft(int slot, int front, long tick)
    {
        VillagerStore store = Store;
        int workplace = store.ActionTarget[front];
        if (!_buildings.Slots.IsAlive(new EntityId(workplace, store.ActionArg[front])) || WorkplaceOf(slot) != workplace)
        {
            store.PopFront(slot);
            return;
        }

        Profession craft = _buildings.DefOf(workplace).Profession;
        int units = WorkUnits(slot, craft == Profession.Blacksmith ? Bonus(SkillEffect.Smithing) : craft == Profession.Tailor ? Bonus(SkillEffect.Tailoring) : 0, workplace);
        if (units == 0)
        {
            return;
        }

        store.ActionData1[front] -= units;
        if (store.ActionData1[front] > 0)
        {
            return;
        }

        store.PopFront(slot);
        RecipeDef recipe = _buildings.RecipeOf(workplace)!;
        if (!HasInputs(workplace, recipe) || !HasRoomForOutputs(workplace, recipe))
        {
            return; // someone took the inputs meanwhile
        }

        foreach (ResourceAmount input in recipe.ResolvedInputs)
        {
            _buildings.Withdraw(workplace, input.ResourceIndex, input.Amount);
        }

        foreach (ResourceAmount output in recipe.ResolvedOutputs)
        {
            int made = output.Amount;
            ResourceCategory category = _data.Resources[output.ResourceIndex].Category;
            SkillEffect? more = category == ResourceCategory.Drink ? SkillEffect.Ale : craft == Profession.WoodCutter ? SkillEffect.Firewood : null;
            if (more is { } effect)
            {
                made = (made * (100 + Bonus(effect)) + 50) / 100;
            }

            _buildings.Deposit(workplace, output.ResourceIndex, made);
        }
    }
}

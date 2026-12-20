using Emberfold.Sim.Buildings;
using Emberfold.Sim.Data;
using Emberfold.Sim.Navigation;
using Emberfold.Sim.Villagers;
using Emberfold.Sim.World;

namespace Emberfold.Sim;

/// <summary>
/// Development set-ups shared by the benchmarks (headless and rendering).
/// Not reachable from normal play: these bypass the command queue on purpose,
/// to build a stress scenario quickly at the start of a run.
/// </summary>
public static class DevScenarios
{
    /// <summary>Food and firewood put in the settlers' cart for the crowd: two years' worth.</summary>
    private const int CrowdFoodPerVillager = 220;
    private const int CrowdFirewoodPerHouse = 70;
    private const int CrowdBarns = 4;
    private const int CrowdBarnOffset = 22;

    /// <summary>
    /// Fills the settlement up to <paramref name="villagers"/> labourers in
    /// households of 8, with a finished house for each, two years of food and
    /// firewood in the cart, stockpiles around the start, and every feature
    /// within <paramref name="radius"/> cells marked for gathering.
    /// </summary>
    /// <returns>The number of stockpiles placed.</returns>
    public static int AddCrowd(Simulation simulation, int villagers = 300, int radius = 90, int stockpiles = 12)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        int startX = simulation.StartX;
        int startY = simulation.StartY;
        int start = simulation.SettlementCell;
        NavMap nav = simulation.Navigation;

        // Stockpiles spread around the start, on clear ground, well apart.
        BuildingDef pile = simulation.Data.Building(GameData.StockpileId);
        int placed = 0;
        for (int y = startY - 70; y < startY + 70 && placed < stockpiles; y++)
        {
            for (int x = startX - 70; x < startX + 70 && placed < stockpiles; x++)
            {
                // 10 x 10 cells x 250 = 25 000 weight each: room for a year of work.
                if (simulation.Buildings.CheckPlacement(pile, x, y, 10, 10) != PlacementResult.Ok
                    || !IsClear(simulation, x, y, 10, 10)
                    || !nav.Reachable(start, simulation.Grid.Index(x, y))
                    || TooClose(simulation, x, y, 24))
                {
                    continue;
                }

                simulation.Buildings.Add(pile, x, y, 10, 10);
                placed++;
            }
        }

        int berries = simulation.Data.Resource("berries").Index;
        int firewood = simulation.Data.Resource("firewood").Index;
        int food = villagers * CrowdFoodPerVillager;

        // Barns among the houses, so nobody walks to the middle to eat.
        BuildingDef barn = simulation.Data.Building("storage_barn");
        for (int i = 0; i < CrowdBarns; i++)
        {
            int bx = startX + (i % 2 == 0 ? -CrowdBarnOffset : CrowdBarnOffset);
            int by = startY + (i < 2 ? -CrowdBarnOffset : CrowdBarnOffset);
            int slot = PlaceCleared(simulation, barn, bx, by, start);
            if (slot >= 0)
            {
                food -= simulation.Buildings.Deposit(slot, berries, food);
            }
        }

        // A house for every household, packed around the start (the ground is cleared for them).
        BuildingDef house = simulation.Data.Building("wooden_house");
        int houses = 0;
        var newHouses = new List<int>();
        // One house per household: the settlers' families, then newcomers in groups of HousingCapacity.
        int housesWanted = simulation.Villagers.FamilyCount;
        for (int k = simulation.Villagers.Store.Slots.Count; k < villagers; k++)
        {
            housesWanted += k % house.HousingCapacity == 0 || k == simulation.Villagers.Store.Slots.Count ? 1 : 0;
        }
        for (int r = 6; r < 60 && houses < housesWanted; r += 5)
        {
            for (int dy = -r; dy <= r && houses < housesWanted; dy += 5)
            {
                for (int dx = -r; dx <= r && houses < housesWanted; dx += 5)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) >= r - 4
                        && TryPlaceCleared(simulation, house, startX + dx, startY + dy, start) is int slot and >= 0)
                    {
                        // Two meals per resident and some firewood, so the first day is not a stampede.
                        simulation.Buildings.Deposit(slot, berries, house.HousingCapacity * 10);
                        simulation.Buildings.Deposit(slot, firewood, 10);
                        newHouses.Add(slot);
                        houses++;
                    }
                }
            }
        }

        for (int slot = 0; slot < simulation.Buildings.Slots.HighWater; slot++)
        {
            if (simulation.Buildings.Slots.IsAlive(slot) && simulation.Buildings.DefOf(slot).Id == GameData.SettlersCartId)
            {
                simulation.Buildings.Deposit(slot, berries, food);
                simulation.Buildings.Deposit(slot, firewood, houses * CrowdFirewoodPerHouse);
                simulation.Buildings.Deposit(slot, simulation.Data.Resource("tool").Index, villagers);
                break;
            }
        }

        int spawned = simulation.Villagers.Store.Slots.Count;
        int firstNewcomer = spawned;
        int family = -1;
        int households = 0;
        for (int r = 1; spawned < villagers && r < 80; r++)
        {
            for (int dy = -r; dy <= r && spawned < villagers; dy++)
            {
                for (int dx = -r; dx <= r && spawned < villagers; dx += 3)
                {
                    int x = startX + dx;
                    int y = startY + dy;
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r || !simulation.Grid.InBounds(x, y))
                    {
                        continue;
                    }

                    int cell = simulation.Grid.Index(x, y);
                    if (nav.CostAt(cell) != NavMap.Blocked && nav.Reachable(start, cell))
                    {
                        if (spawned % house.HousingCapacity == 0 || spawned == firstNewcomer)
                        {
                            family = simulation.Villagers.NewFamily();
                            households++;
                        }

                        int person = simulation.Villagers.Spawn(spawned % simulation.Data.Names.FamilyNames.Length, cell, simulation.Clock.Tick, family).Slot;

                        // Each household moves straight into its own house (from the last ones
                        // placed, so the settlers' own households keep theirs).
                        int home = newHouses.Count - households;
                        if (home >= 0)
                        {
                            simulation.Villagers.Store.Home[person] = newHouses[home];
                            simulation.Villagers.Store.HomeGeneration[person] = simulation.Buildings.Slots.IdOf(newHouses[home]).Generation;
                        }

                        spawned++;
                    }
                }
            }
        }

        simulation.Commands.Enqueue(new MarkGatherCommand(startX - radius, startY - radius, startX + radius, startY + radius));
        return placed;
    }

    /// <summary>
    /// A tidy hamlet on a cleared meadow south of the start, to photograph the
    /// models: a row of houses and a row of workplaces, a stockpile with goods
    /// and a ripening field. Returns the middle of the meadow.
    /// </summary>
    public static (int X, int Y) AddArtVillage(Simulation simulation)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        WorldGrid grid = simulation.Grid;
        int cx = simulation.StartX;
        int cy = simulation.StartY + 22;
        for (int y = cy - 16; y <= cy + 16; y++)
        {
            for (int x = cx - 24; x <= cx + 24; x++)
            {
                if (grid.InBounds(x, y))
                {
                    grid.ClearFeature(x, y);
                }
            }
        }

        void Put(string id, int x, int y, int width = 0, int height = 0)
        {
            BuildingDef def = simulation.Data.Building(id);
            width = width > 0 ? width : def.Width;
            height = height > 0 ? height : def.Height;
            if (simulation.Buildings.CheckPlacement(def, x, y, width, height) == PlacementResult.Ok)
            {
                int slot = simulation.Buildings.Add(def, x, y, width, height).Slot;
                if (def.IsField)
                {
                    ShowCrop(simulation, slot, Buildings.CropStage.Ripe, 100, 12);
                }

                if (def.Id == GameData.StockpileId)
                {
                    simulation.Buildings.Deposit(slot, simulation.Data.Resource("log").Index, 60);
                    simulation.Buildings.Deposit(slot, simulation.Data.Resource("stone").Index, 40);
                    simulation.Buildings.Deposit(slot, simulation.Data.Resource("firewood").Index, 80);
                }
            }
        }

        Put("wooden_house", cx - 13, cy - 7);
        Put("wooden_house", cx - 8, cy - 7);
        Put("wooden_house", cx - 3, cy - 7);
        Put("forester_lodge", cx + 3, cy - 7);
        Put("hunting_cabin", cx + 9, cy - 7);
        Put("storage_barn", cx - 13, cy + 1);
        Put("blacksmith", cx - 6, cy + 2);
        Put("wood_cutter", cx + 1, cy + 3);
        Put("gatherers_hut", cx + 7, cy + 2);
        Put(GameData.StockpileId, cx + 13, cy + 1, 5, 5);
        Put("crop_field", cx - 12, cy + 9, 8, 6);

        // A house half built (no materials come, so it stays that way).
        BuildingDef site = simulation.Data.Building("wooden_house");
        if (simulation.Buildings.CheckPlacement(site, cx + 15, cy - 7, site.Width, site.Height) == PlacementResult.Ok)
        {
            int slot = simulation.Buildings.Add(site, cx + 15, cy - 7, site.Width, site.Height, 0, complete: false).Slot;
            simulation.Buildings.SetState(slot, Buildings.BuildState.Building);
            simulation.Buildings.AddLabor(slot, simulation.Buildings.LaborRequiredTicks(slot) / 2);
        }

        // A dirt road through the square.
        for (int x = cx - 14; x <= cx + 18; x++)
        {
            if (grid.InBounds(x, cy - 2) && simulation.Buildings.Occupancy[grid.Index(x, cy - 2)] == 0)
            {
                grid.SetRoad(x, cy - 2, x > cx + 4 ? RoadKind.Stone : RoadKind.Dirt); // paved at the east end
            }
        }

        // People of every age standing in the square between the rows.
        (int Dx, Villagers.Sex Sex, int Age)[] people =
        [
            (-4, Villagers.Sex.Male, 30), (-3, Villagers.Sex.Female, 28), (-2, Villagers.Sex.Male, 8), (-1, Villagers.Sex.Female, 7),
            (0, Villagers.Sex.Male, 66), (1, Villagers.Sex.Female, 64), (2, Villagers.Sex.Male, 22), (3, Villagers.Sex.Female, 19),
        ];
        foreach ((int dx, Villagers.Sex sex, int age) in people)
        {
            simulation.Villagers.SpawnPerson(dx + 4, grid.Index(cx + dx, cy - 1), simulation.Clock.Tick, -1, sex, age);
        }

        // Every crop ripe in a block of small fields south-east of the square.
        BuildingDef fieldDef = simulation.Data.Building("crop_field");
        Data.CropDef[] crops = simulation.Data.Config.Farming.Crops;
        for (int i = 0; i < crops.Length; i++)
        {
            int fx = cx - 2 + (i % 4 * 5);
            int fy = cy + 9 + (i / 4 * 5);
            if (simulation.Buildings.CheckPlacement(fieldDef, fx, fy, 4, 4) == PlacementResult.Ok)
            {
                int field = simulation.Buildings.Add(fieldDef, fx, fy, 4, 4).Slot;
                PlantCrop(simulation, field, crops[i].Id);
                ShowCrop(simulation, field, Buildings.CropStage.Ripe, 100, 0);
            }
        }

        // An orchard of apples in its prime, ripe, west of the wheat field.
        BuildingDef orchardDef = simulation.Data.Building("orchard");
        if (simulation.Buildings.CheckPlacement(orchardDef, cx - 24, cy + 9, 10, 6) == PlacementResult.Ok)
        {
            int orchard = simulation.Buildings.Add(orchardDef, cx - 24, cy + 9, 10, 6).Slot;
            Data.OrchardConfig orchardConfig = simulation.Data.Config.Orchard;
            simulation.Seeds.LearnTree(0);
            int trees = Farming.OrchardSystem.TreeCount(orchardConfig, 10, 6);
            simulation.Buildings.SetOrchardAge(orchard, 8 * Farming.OrchardSystem.DaysPerYear(simulation.Data.Config));
            simulation.Buildings.SetCrop(orchard, Buildings.CropStage.Ripe, orchardConfig.Trees[0].DegreeDaysToRipe, trees, 2, 100);
        }

        // Three small pastures north-west of the square: cows, sheep and hens.
        BuildingDef pastureDef = simulation.Data.Building("pasture");
        Data.LivestockConfig livestock = simulation.Data.Config.Livestock;
        for (int i = 0; i < livestock.Animals.Length; i++)
        {
            int px = cx - 24 + (i * 8);
            int py = cy - 16;
            if (simulation.Buildings.CheckPlacement(pastureDef, px, py, 7, 7) == PlacementResult.Ok)
            {
                int pasture = simulation.Buildings.Add(pastureDef, px, py, 7, 7).Slot;
                simulation.Seeds.LearnAnimal(i);
                simulation.Buildings.ChooseCrop(pasture, i);
                int capacity = Farming.LivestockSystem.Capacity(simulation.Buildings, livestock, pasture);
                simulation.Buildings.SetLivestock(pasture, capacity, 0, 0);
            }
        }

        // A quarry at the east end of the square.
        Put("quarry", cx + 18, cy - 15);
        PutNear(simulation, "tailor", cx + 16, cy - 8);
        PutNear(simulation, "stone_house", cx + 24, cy + 2);
        PutNear(simulation, "boarding_house", cx + 9, cy + 8);

        // Phase 10: a well in the square, a chapel, a tavern, and a cemetery with graves.
        PutNear(simulation, "well", cx + 2, cy - 5);
        PutNear(simulation, "chapel", cx - 22, cy + 10);
        PutNear(simulation, "tavern", cx - 14, cy + 12);
        PutNear(simulation, "herbalist", cx - 23, cy + 1);
        PutNear(simulation, "hospital", cx - 6, cy + 18);
        PutNear(simulation, "market", cx + 22, cy + 16);
        int cemetery = PutNear(simulation, "cemetery", cx - 22, cy + 18, 9, 8);
        if (cemetery >= 0)
        {
            (int gx, int gy, int gw, int gh) = simulation.Buildings.RectOf(cemetery);
            for (int i = 0; i < 14; i++)
            {
                int cell = grid.Index(gx + 1 + (i % (gw - 2)), gy + 1 + (i / (gw - 2) * 2));
                simulation.Villagers.Graves.Add(cell, simulation.Clock.TicksPerYear * 5L, simulation.Buildings.Slots.IdOf(cemetery));
            }
        }

        // A few deer grazing on the meadow west of the barn.
        int herd = simulation.Deer.AddHerd(grid.Index(cx - 19, cy + 4));
        foreach ((int dx, int dy) in (ReadOnlySpan<(int, int)>)[(-20, 3), (-18, 4), (-19, 6), (-17, 2)])
        {
            simulation.Deer.Add(grid.Index(cx + dx, cy + dy), herd);
        }

        return (cx, cy);
    }

    /// <summary>A finished building at the first free spot searched from (x, y); its slot, or -1.</summary>
    private static int PutNear(Simulation simulation, string id, int x, int y, int width = 0, int height = 0)
    {
        BuildingDef def = simulation.Data.Building(id);
        width = width > 0 ? width : def.Width;
        height = height > 0 ? height : def.Height;
        for (int dy = 0; dy < 20; dy += 2)
        {
            for (int dx = 0; dx < 20; dx += 2)
            {
                if (simulation.Buildings.CheckPlacement(def, x + dx, y + dy, width, height) is PlacementResult.Ok or PlacementResult.FeatureInTheWay)
                {
                    // Clear the trees around it, as builders would have.
                    for (int cy = y + dy - 1; cy <= y + dy + height; cy++)
                    {
                        for (int cx = x + dx - 1; cx <= x + dx + width; cx++)
                        {
                            if (simulation.Grid.InBounds(cx, cy))
                            {
                                simulation.Grid.ClearFeature(cx, cy);
                            }
                        }
                    }

                    return simulation.Buildings.Add(def, x + dx, y + dy, width, height).Slot;
                }
            }
        }

        return -1;
    }

    /// <summary>
    /// A finished trading post on the nearest big river to the start, with a
    /// general merchant moored (for photographs). Returns its centre, or (-1, -1).
    /// </summary>
    public static (int X, int Y) AddTradingPost(Simulation simulation)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        BuildingDef post = simulation.Data.Building("trading_post");
        for (int r = 4; r < 160; r++)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                foreach (int dx in (ReadOnlySpan<int>)[-r, r])
                {
                    int x = simulation.StartX + dx;
                    int y = simulation.StartY + dy;
                    if (simulation.Buildings.CheckPlacement(post, x, y, post.Width, post.Height) is not (Buildings.PlacementResult.Ok or Buildings.PlacementResult.FeatureInTheWay))
                    {
                        continue;
                    }

                    for (int cy = y - 5; cy < y + post.Height + 5; cy++)
                    {
                        for (int cx = x - 5; cx < x + post.Width + 5; cx++)
                        {
                            if (simulation.Grid.InBounds(cx, cy))
                            {
                                simulation.Grid.ClearFeature(cx, cy);
                            }
                        }
                    }

                    int slot = simulation.Buildings.Add(post, x, y, post.Width, post.Height).Slot;
                    int general = Array.FindIndex(simulation.Data.Config.Trade.Merchants, m => m.Id == "general");
                    simulation.Trade.Moor(slot, Math.Max(0, general), simulation.Clock.Tick, simulation.Data.Config.Time.TicksPerDay * 1000, simulation.Seeds, simulation.Events);
                    return (x + (post.Width / 2), y + (post.Height / 2));
                }
            }
        }

        return (-1, -1);
    }

    /// <summary>A merchant of the given kind (its id in the config) moors at a trading post now (photographs and the interface tour).</summary>
    public static void MoorMerchant(Simulation simulation, int post, string merchantId)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        ArgumentException.ThrowIfNullOrEmpty(merchantId);
        int kind = Array.FindIndex(simulation.Data.Config.Trade.Merchants, m => m.Id == merchantId);
        if (kind < 0)
        {
            throw new ArgumentException($"No merchant '{merchantId}'.", nameof(merchantId));
        }

        simulation.Trade.Moor(post, kind, simulation.Clock.Tick, simulation.Data.Config.Time.TicksPerDay, simulation.Seeds, simulation.Events);
    }

    /// <summary>
    /// A finished school and town hall on clear ground near the start, a teacher
    /// wanted, and <paramref name="pupils"/> young people of school age in the
    /// settlement (photographs and the interface tour). Returns their slots, or -1
    /// for a building there is no room for.
    /// </summary>
    public static (int School, int TownHall) AddSchoolAndTownHall(Simulation simulation, int pupils = 6)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        int school = PlaceFinished(simulation, simulation.Data.Building("school"));
        int hall = PlaceFinished(simulation, simulation.Data.Building("town_hall"));
        // A grown man is the teacher, put at the school now: a new labourer would go first to the
        // workplaces earlier in the order, which the scenario's villagers may have free places in.
        if (school >= 0)
        {
            Villagers.VillagerStore store = simulation.Villagers.Store;
            int teacher = simulation.Villagers.SpawnPerson(0, simulation.SettlementCell, simulation.Clock.Tick, -1, Villagers.Sex.Male, 35).Slot;
            store.Profession[teacher] = Villagers.Profession.Teacher;
            store.Workplace[teacher] = school;
            store.WorkplaceGeneration[teacher] = simulation.Buildings.Slots.IdOf(school).Generation;
            simulation.Villagers.SetProfessionTarget(Villagers.Profession.Teacher, 1);
        }
        for (int i = 0; i < pupils; i++)
        {
            Villagers.Sex sex = i % 2 == 0 ? Villagers.Sex.Male : Villagers.Sex.Female;
            simulation.Villagers.SpawnPerson(0, simulation.SettlementCell, simulation.Clock.Tick, -1, sex, 11 + (i % 4));
        }

        return (school, hall);
    }

    /// <summary>A finished building of this kind on clear ground, as near the start as possible; -1 when there is none.</summary>
    /// <summary>
    /// Wins the "Firefighter" achievement at once (task 14.3, for the interface tour): twenty finished wells,
    /// then the monthly check, as the end of a month would run it. Returns the wells placed.
    /// </summary>
    public static int WinFirefighter(Simulation simulation)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        BuildingDef well = simulation.Data.Building("well");
        int placed = 0;
        for (int i = 0; i < 20; i++)
        {
            placed += PlaceFinished(simulation, well) >= 0 ? 1 : 0;
        }

        simulation.Achievements.UpdateMonth(simulation);
        return placed;
    }

    /// <summary>
    /// Kills every villager of the starving kind, as a village lost in a hard winter would (task 32.1), and runs a
    /// tick so that the end is noticed. For the interface tour and for photographs.
    /// </summary>
    public static void LoseVillage(Simulation simulation)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        Villagers.VillagerStore store = simulation.Villagers.Store;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            if (store.Slots.IsAlive(slot))
            {
                simulation.Villagers.KillBy(slot, simulation.Clock.Tick, Villagers.DeathCause.Starvation);
            }
        }

        simulation.Tick();
    }

    /// <summary>Wears a building down to <paramref name="percent"/> of its condition (task 32.6), for the interface tour and photographs.</summary>
    public static void WearOut(Simulation simulation, int slot, int percent)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        simulation.Buildings.SetCondition(slot, percent * (Buildings.BuildingStore.FullCondition / 100));
    }

    /// <summary>
    /// Announces that a household has left, as the monthly check would (task 32.4), for the interface
    /// tour: the village is too small there for anyone to be allowed to go. Nobody is removed.
    /// </summary>
    public static void AnnounceDeparture(Simulation simulation, int slot, int people)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        Villagers.VillagerStore store = simulation.Villagers.Store;
        simulation.Events.Add(new SimEvent(SimEventType.VillagerLeft, simulation.Clock.Tick, (store.FirstName[slot] << 16) | store.FamilyName[slot], people));
    }

    private static int PlaceFinished(Simulation simulation, BuildingDef def)
    {
        // Buildings the player sizes by dragging (fields, pastures) have no size of their own.
        int width = def.Resizable ? Math.Clamp(8, def.MinSize, def.MaxSize) : def.Width;
        int height = def.Resizable ? Math.Clamp(8, def.MinSize, def.MaxSize) : def.Height;
        for (int r = 6; r < 80; r++)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    int x = simulation.StartX + dx;
                    int y = simulation.StartY + dy;
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == r
                        && simulation.Buildings.CheckPlacement(def, x, y, width, height) == PlacementResult.Ok
                        && IsClear(simulation, x, y, width, height))
                    {
                        return simulation.Buildings.Add(def, x, y, width, height).Slot;
                    }
                }
            }
        }

        return -1;
    }

    /// <summary>
    /// A finished fishing dock on the nearest good shore to the start (for
    /// photographs). Returns its centre, or (-1, -1) when there is no shore in reach.
    /// </summary>
    public static (int X, int Y) AddFishingDock(Simulation simulation)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        BuildingDef dock = simulation.Data.Building("fishing_dock");
        for (int r = 4; r < 120; r++)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                foreach (int dx in (ReadOnlySpan<int>)[-r, r])
                {
                    foreach ((int w, int h) in (ReadOnlySpan<(int, int)>)[(dock.Width, dock.Height), (dock.Height, dock.Width)])
                    {
                        int x = simulation.StartX + dx;
                        int y = simulation.StartY + dy;
                        if (simulation.Buildings.CheckPlacement(dock, x, y, w, h) == Buildings.PlacementResult.Ok
                            && simulation.Buildings.WaterAlongside(x, y, w, h) >= Math.Max(w, h))
                        {
                            // A clearing around it, as if the fishers had cut the trees.
                            for (int cy = y - 5; cy < y + h + 5; cy++)
                            {
                                for (int cx = x - 5; cx < x + w + 5; cx++)
                                {
                                    if (simulation.Grid.InBounds(cx, cy))
                                    {
                                        simulation.Grid.ClearFeature(cx, cy);
                                    }
                                }
                            }

                            simulation.Buildings.Add(dock, x, y, w, h);
                            return (x + (w / 2), y + (h / 2));
                        }
                    }
                }
            }
        }

        return (-1, -1);
    }

    /// <summary>A finished mine against the nearest mountain to the start, with a clearing (photographs). Returns its centre or (-1, -1).</summary>
    public static (int X, int Y) AddMine(Simulation simulation)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        BuildingDef mine = simulation.Data.Building("mine");
        for (int r = 4; r < 160; r++)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                foreach (int dx in (ReadOnlySpan<int>)[-r, r])
                {
                    foreach ((int w, int h) in (ReadOnlySpan<(int, int)>)[(mine.Width, mine.Height), (mine.Height, mine.Width)])
                    {
                        int x = simulation.StartX + dx;
                        int y = simulation.StartY + dy;
                        if (simulation.Buildings.CheckPlacement(mine, x, y, w, h) == Buildings.PlacementResult.Ok
                            && simulation.Buildings.MountainAlongside(x, y, w, h) >= Math.Max(w, h))
                        {
                            for (int cy = y - 4; cy < y + h + 4; cy++)
                            {
                                for (int cx = x - 4; cx < x + w + 4; cx++)
                                {
                                    if (simulation.Grid.InBounds(cx, cy))
                                    {
                                        simulation.Grid.ClearFeature(cx, cy);
                                    }
                                }
                            }

                            simulation.Buildings.Add(mine, x, y, w, h);
                            return (x + (w / 2), y + (h / 2));
                        }
                    }
                }
            }
        }

        return (-1, -1);
    }

    /// <summary>
    /// A finished tunnel through the nearest thin ridge to the start (for
    /// photographs), with a short stone road up to each mouth. Returns its west
    /// or north mouth, or (-1, -1) when there is no ridge in reach.
    /// </summary>
    public static (int X, int Y) AddTunnel(Simulation simulation)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        BuildingDef tunnel = simulation.Data.Building("tunnel");
        WorldGrid grid = simulation.Grid;
        for (int r = 4; r < 200; r++)
        {
            for (int d = -r; d <= r; d++)
            {
                foreach ((int x, int y) in (ReadOnlySpan<(int, int)>)[(simulation.StartX + d, simulation.StartY - r), (simulation.StartX + d, simulation.StartY + r)])
                {
                    for (int length = 4; length <= 9; length++)
                    {
                        if (!grid.InBounds(x + length + 4, y) || simulation.Buildings.CheckPlacement(tunnel, x, y, length, 1) != Buildings.PlacementResult.Ok)
                        {
                            continue;
                        }

                        for (int i = 0; i < length; i++)
                        {
                            grid.SetRoad(x + i, y, RoadKind.Tunnel);
                        }

                        foreach (int step in (ReadOnlySpan<int>)[1, 2, 3])
                        {
                            foreach (int rx in (ReadOnlySpan<int>)[x - step, x + length - 1 + step])
                            {
                                if (grid.TerrainAt(rx, y) == TerrainType.Grass && simulation.Buildings.Occupancy[grid.Index(rx, y)] == 0)
                                {
                                    grid.ClearFeature(rx, y);
                                    grid.SetRoad(rx, y, RoadKind.Stone);
                                }
                            }
                        }

                        simulation.Navigation.InvalidateRegions();
                        return (x, y);
                    }
                }
            }
        }

        return (-1, -1);
    }

    /// <summary>Puts a finished field's whole crop at a stage, to look at it (benchmarks and the interface tour).</summary>
    public static void ShowCrop(Simulation simulation, int field, Buildings.CropStage stage, int growthPercent, int harvested)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        int area = simulation.Buildings.Area(field);
        Data.CropDef crop = simulation.Data.Config.Farming.Crops[simulation.Buildings.CropOf(field)];
        simulation.Buildings.SetCrop(field, stage, crop.DegreeDaysToRipe * growthPercent / 100, area, Math.Min(harvested, area), 100);
    }

    /// <summary>Makes a field grow another crop at once (photographs and tests; the player uses <see cref="ChooseCropCommand"/>).</summary>
    public static void PlantCrop(Simulation simulation, int field, string crop)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        int index = simulation.Data.Config.Farming.CropIndexOf(crop);
        simulation.Seeds.Learn(index);
        simulation.Buildings.ChooseCrop(field, index);
        simulation.Buildings.StartCropYear(field);
    }

    /// <summary>
    /// Places one finished copy of every buildable building in a row on clear
    /// ground near the start, to look at the models. Returns the centre of the row.
    /// </summary>
    public static (int X, int Y) AddShowcase(Simulation simulation)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        int startX = simulation.StartX;
        int startY = simulation.StartY;
        int placed = 0;
        int sumX = 0;
        int sumY = 0;
        foreach (BuildingDef def in simulation.Data.Buildings)
        {
            if (!def.Buildable || def.Shape != PlacementShape.Area)
            {
                continue;
            }

            int width = def.Resizable ? Math.Clamp(5, def.MinSize, def.MaxSize) : def.Width;
            int height = def.Resizable ? Math.Clamp(5, def.MinSize, def.MaxSize) : def.Height;
            bool done = false;
            for (int r = 6; r < 80 && !done; r++)
            {
                for (int dx = -r; dx <= r && !done; dx++)
                {
                    int x = startX + dx;
                    int y = startY + r;
                    if (simulation.Buildings.CheckPlacement(def, x, y, width, height) == PlacementResult.Ok
                        && IsClear(simulation, x, y, width, height))
                    {
                        simulation.Buildings.Add(def, x, y, width, height);
                        sumX += x + (width / 2);
                        sumY += y + (height / 2);
                        placed++;
                        done = true;
                    }
                }
            }
        }

        return placed == 0 ? (startX, startY) : (sumX / placed, sumY / placed);
    }

    /// <summary>
    /// The first complete building of a kind set alight, without its trees (task 27.2: photographs of
    /// how each kind of building burns). Returns its slot, or -1 when there is none or it cannot burn.
    /// </summary>
    public static int StartFireIn(Simulation simulation, string buildingId)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        BuildingStore buildings = simulation.Buildings;
        for (int slot = 0; slot < buildings.Slots.HighWater; slot++)
        {
            if (buildings.Slots.IsAlive(slot) && buildings.IsComplete(slot) && buildings.DefOf(slot).Id == buildingId)
            {
                return simulation.Fire.IsBurning(slot) || simulation.Fire.Ignite(slot, simulation.Clock.Tick, simulation.Events) ? slot : -1;
            }
        }

        return -1;
    }

    /// <summary>
    /// A house set alight, with the trees around it set alight too (task 13.4; photographs and the tour).
    /// Works whether or not disasters are on. Returns the house's slot, or -1 when the village has no house.
    /// </summary>
    public static int StartFire(Simulation simulation)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        BuildingStore buildings = simulation.Buildings;
        int house = -1;
        for (int slot = 0; slot < buildings.Slots.HighWater && house < 0; slot++)
        {
            if (buildings.Slots.IsAlive(slot) && buildings.IsComplete(slot) && buildings.DefOf(slot).IsHouse
                && simulation.Fire.Ignite(slot, simulation.Clock.Tick, simulation.Events))
            {
                house = slot;
            }
        }

        if (house < 0)
        {
            return -1;
        }

        // Trees from the house outwards, ring by ring, so the fire forms a patch.
        (int x, int y, int width, int height) = buildings.RectOf(house);
        WorldGrid grid = simulation.Grid;
        int centreX = x + (width / 2);
        int centreY = y + (height / 2);
        int lit = 0;
        for (int ring = 1; ring <= 12 && lit < 24; ring++)
        {
            for (int dy = -ring; dy <= ring && lit < 24; dy++)
            {
                for (int dx = -ring; dx <= ring && lit < 24; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == ring && grid.InBounds(centreX + dx, centreY + dy)
                        && simulation.Fire.IgniteTree(grid.Index(centreX + dx, centreY + dy)))
                    {
                        lit++;
                    }
                }
            }
        }

        return house;
    }

    /// <summary>
    /// A tornado crossing the map from the west, 30 cells west of the start and 40 cells north of it, so it
    /// passes the village by. Returns the cell where it entered, or (-1, -1) when the map is too small.
    /// </summary>
    public static (int X, int Y) StartTornado(Simulation simulation)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        int x = Math.Max(0, simulation.StartX - 30);
        int y = Math.Max(0, simulation.StartY - 40);
        if (!simulation.Grid.InBounds(x, y))
        {
            return (-1, -1);
        }

        simulation.Tornado.Start(x, y, simulation.Grid.Width - x, 0, simulation.Clock.Tick, simulation.Events);
        return (x, y);
    }

    /// <summary>
    /// Blight on a field with a crop growing and sickness in a pasture with animals (task 13.4). Both are
    /// placed near the start when the village has none. Returns their slots (-1 when none could be placed).
    /// </summary>
    public static (int Field, int Pasture) StartBlight(Simulation simulation)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        BuildingStore buildings = simulation.Buildings;
        // A field with a crop grown enough to see (ripe first), so the photographs show the blight.
        int field = -1;
        foreach (Buildings.CropStage wanted in (ReadOnlySpan<Buildings.CropStage>)[Buildings.CropStage.Ripe, Buildings.CropStage.Growing, Buildings.CropStage.Sowing])
        {
            for (int slot = 0; slot < buildings.Slots.HighWater && field < 0; slot++)
            {
                if (buildings.Slots.IsAlive(slot) && buildings.IsComplete(slot) && buildings.DefOf(slot).IsField && buildings.CropStageOf(slot) == wanted
                    && buildings.CropPlanted(slot) > buildings.CropHarvested(slot)) // blight takes only a standing crop
                {
                    field = slot;
                }
            }
        }

        if (field < 0)
        {
            // No crop standing (nothing sown yet, or all harvested): give a field one, or place a field.
            for (int slot = 0; slot < buildings.Slots.HighWater && field < 0; slot++)
            {
                if (buildings.Slots.IsAlive(slot) && buildings.IsComplete(slot) && buildings.DefOf(slot).IsField)
                {
                    field = slot;
                }
            }

            if (field < 0 && (field = PlaceFinished(simulation, simulation.Data.Building("crop_field"))) >= 0)
            {
                PlantCrop(simulation, field, simulation.Data.Config.Farming.Crops[0].Id);
            }

            if (field >= 0)
            {
                ShowCrop(simulation, field, Buildings.CropStage.Growing, 60, 0);
            }
        }

        int pasture = -1;
        for (int slot = 0; slot < buildings.Slots.HighWater && pasture < 0; slot++)
        {
            if (buildings.Slots.IsAlive(slot) && buildings.IsComplete(slot) && buildings.DefOf(slot).IsPasture && buildings.AnimalsIn(slot) > 0)
            {
                pasture = slot;
            }
        }

        if (pasture < 0)
        {
            pasture = PlaceFinished(simulation, simulation.Data.Building("pasture"));
            if (pasture >= 0)
            {
                simulation.Seeds.LearnAnimal(0);
                buildings.ChooseCrop(pasture, 0);
                buildings.SetLivestock(pasture, Farming.LivestockSystem.Capacity(buildings, simulation.Data.Config.Livestock, pasture), 0, 0);
            }
        }

        if (field >= 0)
        {
            simulation.Blight.Infest(field, simulation.Clock.Tick, simulation.Events);
        }

        if (pasture >= 0)
        {
            simulation.Blight.Sicken(pasture, simulation.Clock.Tick, simulation.Events);
        }

        return (field, pasture);
    }

    /// <summary>The first spot on rings around (x, y) where <see cref="TryPlaceCleared"/> works, or -1.</summary>
    /// <summary>
    /// Buildings standing still for different reasons (task 24), for the
    /// interface tour: a workplace turned off, a paused site and a smithy
    /// with no iron. Returns their slots.
    /// </summary>
    public static (int TurnedOff, int Paused, int NoInputs) AddStoppedBuildings(Simulation simulation)
    {
        int anchor = simulation.SettlementCell;
        int x = simulation.StartX;
        int y = simulation.StartY;
        int off = PlaceCleared(simulation, simulation.Data.Building("wood_cutter"), x + 10, y - 8, anchor);
        int paused = PlaceCleared(simulation, simulation.Data.Building("tailor"), x + 16, y - 8, anchor);
        int smithy = PlaceCleared(simulation, simulation.Data.Building("blacksmith"), x + 22, y - 8, anchor);
        if (off < 0 || paused < 0 || smithy < 0)
        {
            return (-1, -1, -1);
        }

        // The tailor's place is handed back to the builders and paused there.
        BuildingDef tailor = simulation.Buildings.DefOf(paused);
        (int tx, int ty, int width, int height) = simulation.Buildings.RectOf(paused);
        int generation = simulation.Buildings.Slots.IdOf(paused).Generation;
        simulation.Commands.Enqueue(new DemolishCommand(paused, generation));
        simulation.Commands.Enqueue(new PlaceBuildingCommand(tailor.Id, tx, ty, width, height));
        simulation.Commands.Enqueue(new SetWorkersCommand(off, simulation.Buildings.Slots.IdOf(off).Generation, 0));
        simulation.Tick();
        paused = simulation.Buildings.BuildingAt(simulation.Grid.Index(tx, ty));
        if (paused < 0)
        {
            return (-1, -1, -1);
        }

        simulation.Commands.Enqueue(new SetPausedCommand(paused, simulation.Buildings.Slots.IdOf(paused).Generation, true));
        for (int resource = 0; resource < simulation.Data.Resources.Count; resource++)
        {
            if (simulation.Data.Resources[resource].Id == "iron")
            {
                for (int building = 0; building < simulation.Buildings.Slots.HighWater; building++)
                {
                    if (simulation.Buildings.Slots.IsAlive(building))
                    {
                        simulation.Buildings.Withdraw(building, resource, int.MaxValue);
                    }
                }
            }
        }

        // Someone has to be at the smithy, or it would be short of people rather than of iron:
        // a builder or a free labourer if there is one, else whoever is first.
        VillagerStore store = simulation.Villagers.Store;
        int smith = -1;
        for (int v = 0; v < store.Slots.HighWater; v++)
        {
            if (store.Slots.IsAlive(v) && simulation.Villagers.IsWorkingAdult(v)
                && (smith < 0 || store.Profession[v] is Profession.Builder or Profession.Laborer))
            {
                smith = v;
                if (store.Profession[v] is Profession.Builder or Profession.Laborer)
                {
                    break;
                }
            }
        }

        if (smith >= 0)
        {
            store.Profession[smith] = Profession.Blacksmith;
            store.Workplace[smith] = smithy;
            store.WorkplaceGeneration[smith] = simulation.Buildings.Slots.IdOf(smithy).Generation;
        }

        simulation.Tick();
        return (off, paused, smithy);
    }

    internal static int PlaceCleared(Simulation simulation, BuildingDef def, int x, int y, int reachableFrom)
    {
        for (int r = 0; r < 40; r++)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == r
                        && TryPlaceCleared(simulation, def, x + dx, y + dy, reachableFrom) is int slot and >= 0)
                    {
                        return slot;
                    }
                }
            }
        }

        return -1;
    }

    /// <summary>
    /// Places a finished building after clearing its cells and a one-cell
    /// border (so it never walls anything in). Returns the slot, or -1 when
    /// the spot is not allowed or not reachable.
    /// </summary>
    private static int TryPlaceCleared(Simulation simulation, BuildingDef def, int x, int y, int reachableFrom)
    {
        // Resizable buildings (stockpiles) get a middling size.
        int width = def.Resizable ? Math.Clamp(6, def.MinSize, def.MaxSize) : def.Width;
        int height = def.Resizable ? Math.Clamp(6, def.MinSize, def.MaxSize) : def.Height;
        WorldGrid grid = simulation.Grid;
        if (simulation.Buildings.CheckPlacement(def, x, y, width, height) != PlacementResult.Ok
            || !grid.InBounds(x - 1, y - 1)
            || !grid.InBounds(x + width, y + height)
            || !simulation.Navigation.Reachable(reachableFrom, grid.Index(x - 1, y - 1)))
        {
            return -1;
        }

        for (int cy = y - 1; cy <= y + height; cy++)
        {
            for (int cx = x - 1; cx <= x + width; cx++)
            {
                int cell = grid.Index(cx, cy);
                if (simulation.Buildings.BuildingAt(cell) >= 0
                    || (simulation.Navigation.CostAt(cell) == NavMap.Blocked && grid.Feature[cell] == 0))
                {
                    return -1; // the border touches another building or water
                }
            }
        }

        for (int cy = y - 1; cy <= y + height; cy++)
        {
            for (int cx = x - 1; cx <= x + width; cx++)
            {
                grid.ClearFeature(cx, cy);
            }
        }

        return simulation.Buildings.Add(def, x, y, width, height).Slot;
    }

    private static bool IsClear(Simulation simulation, int x, int y, int width, int height)
    {
        for (int cy = y; cy < y + height; cy++)
        {
            for (int cx = x; cx < x + width; cx++)
            {
                if (simulation.Grid.Feature[simulation.Grid.Index(cx, cy)] != 0)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool TooClose(Simulation simulation, int x, int y, int distance)
    {
        BuildingStore buildings = simulation.Buildings;
        for (int slot = 0; slot < buildings.Slots.HighWater; slot++)
        {
            if (buildings.Slots.IsAlive(slot))
            {
                (int bx, int by, _, _) = buildings.RectOf(slot);
                if (Math.Max(Math.Abs(bx - x), Math.Abs(by - y)) < distance)
                {
                    return true;
                }
            }
        }

        return false;
    }
}

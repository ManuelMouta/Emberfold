using Banished2.Sim.Buildings;
using Banished2.Sim.Data;
using Banished2.Sim.Villagers;
using Banished2.Sim.World;

namespace Banished2.Sim;

/// <summary>
/// A fixed opening that plays by itself, for tests and benchmarks: the
/// reference for "a sensible player survives the first winter". It only
/// reads the simulation and acts through <see cref="Simulation.Commands"/>,
/// exactly like the interface.
/// </summary>
/// <remarks>
/// The plan: mark stone around the start and lay a stockpile; build
/// one house per family; once the houses stand, a wood cutter and a
/// gatherer's hut (placed where the bushes are), with two gatherers, then a
/// barn; once the barn stands, a 56-cell field on the most fertile ground and
/// a hunting cabin by the closest herd (if one is within 55 cells), with one hunter. Whenever wood or stone runs short it marks more of the closest.
/// Every player does what the help and the warnings ask (task 18.4): a blacksmith with ore
/// marked for it, a field for every seven villagers, and worn-out fields left fallow.
/// The expert watches the food too (task 16.1): no new homes when food runs low, more fields.
/// The average player (<see cref="BotSkill.Average"/>) does only the basics.
/// As the village grows (task 15.1): a forester's lodge once the closest wood is far
/// (its trees are left to its foresters), no new optional buildings while firewood is
/// short, and the trades that can wait stopped while it is very short.
/// </remarks>
public sealed class ReferenceBot
{
    private readonly BotSkill _skill;

    /// <param name="skill">
    /// How well it plays (task 16.1): the yardstick for the difficulty levels.
    /// The expert is the plan described above; the others are what a less careful
    /// player does.
    /// </param>
    public ReferenceBot(BotSkill skill = BotSkill.Expert) => _skill = skill;

    private const int GatherRadius = 40;
    private const int StockpileSize = 6;
    private const int Gatherers = 2;
    private const int Hunters = 1;
    private const int MaxHuntDistance = 55; // no hunting cabin when every herd is further away
    private const int FieldWidth = 8;
    private const int FieldHeight = 7;
    private const int MaterialsCheckTicks = 100;
    private const int WantedLogs = 120;
    private const int OpenTasksLow = 40;
    private const int LowFirewood = 150;
    private const int HighFirewood = 600;
    private const int FirewoodPerPerson = 15;
    private const int SecondWoodCutterFromPeople = 45;
    private const int PeoplePerExtraWoodCutter = 35;
    private const int LogsKeptHome = 150;
    private const int WellCover = 16;
    private const int StoneKeptForHouses = 60;
    private const int FirewoodPerPersonForNomads = 4;
    private const int SpareHousesForNomads = 3;
    private const int ForestPatch = 5;
    private const int GrowCheckTicks = 1500;
    private const int MaxHouses = 14;
    private const int MaxHousesWithNomads = 24;
    private const int PeoplePerField = 7;
    private const int ToolsKept = 8;
    private const int IronToSpare = 80; // with this much iron a tool is put by for everyone, otherwise for one in five
    private const int FieldReach = 30; // cells from the village searched for field ground
    private const int FieldReachStep = 20;
    private const int FieldReachMax = 90;
    private const int PeoplePerExtraGatherer = 12;

    // Phase 8: food variety, once the village has grown a little.
    private const int DockFromPeople = 12;
    private const int OrchardFromPeople = 16;
    private const int PastureFromPeople = 20;
    private const int QuarryFromPeople = 24;
    private const int MineFromPeople = 28;
    private const int TailorFromPeople = 28;
    private const int IronRadius = 60;
    private const int IronRadiusMax = 140; // most of a 256 map: ore is finite and tools must keep coming
    private const int LowIron = 40; // a blacksmith takes 32
    private const int LowStone = 100;
    private const int MaxBarns = 4;
    private const int CemeteryFromPeople = 14;
    private const int WellFromPeople = 16;
    private const int HerbalistFromPeople = 18;
    private const int TavernFromPeople = 26;
    private const int ChapelFromPeople = 30;
    private const int HospitalFromPeople = 34;
    private const int MarketFromPeople = 28;
    private const int SchoolFromPeople = 20;
    private const int TownHallFromPeople = 26;
    private const int FoodPerPersonForNomads = 150;
    private const int TradingPostFromPeople = 22;
    private const int PostSearchRadius = 70;
    private const int StoneHouseStone = 80; // stone in store before a house is built of stone
    private const int DockReach = 45;
    private const int ForesterFromPeople = 12;
    private const int PeoplePerForester = 40;
    private const int MaxForesters = 3;
    private const int FoodPerPersonToGrow = 100; // food put by per person before a new home
    private const int FoodPerPersonLow = 200; // below it, more fields than the village's size calls for
    private const int ExtraFieldsWhenShort = 2;
    private const int ForestFarAway = 30; // cells from the village to the closest tree not a forester's
    private const int FirewoodPerPersonToBuild = 6; // a winter's firewood and some to spare, before new buildings
    private const int FirewoodPerPersonCritical = 3; // below it, trades that can wait stop

    private readonly List<(int Slot, int Generation)> _houses = [];
    private int _stage;
    private bool _ironMarked;
    private int _ironRadius = IronRadius;
    private long _ironClaimed = -1;
    private long _ironMarkedAt;
    private long _housesForNomads = -1;
    private bool _sawFire;
    private bool _postSearched;
    private int _hut = -1;
    private bool _woodShort;
    private bool _woodCritical;

    /// <summary>Call before every tick; issues the next commands of the plan when their time comes.</summary>
    public void Update(Simulation simulation)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        if (_stage > 0 && simulation.Clock.Tick % MaterialsCheckTicks == 0)
        {
            KeepMaterialsComing(simulation);
        }

        if (_stage >= 2 && simulation.Clock.Tick % GrowCheckTicks == 0)
        {
            GrowWithTheVillage(simulation);
        }

        switch (_stage)
        {
            case 0:
                Start(simulation);
                _stage = 1;
                break;

            case 1:
                CollectHouses(simulation);
                if (_houses.Count > 0 && _houses.TrueForAll(h => simulation.Buildings.Slots.IsAlive(new Entities.EntityId(h.Slot, h.Generation)) && simulation.Buildings.IsComplete(h.Slot)))
                {
                    Expand(simulation);
                    _stage = 2;
                }

                break;

            case 2:
                FindHut(simulation);
                if (_hut >= 0 && simulation.Buildings.Slots.IsAlive(_hut) && simulation.Buildings.IsComplete(_hut) && simulation.Buildings.DefOf(_hut).Id == "gatherers_hut")
                {
                    simulation.Commands.Enqueue(new SetWorkersCommand(_hut, simulation.Buildings.Slots.IdOf(_hut).Generation, Gatherers));
                    Place(simulation, "storage_barn", 0, 0, 4, 20, []);
                    _stage = 3;
                }

                break;

            case 3:
                if (Find(simulation, "storage_barn") is int barn && simulation.Buildings.IsComplete(barn))
                {
                    PlaceFieldAndCabin(simulation);
                    _stage = 4;
                }

                break;

            case 4:
                if (Find(simulation, "hunting_cabin") is int cabin && simulation.Buildings.IsComplete(cabin))
                {
                    simulation.Commands.Enqueue(new SetWorkersCommand(cabin, simulation.Buildings.Slots.IdOf(cabin).Generation, Hunters));
                    _stage = 5;
                }

                break;
        }
    }

    /// <summary>
    /// As the village grows (births, couples): always one house standing empty
    /// for the next couple, a field per 10 villagers, and more gatherers.
    /// </summary>
    private void GrowWithTheVillage(Simulation simulation)
    {
        int people = simulation.Villagers.Store.Slots.Count;
        BuildingStore buildings = simulation.Buildings;

        // Short of firewood for the next winter: logs are kept for the wood cutter,
        // so no new building that is not needed to live (see AddVariety, PlaceOnce).
        // Very short: the trades that can wait stop too, and their people labour.
        // Each lasts until there is a fifth more, so it does not flicker.
        int firewood = buildings.TotalStock(simulation.Data.Resource("firewood").Index);
        bool foresight = _skill == BotSkill.Expert; // the others do not watch the firewood until it is gone
        _woodShort = foresight && firewood < Math.Max(LowFirewood, people * FirewoodPerPersonToBuild * (_woodShort ? 6 : 5) / 5);
        _woodCritical = foresight && firewood < Math.Max(LowFirewood, people * FirewoodPerPersonCritical * (_woodCritical ? 6 : 5) / 5);

        // Food put by per person (the expert only): below a level no new home, since an
        // empty house is what lets a new family form, and more fields than the size calls for.
        int foodPerPerson = foresight ? FoodStock(simulation) / Math.Max(1, people) : int.MaxValue;
        int emptyHouses = 0;
        int houseSites = 0;
        for (int slot = 0; slot < buildings.Slots.HighWater; slot++)
        {
            if (buildings.Slots.IsAlive(slot) && buildings.DefOf(slot).IsHouse)
            {
                emptyHouses += buildings.IsComplete(slot) && simulation.Villagers.ResidentsOf(slot) == 0 ? 1 : 0;
                houseSites += buildings.IsComplete(slot) ? 0 : 1;
            }
        }

        // Phase 12: with a town hall, homes kept ready for nomads too.
        bool townHall = Count(simulation, b => b.IsTownHall, finishedOnly: true) > 0;
        if (emptyHouses + houseSites < (townHall ? SpareHousesForNomads : 1) && houseSites == 0
            && (_stage < 4 || foodPerPerson >= FoodPerPersonToGrow)
            && Count(simulation, b => b.IsHouse, finishedOnly: false) < (townHall ? MaxHousesWithNomads : MaxHouses))
        {
            // Phase 9: of stone once there is a quarry and stone and iron to spare.
            bool stone = Count(simulation, b => b.Id == "quarry", finishedOnly: true) > 0
                && buildings.TotalStock(simulation.Data.Resource("stone").Index) >= StoneHouseStone
                && buildings.TotalStock(simulation.Data.Resource("iron").Index) >= simulation.Data.Building("stone_house").Cost.Items.GetValueOrDefault("iron");
            stone &= IronFree(simulation);
            if (Place(simulation, stone ? "stone_house" : "wooden_house", 0, 0, 4, 30, []) && stone)
            {
                _ironClaimed = simulation.Clock.Tick;
            }
        }

        // After the first fire, like a player: wells near everything that can catch fire.
        _sawFire |= simulation.Fire.Count > 0;
        if (_sawFire && _stage >= 2 && _skill == BotSkill.Expert)
        {
            PlaceWells(simulation);
        }

        // Only the fields in use count: those resting feed nobody this year.
        int resting = _stage >= 4 ? RestWornFields(simulation) : 0;
        if (_stage >= 4
            && Count(simulation, b => b.IsField, finishedOnly: false) - resting
                < 1 + (people / PeoplePerField) + (foodPerPerson < FoodPerPersonLow ? ExtraFieldsWhenShort : 0)
            && Count(simulation, b => b.IsField, finishedOnly: false) == Count(simulation, b => b.IsField, finishedOnly: true))
        {
            // Further out once the land near the village is taken.
            for (int reach = FieldReach; !PlaceField(simulation, reach, []) && reach < FieldReachMax; reach += FieldReachStep)
            {
            }
        }

        if (_hut >= 0 && buildings.Slots.IsAlive(_hut) && buildings.IsComplete(_hut) && buildings.DefOf(_hut).Id == "gatherers_hut")
        {
            int gatherers = Math.Min(buildings.MaxWorkers(_hut), Gatherers + (people / PeoplePerExtraGatherer));
            if (buildings.WorkerLimit(_hut) != gatherers)
            {
                simulation.Commands.Enqueue(new SetWorkersCommand(_hut, buildings.Slots.IdOf(_hut).Generation, gatherers));
            }
        }

        if (_stage >= 4 && _skill == BotSkill.Expert) // the barn is up (a hunting cabin may never come: no herd within reach)
        {
            AddVariety(simulation, people);
            TradeWithMerchants(simulation, people);
        }
        else if (_stage >= 4)
        {
            // The basics: a smithy, and another wood cutter as the village grows.
            PlaceOnce(simulation, "blacksmith", Affords(simulation, "blacksmith"), 0, 0, 5, 40);
            int cutters = Count(simulation, b => b.Id == "wood_cutter", finishedOnly: false);
            if (people >= SecondWoodCutterFromPeople + ((cutters - 1) * PeoplePerExtraWoodCutter)
                && cutters == Count(simulation, b => b.Id == "wood_cutter", finishedOnly: true))
            {
                Place(simulation, "wood_cutter", 0, 0, 6, 30, []);
            }
        }

        // Another barn when the barns are nearly full (food would otherwise leave
        // no room for tools and the tailor's coats).
        if (_stage >= 4 && Count(simulation, b => b.Id == "storage_barn", finishedOnly: false) == Count(simulation, b => b.Id == "storage_barn", finishedOnly: true)
            && Count(simulation, b => b.Id == "storage_barn", finishedOnly: false) < MaxBarns && BarnsNearlyFull(simulation))
        {
            Place(simulation, "storage_barn", 0, 0, 4, 30, []);
        }

        // Phase 9: iron ore around the village is gathered too, for the tailor and stone houses.
        // When iron runs low and the marked ore is gone, the next ring out is marked.
        bool lowIron = buildings.TotalStock(simulation.Data.Resource("iron").Index) < LowIron
            && simulation.Clock.Tick - _ironMarkedAt > (long)simulation.Clock.TicksPerYear / 2;
        if (_stage >= 4 && (!_ironMarked || (lowIron && _ironRadius < IronRadiusMax)))
        {
            _ironMarkedAt = simulation.Clock.Tick;
            _ironRadius = _ironMarked ? _ironRadius + 20 : _ironRadius;
            int center = simulation.SettlementCell;
            int cx = center % simulation.Grid.Width;
            int cy = center / simulation.Grid.Width;
            simulation.Commands.Enqueue(new MarkGatherCommand(cx - _ironRadius, cy - _ironRadius, cx + _ironRadius, cy + _ironRadius, GatherFilter.Iron));
            _ironMarked = true;
        }
    }

    private static int Tools(Simulation simulation) =>
        simulation.Buildings.TotalStock(simulation.Data.Resource("tool").Index)
        + simulation.Buildings.TotalStock(simulation.Data.Resource("steel_tool").Index);

    /// <summary>
    /// Once a year, when the soil warning comes: worn-out fields rest from next
    /// spring and recovered ones go back to work. Returns how many rest.
    /// </summary>
    private static int RestWornFields(Simulation simulation)
    {
        BuildingStore buildings = simulation.Buildings;
        FarmingConfig farming = simulation.Data.Config.Farming;
        bool decide = simulation.Clock.Month == farming.SoilWarningMonth;
        int resting = 0;
        for (int field = 0; field < buildings.Slots.HighWater; field++)
        {
            if (!buildings.Slots.IsAlive(field) || !buildings.IsComplete(field) || !buildings.DefOf(field).IsField)
            {
                continue;
            }

            bool fallow = buildings.IsFallow(field);
            if (decide)
            {
                int fertility = Farming.FarmingSystem.AverageFertility(buildings, simulation.Grid, field);
                bool wanted = fertility < (fallow ? farming.RestedFertility : farming.TiredFertility);
                if (wanted != fallow)
                {
                    simulation.Commands.Enqueue(new SetFallowCommand(field, buildings.Slots.IdOf(field).Generation, wanted));
                    fallow = wanted;
                }
            }

            resting += fallow ? 1 : 0;
        }

        return resting;
    }

    private static int FoodStock(Simulation simulation)
    {
        BuildingStore buildings = simulation.Buildings;
        int food = 0;
        for (int b = 0; b < buildings.Slots.HighWater; b++)
        {
            food += buildings.Slots.IsAlive(b) ? buildings.AmountOfCategory(b, ResourceCategory.Food) : 0;
        }

        return food;
    }

    /// <summary>True when every finished barn has less than a tenth of its room free.</summary>
    private static bool BarnsNearlyFull(Simulation simulation)
    {
        BuildingStore buildings = simulation.Buildings;
        bool any = false;
        for (int slot = 0; slot < buildings.Slots.HighWater; slot++)
        {
            if (buildings.Slots.IsAlive(slot) && buildings.IsComplete(slot) && buildings.DefOf(slot).Id == "storage_barn")
            {
                if (buildings.FreeWeight(slot) * 10 >= buildings.Capacity(slot))
                {
                    return false;
                }

                any = true;
            }
        }

        return any;
    }

    /// <summary>
    /// Phase 8: a different crop on each field (of those the village has seeds
    /// for), then a fishing dock, an orchard and a pasture as the village grows,
    /// each with few workers so the labourers are not drained.
    /// </summary>
    private void AddVariety(Simulation simulation, int people)
    {
        BuildingStore buildings = simulation.Buildings;
        Farming.SeedBank seeds = simulation.Seeds;
        int fieldNumber = 0;
        for (int slot = 0; slot < buildings.Slots.HighWater; slot++)
        {
            if (!buildings.Slots.IsAlive(slot) || !buildings.IsComplete(slot))
            {
                continue;
            }

            BuildingDef def = buildings.DefOf(slot);
            int generation = buildings.Slots.IdOf(slot).Generation;
            int wanted = -1;
            if (def.IsField)
            {
                wanted = NthKnown(simulation.Data.Config.Farming.Crops.Length, seeds.Knows, fieldNumber++);
            }
            else if (def.IsOrchard)
            {
                wanted = NthKnown(simulation.Data.Config.Orchard.Trees.Length, seeds.KnowsTree, 0);
            }
            else if (def.IsPasture)
            {
                wanted = NthKnown(simulation.Data.Config.Livestock.Animals.Length, seeds.KnowsAnimal, 0);
            }

            if (wanted >= 0 && buildings.NextCropOf(slot) != wanted)
            {
                simulation.Commands.Enqueue(new ChooseCropCommand(slot, generation, wanted));
            }

            int staff = def.Id switch
            {
                "fishing_dock" => 2,
                "forester_lodge" => 2,
                // Very short of firewood, like a player: the trades that can wait stop, and
                // their people go back to labouring (felling the marked trees, carrying).
                "tailor" or "tavern" or "chapel" or "trading_post" or "school" => _woodCritical ? 0 : 1,
                "orchard" or "pasture" or "herbalist" or "hospital" => 1,
                "market" => _woodCritical ? 0 : 2,
                "quarry" => _woodCritical ? 0 : simulation.Buildings.TotalStock(simulation.Data.Resource("stone").Index) < LowStone ? 4 : 2,
                "mine" => _woodCritical ? 0 : 2,

                // Enough firewood put by: logs go to building instead.
                // Enough tools put by: the smith's logs and iron are wanted elsewhere.
                "blacksmith" => Tools(simulation) > Math.Max(ToolsKept, buildings.TotalStock(simulation.Data.Resource("iron").Index) >= IronToSpare ? people : people / 5) ? 0 : 1,
                "wood_cutter" => simulation.Buildings.TotalStock(simulation.Data.Resource("firewood").Index) > Math.Max(HighFirewood, people * FirewoodPerPerson) ? 0 : buildings.MaxWorkers(slot),
                _ => -1,
            };
            if (staff >= 0 && buildings.WorkerLimit(slot) != Math.Min(staff, buildings.MaxWorkers(slot)))
            {
                simulation.Commands.Enqueue(new SetWorkersCommand(slot, generation, staff));
            }
        }

        // Every adult ends up in a workplace, so few labourers are left to fell trees,
        // and the forest by the village is cut back year by year: once the closest
        // wood is far, a forester's lodge in the thickest wood near the village (and
        // another as it grows) keeps logs coming.
        int lodges = Count(simulation, b => b.Forestry is not null, finishedOnly: false);
        if (people >= ForesterFromPeople && lodges < Math.Min(MaxForesters, 1 + (people / PeoplePerForester))
            && lodges == Count(simulation, b => b.Forestry is not null, finishedOnly: true)
            && ClosestTreeOutsideForestry(simulation) > ForestFarAway)
        {
            BuildingDef lodge = simulation.Data.Building("forester_lodge");
            (int x, int y) = RichestSpot(simulation, lodge, [], Features.IsTree);
            if (x >= 0)
            {
                simulation.Commands.Enqueue(new PlaceBuildingCommand(lodge.Id, x, y, lodge.Width, lodge.Height));
            }
        }

        if (!_woodShort && people >= DockFromPeople && Count(simulation, b => b.Fishing is not null, finishedOnly: false) == 0)
        {
            PlaceDock(simulation);
        }

        if (!_woodShort && people >= OrchardFromPeople && seeds.TreeCount > 0 && Count(simulation, b => b.IsOrchard, finishedOnly: false) == 0)
        {
            Place(simulation, "orchard", 9, 8, 8, 30, []);
        }

        if (!_woodShort && people >= PastureFromPeople && seeds.AnimalCount > 0 && Count(simulation, b => b.IsPasture, finishedOnly: false) == 0)
        {
            Place(simulation, "pasture", 10, 10, 8, 30, []);
        }

        // Phase 9: a quarry, a mine where a mountain is near, and a tailor once there is leather or wool.
        if (!_woodShort && people >= QuarryFromPeople && Count(simulation, b => b.Id == "quarry", finishedOnly: false) == 0)
        {
            Place(simulation, "quarry", 0, 0, 10, 40, []);
        }

        if (!_woodShort && people >= MineFromPeople && Count(simulation, b => b.Id == "mine", finishedOnly: false) == 0)
        {
            Place(simulation, "mine", 0, 0, 8, 50, []);
        }

        // Task 18.4: tools wear out and everyone then works at half speed, so the
        // smithy comes before the other buildings that need iron.
        PlaceOnce(simulation, "blacksmith", Affords(simulation, "blacksmith"), 0, 0, 5, 40);

        int cloth = buildings.TotalStock(simulation.Data.Resource("leather").Index) + buildings.TotalStock(simulation.Data.Resource("wool").Index);
        // Placed as soon as its iron is in (stone follows): coats are wanted before winter.
        PlaceOnce(simulation, "tailor", people >= TailorFromPeople && cloth >= 4
            && buildings.TotalStock(simulation.Data.Resource("iron").Index) >= simulation.Data.Building("tailor").Cost.Items.GetValueOrDefault("iron"), 0, 0, 4, 30);

        // Phase 10: a cemetery and a herbalist, then (the stone and iron go to
        // the first stone house before them) a well, a tavern, a chapel and a hospital.
        bool stoneHouse = Count(simulation, b => b.Id == "stone_house", finishedOnly: false) > 0;
        PlaceOnce(simulation, "cemetery", people >= CemeteryFromPeople, 7, 7, 10, 35);
        PlaceOnce(simulation, "herbalist", people >= HerbalistFromPeople, 0, 0, 8, 40);
        // Task 21.6: a well and a tavern before the village comes to expect them, stone house or not.
        PlaceOnce(simulation, "well", (stoneHouse || DemandSoon(simulation, "well")) && people >= WellFromPeople, 0, 0, 3, 20);
        // Buildings that need iron, one at a time (see IronFree), in this order of priority
        // (Phases 10 to 12): market, tavern, school, chapel, town hall, hospital.
        PlaceOnce(simulation, "market", stoneHouse && people >= MarketFromPeople && Affords(simulation, "market"), 0, 0, 6, 30);
        PlaceOnce(simulation, "tavern", (stoneHouse || DemandSoon(simulation, "ale")) && people >= TavernFromPeople && Affords(simulation, "tavern"), 0, 0, 4, 30);
        PlaceOnce(simulation, "school", stoneHouse && people >= SchoolFromPeople && Affords(simulation, "school"), 0, 0, 4, 30);
        PlaceOnce(simulation, "chapel", stoneHouse && people >= ChapelFromPeople && Affords(simulation, "chapel"), 0, 0, 4, 30);
        PlaceOnce(simulation, "town_hall", stoneHouse && people >= TownHallFromPeople && Affords(simulation, "town_hall"), 0, 0, 4, 30);
        PlaceOnce(simulation, "hospital", stoneHouse && people >= HospitalFromPeople && Affords(simulation, "hospital"), 0, 0, 6, 35);

        // A bigger village (nomads taken in) burns more: another wood cutter every 35 people from 45.
        int cutters = Count(simulation, b => b.Id == "wood_cutter", finishedOnly: false);
        if (people >= SecondWoodCutterFromPeople + ((cutters - 1) * PeoplePerExtraWoodCutter)
            && cutters == Count(simulation, b => b.Id == "wood_cutter", finishedOnly: true))
        {
            Place(simulation, "wood_cutter", 0, 0, 6, 30, []);
        }

        // Nomads (task 12.3): taken in when there is food for everyone and a home for
        // each family; while they wait (a month), wooden houses are put up for them.
        if (simulation.Nomads.Waiting > 0)
        {
            int food = 0;
            int emptyHouses = 0;
            int houseSites = 0;
            for (int b = 0; b < buildings.Slots.HighWater; b++)
            {
                if (!buildings.Slots.IsAlive(b))
                {
                    continue;
                }

                food += buildings.AmountOfCategory(b, ResourceCategory.Food);
                if (buildings.DefOf(b).IsHouse && !buildings.DefOf(b).IsBoardingHouse)
                {
                    emptyHouses += buildings.IsComplete(b) && simulation.Villagers.ResidentsOf(b) == 0 ? 1 : 0;
                    houseSites += buildings.IsComplete(b) ? 0 : 1;
                }
            }

            int families = (simulation.Nomads.Waiting + 2) / 3;
            int everyone = people + simulation.Nomads.Waiting;
            if (food < everyone * FoodPerPersonForNomads
                || buildings.TotalStock(simulation.Data.Resource("firewood").Index) < everyone * FirewoodPerPersonForNomads)
            {
                simulation.Commands.Enqueue(new Villagers.RefuseNomadsCommand());
            }
            else if (emptyHouses >= families)
            {
                simulation.Commands.Enqueue(new Villagers.AcceptNomadsCommand());
            }
            else if (emptyHouses + houseSites < families && _housesForNomads != simulation.Clock.Tick)
            {
                _housesForNomads = simulation.Clock.Tick + 1; // one site a check: the last one shows next tick
                Place(simulation, "wooden_house", 0, 0, 4, 30, []);
            }
        }
    }

    /// <summary>
    /// Phase 11 trade: a trading post on a big river (searched once), leather,
    /// wool, firewood and logs kept there to pay with, an order for the seeds of a crop the
    /// village lacks, and, when a merchant calls, seeds, saplings or animals
    /// (for pastures with room) bought with what is there.
    /// </summary>
    private void TradeWithMerchants(Simulation simulation, int people)
    {
        // Iron and stone go to the first stone house first.
        bool stoneHouse = Count(simulation, b => b.Id == "stone_house", finishedOnly: false) > 0;
        if (!_woodCritical && !_postSearched && stoneHouse && simulation.Unlocks.IsOpen(simulation.Data.Building("trading_post").Index) && people >= TradingPostFromPeople && Affords(simulation, "trading_post")
            && Count(simulation, b => b.IsTradingPost, finishedOnly: false) == 0 && IronFree(simulation))
        {
            _postSearched = true;
            if (Place(simulation, "trading_post", 0, 0, 6, PostSearchRadius, []))
            {
                _ironClaimed = simulation.Clock.Tick;
            }
        }

        BuildingStore buildings = simulation.Buildings;
        Trade.TradeSystem trade = simulation.Trade;
        for (int post = 0; post < buildings.Slots.HighWater; post++)
        {
            if (!buildings.Slots.IsAlive(post) || !buildings.IsComplete(post) || !buildings.DefOf(post).IsTradingPost)
            {
                continue;
            }

            int generation = buildings.Slots.IdOf(post).Generation;
            // Enough to pay for seeds ordered (2500 + 25% = 3125) with leather or wool alone, or with wood;
            // wood only while the village has it to spare (it heats and builds the village first).
            bool spareWood = buildings.TotalStock(simulation.Data.Resource("firewood").Index) >= Math.Max(HighFirewood, people * FirewoodPerPerson)
                && buildings.TotalStock(simulation.Data.Resource("log").Index) >= LogsKeptHome;
            foreach ((string id, int amount) in (ReadOnlySpan<(string, int)>)[("leather", 400), ("wool", 400), ("firewood", spareWood ? 400 : 0), ("log", spareWood ? 1000 : 0)])
            {
                int resource = simulation.Data.Resource(id).Index;
                if (trade.TargetOf(post, resource) != amount)
                {
                    simulation.Commands.Enqueue(new SetTradeTargetCommand(post, generation, resource, amount));
                }
            }

            int unknownCrop = -1;
            for (int crop = 0; crop < simulation.Data.Config.Farming.Crops.Length && unknownCrop < 0; crop++)
            {
                unknownCrop = simulation.Seeds.Knows(crop) ? -1 : crop;
            }

            if (unknownCrop >= 0 && trade.OrderAt(post).Kind == Trade.OfferKind.None && trade.MerchantAt(post) < 0)
            {
                simulation.Commands.Enqueue(new PlaceOrderCommand(post, generation, Trade.OfferKind.Seeds, unknownCrop, 1));
            }

            // A village with no animals makes room for some it may buy.
            if (simulation.Seeds.AnimalCount == 0 && Count(simulation, b => b.IsPasture, finishedOnly: false) == 0)
            {
                Place(simulation, "pasture", 10, 10, 8, 30, []);
            }

            if (trade.MerchantAt(post) >= 0)
            {
                BuyFrom(simulation, post, generation);
            }
        }
    }

    /// <summary>Buys one wanted line (seeds or saplings the village lacks, or animals with pasture room), paying with the post's goods.</summary>
    private static void BuyFrom(Simulation simulation, int post, int generation)
    {
        Trade.TradeSystem trade = simulation.Trade;
        for (int line = 0; line < Trade.TradeSystem.MaxOffers; line++)
        {
            Trade.OfferKind kind = trade.OfferKindOf(post, line);
            int index = trade.OfferIndex(post, line);
            int amount = kind switch
            {
                Trade.OfferKind.Seeds when !simulation.Seeds.Knows(index) => 1,
                Trade.OfferKind.Saplings when !simulation.Seeds.KnowsTree(index) => 1,
                Trade.OfferKind.Animals => Math.Min(2, Math.Min(trade.OfferAmount(post, line), TradeCommands.PastureRoom(simulation, index))),
                _ => 0,
            };
            if (amount <= 0 || trade.OfferAmount(post, line) < amount)
            {
                continue;
            }

            // Pay with what the merchant takes, until the value is covered.
            long needed = (long)amount * trade.UnitValue(kind, index, trade.OfferIsOrder(post, line));
            var give = new List<int>();
            var giveAmounts = new List<int>();
            for (int r = 0; r < simulation.Data.Resources.Count && needed > 0; r++)
            {
                int have = simulation.Buildings.AmountOf(post, r);
                int value = simulation.Data.Resources[r].TradeValue;
                if (have <= 0 || !trade.Buys(post, r))
                {
                    continue;
                }

                int units = (int)Math.Min(have, (needed + value - 1) / value);
                give.Add(r);
                giveAmounts.Add(units);
                needed -= (long)units * value;
            }

            if (needed <= 0 && TradeCommands.Check(simulation, post, generation, [.. give], [.. giveAmounts], [line], [amount]) is null)
            {
                simulation.Commands.Enqueue(new TradeCommand(post, generation, [.. give], [.. giveAmounts], [line], [amount]));
                return;
            }
        }
    }

    /// <summary>Places a building of this kind when the condition holds and there is none yet (built or being built).</summary>
    private void PlaceOnce(Simulation simulation, string id, bool when, int width, int height, int minRadius, int maxRadius)
    {
        if (!when || _woodCritical || Count(simulation, b => b.Id == id, finishedOnly: false) > 0)
        {
            return;
        }

        bool iron = NeedsIron(simulation.Data.Building(id));
        if (iron && !IronFree(simulation))
        {
            return;
        }

        if (Place(simulation, id, width, height, minRadius, maxRadius, []) && iron)
        {
            _ironClaimed = simulation.Clock.Tick;
        }
    }

    /// <summary>
    /// After a fire (Phase 13): a well within reach of every building
    /// that can catch fire, so there is water to fight it. One site at a time.
    /// </summary>
    private static void PlaceWells(Simulation simulation)
    {
        BuildingStore buildings = simulation.Buildings;
        if (buildings.TotalStock(simulation.Data.Resource("stone").Index) < simulation.Data.Building("well").Cost.Items.GetValueOrDefault("stone") + StoneKeptForHouses)
        {
            return;
        }

        int wellSites = 0;
        for (int b = 0; b < buildings.Slots.HighWater; b++)
        {
            wellSites += buildings.Slots.IsAlive(b) && buildings.DefOf(b).WaterSource && !buildings.IsComplete(b) ? 1 : 0;
        }

        if (wellSites > 0)
        {
            return;
        }

        for (int b = 0; b < buildings.Slots.HighWater; b++)
        {
            if (!buildings.Slots.IsAlive(b) || buildings.DefOf(b).FireChance == 0)
            {
                continue;
            }

            (int x, int y, int width, int height) = buildings.RectOf(b);
            int cx = x + (width / 2);
            int cy = y + (height / 2);
            bool covered = false;
            for (int w = 0; w < buildings.Slots.HighWater && !covered; w++)
            {
                if (buildings.Slots.IsAlive(w) && buildings.DefOf(w).WaterSource)
                {
                    (int wx, int wy, _, _) = buildings.RectOf(w);
                    covered = Math.Max(Math.Abs(wx - cx), Math.Abs(wy - cy)) <= WellCover;
                }
            }

            if (!covered)
            {
                PlaceAround(simulation, "well", cx, cy, 0, 0, 3, 8, []);
                return;
            }
        }
    }

    private static bool NeedsIron(BuildingDef def) => def.Cost.Items.GetValueOrDefault("iron") > 0;

    /// <summary>
    /// Iron is scarce: no new building that needs it while another such
    /// building is still a site (or was placed this check). The order of the
    /// calls sets the priority, and every site placed gets finished.
    /// </summary>
    private bool IronFree(Simulation simulation)
    {
        if (_ironClaimed == simulation.Clock.Tick)
        {
            return false;
        }

        BuildingStore buildings = simulation.Buildings;
        for (int b = 0; b < buildings.Slots.HighWater; b++)
        {
            if (buildings.Slots.IsAlive(b) && !buildings.IsComplete(b) && NeedsIron(buildings.DefOf(b)))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Whether the village has the iron and stone a building costs.</summary>
    /// <summary>The village is a few people short of expecting this (task 21.6), or already does.</summary>
    private static bool DemandSoon(Simulation simulation, string id)
    {
        Villagers.VillagerSystem villagers = simulation.Villagers;
        for (int d = 0; d < villagers.DemandCount; d++)
        {
            if (villagers.Demand(d).Id == id)
            {
                return villagers.Store.Slots.Count + DemandLookahead >= villagers.DemandFrom(d);
            }
        }

        return false;
    }

    private const int DemandLookahead = 6;

    private static bool Affords(Simulation simulation, string id)
    {
        BuildingDef def = simulation.Data.Building(id);
        BuildingStore buildings = simulation.Buildings;
        foreach (string material in (ReadOnlySpan<string>)["iron", "stone"])
        {
            if (buildings.TotalStock(simulation.Data.Resource(material).Index) < def.Cost.Items.GetValueOrDefault(material))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The <paramref name="n"/>-th known kind (wrapping round), or -1 when none is known.</summary>
    private static int NthKnown(int kinds, Func<int, bool> known, int n)
    {
        int count = 0;
        for (int kind = 0; kind < kinds; kind++)
        {
            count += known(kind) ? 1 : 0;
        }

        if (count == 0)
        {
            return -1;
        }

        int pick = n % count;
        for (int kind = 0; kind < kinds; kind++)
        {
            if (known(kind) && pick-- == 0)
            {
                return kind;
            }
        }

        return -1;
    }

    /// <summary>A fishing dock on the closest reachable shore with water along a whole side.</summary>
    private static void PlaceDock(Simulation simulation)
    {
        BuildingDef dock = simulation.Data.Building("fishing_dock");
        WorldGrid grid = simulation.Grid;
        int center = simulation.SettlementCell;
        int cx = center % grid.Width;
        int cy = center / grid.Width;
        for (int r = 4; r <= DockReach; r++)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r)
                    {
                        continue;
                    }

                    foreach ((int w, int h) in (ReadOnlySpan<(int, int)>)[(dock.Width, dock.Height), (dock.Height, dock.Width)])
                    {
                        int x = cx + dx;
                        int y = cy + dy;
                        if (simulation.Buildings.CheckPlacement(dock, x, y, w, h) == PlacementResult.Ok
                            && simulation.Buildings.WaterAlongside(x, y, w, h) >= Math.Max(w, h)
                            && simulation.Navigation.Reachable(center, grid.Index(x, y)))
                        {
                            simulation.Commands.Enqueue(new PlaceBuildingCommand("fishing_dock", x, y, w, h));
                            return;
                        }
                    }
                }
            }
        }
    }

    private static int Count(Simulation simulation, Func<BuildingDef, bool> kind, bool finishedOnly)
    {
        int count = 0;
        for (int slot = 0; slot < simulation.Buildings.Slots.HighWater; slot++)
        {
            count += simulation.Buildings.Slots.IsAlive(slot) && kind(simulation.Buildings.DefOf(slot))
                && (!finishedOnly || simulation.Buildings.IsComplete(slot)) ? 1 : 0;
        }

        return count;
    }

    private static int? Find(Simulation simulation, string id)
    {
        for (int slot = 0; slot < simulation.Buildings.Slots.HighWater; slot++)
        {
            if (simulation.Buildings.Slots.IsAlive(slot) && simulation.Buildings.DefOf(slot).Id == id)
            {
                return slot;
            }
        }

        return null;
    }

    /// <summary>A hunting cabin by the closest herd (fields come with the wood cutter and as the village grows).</summary>
    private static void PlaceFieldAndCabin(Simulation simulation)
    {
        var reserved = new List<(int X, int Y, int W, int H)>();
        WorldGrid grid = simulation.Grid;
        int center = simulation.SettlementCell;
        int cx = center % grid.Width;
        int cy = center / grid.Width;
        int herdCell = -1;
        int herdDistance = int.MaxValue;
        for (int herd = 0; herd < simulation.Deer.HerdCount; herd++)
        {
            int c = simulation.Deer.HerdCenter(herd);
            int distance = Math.Max(Math.Abs((c % grid.Width) - cx), Math.Abs((c / grid.Width) - cy));
            if (distance < herdDistance && distance <= MaxHuntDistance && simulation.Navigation.Reachable(center, c))
            {
                herdDistance = distance;
                herdCell = c;
            }
        }

        if (herdCell >= 0)
        {
            // By the herd (deer keep away from the village, as in the original).
            PlaceNear(simulation, "hunting_cabin", herdCell % grid.Width, herdCell / grid.Width, reserved);
        }
    }

    /// <summary>A 56-cell field on the most fertile free ground within reach of the village; false when there is none.</summary>
    private static bool PlaceField(Simulation simulation, int reach, List<(int X, int Y, int W, int H)> reserved)
    {
        WorldGrid grid = simulation.Grid;
        int center = simulation.SettlementCell;
        int cx = center % grid.Width;
        int cy = center / grid.Width;
        BuildingDef field = simulation.Data.Building("crop_field");
        (int X, int Y) best = (-1, -1);
        int bestFertility = -1;
        for (int y = cy - reach; y <= cy + reach; y += 2)
        {
            for (int x = cx - reach; x <= cx + reach; x += 2)
            {
                if (!Fits(simulation, field, x, y, FieldWidth, FieldHeight, reserved) || !simulation.Navigation.Reachable(center, grid.Index(x - 1, y - 1)))
                {
                    continue;
                }

                int fertility = 0;
                for (int fy = y; fy < y + FieldHeight; fy++)
                {
                    for (int fx = x; fx < x + FieldWidth; fx++)
                    {
                        fertility += grid.Fertility[grid.Index(fx, fy)];
                    }
                }

                if (fertility > bestFertility)
                {
                    bestFertility = fertility;
                    best = (x, y);
                }
            }
        }

        if (best.X >= 0)
        {
            reserved.Add((best.X, best.Y, FieldWidth, FieldHeight));
            simulation.Commands.Enqueue(new PlaceBuildingCommand("crop_field", best.X, best.Y, FieldWidth, FieldHeight));
        }

        return best.X >= 0;
    }

    private static void PlaceNear(Simulation simulation, string id, int x0, int y0, List<(int X, int Y, int W, int H)> reserved)
    {
        BuildingDef def = simulation.Data.Building(id);
        for (int r = 0; r < 30; r++)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    int x = x0 + dx;
                    int y = y0 + dy;
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == r
                        && Fits(simulation, def, x, y, def.Width, def.Height, reserved)
                        && simulation.Navigation.Reachable(simulation.SettlementCell, simulation.Grid.Index(x - 1, y - 1)))
                    {
                        reserved.Add((x, y, def.Width, def.Height));
                        simulation.Commands.Enqueue(new PlaceBuildingCommand(id, x, y, def.Width, def.Height));
                        return;
                    }
                }
            }
        }
    }

    private void Start(Simulation simulation)
    {
        int center = simulation.SettlementCell;
        int cx = center % simulation.Grid.Width;
        int cy = center / simulation.Grid.Width;
        // Stone around the start; trees are marked a patch at a time as wood is needed.
        simulation.Commands.Enqueue(new MarkGatherCommand(cx - GatherRadius, cy - GatherRadius, cx + GatherRadius, cy + GatherRadius, GatherFilter.Stone));
        KeepMaterialsComing(simulation);

        var reserved = new List<(int X, int Y, int W, int H)>();
        Place(simulation, GameData.StockpileId, StockpileSize, StockpileSize, 3, 12, reserved);

        // A field costs nothing but clearing: laid now, it is sown in the first spring.
        PlaceField(simulation, FieldReach, reserved);
        // One house per family, less those the difficulty starts with.
        int families = simulation.Data.Difficulty(simulation.Params.DifficultyId).Families;
        for (int i = Count(simulation, b => b.IsHouse, finishedOnly: false); i < families; i++)
        {
            Place(simulation, "wooden_house", 0, 0, 4, 20, reserved);
        }
    }

    /// <summary>
    /// Like a player keeping an eye on materials: when few logs are stored or
    /// few trees are marked, marks a patch of the closest reachable forest;
    /// when a site waits for stone that no storage has and no rock is marked,
    /// marks the closest reachable rocks.
    /// </summary>
    private static void KeepMaterialsComing(Simulation simulation)
    {
        int center = simulation.SettlementCell;
        int log = simulation.Data.Resource("log").Index;

        // Short of firewood: twice as much wood wanted, twice as many trees marked.
        int shortOfFirewood = simulation.Buildings.TotalStock(simulation.Data.Resource("firewood").Index) < LowFirewood ? 2 : 1;
        if (simulation.Buildings.TotalStock(log) < WantedLogs * shortOfFirewood
            && ReachableTasks(simulation, center, stone: false) < OpenTasksLow * shortOfFirewood)
        {
            MarkClosest(simulation, center, stone: false);
        }

        int stone = simulation.Data.Resource("stone").Index;
        if (simulation.Buildings.TotalStock(stone) == 0 && SitesMissing(simulation, stone) && ReachableTasks(simulation, center, stone: true) == 0)
        {
            MarkClosest(simulation, center, stone: true);
        }
    }

    private static bool SitesMissing(Simulation simulation, int resource)
    {
        for (int site = 0; site < simulation.Buildings.Slots.HighWater; site++)
        {
            if (simulation.Buildings.Slots.IsAlive(site) && !simulation.Buildings.IsComplete(site) && simulation.Buildings.MissingAmount(site, resource) > 0)
            {
                return true;
            }
        }

        return false;
    }

    private static void MarkClosest(Simulation simulation, int center, bool stone)
    {
        WorldGrid grid = simulation.Grid;
        int cx = center % grid.Width;
        int cy = center / grid.Width;
        for (int r = 1; r < Math.Max(grid.Width, grid.Height); r++)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    int x = cx + dx;
                    int y = cy + dy;
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r || !grid.InBounds(x, y))
                    {
                        continue;
                    }

                    int cell = grid.Index(x, y);
                    if (IsWanted((FeatureKind)grid.Feature[cell], stone)
                        && !simulation.Tasks.IsMarked(cell)
                        && (stone || !InForesterCircle(simulation, x, y))
                        && simulation.Buildings.Occupancy[cell] == 0
                        && simulation.Navigation.Reachable(center, cell))
                    {
                        simulation.Commands.Enqueue(new MarkGatherCommand(
                            x - ForestPatch, y - ForestPatch, x + ForestPatch, y + ForestPatch, stone ? GatherFilter.Stone : GatherFilter.Trees));
                        return;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Trees a forester's lodge looks after are left to its foresters: marked,
    /// they would be kept for labourers, and the foresters would only plant.
    /// The patch marked around a tree is kept clear of the circle too.
    /// </summary>
    private static bool InForesterCircle(Simulation simulation, int x, int y)
    {
        BuildingStore buildings = simulation.Buildings;
        for (int b = 0; b < buildings.Slots.HighWater; b++)
        {
            if (buildings.Slots.IsAlive(b) && buildings.DefOf(b).Forestry is not null)
            {
                (int bx, int by, int width, int height) = buildings.RectOf(b);
                int dx = x - (bx + (width / 2));
                int dy = y - (by + (height / 2));
                int radius = (int)(buildings.DefOf(b).WorkDiameter / 2) + ForestPatch + 1;
                if ((dx * dx) + (dy * dy) <= radius * radius)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Rings out from the village to the closest tree outside the foresters' circles.</summary>
    private static int ClosestTreeOutsideForestry(Simulation simulation)
    {
        WorldGrid grid = simulation.Grid;
        int center = simulation.SettlementCell;
        int cx = center % grid.Width;
        int cy = center / grid.Width;
        for (int r = 1; r <= ForestFarAway * 2; r++)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    int x = cx + dx;
                    int y = cy + dy;
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == r && grid.InBounds(x, y)
                        && Features.IsTree((FeatureKind)grid.Feature[grid.Index(x, y)]) && !InForesterCircle(simulation, x, y))
                    {
                        return r;
                    }
                }
            }
        }

        return int.MaxValue;
    }

    private static bool IsWanted(FeatureKind kind, bool stone) => stone ? kind == FeatureKind.Stone : Features.IsTree(kind);

    private static int ReachableTasks(Simulation simulation, int center, bool stone)
    {
        int count = 0;
        for (int task = 0; task < simulation.Tasks.Slots.HighWater; task++)
        {
            if (simulation.Tasks.Slots.IsAlive(task))
            {
                int cell = simulation.Tasks.CellOf(task);
                count += IsWanted((FeatureKind)simulation.Grid.Feature[cell], stone) && simulation.Navigation.Reachable(center, cell) ? 1 : 0;
            }
        }

        return count;
    }

    /// <summary>Remembers the houses once their placement commands have been applied.</summary>
    private void CollectHouses(Simulation simulation)
    {
        if (_houses.Count > 0)
        {
            return;
        }

        for (int slot = 0; slot < simulation.Buildings.Slots.HighWater; slot++)
        {
            if (simulation.Buildings.Slots.IsAlive(slot) && simulation.Buildings.DefOf(slot).IsHouse)
            {
                _houses.Add((slot, simulation.Buildings.Slots.IdOf(slot).Generation));
            }
        }
    }

    private void Expand(Simulation simulation)
    {
        var reserved = new List<(int X, int Y, int W, int H)>();
        Place(simulation, "wood_cutter", 0, 0, 4, 20, reserved);
        (int x, int y) = BushiestSpot(simulation, simulation.Data.Building("gatherers_hut"), reserved);
        if (x >= 0)
        {
            simulation.Commands.Enqueue(new PlaceBuildingCommand("gatherers_hut", x, y, 4, 4));
            _hut = -2; // found once placed
        }
    }

    /// <summary>
    /// Places a building on the first free spot on rings around the settlement,
    /// keeping a one-cell walkway around it and away from spots already chosen this tick.
    /// </summary>
    private static bool Place(Simulation simulation, string id, int width, int height, int minRadius, int maxRadius, List<(int X, int Y, int W, int H)> reserved)
    {
        int center = simulation.SettlementCell;
        return PlaceAround(simulation, id, center % simulation.Grid.Width, center / simulation.Grid.Width, width, height, minRadius, maxRadius, reserved);
    }

    private static bool PlaceAround(Simulation simulation, string id, int cx, int cy, int width, int height, int minRadius, int maxRadius, List<(int X, int Y, int W, int H)> reserved)
    {
        BuildingDef def = simulation.Data.Building(id);
        if (!simulation.Unlocks.IsOpen(def.Index))
        {
            return false; // not yet: the rules of task 21.4 apply to the bot too
        }

        width = width > 0 ? width : def.Width;
        height = height > 0 ? height : def.Height;
        for (int r = minRadius; r <= maxRadius + 20; r++)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r)
                    {
                        continue;
                    }

                    int x = cx + dx;
                    int y = cy + dy;
                    if (Fits(simulation, def, x, y, width, height, reserved))
                    {
                        reserved.Add((x, y, width, height));
                        simulation.Commands.Enqueue(new PlaceBuildingCommand(id, x, y, width, height));
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static bool Fits(Simulation simulation, BuildingDef def, int x, int y, int width, int height, List<(int X, int Y, int W, int H)> reserved)
    {
        if (simulation.Buildings.CheckPlacement(def, x, y, width, height) != PlacementResult.Ok)
        {
            return false;
        }

        // By the water the village may be on the other bank: the site must be reachable.
        WorldGrid grid = simulation.Grid;
        if (def.NeedsShore && !simulation.Navigation.Reachable(simulation.SettlementCell, grid.Index(x, y)))
        {
            return false;
        }

        for (int cy = y - 1; cy <= y + height; cy++)
        {
            for (int cx = x - 1; cx <= x + width; cx++)
            {
                // A mine stands against the mountain: rock in its margin is fine.
                if (!grid.InBounds(cx, cy)
                    || simulation.Buildings.Occupancy[grid.Index(cx, cy)] != 0
                    || (grid.Terrain[grid.Index(cx, cy)] != (byte)TerrainType.Grass
                        && !(def.NeedsMountain && grid.Terrain[grid.Index(cx, cy)] == (byte)TerrainType.Mountain)
                        && !(def.NeedsShore && grid.Terrain[grid.Index(cx, cy)] is (byte)TerrainType.Water or (byte)TerrainType.Shore)))
                {
                    return false;
                }
            }
        }

        foreach ((int rx, int ry, int rw, int rh) in reserved)
        {
            if (x - 1 < rx + rw && rx < x + width + 1 && y - 1 < ry + rh && ry < y + height + 1)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The spot within 40 cells of the start with the most berries in the hut's circle.</summary>
    private static (int X, int Y) BushiestSpot(Simulation simulation, BuildingDef hut, List<(int X, int Y, int W, int H)> reserved) =>
        RichestSpot(simulation, hut, reserved, kind => kind == FeatureKind.BerryBush);

    /// <summary>The spot within 40 cells of the start with the most of a feature in the building's circle.</summary>
    private static (int X, int Y) RichestSpot(Simulation simulation, BuildingDef hut, List<(int X, int Y, int W, int H)> reserved, Func<FeatureKind, bool> wanted)
    {
        WorldGrid grid = simulation.Grid;
        int center = simulation.SettlementCell;
        int cx = center % grid.Width;
        int cy = center / grid.Width;
        int radius = (int)(hut.WorkDiameter / 2);
        (int X, int Y) best = (-1, -1);
        int bestScore = -1;
        for (int y = cy - 40; y <= cy + 40; y += 4)
        {
            for (int x = cx - 40; x <= cx + 40; x += 4)
            {
                if (!Fits(simulation, hut, x, y, hut.Width, hut.Height, reserved)
                    || !simulation.Navigation.Reachable(center, grid.Index(x - 1, y - 1)))
                {
                    continue;
                }

                int score = 0;
                for (int by = Math.Max(0, y - radius); by < Math.Min(grid.Height, y + radius); by += 2)
                {
                    for (int bx = Math.Max(0, x - radius); bx < Math.Min(grid.Width, x + radius); bx += 2)
                    {
                        score += wanted((FeatureKind)grid.Feature[grid.Index(bx, by)]) ? 1 : 0;
                    }
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    best = (x, y);
                }
            }
        }

        return best;
    }

    /// <summary>The gatherer's hut, once its placement has been applied.</summary>
    private void FindHut(Simulation simulation)
    {
        if (_hut != -2)
        {
            return;
        }

        for (int slot = 0; slot < simulation.Buildings.Slots.HighWater; slot++)
        {
            if (simulation.Buildings.Slots.IsAlive(slot) && simulation.Buildings.DefOf(slot).Profession == Profession.Gatherer)
            {
                _hut = slot;
                return;
            }
        }
    }
}

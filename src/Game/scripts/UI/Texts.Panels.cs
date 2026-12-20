using Emberfold.Sim.Buildings;
using Emberfold.Sim.Climate;
using Emberfold.Sim.Data;
using Emberfold.Sim.World;

namespace Emberfold.Game.UI;

/// <summary>Texts of the building panel, the villagers, the menus and the messages of the game.</summary>
public static partial class Texts
{
    // --- Shared -------------------------------------------------------------------------------

    public static string Back => Lang.T("common.back");

    public static string Confirm => Lang.T("common.confirm");

    // --- Title, new game and load screens ------------------------------------------------------

    public static string GameTitle => Lang.T("app.title");

    public static string Tagline => Lang.T("menu.tagline");

    public static string MenuContinue => Lang.T("menu.continue");

    public static string MenuNewGame => Lang.T("menu.newGame");

    public static string MenuExit => Lang.T("menu.exit");

    public static string NewGameName => Lang.T("newGame.name");

    public static string NewGameSeed => Lang.T("newGame.seed");

    public static string NewGameRandomSeed => Lang.T("newGame.randomSeed");

    public static string NewGameTerrain => Lang.T("newGame.terrain");

    public static string NewGameSize => Lang.T("newGame.size");

    public static string NewGameClimate => Lang.T("newGame.climate");

    public static string NewGameDifficulty => Lang.T("newGame.difficulty");

    public static string NewGameStart => Lang.T("newGame.start");

    public static string NewGameBadSeed => Lang.T("newGame.badSeed");

    public static string LoadButton => Lang.T("load.load");

    public static string DeleteButton => Lang.T("load.delete");

    public static string NoSaves => Lang.T("load.none");

    public static string TestVillage => Lang.T("village.test");

    public static string Generating => Lang.T("loading.generating");

    public static string Loading => Lang.T("loading.loading");

    public static string Moment => Lang.T("loading.moment");

    public static string DataError => Lang.T("error.data");

    public static string CreateError => Lang.T("error.create");

    public static string LoadError => Lang.T("error.load");

    public static string DifficultyOption(string name, int families) => Lang.F("newGame.difficultyOption", name, families);

    /// <summary>
    /// What a difficulty level means (task 16.2): its description, then the start it gives
    /// (people, stock, what is built, seeds and animals) and the rules it changes, all read from the data.
    /// </summary>
    public static string DifficultyDescription(DifficultyDef difficulty, GameData data)
    {
        int food = 0;
        foreach ((string id, int amount) in difficulty.Resources)
        {
            food += data.Resource(id).Category == ResourceCategory.Food ? amount : 0;
        }

        var built = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (string id in difficulty.Buildings)
        {
            string name = Lang.Name(data.Building(id));
            built[name] = built.GetValueOrDefault(name) + 1;
        }

        string buildings = built.Count == 0
            ? Lang.T("newGame.difficultyNothingBuilt")
            : string.Join(", ", built.Select(b => b.Value > 1 ? Lang.F("newGame.difficultyCount", b.Key, b.Value) : b.Key));
        string rules = difficulty.AppetitePercent == 100 && difficulty.OutbreakPercent == 100
            ? Lang.T("newGame.difficultyRulesBase")
            : Lang.F("newGame.difficultyRules", difficulty.AppetitePercent, difficulty.OutbreakPercent);

        // Only matters with disasters on, which is the other choice on the same screen.
        if (difficulty.DisasterPercent != 100)
        {
            rules += "\n" + Lang.F("newGame.difficultyDisasters", difficulty.DisasterPercent);
        }

        return string.Join(
            "\n",
            Lang.Description(difficulty),
            Lang.F("newGame.difficultyPeople", difficulty.Families, difficulty.Children),
            Lang.F("newGame.difficultyStock", food, difficulty.Resources.GetValueOrDefault("firewood"), difficulty.Resources.GetValueOrDefault("hide_coat")),
            Lang.F("newGame.difficultyBuilt", buildings),
            Lang.F("newGame.difficultySeeds", difficulty.Seeds.Length, difficulty.Saplings.Length, difficulty.Livestock.Length),
            rules);
    }

    public static string ContinueTooltip(string village, int year) => Lang.F("menu.continueTooltip", village, year);

    public static string DamagedSave(string name, string when) => Lang.F("load.damaged", name, when);

    public static string Autosave(string village) => Lang.F("load.autosave", village);

    public static string SaveLine(string label, int year, int month, string climate, string difficulty, string when) =>
        Lang.F("load.line", label, year, Month(month).ToLowerInvariant(), climate, difficulty, when);

    // --- Diet (task 8.6) ----------------------------------------------------------------------

    /// <summary>The state of mind of a villager, with what weighs on it.</summary>
    public static string Mood(bool content, bool grieving, bool joyful, bool eyesore)
    {
        string mood = Lang.T(content ? "mood.content" : "mood.unhappy");
        string line = char.ToUpperInvariant(mood[0]) + mood[1..];
        line += grieving ? " · " + Lang.T("mood.grieving") : string.Empty;
        line += joyful ? " · " + Lang.T("mood.joyful") : string.Empty;
        line += eyesore ? " · " + Lang.T("mood.eyesore") : string.Empty;
        return line;
    }

    /// <summary>Happiness with an arrow for where it is heading.</summary>
    public static string Trend(int happiness, int target) =>
        Percent(happiness, 100) + (target > happiness ? " ↑" : target < happiness ? " ↓" : string.Empty);

    public static string Diet(int groups, int capPercent) => Lang.F("villager.diet", groups, capPercent);

    public static string FoodGroupsLine(int grain, int vegetable, int fruit, int protein) => Lang.F("food.groups", grain, vegetable, fruit, protein);

    // --- Building panel ------------------------------------------------------------------------

    public static string PanelPause => Lang.T("panel.pause");

    public static string PanelResume => Lang.T("panel.resume");

    public static string PanelDemolish => Lang.T("panel.demolish");

    public static string PanelCancelSite => Lang.T("panel.cancelSite");

    public static string PanelFallow => Lang.T("panel.fallow");

    public static string PanelSowAgain => Lang.T("panel.sowAgain");

    public static string PanelFallowTip => Lang.T("panel.fallowTip");

    public static string PanelAutoFallow => Lang.T("panel.autoFallow");

    public static string PanelAutoFallowTip => Lang.T("panel.autoFallowTip");

    public static string PanelFewerWorkers => Lang.T("panel.fewerWorkers");

    public static string PanelMoreWorkers => Lang.T("panel.moreWorkers");

    public static string PanelClearing => Lang.T("panel.clearing");

    public static string PanelEmptyStorage => Lang.T("panel.emptyStorage");

    public static string PanelFinished => Lang.T("panel.finished");

    public static string PanelCropTip => Lang.T("panel.cropTip");

    /// <summary>A building that works only in a later phase of the game, with its name.</summary>
    public static string NameInactive(string name) => Lang.F("panel.inactive", name);

    public static string PanelBuilding(float progress, bool paused) =>
        Lang.F(paused ? "panel.buildingPaused" : "panel.building", progress * 100f);

    public static string PanelLabor(int percent) => Lang.F("panel.labor", percent);

    /// <summary>Why a building stands still (task 24.3); <paramref name="resource"/> for the reasons about goods.</summary>
    public static string Stop(Sim.Villagers.StopReason reason, string resource) => reason switch
    {
        Sim.Villagers.StopReason.Paused => Lang.T("stop.paused"),
        Sim.Villagers.StopReason.NoBuilders => Lang.T("stop.noBuilders"),
        Sim.Villagers.StopReason.NoMaterials => Lang.F("stop.noMaterials", resource),
        Sim.Villagers.StopReason.TurnedOff => Lang.T("stop.turnedOff"),
        Sim.Villagers.StopReason.NoWorkers => Lang.T("stop.noWorkers"),
        Sim.Villagers.StopReason.AtLimit => Lang.T("stop.atLimit"),
        Sim.Villagers.StopReason.DepositSpent => Lang.T("stop.depositSpent"),
        Sim.Villagers.StopReason.NoInputs => Lang.F("stop.noInputs", resource),
        Sim.Villagers.StopReason.NoRoom => Lang.F("stop.noRoom", resource),
        Sim.Villagers.StopReason.OutOfReach => Lang.T("stop.outOfReach"),
        Sim.Villagers.StopReason.Snow => Lang.T("stop.snow"),
        Sim.Villagers.StopReason.NoBerries => Lang.T("stop.noBerries"),
        Sim.Villagers.StopReason.NoDeer => Lang.T("stop.noDeer"),
        _ => string.Empty,
    };

    public static string PanelStorageUse(int stored, int capacity) =>
        Lang.F("panel.storageUse", stored, capacity, stored * 100 / Math.Max(1, capacity));

    public static string PanelWorkers(int working, int wanted, int most) => Lang.F("panel.workers", working, wanted, most);

    public static string Delivered(string resource, int delivered, int required, bool noneInStorage) =>
        Lang.F(noneInStorage ? "panel.deliveredNone" : "panel.delivered", resource, delivered, required);

    // Fields
    public static string CropWaiting => Lang.T("crop.waiting");

    public static string CropFallow => Lang.T("crop.fallow");

    public static string CropNothing => Lang.T("crop.nothing");

    public static string CropLost => Lang.T("crop.lost");

    public static string CropHarvested => Lang.T("crop.harvested");

    public static string FieldTired => Lang.T("field.tired");

    public static string FieldRested => Lang.T("field.rested");

    /// <summary>The yearly soil warning: fields to rest, fallow fields ready again, or both.</summary>
    public static string SoilWarning(int tired, int rested, int tiredFertility)
    {
        string rest = tired == 0 ? string.Empty : Lang.F(tired == 1 ? "event.fieldTired" : "event.fieldsTired", tired, tiredFertility);
        string back = rested == 0 ? string.Empty : Lang.F(rested == 1 ? "event.fieldRested" : "event.fieldsRested", rested);
        return rest.Length > 0 && back.Length > 0 ? rest + " " + back : rest + back;
    }

    public static string FieldFertility(int percent, bool fallowNextYear) =>
        Lang.F(fallowNextYear ? "field.fertilityFallow" : "field.fertility", percent);

    public static string PanelCrop(string now, string next, int known, int all) =>
        now == next ? Lang.F("panel.crop", now, known, all) : Lang.F("panel.cropNext", now, next);

    public static string PanelTree(string now, string next, int known, int all) =>
        now == next ? Lang.F("panel.tree", now, known, all) : Lang.F("panel.treeNext", now, next);

    public static string SaplingsFound(string fruit) => Lang.F("event.saplings", fruit);

    public static string OrchardTrees(int planted, int trees) =>
        planted < trees ? Lang.F("orchard.planted", planted, trees) : Lang.F("orchard.trees", trees);

    public static string OrchardYoung(int years, int left) => Lang.F("orchard.young", Years(years), Years(left));

    public static string OrchardBearing(int years, int percent) => Lang.F("orchard.bearing", Years(years), percent);

    public static string FruitGrowing(int percent) => Lang.F("orchard.growing", percent);

    public static string FruitRipe(int picked, int trees) => Lang.F("orchard.ripe", picked, trees);

    /// <summary>Plural name of a kind of livestock.</summary>
    public static string Animals(string id) => id switch
    {
        "cow" => Lang.T("animal.cow"),
        "sheep" => Lang.T("animal.sheep"),
        "chicken" => Lang.T("animal.chicken"),
        _ => id,
    };

    public static string LivestockFound(string id) => Lang.F("event.livestock", Animals(id).ToLowerInvariant());

    public static string PanelAnimals(string now, string next, int known, int all) =>
        now == next ? Lang.F("panel.animals", now, known, all) : Lang.F("panel.animalsNext", now, next);

    public static string Herd(int animals, int capacity) => Lang.F("panel.herd", animals, capacity);

    public static string HerdEmpty(string kind) => Lang.F("panel.herdEmpty", kind.ToLowerInvariant());

    public static string ProductsWaiting(int units, string product) => Lang.F("panel.products", units, product.ToLowerInvariant());

    public static string Manure(int radius) => Lang.F("panel.manure", radius);

    public static string Outbreak(string disease) => Lang.F("event.outbreak", disease.ToLowerInvariant());

    public static string MerchantArrived(string merchant) => Lang.F("event.merchantArrived", merchant.ToLowerInvariant());

    public static string MerchantLeft(string merchant) => Lang.F("event.merchantLeft", merchant.ToLowerInvariant());

    public static string Illness(string disease, int daysLeft, bool inHospital) =>
        Lang.F(inHospital ? "villager.illnessHospital" : "villager.illness", disease.ToLowerInvariant(), DayCount(daysLeft));

    public static string HospitalBeds(int patients, int beds) => Lang.F("hospital.beds", patients, beds);

    public static string HospitalNeedsPhysician => Lang.T("hospital.noPhysician");

    public static string MarketNote(float radius) => Lang.F("market.note", (int)radius);

    public static string SeedsFound(string crop) => Lang.F("event.seeds", crop.ToLowerInvariant());

    public static string CropSowing(int planted, int area) => Lang.F("crop.sowing", planted, area);

    public static string CropGrowing(int percent) => Lang.F("crop.growing", percent);

    public static string CropRipe(int harvested, int planted) => Lang.F("crop.ripe", harvested, planted);

    public static string CropForecast(int health, int expected) => Lang.F("crop.forecast", health, expected);

    // Houses
    public static string HouseEmpty => Lang.T("house.empty");

    public static string HouseFireLit => Lang.T("house.fireLit");

    public static string HouseFireOut => Lang.T("house.fireOut");

    public static string BoardingHouseNote(int households) => Lang.F("house.boarding", households);

    public static string ChapelServes(int seats, int people, int happiness) =>
        people <= seats
            ? Lang.F("chapel.all", people, seats, happiness)
            : Lang.F("chapel.crowded", seats, people);

    public static string HerbalistForest(int trees, int reference, int percent) => Lang.F("herbalist.forest", trees, reference, percent);

    public static string ChapelNeedsCleric => Lang.T("chapel.noCleric");

    public static string CheersNearby(int happiness, int radius) => Lang.F("cheers.nearby", happiness, radius);

    public static string CheersWhenStaffed => Lang.T("cheers.noWorker");

    public static string CemeteryPlots(int used, int plots) =>
        used < plots
            ? Lang.F("cemetery.room", used, plots)
            : Lang.F("cemetery.full", used, plots);

    public static string HouseFuelUse(int percent) => Lang.F("house.fuel", percent);

    public static string HouseResidents(int residents, int capacity) => Lang.F("house.residents", residents, capacity);

    public static string HouseResident(string name, int age, string stage) => Lang.F("house.resident", name, Years(age), stage);

    public static string HouseSupplies(int food, int firewood) => Lang.F("house.supplies", food, firewood);

    public static string HouseWell(bool near) => Lang.T(near ? "house.wellNear" : "house.noWell");

    public static string HouseCrowded => Lang.T("house.crowded");

    // Workplaces
    /// <summary>What a workplace makes, from what it needs, and how long one cycle of work takes.</summary>
    public static string Production(string outputs, string? inputs, string duration) =>
        inputs is null
            ? Lang.F("work.produces", outputs, duration)
            : Lang.F("work.producesFrom", outputs, inputs, duration);

    public static string WhoWorksHere => Lang.T("work.whoWorksHere");

    public static string OnSite => Lang.T("work.onSite");

    public static string OnSiteWithCapacity(int stored, int capacity) => Lang.F("work.onSiteCapacity", stored, capacity);

    public static string NextHunt(long days) => Lang.F("hunt.next", DayCount(days));

    public static string HuntsDeer(int amount, string resource, int days) => Lang.F("hunt.deer", amount, resource, DayCount(days));

    public static string FishesIn(int water, int fishPercent, int waterPercent) => Lang.F("fish.in", water, waterPercent, fishPercent);

    public static string Extracts(int amount, string resource, string duration) => Lang.F("work.extracts", amount, resource.ToLowerInvariant(), duration);

    public static string Deposit(int percent, int left, string resource) => Lang.F("work.deposit", percent, left, resource.ToLowerInvariant());


    /// <summary>The coat a villager wears: one coat, the singular name, by resource id.</summary>
    public static string CoatName(string coatId)
    {
        string name = Lang.T($"coat.one.{coatId}");
        return char.ToUpperInvariant(name[0]) + name[1..];
    }

    public static string Makes(string resource) => Lang.F("work.makes", resource.ToLowerInvariant());

    public static string MineDigs(string resource) => Lang.F("work.mine", resource.ToLowerInvariant());

    public static string ForestsInRadius(int radius) => Lang.F("work.forests", radius);

    public static string GathersInRadius(int radius) => Lang.F("work.gathers", radius);

    public static string Worker(string name, int skill, string activity) => Lang.F("work.worker", name, skill, activity.ToLowerInvariant());

    // --- Build menu ---------------------------------------------------------------------------

    public static string Category(Sim.Data.BuildingCategory category) => category switch
    {
        Sim.Data.BuildingCategory.Housing => Lang.T("category.housing"),
        Sim.Data.BuildingCategory.Storage => Lang.T("category.storage"),
        Sim.Data.BuildingCategory.Food => Lang.T("category.food"),
        Sim.Data.BuildingCategory.Production => Lang.T("category.production"),
        Sim.Data.BuildingCategory.Infrastructure => Lang.T("category.infrastructure"),
        _ => Lang.T("category.services"),
    };

    public static string GatherButton => Lang.T("build.gather");

    public static string CancelGatherButton => Lang.T("build.cancelGather");

    public static string LaterPhase => Lang.T("build.laterPhase");

    public static string CardMaterials => Lang.T("card.materials");

    public static string CardMaterialsPerCell => Lang.T("card.materialsPerCell");

    public static string CardNoMaterials => Lang.T("card.noMaterials");

    public static string CardInStore(int amount) => Lang.F("card.inStore", amount);

    public static string CardLabor(int labor, bool perCell) =>
        labor == 0 ? Lang.T("card.noLabor") : Lang.F(perCell ? "card.laborPerCell" : "card.labor", labor);

    public static string CardWorkers(int workers) => Lang.F(workers == 1 ? "card.worker" : "card.workers", workers);

    public static string CardUnlocked => Lang.T("card.unlocked");

    public static string CardNeeds => Lang.T("card.needs");

    public static string CardPeople(int needed, int people) => Lang.F("card.people", needed, people);

    public static string CardBuilt(string building) => Lang.F("card.built", building);

    public static string BuildingUnlocked(string building) => Lang.F("event.buildingUnlocked", building);

    public static string SpeedPause => Lang.T("speed.pause");

    public static string SpeedTip(int level, int times) => Lang.F("speed.level" + level, times);

    public static string GatherHint => Lang.T("hint.gather");

    public static string CancelGatherHint => Lang.T("hint.cancelGather");

    /// <summary>The hint above the toolbar while a building is being placed.</summary>
    public static string PlaceStraight => Lang.T("place.line");

    public static string PlaceArea => Lang.T("place.area");

    public static string PlaceClick => Lang.T("place.click");

    /// <summary>The cost of a building: its materials, and its labour (per cell, for the buildings that cost it by cell).</summary>
    public static string Cost(string materials, int labor, bool perCell)
    {
        string work = labor > 0
            ? Lang.F(perCell ? "cost.laborPerCell" : "cost.labor", labor)
            : Lang.T(perCell ? "cost.noLaborPerCell" : "cost.noLabor");
        return materials.Length == 0 ? work : materials + ", " + work;
    }

    // --- Placement messages (Interaction) -------------------------------------------------------

    public static string Placement(Sim.Buildings.PlacementResult result) => result switch
    {
        PlacementResult.OutOfMap => Lang.T("placement.outOfMap"),
        PlacementResult.BadSize => Lang.T("placement.badSize"),
        PlacementResult.Water => Lang.T("placement.water"),
        PlacementResult.Mountain => Lang.T("placement.mountain"),
        PlacementResult.Occupied => Lang.T("placement.occupied"),
        PlacementResult.FeatureInTheWay => Lang.T("placement.featureInTheWay"),
        PlacementResult.NotBuildable => Lang.T("placement.notBuildable"),
        PlacementResult.TooSteep => Lang.T("placement.tooSteep"),
        PlacementResult.Road => Lang.T("placement.road"),
        PlacementResult.NeedsWater => Lang.T("placement.needsWater"),
        PlacementResult.NeedsLandAtEnds => Lang.T("placement.needsLandAtEnds"),
        PlacementResult.NeedsRock => Lang.T("placement.needsRock"),
        PlacementResult.NeedsBigRiver => Lang.T("placement.needsBigRiver"),
        PlacementResult.NeedsShore => Lang.T("placement.needsShore"),
        PlacementResult.NeedsMountain => Lang.T("placement.needsMountain"),
        PlacementResult.Pit => Lang.T("placement.pit"),
        PlacementResult.Locked => Lang.T("placement.locked"),
        _ => string.Empty,
    };

    // --- Game messages and the status bar -------------------------------------------------------

    public static string SaveDone => Lang.T("save.done");

    public static string NoQuickSave => Lang.T("save.noQuick");

    public static string SaveFailed => Lang.T("save.failed");

    public static string GatherNothing => Lang.T("gather.nothing");

    public static string HudDate(int year, int month, int day) => Lang.F("hud.date", year, Month(month), day + 1);

    public static string HudClimate(float temperature, WinterSeverity winter, SummerKind summer) =>
        Lang.F("hud.climate", temperature, Winter(winter), Summer(summer));

    public static string HudPaused => Lang.T("hud.paused");

    public static string HudSlowed => Lang.T("hud.slowed");

    public static string FoodCount(int food, int villagers) => Lang.F("hud.food", food, Villagers(villagers));

    public static string Overlay(OverlayMode mode) => mode switch
    {
        OverlayMode.Fertility => Lang.T("overlay.fertility"),
        OverlayMode.Walkability => Lang.T("overlay.walkability"),
        OverlayMode.Happiness => Lang.T("overlay.happiness"),
        _ => string.Empty,
    };

    public static string CellTitle(int x, int y) => Lang.F("cell.title", x, y);

    public static string CellTerrain(TerrainType terrain, float elevation) => Lang.F("cell.terrain", Terrain(terrain), elevation);

    public static string CellFertility(int percent) => Lang.F("cell.fertility", percent);

    public static string CellTree(string feature, string stage, int lifePercent) => Lang.F("cell.tree", feature, stage, lifePercent);

    public static string CellBerries(string feature, int berries) => Lang.F("cell.berries", feature, berries);

    public static string CellUnits(string feature, int units) => Lang.F("cell.units", feature, units);

    public static string CellBlocked => Lang.T("cell.blocked");

    public static string CellPassage(int percent) => Lang.F("cell.passage", percent);

    public static string CellMarked => Lang.T("cell.marked");

    // --- Villagers ----------------------------------------------------------------------------

    public static string VillagerHeader(string name, int age, string stage) => Lang.F("villager.header", name, Years(age), stage);

    public static string Carrying(int amount, string resource) => Lang.F("villager.carrying", amount, resource.ToLowerInvariant());

    public static string HomeState(bool hasHome) => Lang.T(hasHome ? "villager.hasHome" : "villager.noHome");

    /// <summary>Married, in the grammar of the villager's sex: "Casado com", "Casada com".</summary>
    public static string Married(bool female, string spouse) => Lang.F(female ? "villager.marriedFemale" : "villager.marriedMale", spouse);

    public static string Single(bool female) => Lang.T(female ? "villager.singleFemale" : "villager.singleMale");

    public static string Expecting => Lang.T("villager.expecting");

    public static string Productivity(int percent) => Lang.F("villager.productivity", percent);

    public static string NotWorkingYet => Lang.T("villager.notWorking");

    public static string Pupil(bool female) => Lang.T(female ? "villager.pupilFemale" : "villager.pupilMale");

    public static string Retired(bool female) => Lang.T(female ? "villager.retiredFemale" : "villager.retiredMale");

    public static string FollowHint => Lang.T("villager.followHint");

    public static string BestAt(string skills) => Lang.F("villager.bestAt", skills);

    // --- Bars and the village overview (tasks 22.3 and 22.4) --------------------------------------

    public static string BarFullness => Lang.T("bar.fullness");

    public static string BarWarmth => Lang.T("bar.warmth");

    public static string BarHealth => Lang.T("bar.health");

    public static string BarHappiness => Lang.T("bar.happiness");

    public static string BarSkill => Lang.T("bar.skill");

    public static string BarTool => Lang.T("bar.tool");

    public static string BarCoat => Lang.T("bar.coat");

    public static string BarNone => Lang.T("bar.none");

    public static string BarFood => Lang.T("bar.food");

    public static string BarFuel => Lang.T("bar.fuel");

    public static string BarHoused => Lang.T("bar.housed");

    public static string BarWithTool => Lang.T("bar.withTool");

    public static string BarWithCoat => Lang.T("bar.withCoat");

    public static string VillageButton => Lang.T("village.button");

    public static string VillageClose => Lang.T("village.close");

    public static string VillageWellBeing => Lang.T("village.wellBeing");

    public static string VillageReserves => Lang.T("village.reserves");

    public static string VillageBelongings => Lang.T("village.belongings");

    public static string VillagePeople(int people, int adults, int students, int children) =>
        Villagers(people) + " · " + Lang.F("townHall.stages", adults, students, children);

    public static string VillageWork(int workers, int laborers) => Lang.F("village.work", workers, laborers);

    public static string VillageHungry(int count) => count > 0 ? Lang.F("village.hungry", count) : string.Empty;

    public static string VillageCold(int count) => count > 0 ? Lang.F("village.cold", count) : string.Empty;

    public static string VillageSick(int count) => count > 0 ? Lang.F(count == 1 ? "village.sickOne" : "village.sick", count) : string.Empty;

    public static string VillageUnhappy(int count) => count > 0 ? Lang.F(count == 1 ? "village.unhappyOne" : "village.unhappy", count) : string.Empty;

    public static string VillageLacking(int count) => count > 0 ? Lang.F("village.lacking", count) : string.Empty;

    public static string VillageMonths(int months) => Lang.F(months == 1 ? "village.month" : "village.months", months);

    public static string VillageUnits(int amount) => Lang.F("village.units", amount);

    // --- Professions panel --------------------------------------------------------------------

    public static string ProfessionCount(int current, int capacity, int wanted) => Lang.F("profession.count", current, capacity, wanted);

    public static string BuilderCount(int current, int wanted) => Lang.F("profession.countBuilder", current, wanted);

    public static string Average(int average) => Lang.F("profession.average", average);

    public static string BestSkill(string average, string name, int skill) => Lang.F("profession.best", average, name, skill);

    // --- Debug panel (developer view, reached with its key) ------------------------------------

    public static string DebugChunks(double rebuildsPerSecond) => Lang.F("debug.chunks", rebuildsPerSecond);

    public static string DebugAllocated(double kbPerSecond, int gen0) => Lang.F("debug.allocated", kbPerSecond, gen0);

    public static string DebugFps(double fps, double processMs) => Lang.F("debug.fps", fps, processMs);

    public static string DebugDraw(double calls, double millionTriangles) => Lang.F("debug.draw", calls, millionTriangles);

    public static string DebugVideo(double megabytes) => Lang.F("debug.video", megabytes);

    public static string DebugSimulation(double peakMs, long ticks) => Lang.F("debug.simulation", peakMs, ticks);

    public static string DebugTick(double averageUs, double peakUs) => Lang.F("debug.tick", averageUs, peakUs);

    public static string DebugSystems(double commands, double climate, double ecology, double villagers, double villagersPeak) =>
        Lang.F("debug.systems", commands, climate, ecology, villagers, villagersPeak);

    public static string DebugPaths(long nodes, long searches, long tasks) => Lang.F("debug.paths", nodes, searches, tasks);

    public static string DebugObjects(long objects, long tick) => Lang.F("debug.objects", objects, tick);

    public static string DebugSeason(float leaves, float autumn, float winter, float snow, float ice) =>
        Lang.F("debug.season", leaves, autumn, winter, snow, ice);

    // --- Trading post (task 11.4) ---------------------------------------------------------------

    public static string PanelTrade => Lang.T("panel.trade");

    public static string TradeTabStock => Lang.T("trade.tabStock");

    public static string TradeTabBarter => Lang.T("trade.tabBarter");

    public static string TradeTabOrder => Lang.T("trade.tabOrder");

    public static string TradeClose => Lang.T("trade.close");

    public static string TradeStockNote => Lang.T("trade.stockNote");

    public static string TradeColGood => Lang.T("trade.colGood");

    public static string TradeColPost => Lang.T("trade.colPost");

    public static string TradeColTarget => Lang.T("trade.colTarget");

    public static string TradeColVillage => Lang.T("trade.colVillage");

    public static string TradeNoMerchant => Lang.T("trade.noMerchant");

    public static string TradeOffers => Lang.T("trade.offers");

    public static string TradeAccepts => Lang.T("trade.accepts");

    public static string TradeOrdered => Lang.T("trade.ordered");

    public static string TradeChooseTake => Lang.T("trade.chooseTake");

    public static string TradeChooseGive => Lang.T("trade.chooseGive");

    public static string TradeReady => Lang.T("trade.ready");

    public static string TradeTrade => Lang.T("trade.trade");

    public static string TradeDismiss => Lang.T("trade.dismiss");

    public static string TradeOrderKind => Lang.T("trade.orderKind");

    public static string TradeOrderItem => Lang.T("trade.orderItem");

    public static string TradeOrderAmount => Lang.T("trade.orderAmount");

    public static string TradeOrderNone => Lang.T("trade.orderNone");

    public static string TradeOrderNote => Lang.T("trade.orderNote");

    public static string TradePlace => Lang.T("trade.place");

    public static string TradeCancelOrder => Lang.T("trade.cancelOrder");

    public static string TradeMerchant(string merchant, string leaves) => Lang.F("trade.merchant", merchant, leaves);

    public static string TradeNextMerchant(string next) => Lang.F("trade.nextMerchant", next);

    public static string TradeOfferDetail(int amount, int value) => Lang.F("trade.offerDetail", amount, value);

    public static string TradeGiveDetail(int amount, int value) => Lang.F("trade.giveDetail", amount, value);

    public static string TradeTotals(long given, long taken) => Lang.F("trade.totals", given, taken);

    public static string TradeOrderCurrent(int amount, string item) => Lang.F("trade.orderCurrent", amount, item.ToLowerInvariant());

    public static string TradeOrderPrice(int unit, int markupPercent, int total) => Lang.F("trade.orderPrice", unit, markupPercent, total);

    public static string TradeSeeds(string crop) => Lang.F("trade.seeds", crop.ToLowerInvariant());

    public static string TradeSaplings(string tree) => Lang.F("trade.saplings", tree.ToLowerInvariant());

    public static string TradeKind(Sim.Trade.OfferKind kind) => kind switch
    {
        Sim.Trade.OfferKind.Goods => Lang.T("trade.kind.goods"),
        Sim.Trade.OfferKind.Seeds => Lang.T("trade.kind.seeds"),
        Sim.Trade.OfferKind.Saplings => Lang.T("trade.kind.saplings"),
        Sim.Trade.OfferKind.Animals => Lang.T("trade.kind.animals"),
        _ => string.Empty,
    };

    public static string TradeRefusal(Sim.TradeCommands.Refusal refusal) => refusal switch
    {
        Sim.TradeCommands.Refusal.NoMerchant => Lang.T("trade.refusal.noMerchant"),
        Sim.TradeCommands.Refusal.NotAccepted => Lang.T("trade.refusal.notAccepted"),
        Sim.TradeCommands.Refusal.NotEnough => Lang.T("trade.refusal.notEnough"),
        Sim.TradeCommands.Refusal.NoRoom => Lang.T("trade.refusal.noRoom"),
        Sim.TradeCommands.Refusal.NoPasture => Lang.T("trade.refusal.noPasture"),
        _ => Lang.T("trade.refusal.tooLittle"),
    };

    // --- Town hall, school and nomads (task 12.4) ---------------------------------------------

    public static string PanelTownHall => Lang.T("panel.townHall");

    public static string TownHallClose => Lang.T("townHall.close");

    public static string TownHallTabCharts => Lang.T("townHall.tabCharts");

    public static string TownHallTabInventory => Lang.T("townHall.tabInventory");

    public static string TownHallTabPeople => Lang.T("townHall.tabPeople");

    public static string TownHallTabNomads => Lang.T("townHall.tabNomads");

    public static string TownHallRange => Lang.T("townHall.range");

    public static string TownHallInventoryNote => Lang.T("townHall.inventoryNote");

    public static string TownHallFamilies(int count) => Lang.F("townHall.families", count);

    /// <summary>"lenha ×3".</summary>
    public static string Times(string name, int count) => Lang.F("newGame.difficultyCount", name, count);

    public static string TownHallHouses(int houses, int empty) => Lang.F("townHall.houses", houses, empty);

    public static string TownHallHomeless(int count) => Lang.F("townHall.homeless", count);

    public static string TownHallPeople(int people) => Lang.F("townHall.people", people);

    public static string TownHallStages(int adults, int students, int children) => Lang.F("townHall.stages", adults, students, children);

    public static string TownHallNoNomads => Lang.T("townHall.noNomads");

    public static string TownHallNomadsWaiting(int count) => Lang.F("townHall.nomadsWaiting", count);

    public static string TownHallNomadsLeave(string days) => Lang.F("townHall.nomadsLeave", days);

    public static string TownHallNomadsNote => Lang.T("townHall.nomadsNote");

    public static string TownHallAccept => Lang.T("townHall.accept");

    public static string TownHallRefuse => Lang.T("townHall.refuse");

    /// <summary>The town hall's own panel: how many nomads wait at its door, if any.</summary>
    public static string TownHallPanelNomads(int waiting) => waiting > 0 ? Lang.F("townHall.panelNomads", waiting) : Lang.T("townHall.panelNoNomads");

    public static string SchoolPupils(int pupils, int places) => Lang.F("school.pupils", pupils, places);

    public static string SchoolTeacher(bool present) => Lang.T(present ? "school.teacher" : "school.noTeacher");

    public static string SchoolAverageSchooling(int percent) => Lang.F("school.averageSchooling", percent);

    public static string SchoolNoPupils => Lang.T("school.noPupils");

    /// <summary>A villager's schooling in percent, with "at school" when they have a place there today.</summary>
    public static string Schooling(int percent, bool atSchool) => Lang.F(atSchool ? "villager.schoolingAt" : "villager.schooling", percent);

    public static string NomadsArrived(int size) => Lang.F("event.nomadsArrived", size);

    /// <summary>A household left the village unhappy (task 32.4); <paramref name="size"/> counts the one who decided.</summary>
    public static string Emigrated(string name, int size) =>
        size <= 1 ? Lang.F("event.leftAlone", name) : Lang.F("event.leftFamily", name, size - 1);

    public static string NomadsLeft(int size) => Lang.F("event.nomadsLeft", size);

    public static string NomadsJoined(int size) => Lang.F("event.nomadsJoined", size);

    // --- Disasters ----------------------------------------------------------------------------

    public static string NewGameDisasters => Lang.T("newGame.disasters");

    public static string DisastersOn => Lang.T("newGame.disastersOn");

    public static string DisastersOff => Lang.T("newGame.disastersOff");

    public static string HudDisasters(bool on) => Lang.T(on ? "hud.disastersOn" : "hud.disastersOff");

    public static string PanelBurning(int percent) => Lang.F("panel.burning", percent);

    /// <summary>The condition of a building that wears (task 32.6) and what it means just now.</summary>
    public static string PanelCondition(int percent, bool beingRepaired, bool poor, bool failing) =>
        beingRepaired ? Lang.F("panel.conditionRepairing", percent)
        : failing ? Lang.F("panel.conditionFailing", percent)
        : poor ? Lang.F("panel.conditionPoor", percent)
        : Lang.F("panel.condition", percent);

    public static string BuildingWorn(string building) => Lang.F("event.buildingWorn", building);

    public static string BuildingCollapsed(string building) => Lang.F("event.buildingCollapsed", building);

    public static string BuildingRepaired(string building) => Lang.F("event.buildingRepaired", building);

    public static string PanelBlight => Lang.T("panel.blight");

    public static string PanelBlightRepeat(int years) => Lang.F("panel.blightRepeat", Years(years));

    public static string PanelSick => Lang.T("panel.sick");

    public static string FireStarted(string building) => Lang.F("event.fireStarted", building);

    public static string BuildingBurnt(string building) => Lang.F("event.buildingBurnt", building);

    public static string FireOut(string building) => Lang.F("event.fireOut", building);

    // --- Perishable food (task 14.4) -------------------------------------------------------

    public static string NewGamePerishable => Lang.T("newGame.perishable");

    public static string PerishableOn => Lang.T("newGame.perishableOn");

    public static string PerishableOff => Lang.T("newGame.perishableOff");

    public static string HudPerishable => Lang.T("hud.perishable");

    public static string RuinRebuilt(string building) => Lang.F("event.ruinRebuilt", building);

    public static string FoodSpoiled(int amount) => Lang.F("event.foodSpoiled", amount);

    public static string PanelSpoilage(int percent, int lostLastMonth) => Lang.F("panel.spoilage", percent, lostLastMonth);

    public static string TornadoStarted => Lang.T("event.tornadoStarted");

    public static string TornadoEnded(int buildings, int killed) => Lang.F("event.tornadoEnded", Buildings(buildings), Villagers(killed));

    public static string BlightField(string crop) => Lang.F("event.blightField", crop.ToLowerInvariant());

    public static string BlightOrchard(string fruit) => Lang.F("event.blightOrchard", fruit.ToLowerInvariant());

    public static string LivestockSick(string animals) => Lang.F("event.livestockSick", animals.ToLowerInvariant());

    /// <summary>"1 edifício", "3 edifícios" (or "1 building", "3 buildings").</summary>
    public static string Buildings(int count) => Lang.F(count == 1 ? "count.building" : "count.buildings", count);
}

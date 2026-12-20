using Emberfold.Sim.Climate;
using Emberfold.Sim.World;

namespace Emberfold.Game.UI;

/// <summary>
/// Display texts. Every text is a key of the language files (<c>locale/*.jsonc</c>),
/// read through <see cref="Lang"/>; numbers come in as placeholders, so each language
/// writes them its own way.
/// </summary>
public static partial class Texts
{
    // --- Language and options (task 11.0) ---------------------------------------------------

    /// <summary>A language's own name, the same whatever language is in use.</summary>
    public static string LanguageName(Language language) => Lang.T(language == Language.English ? "language.english" : "language.portuguese");

    public static string OptionsLanguage => Lang.T("options.language");

    public static string LanguageNote => Lang.T("options.languageNote");

    // --- Top bar, alerts and event log ------------------------------------------------------

    public static string ProfessionsTitle => Lang.T("hud.professions");

    public static string EventLogTitle => Lang.T("hud.eventLog");

    public static string HudHint => Lang.T("hud.hint");

    public static string NoFirewood => Lang.T("alert.noFirewood");

    public static string NoFood => Lang.T("alert.noFood");

    public static string Homeless(int count) => Lang.F("alert.homeless", count);

    public static string NoWorkersFor(int buildings) => Lang.F(buildings == 1 ? "alert.noWorkersOne" : "alert.noWorkers", buildings);

    public static string StockpilesFull => Lang.T("alert.stockpilesFull");

    public static string BarnsFull => Lang.T("alert.barnsFull");

    // --- Help (task 7.5) ----------------------------------------------------------------------

    public static string HelpTitle => Lang.T("help.title");

    public static string HelpControlsTitle => Lang.T("help.controls");

    public static string HelpStepsTitle => Lang.T("help.steps");

    public static string HelpClose => Lang.T("help.close");

    public static string StepStorage => Lang.T("help.step.storage");

    public static string StepGather => Lang.T("help.step.gather");

    public static string StepHouses => Lang.T("help.step.houses");

    public static string StepFood => Lang.T("help.step.food");

    public static string StepFirewood => Lang.T("help.step.firewood");

    public static string StepForester => Lang.T("help.step.forester");

    public static string StepTools => Lang.T("help.step.tools");

    public static string StepFoodStock => Lang.T("help.step.foodStock");

    public static string HelpTipFields(int cells, int people) => Lang.F("help.tip.fields", cells, people);

    public static string HelpTipSoil(int cost, int recovery, int manureRadius, int manure) =>
        Lang.F("help.tip.soil", cost, recovery, manureRadius, manure);

    public static string HelpTips => Lang.T("help.tips");

    public static string[] HelpTipLines =>
    [
        Lang.T("help.tip.winter"),
        Lang.T("help.tip.limits"),
        Lang.T("help.tip.unlock"),
        Lang.T("help.tip.demands"),
        Lang.T("help.tip.skills"),
        Lang.T("help.tip.workers"),
        Lang.T("help.tip.inspect"),
        Lang.T("help.tip.icons"),
        Lang.T("help.tip.food"),
        Lang.T("help.tip.disasters"),
    ];

    /// <summary>Every rebindable action with its name, in the order the help and the options list them.</summary>
    public static (string Action, string Label)[] ActionLabels =>
    [
        (InputActions.CameraForward, Lang.T("action.cameraForward")),
        (InputActions.CameraBack, Lang.T("action.cameraBack")),
        (InputActions.CameraLeft, Lang.T("action.cameraLeft")),
        (InputActions.CameraRight, Lang.T("action.cameraRight")),
        (InputActions.CameraRotateLeft, Lang.T("action.rotateLeft")),
        (InputActions.CameraRotateRight, Lang.T("action.rotateRight")),
        (InputActions.CameraZoomIn, Lang.T("action.zoomIn")),
        (InputActions.CameraZoomOut, Lang.T("action.zoomOut")),
        (InputActions.FollowSelected, Lang.T("action.followSelected")),
        (InputActions.Pause, Lang.T("action.pause")),
        (InputActions.Speed1, Lang.T("action.speed1")),
        (InputActions.Speed2, Lang.T("action.speed2")),
        (InputActions.Speed3, Lang.T("action.speed3")),
        (InputActions.ToolGather, Lang.T("action.gather")),
        (InputActions.ToolCancelGather, Lang.T("action.cancelGather")),
        (InputActions.ToolStockpile, Lang.T("action.stockpile")),
        (InputActions.ToolHouse, Lang.T("action.house")),
        (InputActions.ToolRoad, Lang.T("action.road")),
        (InputActions.Rotate, Lang.T("action.rotateBuilding")),
        (InputActions.CycleOverlay, Lang.T("action.overlay")),
        (InputActions.ToggleGrid, Lang.T("action.grid")),
        (InputActions.ToggleProfessions, Lang.T("action.professions")),
        (InputActions.ToggleEventLog, Lang.T("action.events")),
        (InputActions.ToggleStatistics, Lang.T("action.statistics")),
        (InputActions.ToggleVillage, Lang.T("action.village")),
        (InputActions.ToggleAchievements, Lang.T("action.achievements")),
        (InputActions.ToggleHelp, Lang.T("action.help")),
        (InputActions.QuickSave, Lang.T("action.quickSave")),
        (InputActions.QuickLoad, Lang.T("action.quickLoad")),
        (InputActions.ToggleDebug, Lang.T("action.debugPanel")),
        (InputActions.Menu, Lang.T("action.menu")),
    ];

    public static string[] MouseHelp =>
    [
        Lang.T("mouse.select"),
        Lang.T("mouse.back"),
        Lang.T("mouse.pan"),
        Lang.T("mouse.zoom"),
    ];

    /// <summary>The name of a key in the current language; keys without a name keep their own.</summary>
    public static string KeyName(string key) => key switch
    {
        "Up" => Lang.T("key.up"),
        "Down" => Lang.T("key.down"),
        "Left" => Lang.T("key.left"),
        "Right" => Lang.T("key.right"),
        "Space" => Lang.T("key.space"),
        "Escape" => Lang.T("key.escape"),
        "Equal" => "=",
        "Minus" => "-",
        "Kp Add" => Lang.T("key.keypadAdd"),
        "Kp Subtract" => Lang.T("key.keypadSubtract"),
        "Enter" => Lang.T("key.enter"),
        "Backspace" => Lang.T("key.backspace"),
        "Tab" => Lang.T("key.tab"),
        _ => key,
    };

    // --- Statistics (task 7.1) ----------------------------------------------------------------

    public static string StatisticsTitle => Lang.T("stats.title");

    public static string StatisticsClose => Lang.T("stats.close");

    public static string StatisticsNote => Lang.T("stats.note");

    // Achievements (task 14.3): the window, its notice and the time of each win.
    public static string SkillsButton(int free) => free > 0 ? Lang.F("skills.buttonFree", free) : Lang.T("skills.button");

    public static string SkillsTitle => Lang.T("skills.title");

    public static string SkillsClose => Lang.T("skills.close");

    public static string SkillsNote(int people) => Lang.F("skills.note", people);

    public static string SkillsTokens(int free, int spent, int earned) => Lang.F("skills.tokens", free, spent, earned);

    public static string SkillsNext(int next, int people) => Lang.F("skills.next", next, people);

    public static string SkillsCostShort(int cost) => Lang.F("skills.costShort", cost);

    public static string SkillsBuy(int cost) => Lang.F(cost == 1 ? "skills.buy1" : "skills.buy", cost);

    public static string SkillsLevel(int level, string branch) => Lang.F("skills.level", level, branch);

    public static string SkillsEffect(string effect) => Lang.F("skills.effect", effect);

    public static string SkillsOwned => Lang.T("skills.owned");

    public static string SkillsAvailable(int cost, int free) => Lang.F("skills.available", cost, free);

    public static string SkillsPick => Lang.T("skills.pick");

    public static string SkillsInfo => Lang.T("skills.info");

    public static string SkillsPairsActive(int pairs) => Lang.F("skills.pairsActive", pairs);

    public static string SkillsPair(string name, string partner, string bonus, string where) => Lang.F("skills.pair", name, partner, bonus, where);

    public static string SkillsPairOn => Lang.T("skills.pairOn");

    public static string SkillsPairSamePath => Lang.T("skills.pairSamePath");

    public static string SkillsPairOtherPath => Lang.T("skills.pairOtherPath");

    public static string SkillsConfirm => Lang.T("skills.confirm");

    public static string SkillsReason(Sim.Progress.SkillBuyResult reason) => reason switch
    {
        Sim.Progress.SkillBuyResult.OtherBranch => Lang.T("skills.otherBranch"),
        Sim.Progress.SkillBuyResult.NeedsParent => Lang.T("skills.needsParent"),
        Sim.Progress.SkillBuyResult.FinishAPathFirst => Lang.T("skills.finishFirst"),
        _ => Lang.T("skills.noTokens"),
    };

    public static string SkillTokenEarned(int free) => Lang.F("event.skillToken", free);

    public static string DemandsButton => Lang.T("demands.button");

    public static string DemandsTitle => Lang.T("demands.title");

    public static string DemandsClose => Lang.T("demands.close");

    public static string DemandsNote(int penalty) => Lang.F("demands.note", penalty);

    public static string DemandsSummary(int people, int unhappy) => Lang.F("demands.summary", people, unhappy);

    public static string DemandsFrom(int people) => Lang.F("demands.from", people);

    public static string DemandsMet(int met, int adults) => Lang.F("demands.met", met, adults);

    public static string DemandsNotYet => Lang.T("demands.notYet");

    public static string VillagerUnmet(string demands) => Lang.F("villager.unmet", demands);

    public static string LimitsButton => Lang.T("limits.button");

    public static string LimitsTitle => Lang.T("limits.title");

    public static string LimitsNote => Lang.T("limits.note");

    public static string LimitsNone => Lang.T("limits.none");

    public static string LimitsRemove => Lang.T("limits.remove");

    public static string LimitsClose => Lang.T("limits.close");

    public static string LimitsStored(int amount) => Lang.F("limits.stored", amount);


    public static string AchievementsButton => Lang.T("achievements.button");

    public static string AchievementsTitle => Lang.T("achievements.title");

    public static string AchievementsClose => Lang.T("achievements.close");

    public static string AchievementsNote => Lang.T("achievements.note");

    public static string AchievementNotWon => Lang.T("achievements.notWon");

    public static string AchievementWonElsewhere => Lang.T("achievements.elsewhere");

    /// <summary>When an achievement was won: the year and the month (0 is early spring, as the calendar).</summary>
    public static string AchievementWonAt(int year, int month) => Lang.F("achievements.wonAt", year, Month(month).ToLowerInvariant());

    public static string AchievementProgress(int now, int needed) => Lang.F("achievements.progress", now, needed);

    public static string AchievementsSummary(int thisGame, int total, int everywhere) => Lang.F("achievements.summary", thisGame, total, everywhere);

    /// <summary>The notice and log line of an achievement won.</summary>
    public static string AchievementWon(string name) => Lang.F("achievements.notice", name);

    public static string StatTitle(Sim.Statistics.StatSeries series) => series switch
    {
        Sim.Statistics.StatSeries.Population => Lang.T("stats.population"),
        Sim.Statistics.StatSeries.Food => Lang.T("stats.food"),
        Sim.Statistics.StatSeries.Firewood => Lang.T("stats.firewood"),
        Sim.Statistics.StatSeries.Happiness => Lang.T("stats.happiness"),
        Sim.Statistics.StatSeries.Health => Lang.T("stats.health"),
        Sim.Statistics.StatSeries.Adults => Lang.T("stats.adults"),
        Sim.Statistics.StatSeries.Students => Lang.T("stats.students"),
        Sim.Statistics.StatSeries.Children => Lang.T("stats.children"),
        _ => Lang.T("stats.tools"),
    };

    /// <summary>A range of years in the town hall's charts: "1 year", "5 years".</summary>
    public static string RangeYears(int years) => years == 1 ? Lang.T("townHall.yearOne") : Lang.F("townHall.years", years);

    public static string StatValue(int now, int max) => Lang.F("stats.value", now, max);

    /// <summary>Axis labels: 950, 1,2 mil, 15 mil (or 1.2k, 15k).</summary>
    public static string Compact(int value) => value switch
    {
        < 1000 => value.ToString(System.Globalization.CultureInfo.InvariantCulture),
        < 10000 => Lang.F("chart.thousands", value / 1000f),
        _ => Lang.F("chart.thousandsWhole", value / 1000),
    };

    public static string YearMark(int year) => Lang.F("chart.year", year);

    // --- Options (task 7.4) -------------------------------------------------------------------

    public static string OptionsTitle => Lang.T("options.title");

    public static string OptionsDone => Lang.T("options.done");

    public static string OptionsGraphicsTab => Lang.T("options.tab.graphics");

    public static string OptionsSoundTab => Lang.T("options.tab.sound");

    public static string OptionsKeysTab => Lang.T("options.tab.keys");

    public static string OptionsQuality => Lang.T("options.quality");

    public static string OptionsFullscreen => Lang.T("options.fullscreen");

    public static string OptionsVSync => Lang.T("options.vsync");

    public static string OptionsIcons => Lang.T("options.icons");

    /// <summary>In the order of <see cref="IconSize"/>.</summary>
    public static string[] IconSizeNames =>
        [Lang.T("options.iconsHidden"), Lang.T("options.iconsSmall"), Lang.T("options.iconsNormal"), Lang.T("options.iconsLarge")];

    public static string QualityNote => Lang.T("options.qualityNote");

    public static string PressAKey => Lang.T("options.pressAKey");

    public static string ResetKeys => Lang.T("options.resetKeys");

    public static string KeysNote => Lang.T("options.keysNote");

    public static string[] QualityNames =>
    [
        Lang.T("quality.low"),
        Lang.T("quality.medium"),
        Lang.T("quality.high"),
    ];

    public static string BusName(Audio.AudioBus bus) => bus switch
    {
        Audio.AudioBus.Master => Lang.T("bus.master"),
        Audio.AudioBus.Ambience => Lang.T("bus.ambience"),
        Audio.AudioBus.Effects => Lang.T("bus.effects"),
        _ => Lang.T("bus.interface"),
    };

    // --- Pause menu ---------------------------------------------------------------------------

    public static string MenuResume => Lang.T("pause.resume");

    public static string MenuSave => Lang.T("pause.save");

    public static string MenuLoad => Lang.T("menu.load");

    public static string MenuOptions => Lang.T("menu.options");

    public static string MenuMainMenu => Lang.T("pause.mainMenu");

    public static string MenuQuit => Lang.T("pause.quit");

    /// <summary>The name of a month: the three months of each season, as the original's calendar.</summary>
    public static string Month(int month) => Math.Clamp(month, 0, 11) switch
    {
        0 => Lang.T("month.0"),
        1 => Lang.T("month.1"),
        2 => Lang.T("month.2"),
        3 => Lang.T("month.3"),
        4 => Lang.T("month.4"),
        5 => Lang.T("month.5"),
        6 => Lang.T("month.6"),
        7 => Lang.T("month.7"),
        8 => Lang.T("month.8"),
        9 => Lang.T("month.9"),
        10 => Lang.T("month.10"),
        _ => Lang.T("month.11"),
    };

    private static readonly string[] VillageNames =
    [
        "Vale Escuro", "Pedra Alta", "Ribeira Funda", "Souto Velho", "Carvalhal", "Fonte Fria",
        "Monte Sereno", "Lameiras", "Vau do Rio", "Pinhal Novo", "Penedo", "Castanheira",
    ];

    /// <summary>Short date for the event log: "Ano 2, Inverno".</summary>
    public static string Date(int year, int month) => Lang.F("date.short", year, Month(month).ToLowerInvariant());

    public static string MoreOf(Sim.Villagers.Profession profession) => Lang.F("action.more", Profession(profession).ToLowerInvariant());

    public static string FewerOf(Sim.Villagers.Profession profession) => Lang.F("action.fewer", Profession(profession).ToLowerInvariant());

    public static string Death(string name, Sim.Villagers.DeathCause cause) => cause switch
    {
        Sim.Villagers.DeathCause.Starvation => Lang.F("death.starvation", name),
        Sim.Villagers.DeathCause.Cold => Lang.F("death.cold", name),
        Sim.Villagers.DeathCause.OldAge => Lang.F("death.oldAge", name),
        Sim.Villagers.DeathCause.Accident => Lang.F("death.accident", name),
        Sim.Villagers.DeathCause.Disease => Lang.F("death.disease", name),
        Sim.Villagers.DeathCause.Tornado => Lang.F("death.tornado", name),
        _ => Lang.F("death.other", name),
    };

    // --- End of the game (task 32.1) -------------------------------------------------------------

    public static string EndTitle => Lang.T("end.title");

    public static string EndCause(Sim.Villagers.DeathCause cause) => cause switch
    {
        Sim.Villagers.DeathCause.Starvation => Lang.T("end.cause.starvation"),
        Sim.Villagers.DeathCause.Cold => Lang.T("end.cause.cold"),
        Sim.Villagers.DeathCause.OldAge => Lang.T("end.cause.oldAge"),
        Sim.Villagers.DeathCause.Accident => Lang.T("end.cause.accident"),
        Sim.Villagers.DeathCause.Disease => Lang.T("end.cause.disease"),
        Sim.Villagers.DeathCause.Tornado => Lang.T("end.cause.tornado"),
        _ => Lang.T("end.cause.other"),
    };

    public static string EndPeople(int peak) => Lang.F("end.people", peak);

    public static string EndYears(int years) => Lang.F(years == 1 ? "end.yearsOne" : "end.years", years);

    public static string EndAchievements => Lang.T("end.achievements");

    public static string EndStock => Lang.T("end.stock");

    public static string EndTotal => Lang.T("end.total");

    public static string EndPoints(int points) => Lang.F("end.points", points);

    public static string EndNewRecord => Lang.T("end.newRecord");

    public static string EndBest(int best, string level, string climate) =>
        best > 0 ? Lang.F("end.best", best, level, climate) : Lang.F("end.firstScore", level, climate);

    public static string EndKeepWatching => Lang.T("end.keepWatching");

    public static string EndNewGame => Lang.T("menu.newGame");

    public static string Completed(string building) => Lang.F("event.completed", building);

    public static string Born(string name, Sim.Villagers.Sex sex) =>
        Lang.F(sex == Sim.Villagers.Sex.Female ? "event.bornGirl" : "event.bornBoy", name);

    /// <summary>A life stage, in the grammar of the sex: "menina", "idoso"...</summary>
    public static string Stage(Sim.Villagers.LifeStage stage, Sim.Villagers.Sex sex) => (stage, sex) switch
    {
        (Sim.Villagers.LifeStage.Child, Sim.Villagers.Sex.Female) => Lang.T("stage.girl"),
        (Sim.Villagers.LifeStage.Child, _) => Lang.T("stage.boy"),
        (Sim.Villagers.LifeStage.Elder, Sim.Villagers.Sex.Female) => Lang.T("stage.elderWoman"),
        (Sim.Villagers.LifeStage.Elder, _) => Lang.T("stage.elderMan"),
        (_, Sim.Villagers.Sex.Female) => Lang.T("stage.woman"),
        _ => Lang.T("stage.man"),
    };

    /// <summary>"1 ano", "3 anos" (or "1 year", "3 years").</summary>
    public static string Years(int years) => Lang.F(years == 1 ? "count.year" : "count.years", years);

    /// <summary>"1 dia", "3 dias" (or "1 day", "3 days").</summary>
    public static string DayCount(long days) => Lang.F(days == 1 ? "count.day" : "count.days", days);

    /// <summary>"1 aldeão", "3 aldeões" (or "1 villager", "3 villagers").</summary>
    public static string Villagers(int count) => Lang.F(count == 1 ? "count.villager" : "count.villagers", count);

    /// <summary>A duration in game days ("meio dia", "1 dia", "3 dias").</summary>
    public static string Days(int ticks, int ticksPerDay)
    {
        float days = (float)ticks / ticksPerDay;
        return days < 0.75f ? Lang.T("duration.halfDay") : DayCount((long)MathF.Round(days));
    }

    /// <summary>A 0-to-max value as a rounded percentage.</summary>
    public static string Percent(int value, int max) => Lang.F("percent", max <= 0 ? 0 : value * 100 / max);

    public static string Winter(WinterSeverity winter) => winter switch
    {
        WinterSeverity.Harsh => Lang.T("winter.harsh"),
        WinterSeverity.Mild => Lang.T("winter.mild"),
        _ => Lang.T("winter.normal"),
    };

    public static string Summer(SummerKind summer) => summer switch
    {
        SummerKind.Dry => Lang.T("summer.dry"),
        SummerKind.Wet => Lang.T("summer.wet"),
        _ => Lang.T("summer.normal"),
    };

    public static string Terrain(TerrainType terrain) => terrain switch
    {
        TerrainType.Grass => Lang.T("terrain.grass"),
        TerrainType.Shore => Lang.T("terrain.shore"),
        TerrainType.Water => Lang.T("terrain.water"),
        TerrainType.Mountain => Lang.T("terrain.mountain"),
        TerrainType.Pit => Lang.T("terrain.pit"),
        _ => "?",
    };

    public static string Feature(FeatureKind kind) => kind switch
    {
        FeatureKind.Conifer => Lang.T("feature.conifer"),
        FeatureKind.Broadleaf => Lang.T("feature.broadleaf"),
        FeatureKind.BerryBush => Lang.T("feature.berryBush"),
        FeatureKind.Stone => Lang.T("feature.stone"),
        FeatureKind.IronOre => Lang.T("feature.ironOre"),
        _ => Lang.T("feature.none"),
    };

    public static string TreeStage(TreeStage stage) => stage switch
    {
        Sim.World.TreeStage.Sapling => Lang.T("tree.sapling"),
        Sim.World.TreeStage.Young => Lang.T("tree.young"),
        Sim.World.TreeStage.Mature => Lang.T("tree.mature"),
        _ => Lang.T("tree.old"),
    };

    public static string Activity(Sim.Villagers.Activity activity) => activity switch
    {
        Sim.Villagers.Activity.WalkingToWork => Lang.T("activity.walkingToWork"),
        Sim.Villagers.Activity.Working => Lang.T("activity.working"),
        Sim.Villagers.Activity.Carrying => Lang.T("activity.carrying"),
        Sim.Villagers.Activity.WaitingForPath => Lang.T("activity.waitingForPath"),
        Sim.Villagers.Activity.FetchingMaterials => Lang.T("activity.fetchingMaterials"),
        Sim.Villagers.Activity.DeliveringMaterials => Lang.T("activity.deliveringMaterials"),
        Sim.Villagers.Activity.Building => Lang.T("activity.building"),
        Sim.Villagers.Activity.GoingToEat => Lang.T("activity.goingToEat"),
        Sim.Villagers.Activity.Eating => Lang.T("activity.eating"),
        Sim.Villagers.Activity.WarmingUp => Lang.T("activity.warmingUp"),
        Sim.Villagers.Activity.StockingHome => Lang.T("activity.stockingHome"),
        Sim.Villagers.Activity.FetchingTool => Lang.T("activity.fetchingTool"),
        Sim.Villagers.Activity.Hunting => Lang.T("activity.hunting"),
        Sim.Villagers.Activity.Sowing => Lang.T("activity.sowing"),
        Sim.Villagers.Activity.Reaping => Lang.T("activity.reaping"),
        Sim.Villagers.Activity.Fishing => Lang.T("activity.fishing"),
        Sim.Villagers.Activity.Herding => Lang.T("activity.herding"),
        Sim.Villagers.Activity.Digging => Lang.T("activity.digging"),
        Sim.Villagers.Activity.Resting => Lang.T("activity.resting"),
        Sim.Villagers.Activity.Drinking => Lang.T("activity.drinking"),
        Sim.Villagers.Activity.GatheringHerbs => Lang.T("activity.gatheringHerbs"),
        Sim.Villagers.Activity.TakingHerbs => Lang.T("activity.takingHerbs"),
        Sim.Villagers.Activity.Ill => Lang.T("activity.ill"),
        Sim.Villagers.Activity.InHospital => Lang.T("activity.inHospital"),
        Sim.Villagers.Activity.Studying => Lang.T("activity.studying"),
        Sim.Villagers.Activity.FightingFire => Lang.T("activity.fightingFire"),
        _ => Lang.T("activity.none"),
    };

    public static string Free => Lang.T("activity.free");

    public static string Profession(Sim.Villagers.Profession profession) => profession switch
    {
        Sim.Villagers.Profession.Builder => Lang.T("profession.builder"),
        Sim.Villagers.Profession.Gatherer => Lang.T("profession.gatherer"),
        Sim.Villagers.Profession.Hunter => Lang.T("profession.hunter"),
        Sim.Villagers.Profession.WoodCutter => Lang.T("profession.woodCutter"),
        Sim.Villagers.Profession.Blacksmith => Lang.T("profession.blacksmith"),
        Sim.Villagers.Profession.Forester => Lang.T("profession.forester"),
        Sim.Villagers.Profession.Farmer => Lang.T("profession.farmer"),
        Sim.Villagers.Profession.Fisher => Lang.T("profession.fisher"),
        Sim.Villagers.Profession.Herder => Lang.T("profession.herder"),
        Sim.Villagers.Profession.Miner => Lang.T("profession.miner"),
        Sim.Villagers.Profession.Stonecutter => Lang.T("profession.stonecutter"),
        Sim.Villagers.Profession.Tailor => Lang.T("profession.tailor"),
        Sim.Villagers.Profession.Cleric => Lang.T("profession.cleric"),
        Sim.Villagers.Profession.Brewer => Lang.T("profession.brewer"),
        Sim.Villagers.Profession.Herbalist => Lang.T("profession.herbalist"),
        Sim.Villagers.Profession.Physician => Lang.T("profession.physician"),
        Sim.Villagers.Profession.Vendor => Lang.T("profession.vendor"),
        Sim.Villagers.Profession.Trader => Lang.T("profession.trader"),
        Sim.Villagers.Profession.Teacher => Lang.T("profession.teacher"),
        _ => Lang.T("profession.laborer"),
    };

    public static string Style(TerrainStyle style) => style == TerrainStyle.Mountains ? Lang.T("style.mountains") : Lang.T("style.valleys");

    /// <summary>A village name, drawn at random for a new game (proper names, the same in every language).</summary>
    public static string RandomVillageName(Random random) => VillageNames[random.Next(VillageNames.Length)];
}

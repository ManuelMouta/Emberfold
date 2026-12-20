using Emberfold.Sim.Animals;
using Emberfold.Sim.Buildings;
using Emberfold.Sim.Climate;
using Emberfold.Sim.Core;
using Emberfold.Sim.Data;
using Emberfold.Sim.Diagnostics;
using Emberfold.Sim.Ecology;
using Emberfold.Sim.Navigation;
using Emberfold.Sim.Tasks;
using Emberfold.Sim.Time;
using Emberfold.Sim.Villagers;
using Emberfold.Sim.World;

namespace Emberfold.Sim;

/// <summary>Choices made on the "new game" screen. Stored in save files.</summary>
public sealed record NewGameParams(
    MapGenParams Map,
    string ClimateId = "fair",
    string DifficultyId = "medium",
    string VillageName = "Nova Aldeia",
    bool Disasters = false,
    bool PerishableFood = false);

/// <summary>
/// The whole game state plus the fixed-step update that advances it.
/// </summary>
/// <remarks>
/// Rules that keep the simulation deterministic and testable:
/// <list type="bullet">
/// <item>It never references the engine, the clock of the computer or the frame rate
/// (the only exception is <see cref="Timings"/>, which is diagnostic and never read back).</item>
/// <item>The outside world changes it only through <see cref="Commands"/>.</item>
/// <item>The outside world learns about it by reading state and <see cref="Events"/>.</item>
/// <item>Systems run in the fixed order written in <see cref="Tick"/>.</item>
/// </list>
/// </remarks>
public sealed class Simulation
{
    private Simulation(GameData data, NewGameParams parameters, WorldGrid grid, int startX, int startY)
    {
        Data = data;
        Params = parameters;
        Grid = grid;
        StartX = startX;
        StartY = startY;
        Clock = new SimClock(data.Config.Time);
        Climate = new ClimateSystem(data.Climate(parameters.ClimateId), parameters.Map.Seed);
        Ecology = new EcologySystem(data.Config.Ecology, parameters.Map.Seed);
        Deer = new DeerSystem(data.Config.Deer, parameters.Map.Seed);
        Fish = new Fishing.FishSystem(data.Config.Fish);
        Navigation = new NavMap(grid);
        Coarse = new CoarseGraph(Navigation);
        Buildings = new BuildingStore(data, grid, Navigation);
        Tasks = new TaskBoard(grid);
        Villagers = new VillagerSystem(data, grid, Navigation, Coarse, Buildings, Tasks, parameters.Map.Seed);
        Villagers.SetDifficulty(data.Difficulty(parameters.DifficultyId));
        Construction = new ConstructionSystem(data, grid, Navigation, Buildings, Tasks, Villagers.Store, Events);
        Ruins = new Disasters.RuinsSystem(data, Buildings);
        Wear = new Buildings.WearSystem(data, Buildings);
        Villagers.Wear = Wear;
        Limits = new Buildings.ProductionLimits(data, Buildings);
        DifficultyDef level = data.Difficulty(parameters.DifficultyId);
        SkillTree = new Progress.SkillTree(data.Config.SkillTree, (level.Families * 2) + level.Children);
        Unlocks = new Buildings.UnlockSystem(data, Buildings, data.Difficulty(parameters.DifficultyId).UnlockPercent);
        Trade = new Trade.TradeSystem(data, Buildings, parameters.Map.Seed);
        Villagers.Trade = Trade;
        Nomads = new Villagers.NomadSystem(data, Buildings, Villagers, parameters.Map.Seed);
        Fire = new Disasters.FireSystem(data, grid, Buildings, Tasks, parameters.Disasters, parameters.Map.Seed);
        Fire.Destroy = (slot, tick) =>
        {
            Ruins.Record(slot);
            Construction.Destroy(slot, tick);
        };
        Villagers.Fire = Fire;
        Tornado = new Disasters.TornadoSystem(data, grid, Buildings, Tasks, Villagers, Deer, parameters.Disasters, parameters.Map.Seed);
        Tornado.Destroy = (slot, tick) =>
        {
            Ruins.Record(slot);
            Construction.Destroy(slot, tick);
        };
        Blight = new Disasters.BlightSystem(data, Buildings, parameters.Disasters, parameters.Map.Seed);
        Fire.FrequencyPercent = Tornado.FrequencyPercent = Blight.FrequencyPercent = data.Difficulty(parameters.DifficultyId).DisasterPercent;
        Achievements = new Achievements.AchievementSystem(data);
        Spoilage = new Buildings.SpoilageSystem(data, Buildings, data.Climate(parameters.ClimateId), parameters.PerishableFood);
        Nomads.Joined = Achievements.AddNomads;
        Villagers.Construction = Construction;
        Villagers.Events = Events;
        Villagers.Deer = Deer;
        Villagers.Fish = Fish;
        Villagers.Seeds = Seeds;
        Villagers.Tree = SkillTree;
        Buildings.Tree = SkillTree;
        Spoilage.Tree = SkillTree;
        Blight.Tree = SkillTree;
        Fire.Tree = SkillTree;
        Ecology.Tree = SkillTree;
        Trade.Tree = SkillTree;
        Villagers.Limits = Limits;
        End = new Progress.VillageEnd(data.Config.Legacy);
        Villagers.End = End;
        Villagers.Climate = Climate;
        Ecology.Occupancy = Buildings.Occupancy;
        Ecology.GatherMarks = Tasks;
    }

    public GameData Data { get; }

    public NewGameParams Params { get; }

    public WorldGrid Grid { get; }

    public SimClock Clock { get; }

    public ClimateSystem Climate { get; }

    public EcologySystem Ecology { get; }

    public DeerSystem Deer { get; }

    /// <summary>The crops the village knows how to sow.</summary>
    public Farming.SeedBank Seeds { get; } = new();

    /// <summary>Fish in the water, per map chunk.</summary>
    public Fishing.FishSystem Fish { get; }

    public NavMap Navigation { get; }

    /// <summary>Walking-distance estimates. Derived from the map; not saved.</summary>
    public CoarseGraph Coarse { get; }

    public BuildingStore Buildings { get; }

    public TaskBoard Tasks { get; }

    public VillagerSystem Villagers { get; }

    /// <summary>Moves construction sites through their states. Holds no state of its own.</summary>
    public ConstructionSystem Construction { get; }

    public CommandQueue Commands { get; } = new();

    /// <summary>Monthly history of the village, for the statistics charts.</summary>
    public Statistics.VillageStatistics Statistics { get; } = new();

    /// <summary>Nomads asking to join (task 12.3).</summary>
    public Villagers.NomadSystem Nomads { get; }

    /// <summary>Food going off, when perishable food is on (task 14.4).</summary>
    public Buildings.SpoilageSystem Spoilage { get; }

    public Disasters.RuinsSystem Ruins { get; }

    /// <summary>The wear of buildings (task 32.6); their condition is saved in <see cref="Buildings"/>.</summary>
    public Buildings.WearSystem Wear { get; }

    /// <summary>The production limits the player set.</summary>
    public Buildings.ProductionLimits Limits { get; }

    /// <summary>The village's skill tree (task 21.8).</summary>
    public Progress.SkillTree SkillTree { get; }

    /// <summary>Whether the village is lost, and what it leaves behind (task 32.1).</summary>
    public Progress.VillageEnd End { get; }

    /// <summary>Which buildings the village can build (task 21.4).</summary>
    public Buildings.UnlockSystem Unlocks { get; }

    /// <summary>Optional goals (task 14.3).</summary>
    public Achievements.AchievementSystem Achievements { get; }

    /// <summary>Fires (task 13.1).</summary>
    public Disasters.FireSystem Fire { get; }

    /// <summary>Tornadoes (task 13.2).</summary>
    public Disasters.TornadoSystem Tornado { get; }

    /// <summary>Crop blight and livestock sickness (task 13.3).</summary>
    public Disasters.BlightSystem Blight { get; }

    /// <summary>Trading posts and merchants (tasks 11.2 and 11.3).</summary>
    public Trade.TradeSystem Trade { get; }

    public EventBuffer Events { get; } = new();

    /// <summary>Time spent per system. Diagnostic only; not part of the game state.</summary>
    public SimTimings Timings { get; } = new();

    /// <summary>Cell where the settlers start (it may end up under the cart).</summary>
    public int StartX { get; }

    public int StartY { get; }

    /// <summary>
    /// A walkable cell at the heart of the settlement (beside the settlers'
    /// cart): the reference point for "can the village reach this?".
    /// </summary>
    public int SettlementCell
    {
        get
        {
            int start = Grid.Index(StartX, StartY);
            for (int slot = 0; slot < Buildings.Slots.HighWater; slot++)
            {
                if (Buildings.Slots.IsAlive(slot) && Buildings.DefOf(slot).Id == GameData.SettlersCartId)
                {
                    int access = Buildings.NearestFreeCell(slot, start);
                    return access >= 0 ? access : start;
                }
            }

            return start;
        }
    }

    public static Simulation CreateNew(GameData data, NewGameParams parameters)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(parameters);
        if (!data.HasClimate(parameters.ClimateId))
        {
            throw new ArgumentException($"Unknown climate '{parameters.ClimateId}'.", nameof(parameters));
        }

        if (!data.HasDifficulty(parameters.DifficultyId))
        {
            throw new ArgumentException($"Unknown difficulty '{parameters.DifficultyId}'.", nameof(parameters));
        }

        GeneratedMap map = MapGenerator.Generate(parameters.Map);
        var simulation = new Simulation(data, parameters, map.Grid, map.StartX, map.StartY);
        simulation.Ecology.SetCapacityFromMap(map.Grid);
        simulation.Climate.StartYear();
        simulation.Climate.UpdateDay(simulation.Clock);
        Settlement.Arrive(simulation);
        simulation.Deer.Populate(simulation.Grid, simulation.Navigation, simulation.SettlementCell);
        simulation.Fish.Initialize(simulation.Grid, fill: true);
        simulation.Seeds.StartWith(data.Config, data.Difficulty(parameters.DifficultyId));
        simulation.SkillTree.Shuffle(parameters.Map.Seed); // a different tree in every game
        simulation.RecordStatistics(); // month 0: what the settlers brought
        simulation.Unlocks.UpdateDay(simulation.Villagers.Store.Slots.Count, 0, null); // what the start already meets, quietly
        return simulation;
    }

    /// <summary>
    /// A simulation on a hand-made map with nobody on it, for exact scenario tests.
    /// </summary>
    internal static Simulation CreateEmpty(GameData data, WorldGrid grid, string climateId = "mild", bool disasters = false, bool perishable = false, int frequencyPercent = 100)
    {
        var parameters = new NewGameParams(new MapGenParams(1, grid.Width, grid.Height), climateId, "easy", "Teste", disasters, perishable); // Easy has the base rules of appetite and illness (task 16.1); disasters at the base chance
        var simulation = new Simulation(data, parameters, grid, grid.Width / 2, grid.Height / 2);
        simulation.Fire.FrequencyPercent = simulation.Tornado.FrequencyPercent = simulation.Blight.FrequencyPercent = frequencyPercent;
        simulation.Ecology.SetCapacityFromMap(grid);
        simulation.Fish.Initialize(grid, fill: true);
        simulation.Climate.StartYear();
        simulation.Climate.UpdateDay(simulation.Clock);
        simulation.Unlocks.OpenAll();
        return simulation;
    }

    /// <summary>
    /// Plays a game again from the start, applying each logged command at the
    /// tick it was originally applied, and stops at <paramref name="untilTick"/>.
    /// The result must match the original game exactly; this is how determinism
    /// is checked on real play sessions.
    /// </summary>
    public static Simulation Replay(GameData data, NewGameParams parameters, IReadOnlyList<LoggedCommand> log, long untilTick)
    {
        ArgumentNullException.ThrowIfNull(log);
        Simulation simulation = CreateNew(data, parameters);
        int next = 0;
        while (simulation.Clock.Tick < untilTick)
        {
            while (next < log.Count && log[next].Tick == simulation.Clock.Tick)
            {
                simulation.Commands.Enqueue(log[next].Command);
                next++;
            }

            if (next < log.Count && log[next].Tick < simulation.Clock.Tick)
            {
                throw new InvalidOperationException("The command log is not in tick order.");
            }

            simulation.Tick();
        }

        // Orders given while paused at the last tick: applied, with no time passing.
        while (next < log.Count && log[next].Tick == untilTick)
        {
            simulation.Commands.Enqueue(log[next].Command);
            next++;
        }

        simulation.ApplyCommands();
        return simulation;
    }

    /// <summary>Rebuilds a simulation around state read from a save file.</summary>
    internal static Simulation Restore(GameData data, NewGameParams parameters, WorldGrid grid, int startX, int startY) =>
        new(data, parameters, grid, startX, startY);

    /// <summary>
    /// Applies the orders waiting without letting time pass, so that they work
    /// while the game is paused. The next <see cref="Tick"/> would have applied
    /// them at this same point, so the game comes out the same either way.
    /// </summary>
    public void ApplyCommands() => Commands.ApplyAll(this);

    /// <summary>Advances the game by one fixed step.</summary>
    public void Tick()
    {
        long tickStart = SimTimings.Now();

        long start = tickStart;
        Villagers.ForgetTickCaches();
        Commands.ApplyAll(this);
        Timings.Record(SimSystem.Commands, start);

        Clock.Advance();

        start = SimTimings.Now();
        if (Clock.IsStartOfDay)
        {
            if (Clock.IsStartOfYear)
            {
                Climate.StartYear();
                Events.Add(new SimEvent(SimEventType.YearStarted, Clock.Tick, Clock.Year));
            }

            if (Clock.IsStartOfMonth)
            {
                Spoilage.UpdateMonth(Clock.Tick, Clock.Month, Events);
                Events.Add(new SimEvent(SimEventType.MonthStarted, Clock.Tick, Clock.Month));
                Deer.StartMonth(Clock.Month, Climate.Winter == WinterSeverity.Harsh, Grid);
                RecordStatistics();
                if (Clock.Month == Data.Config.Farming.SoilWarningMonth)
                {
                    Farming.FarmingSystem.RestFieldsByThemselves(Buildings, Grid, Data.Config.Farming);
                    Farming.FarmingSystem.WarnAboutSoil(Buildings, Grid, Data.Config.Farming, Clock.Tick, Events);
                }
            }

            Climate.UpdateDay(Clock);
            Fish.UpdateDay();
            Farming.FarmingSystem.UpdateDay(Buildings, Grid, Data.Config.Farming, Clock.Month, Clock.IsStartOfYear, (int)MathF.Floor(Climate.TemperatureC));
            Farming.OrchardSystem.UpdateDay(Buildings, Data.Config, Seeds, Clock.IsStartOfYear, (int)MathF.Floor(Climate.TemperatureC));
            Farming.LivestockSystem.UpdateDay(Buildings, Grid, Data.Config, Seeds, Clock.IsStartOfYear, SkillTree);
            Blight.UpdateDay(Clock.Tick, Clock.IsStartOfYear, Events);
            Trade.UpdateDay(Clock.Tick, Data.Config.Time.TicksPerDay, Seeds, Events, Villagers.IllnessFromVisitors);
            Nomads.UpdateDay(Clock.Tick, Data.Config.Time.TicksPerDay, Events);
            Fire.UpdateDay(Clock.Tick, Events);
            Tornado.UpdateDay(Clock.Tick, Events);
            Ruins.UpdateDay(Clock.Tick, Events, Construction);
            Wear.UpdateDay(Clock.Tick, Events, Ruins, Construction);
            Unlocks.UpdateDay(Villagers.Store.Slots.Count, Clock.Tick, Events);
            SkillTree.UpdateDay(Villagers.Store.Slots.Count, Clock.Tick, Events);
        }

        Fire.Tick(Clock.Tick, Events);
        Tornado.Tick(Clock.Tick, Events);

        Timings.Record(SimSystem.Climate, start);

        start = SimTimings.Now();
        Ecology.Tick(Grid, Clock.Season, Climate.TemperatureC);
        Deer.Tick(Clock.Tick, Grid, Navigation, Buildings.Occupancy);
        Timings.Record(SimSystem.Ecology, start);

        start = SimTimings.Now();
        Villagers.Tick(Clock.Tick, Clock.IsStartOfDay, Climate.TemperatureC);
        Construction.Tick(Clock.Tick);
        if (End.Check(this))
        {
            Events.Add(new SimEvent(SimEventType.VillageEnded, Clock.Tick, End.LastDeathCause, End.Legacy.Total));
        }

        Timings.Record(SimSystem.Villagers, start);

        Timings.RecordTick(tickStart);
    }

    private void RecordStatistics()
    {
        Statistics.Record((Clock.Year * 12) + Clock.Month, Villagers.Store, Data.Config.Needs.MaxHealth, Buildings);
        (int adults, int students, int children) = Villagers.CountByStage();
        Statistics.RecordDetails(adults, students, children, Buildings, Data.Resources.Count);
        Achievements.UpdateMonth(this);
    }

    public void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            Tick();
        }
    }

    /// <summary>
    /// Hash of everything that defines the game state. Two simulations with the
    /// same hash will evolve identically given the same commands.
    /// </summary>
    public ulong ComputeStateHash()
    {
        StateHasher hasher = HashSmallState();
        Grid.AddTo(ref hasher);
        return hasher.Value;
    }

    /// <summary>
    /// First part of the state hash: everything except the map layers. Split
    /// out so that saving can hash copied map layers on a background thread.
    /// </summary>
    internal StateHasher HashSmallState()
    {
        StateHasher hasher = StateHasher.Create();
        hasher.Add(Clock.Tick);
        hasher.Add(StartX);
        hasher.Add(StartY);
        Climate.AddTo(ref hasher);
        Ecology.AddTo(ref hasher);
        Deer.AddTo(ref hasher);
        Fish.AddTo(ref hasher);
        Seeds.AddTo(ref hasher);
        Buildings.AddTo(ref hasher);
        Tasks.AddTo(ref hasher);
        Villagers.AddTo(ref hasher);
        Commands.AddPendingTo(ref hasher);
        Trade.AddTo(ref hasher);
        Nomads.AddTo(ref hasher);
        Fire.AddTo(ref hasher);
        Tornado.AddTo(ref hasher);
        Blight.AddTo(ref hasher);
        Statistics.AddTo(ref hasher);
        Achievements.AddTo(ref hasher);
        Spoilage.AddTo(ref hasher);
        Ruins.AddTo(ref hasher);
        Limits.AddTo(ref hasher);
        Unlocks.AddTo(ref hasher);
        SkillTree.AddTo(ref hasher);
        End.AddTo(ref hasher);

        return hasher;
    }
}

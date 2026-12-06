using Banished2.Sim.Climate;
using Banished2.Sim.Core;
using Banished2.Sim.Data;
using Banished2.Sim.Ecology;
using Banished2.Sim.Navigation;
using Banished2.Sim.Time;
using Banished2.Sim.World;

namespace Banished2.Sim;

/// <summary>Choices made on the "new game" screen. Stored in save files.</summary>
public sealed record NewGameParams(MapGenParams Map, string ClimateId = "fair", string DifficultyId = "medium");

/// <summary>
/// The whole game state plus the fixed-step update that advances it.
/// </summary>
/// <remarks>
/// Rules that keep the simulation deterministic and testable:
/// <list type="bullet">
/// <item>It never references the engine, the clock of the computer or the frame rate.</item>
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
        Navigation = new NavMap(grid);
    }

    public GameData Data { get; }

    public NewGameParams Params { get; }

    public WorldGrid Grid { get; }

    public SimClock Clock { get; }

    public ClimateSystem Climate { get; }

    public EcologySystem Ecology { get; }

    public NavMap Navigation { get; }

    public CommandQueue Commands { get; } = new();

    public EventBuffer Events { get; } = new();

    /// <summary>Cell where the settlers start.</summary>
    public int StartX { get; }

    public int StartY { get; }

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
        simulation.Climate.StartYear();
        simulation.Climate.UpdateDay(simulation.Clock);
        return simulation;
    }

    /// <summary>Rebuilds a simulation around state read from a save file.</summary>
    internal static Simulation Restore(GameData data, NewGameParams parameters, WorldGrid grid, int startX, int startY) =>
        new(data, parameters, grid, startX, startY);

    /// <summary>Advances the game by one fixed step.</summary>
    public void Tick()
    {
        Commands.ApplyAll(this);

        Clock.Advance();
        if (Clock.IsStartOfDay)
        {
            if (Clock.IsStartOfYear)
            {
                Climate.StartYear();
                Events.Add(new SimEvent(SimEventType.YearStarted, Clock.Tick, Clock.Year));
            }

            if (Clock.IsStartOfMonth)
            {
                Events.Add(new SimEvent(SimEventType.MonthStarted, Clock.Tick, Clock.Month));
            }

            Climate.UpdateDay(Clock);
        }

        Ecology.Tick(Grid, Clock.Season, Climate.TemperatureC);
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
        StateHasher hasher = StateHasher.Create();
        hasher.Add(Clock.Tick);
        hasher.Add(StartX);
        hasher.Add(StartY);
        Climate.AddTo(ref hasher);
        Ecology.AddTo(ref hasher);
        Grid.AddTo(ref hasher);
        return hasher.Value;
    }
}

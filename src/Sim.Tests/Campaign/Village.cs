using System.Globalization;
using System.Text;
using Emberfold.Sim.Data;
using Emberfold.Sim.Statistics;
using Emberfold.Sim.Villagers;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Tests.Campaign;

/// <summary>One village of the campaign: how it is set up and who plays it.</summary>
internal sealed record VillageSpec(
    string Difficulty, BotSkill Skill, string Climate, TerrainStyle Style, int Size,
    bool Disasters, bool Perishable, ulong Seed, int Years, string Strategy = "ref")
{
    public Simulation Create(GameData data) => Simulation.CreateNew(data, Params);

    public NewGameParams Params => new(new MapGenParams(Seed, Size, Size, Style), Climate, Difficulty, "Teste", Disasters, Perishable);

    public const string Header = "difficulty,skill,climate,style,size,disasters,perishable,seed,years,strategy";

    public override string ToString() => string.Create(
        CultureInfo.InvariantCulture,
        $"{Difficulty},{Skill},{Climate},{Style},{Size},{(Disasters ? 1 : 0)},{(Perishable ? 1 : 0)},{Seed},{Years},{Strategy}");
}

/// <summary>Plays a village and measures it. Read-only except through the player's commands.</summary>
internal sealed class VillageRun
{
    public const int TicksPerYear = 36_000;
    private const int TicksPerMonth = 3000;
    private const int WinterFromMonth = 9;

    private readonly int[] _deaths = new int[7];
    private readonly int[] _events = new int[32];
    private readonly Dictionary<int, Danger> _inDanger = [];

    private readonly record struct Danger(int HomeFuel, int HomeFood, bool Homeless, int Coat, int Age, string Doing);

    private int _peak;
    private int _collapseMonth = -1;
    private int _born;
    private int _joined;
    private int _arrived;
    private int _refused;
    private int _tornadoDestroyed;
    private int _spoiled;
    private int _coldStocked;
    private int _coldHomeEmpty;
    private int _coldHomeless;
    private int _hungerStocked;
    private int _hungerHomeEmpty;
    private int _infections;
    private int _mostSick;
    private int _ruinsMax;
    private int _winterDeaths;
    private int _firstCleanWinter = -1;
    private int _firstDeathYear = -1;
    private bool[] _sick = new bool[256];
    private (long Birth, int Cell, int Progress, bool Standing)[] _where = new (long, int, int, bool)[256];
    private readonly HashSet<int> _stood = [];
    private int _standstills;
    private int _standstillDeaths;
    private readonly List<string> _years = [];

    public List<string> ColdDeaths { get; } = [];

    /// <summary>Called after every tick, before the events are cleared.</summary>
    public Action<Simulation, int>? Observer { get; set; }

    public Simulation Play(GameData data, VillageSpec spec)
    {
        Simulation simulation = spec.Create(data);
        var player = new Player(spec.Skill, spec.Strategy);
        _peak = simulation.Villagers.Store.Slots.Count;
        for (int i = 0; i < spec.Years * TicksPerYear; i++)
        {
            player.Update(simulation);
            if (i % 10 == 0)
            {
                WatchDanger(simulation);
            }

            simulation.Tick();
            ReadEvents(simulation, i);
            Observer?.Invoke(simulation, i);
            simulation.Events.Clear();

            int people = simulation.Villagers.Store.Slots.Count;
            _peak = Math.Max(_peak, people);
            if (_collapseMonth < 0 && people * 2 < _peak)
            {
                _collapseMonth = (i + 1) / TicksPerMonth;
            }

            if (i % 20 == 0)
            {
                WatchSickness(simulation);
            }

            if (i % 100 == 99)
            {
                WatchStandstill(simulation);
            }

            if ((i + 1) % TicksPerMonth == 0)
            {
                EndOfMonth(simulation, (i + 1) / TicksPerMonth);
            }

            if (people == 0)
            {
                break;
            }
        }

        return simulation;
    }

    private void WatchDanger(Simulation simulation)
    {
        VillagerStore store = simulation.Villagers.Store;
        NeedsConfig needs = simulation.Data.Config.Needs;
        for (int v = 0; v < store.Slots.HighWater; v++)
        {
            if (!store.Slots.IsAlive(v) || (store.Warmth[v] >= needs.FreezingAt && store.Fullness[v] >= needs.StarvingAt / 4 && store.Health[v] >= 100))
            {
                continue;
            }

            int home = simulation.Villagers.HomeOf(v);
            _inDanger[(store.FirstName[v] << 16) | store.FamilyName[v]] = new Danger(
                home < 0 ? 0 : simulation.Buildings.AmountOfCategory(home, ResourceCategory.Fuel),
                home < 0 ? 0 : simulation.Buildings.AmountOfCategory(home, ResourceCategory.Food),
                home < 0,
                store.Coat[v],
                simulation.Villagers.AgeOf(v),
                $"{store.Profession[v]}:{store.FrontKind(v)}>{store.NextKind(v)} warmth {store.Warmth[v]} full {store.Fullness[v]}");
        }
    }

    /// <summary>
    /// Villagers that should be walking and have not moved at all for a whole day: the
    /// first day it is noticed counts as one episode.
    /// </summary>
    private void WatchStandstill(Simulation simulation)
    {
        VillagerStore store = simulation.Villagers.Store;
        if (_where.Length < store.Slots.HighWater)
        {
            Array.Resize(ref _where, store.Slots.HighWater * 2);
        }

        for (int v = 0; v < store.Slots.HighWater; v++)
        {
            if (!store.Slots.IsAlive(v) || store.FrontKind(v) != ActionType.MoveTo)
            {
                _where[v] = default;
                continue;
            }

            (long Birth, int Cell, int Progress, bool Standing) was = _where[v];
            bool standing = was.Birth == store.BirthTick[v] && was.Cell == store.FromCell[v] && was.Progress == store.Progress[v];
            _standstills += standing && !was.Standing ? 1 : 0;
            if (standing)
            {
                _stood.Add((store.FirstName[v] << 16) | store.FamilyName[v]);
            }

            _where[v] = (store.BirthTick[v], store.FromCell[v], store.Progress[v], standing);
        }
    }

    private void WatchSickness(Simulation simulation)
    {
        VillagerStore store = simulation.Villagers.Store;
        if (_sick.Length < store.Slots.HighWater)
        {
            Array.Resize(ref _sick, store.Slots.HighWater * 2);
        }

        int now = 0;
        for (int v = 0; v < store.Slots.HighWater; v++)
        {
            bool ill = store.Slots.IsAlive(v) && store.Disease[v] != 0;
            _infections += ill && !_sick[v] ? 1 : 0;
            _sick[v] = ill;
            now += ill ? 1 : 0;
        }

        _mostSick = Math.Max(_mostSick, now);
    }

    private void ReadEvents(Simulation simulation, int i)
    {
        _ruinsMax = Math.Max(_ruinsMax, simulation.Ruins.Count);
        foreach (SimEvent e in simulation.Events.Pending)
        {
            _events[(int)e.Type]++;
            switch (e.Type)
            {
                case SimEventType.VillagerBorn:
                    _born++;
                    break;
                case SimEventType.NomadsJoined:
                    _joined += e.A;
                    break;
                case SimEventType.NomadsArrived:
                    _arrived += e.A;
                    break;
                case SimEventType.NomadsLeft:
                    _refused += e.A;
                    break;
                case SimEventType.TornadoEnded:
                    _tornadoDestroyed += e.A;
                    break;
                case SimEventType.FoodSpoiled:
                    _spoiled += e.A;
                    break;
                case SimEventType.VillagerDied:
                    Death(simulation, e, i);
                    break;
            }
        }
    }

    private void Death(Simulation simulation, SimEvent e, int i)
    {
        _deaths[e.B]++;
        var cause = (DeathCause)e.B;
        _standstillDeaths += cause is DeathCause.Cold or DeathCause.Starvation && _stood.Contains(e.A) ? 1 : 0;
        if (cause is DeathCause.OldAge)
        {
            return;
        }

        int month = (i / TicksPerMonth) % 12;
        _winterDeaths += month >= WinterFromMonth && cause is DeathCause.Cold or DeathCause.Starvation ? 1 : 0;
        if (_firstDeathYear < 0)
        {
            _firstDeathYear = i / TicksPerYear;
        }

        if (cause is not (DeathCause.Cold or DeathCause.Starvation) || !_inDanger.TryGetValue(e.A, out Danger d))
        {
            return;
        }

        int fuel = 0;
        int food = 0;
        for (int b = 0; b < simulation.Buildings.Slots.HighWater; b++)
        {
            if (simulation.Buildings.Slots.IsAlive(b) && simulation.Buildings.IsComplete(b) && !simulation.Buildings.DefOf(b).IsHouse)
            {
                fuel += simulation.Buildings.AmountOfCategory(b, ResourceCategory.Fuel);
                food += simulation.Buildings.AmountOfCategory(b, ResourceCategory.Food);
            }
        }

        if (cause == DeathCause.Cold)
        {
            _coldStocked += fuel >= 20 ? 1 : 0;
            _coldHomeEmpty += !d.Homeless && d.HomeFuel == 0 ? 1 : 0;
            _coldHomeless += d.Homeless ? 1 : 0;
        }
        else
        {
            _hungerStocked += food >= 100 ? 1 : 0;
            _hungerHomeEmpty += !d.Homeless && d.HomeFood == 0 ? 1 : 0;
        }

        if (ColdDeaths.Count < 40)
        {
            ColdDeaths.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"{cause} y{i / (double)TicksPerYear:0.00} storeFuel {fuel} storeFood {food} homeFuel {d.HomeFuel} homeFood {d.HomeFood} homeless {(d.Homeless ? 1 : 0)} coat {d.Coat} age {d.Age} {d.Doing} temp {simulation.Climate.TemperatureC:0}"));
        }
    }

    private void EndOfMonth(Simulation simulation, int monthsDone)
    {
        if (monthsDone % 12 != 0)
        {
            return;
        }

        int year = (monthsDone / 12) - 1;
        if (_winterDeaths == 0 && _firstCleanWinter < 0)
        {
            _firstCleanWinter = year;
        }

        _winterDeaths = 0;

        // The samples taken at the start of winter: what the village goes into the cold with.
        VillageStatistics statistics = simulation.Statistics;
        int sample = Math.Min((year * 12) + WinterFromMonth, statistics.Count - 1); // sample 0 is the start of the game
        int people = Math.Max(1, statistics.Value(StatSeries.Population, sample));
        // Mean soil fertility of the finished fields (it falls with every harvest).
        long fertility = 0;
        int cells = 0;
        for (int b = 0; b < simulation.Buildings.Slots.HighWater; b++)
        {
            if (simulation.Buildings.Slots.IsAlive(b) && simulation.Buildings.IsComplete(b) && simulation.Buildings.DefOf(b).IsField)
            {
                (int x, int y, int width, int height) = simulation.Buildings.RectOf(b);
                for (int fy = y; fy < y + height; fy++)
                {
                    for (int fx = x; fx < x + width; fx++)
                    {
                        fertility += simulation.Grid.Fertility[simulation.Grid.Index(fx, fy)];
                        cells++;
                    }
                }
            }
        }

        _years.Add(string.Create(
            CultureInfo.InvariantCulture,
            $"{statistics.Value(StatSeries.Population, sample)}:{statistics.Value(StatSeries.Food, sample) / people}:{statistics.Value(StatSeries.Firewood, sample) / people}:{statistics.Value(StatSeries.Happiness, sample)}:{statistics.Value(StatSeries.Health, sample)}:{(cells == 0 ? 0 : fertility / cells)}:{statistics.Value(StatSeries.Tools, sample)}"));
    }

    public const string Header = VillageSpec.Header
        + ",final,peak,meanPop,collapsed,collapseMonth,born,joined,nomadsArrived,nomadsLeft,starved,cold,oldAge,accident,disease,tornado"
        + ",firstDeathYear,firstCleanWinter,coldStocked,coldHomeEmpty,coldHomeless,hungerStocked,hungerHomeEmpty"
        + ",outbreaks,infections,mostSick,fires,burnt,fireOut,tornadoes,tornadoDestroyed,blights,sickHerds,ruinsRebuilt,ruinsMax,ruinsLeft,spoiled,merchants,trades,achievements,popBalance,yearly,buildings,standstills,standstillDeaths";

    public string Row(Simulation simulation, VillageSpec spec)
    {
        VillagerStore store = simulation.Villagers.Store;
        int final = store.Slots.Count;
        double mean = 0;
        VillageStatistics statistics = simulation.Statistics;
        for (int s = 0; s < statistics.Count; s++)
        {
            mean += statistics.Value(StatSeries.Population, s);
        }

        mean /= Math.Max(1, statistics.Count);
        int trades = simulation.Commands.Log.Count(c => c.Command is TradeCommand);

        var built = new SortedDictionary<string, int>(StringComparer.Ordinal);
        for (int b = 0; b < simulation.Buildings.Slots.HighWater; b++)
        {
            if (simulation.Buildings.Slots.IsAlive(b) && simulation.Buildings.IsComplete(b))
            {
                string id = simulation.Buildings.DefOf(b).Id;
                built[id] = built.GetValueOrDefault(id) + 1;
            }
        }

        var won = new StringBuilder();
        for (int a = 0; a < simulation.Achievements.Count; a++)
        {
            if (simulation.Achievements.IsWon(a))
            {
                won.Append(won.Length > 0 ? "|" : "").Append(simulation.Achievements.Def(a).Id);
            }
        }

        // Everyone who ever lived here is either still alive or has a death event.
        int balance = statistics.Value(StatSeries.Population, 0) + _born + _joined - _deaths.Sum() - final;
        int E(SimEventType type) => _events[(int)type];
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{spec},{final},{_peak},{mean:0.0},{(final * 2 < _peak ? 1 : 0)},{_collapseMonth},{_born},{_joined},{_arrived},{_refused},{_deaths[1]},{_deaths[2]},{_deaths[3]},{_deaths[4]},{_deaths[5]},{_deaths[6]},{_firstDeathYear},{_firstCleanWinter},{_coldStocked},{_coldHomeEmpty},{_coldHomeless},{_hungerStocked},{_hungerHomeEmpty},{E(SimEventType.Outbreak)},{_infections},{_mostSick},{E(SimEventType.FireStarted)},{E(SimEventType.BuildingBurnt)},{E(SimEventType.FireOut)},{E(SimEventType.TornadoStarted)},{_tornadoDestroyed},{E(SimEventType.Blight)},{E(SimEventType.LivestockSick)},{E(SimEventType.RuinRebuilt)},{_ruinsMax},{simulation.Ruins.Count},{_spoiled},{E(SimEventType.MerchantArrived)},{trades},{won},{balance},{string.Join('|', _years)},{string.Join('|', built.Select(p => $"{p.Key}={p.Value}"))},{_standstills},{_standstillDeaths}");
    }
}

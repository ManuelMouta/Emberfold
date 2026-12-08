using Banished2.Sim.Core;
using Banished2.Sim.Data;
using Banished2.Sim.Villagers;

namespace Banished2.Sim.Achievements;

/// <summary>
/// The original's achievements as optional goals (task 14.3). They change
/// nothing in the game. Checked once a month, after the statistics sample:
/// what lasts for years is counted in whole months in a row.
/// </summary>
/// <remarks>
/// Saved state: the tick each achievement was won (-1 while not), the months
/// in a row of the ones that last, the buildings ever finished (for "without
/// ever building"), and the nomads taken in and the value traded in all.
/// </remarks>
public sealed class AchievementSystem
{
    private readonly GameData _data;
    private readonly AchievementDef[] _defs;
    private readonly long[] _wonAt;
    private readonly int[] _months;
    private readonly bool[] _everBuilt;

    // Scratch for the monthly check (no allocation after the first month).
    private readonly int[] _buildingCount;
    private readonly bool[] _profession = new bool[VillagerStore.ProfessionKinds];
    private readonly bool[] _cropGrown;
    private readonly bool[] _treeGrown;
    private readonly bool[] _animalKept;

    public AchievementSystem(GameData data)
    {
        _data = data;
        _defs = data.Config.Achievements;
        _wonAt = new long[_defs.Length];
        Array.Fill(_wonAt, -1L);
        _months = new int[_defs.Length];
        _everBuilt = new bool[data.Buildings.Count];
        _buildingCount = new int[data.Buildings.Count];
        _cropGrown = new bool[data.Config.Farming.Crops.Length];
        _treeGrown = new bool[data.Config.Orchard.Trees.Length];
        _animalKept = new bool[data.Config.Livestock.Animals.Length];
    }

    public int Count => _defs.Length;

    public AchievementDef Def(int index) => _defs[index];

    public bool IsWon(int index) => _wonAt[index] >= 0;

    /// <summary>The tick it was won, or -1.</summary>
    public long WonAt(int index) => _wonAt[index];

    /// <summary>Months in a row so far, for the ones that last for years.</summary>
    public int MonthsInARow(int index) => _months[index];

    public long NomadsJoined { get; private set; }

    public long ValueTraded { get; private set; }

    internal void AddNomads(int people) => NomadsJoined += people;

    internal void AddTraded(long value) => ValueTraded += value;

    /// <summary>Once a month, after the statistics have been sampled.</summary>
    internal void UpdateMonth(Simulation simulation)
    {
        Buildings.BuildingStore buildings = simulation.Buildings;
        Array.Clear(_buildingCount);
        for (int b = 0; b < buildings.Slots.HighWater; b++)
        {
            if (buildings.Slots.IsAlive(b) && buildings.IsComplete(b))
            {
                int def = buildings.DefOf(b).Index;
                _buildingCount[def]++;
                _everBuilt[def] = true;
            }
        }

        int people = simulation.Villagers.Store.Slots.Count;
        for (int i = 0; i < _defs.Length; i++)
        {
            if (_wonAt[i] >= 0)
            {
                continue;
            }

            AchievementDef def = _defs[i];
            bool met;
            if (IsLasting(def.Kind))
            {
                _months[i] = Holds(def, simulation, people) ? _months[i] + 1 : 0;
                met = _months[i] >= def.Years * 12;
            }
            else
            {
                met = Holds(def, simulation, people);
            }

            if (met)
            {
                _wonAt[i] = simulation.Clock.Tick;
                simulation.Events.Add(new SimEvent(SimEventType.AchievementWon, simulation.Clock.Tick, i));
            }
        }
    }

    private static bool IsLasting(AchievementKind kind) => kind is AchievementKind.HealthyYears or AchievementKind.HappyYears
        or AchievementKind.AllProfessionsYears or AchievementKind.EducatedYears or AchievementKind.WarmCoatYears or AchievementKind.SurviveYears;

    private bool Holds(AchievementDef def, Simulation simulation, int people)
    {
        switch (def.Kind)
        {
            case AchievementKind.Population:
                if (people < def.Count || simulation.Clock.Year < def.FromYear)
                {
                    return false;
                }

                foreach (string id in def.NeverBuilt)
                {
                    if (_everBuilt[_data.Building(id).Index])
                    {
                        return false;
                    }
                }

                return true;
            case AchievementKind.NomadsJoined:
                return NomadsJoined >= def.Count;
            case AchievementKind.TradedValue:
                return ValueTraded >= def.Count;
            case AchievementKind.GrowsEverything:
                return GrowsEverything(simulation.Buildings);
            case AchievementKind.Animals:
                foreach (AchievementNeed need in def.Needs)
                {
                    if (AnimalsOf(simulation, AnimalIndex(need.Id)) < need.Count)
                    {
                        return false;
                    }
                }

                return true;
            case AchievementKind.Buildings:
                foreach (AchievementNeed need in def.Needs)
                {
                    if (_buildingCount[_data.Building(need.Id).Index] < need.Count)
                    {
                        return false;
                    }
                }

                return true;
            case AchievementKind.StoneRoads:
                return simulation.Grid.StoneRoadCellCount >= def.Count;
            case AchievementKind.Stock:
                foreach (AchievementNeed need in def.Needs)
                {
                    if (StockOf(simulation, need.Id) < need.Count)
                    {
                        return false;
                    }
                }

                return true;
            case AchievementKind.Graves:
                return simulation.Villagers.Graves.Slots.Count >= def.Count;
            case AchievementKind.HealthyYears:
                return people >= def.MinPeople && LatestSample(simulation, Statistics.StatSeries.Health) >= def.Percent;
            case AchievementKind.HappyYears:
                return people >= def.MinPeople && LatestSample(simulation, Statistics.StatSeries.Happiness) >= def.Percent;
            case AchievementKind.AllProfessionsYears:
                return people >= def.MinPeople && EveryProfession(simulation.Villagers.Store);
            case AchievementKind.EducatedYears:
                return Schooled(simulation) >= def.Count;
            case AchievementKind.WarmCoatYears:
                return Wearing(simulation, _data.Resource("warm_coat").Index) >= def.Count;
            case AchievementKind.SurviveYears:
                return people >= def.Count && OnMap(def, simulation.Params);
            default:
                return false;
        }
    }

    /// <summary>
    /// A field sowing every crop, an orchard of every tree and a pasture with
    /// every animal, at once (F-012: knowing them was won at the start on Easy).
    /// </summary>
    private bool GrowsEverything(Buildings.BuildingStore buildings)
    {
        Array.Clear(_cropGrown);
        Array.Clear(_treeGrown);
        Array.Clear(_animalKept);
        for (int b = 0; b < buildings.Slots.HighWater; b++)
        {
            if (!buildings.Slots.IsAlive(b) || !buildings.IsComplete(b))
            {
                continue;
            }

            BuildingDef def = buildings.DefOf(b);
            if (def.IsField && !buildings.IsFallow(b))
            {
                _cropGrown[buildings.CropOf(b)] = true;
            }
            else if (def.IsOrchard)
            {
                _treeGrown[buildings.CropOf(b)] = true;
            }
            else if (def.IsPasture && buildings.AnimalsIn(b) > 0)
            {
                _animalKept[buildings.CropOf(b)] = true;
            }
        }

        return Array.IndexOf(_cropGrown, false) < 0 && Array.IndexOf(_treeGrown, false) < 0 && Array.IndexOf(_animalKept, false) < 0;
    }

    private int AnimalIndex(string id) => Array.FindIndex(_data.Config.Livestock.Animals, a => a.Id == id);

    private static int AnimalsOf(Simulation simulation, int animal)
    {
        Buildings.BuildingStore buildings = simulation.Buildings;
        int total = 0;
        for (int b = 0; b < buildings.Slots.HighWater; b++)
        {
            if (buildings.Slots.IsAlive(b) && buildings.IsComplete(b) && buildings.DefOf(b).IsPasture && buildings.CropOf(b) == animal)
            {
                total += buildings.AnimalsIn(b);
            }
        }

        return total;
    }

    /// <summary>Stock of a resource by id, or of a whole category (Food, Clothing, Tool...).</summary>
    private int StockOf(Simulation simulation, string id)
    {
        if (_data.HasResource(id))
        {
            return simulation.Buildings.TotalStock(_data.Resource(id).Index);
        }

        var category = Enum.Parse<ResourceCategory>(id);
        int total = 0;
        for (int r = 0; r < _data.Resources.Count; r++)
        {
            total += _data.Resources[r].Category == category ? simulation.Buildings.TotalStock(r) : 0;
        }

        return total;
    }

    private static int LatestSample(Simulation simulation, Statistics.StatSeries series)
    {
        Statistics.VillageStatistics statistics = simulation.Statistics;
        return statistics.Count == 0 ? 0 : statistics.Value(series, statistics.Count - 1);
    }

    /// <summary>Every profession has someone in it (labourers do not count as one).</summary>
    private bool EveryProfession(VillagerStore store)
    {
        Array.Clear(_profession);
        for (int v = 0; v < store.Slots.HighWater; v++)
        {
            if (store.Slots.IsAlive(v))
            {
                _profession[(int)store.Profession[v]] = true;
            }
        }

        for (int p = 1; p < _profession.Length; p++)
        {
            if (!_profession[p])
            {
                return false;
            }
        }

        return true;
    }

    private int Schooled(Simulation simulation)
    {
        VillagerSystem villagers = simulation.Villagers;
        VillagerStore store = villagers.Store;
        int adultAge = _data.Config.Population.AdultAge;
        int count = 0;
        for (int v = 0; v < store.Slots.HighWater; v++)
        {
            count += store.Slots.IsAlive(v) && villagers.AgeOf(v) >= adultAge && villagers.SchoolingOf(v) >= 100 ? 1 : 0;
        }

        return count;
    }

    private static int Wearing(Simulation simulation, int coat)
    {
        VillagerStore store = simulation.Villagers.Store;
        int count = 0;
        for (int v = 0; v < store.Slots.HighWater; v++)
        {
            count += store.Slots.IsAlive(v) && store.Coat[v] == coat ? 1 : 0;
        }

        return count;
    }

    private bool OnMap(AchievementDef def, NewGameParams parameters)
    {
        if (def.MapSize is not null)
        {
            MapSizeDef? size = Array.Find(_data.Config.MapSizes, s => s.Id == def.MapSize);
            if (size is null || parameters.Map.Width != size.Size)
            {
                return false;
            }
        }

        return (def.Style is null || string.Equals(def.Style, parameters.Map.Style.ToString(), StringComparison.OrdinalIgnoreCase))
            && (def.Climate is null || def.Climate == parameters.ClimateId);
    }

    internal void Write(BinaryWriter writer)
    {
        writer.Write(_defs.Length);
        for (int i = 0; i < _defs.Length; i++)
        {
            writer.Write(_wonAt[i]);
            writer.Write(_months[i]);
        }

        writer.Write(_everBuilt.Length);
        foreach (bool built in _everBuilt)
        {
            writer.Write(built);
        }

        writer.Write(NomadsJoined);
        writer.Write(ValueTraded);
    }

    /// <summary>Reads what was saved; achievements added since start not won.</summary>
    internal void Read(BinaryReader reader)
    {
        int count = reader.ReadInt32();
        for (int i = 0; i < count; i++)
        {
            long wonAt = reader.ReadInt64();
            int months = reader.ReadInt32();
            if (i < _defs.Length)
            {
                _wonAt[i] = wonAt;
                _months[i] = months;
            }
        }

        int buildings = reader.ReadInt32();
        for (int i = 0; i < buildings; i++)
        {
            bool built = reader.ReadBoolean();
            if (i < _everBuilt.Length)
            {
                _everBuilt[i] = built;
            }
        }

        NomadsJoined = reader.ReadInt64();
        ValueTraded = reader.ReadInt64();
    }

    internal void AddTo(ref StateHasher hasher)
    {
        hasher.Add<long>(_wonAt);
        hasher.Add<int>(_months);
        hasher.Add(_everBuilt.Length);
        for (int i = 0; i < _everBuilt.Length; i++)
        {
            hasher.Add(_everBuilt[i] ? 1 : 0);
        }

        hasher.Add(NomadsJoined);
        hasher.Add(ValueTraded);
    }
}

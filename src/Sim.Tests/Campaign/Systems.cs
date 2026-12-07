using System.Globalization;
using Banished2.Sim.Data;
using Banished2.Sim.Villagers;
using Banished2.Sim.World;

namespace Banished2.Sim.Tests.Campaign;

/// <summary>
/// Section E: the systems seen over many long games with disasters on: when and how
/// often disasters come, how long ruins wait, how big outbreaks get, nomads, trade,
/// schooling and achievements. Settings: B2_SEEDS, B2_YEARS, B2_DIFF, B2_STRATEGY.
/// Writes out/campaign/&lt;B2_NAME&gt;.txt.
/// </summary>
internal static class Systems
{
    private sealed class Tally
    {
        public int Villages;
        public double VillageYears;
        public readonly int[] FirstDisasterYear = new int[40];
        public int DisastersInGrace;
        public int Fires, Burnt, FireOut, Tornadoes, TornadoDestroyed, TornadoKills, Blights, SickHerds;
        public int Rebuilt, RuinsLeft, Recorded;
        public readonly List<int> RebuildDays = [];
        public int Outbreaks, NomadGroups, NomadsArrived, NomadsJoined, NomadGroupsLeft, Merchants;
        public readonly List<int> OutbreakSizes = [];
        public readonly List<int> OutbreakDeaths = [];
        public long DiseaseDeaths;
        public readonly List<int> NomadFirstYear = [];
        public readonly SortedDictionary<string, List<int>> Achievements = new(StringComparer.Ordinal);
        public long SchooledAdults, Adults, SkillSum;
        public long SpoiledUnits, FoodSampled, SpoilMonths;
        public long WellsAtEnd;
        public int Kept50For20Years;
    }

    public static void Run(Action<string> log)
    {
        GameData data = Matrix.Data();
        var specs = new List<VillageSpec>();
        foreach (string difficulty in CampaignOptions.List("B2_DIFF", "easy,medium,hard"))
        {
            foreach (ulong seed in CampaignOptions.Seeds("B2_SEEDS", "401-430"))
            {
                specs.Add(new VillageSpec(difficulty, BotSkill.Expert, CampaignOptions.Get("B2_CLIMATE", "fair"),
                    Enum.Parse<TerrainStyle>(CampaignOptions.Get("B2_STYLE", "Valleys")), 256, CampaignOptions.Get("B2_DIS", "1") == "1", true, seed,
                    CampaignOptions.Int("B2_YEARS", 20), CampaignOptions.Get("B2_STRATEGY", "competent")));
            }
        }

        var tallies = new SortedDictionary<string, Tally>(StringComparer.Ordinal);
        object gate = new();
        Parallel.ForEach(
            System.Collections.Concurrent.Partitioner.Create(specs, System.Collections.Concurrent.EnumerablePartitionerOptions.NoBuffering),
            CampaignOptions.Parallelism,
            spec =>
            {
                lock (gate)
                {
                    if (!tallies.ContainsKey(spec.Difficulty))
                    {
                        tallies[spec.Difficulty] = new Tally();
                    }
                }

                var mine = new Tally();
                Play(data, spec, mine);
                lock (gate)
                {
                    Merge(tallies[spec.Difficulty], mine);
                }
            });

        var lines = new List<string>();
        foreach ((string difficulty, Tally t) in tallies)
        {
            Print(difficulty, t, data, lines);
        }

        string path = Path.Combine(CampaignOptions.OutputDirectory(), CampaignOptions.Get("B2_NAME", "systems") + ".txt");
        File.WriteAllLines(path, lines);
        log($"systems: {specs.Count} villages -> {path}");
    }

    private static void Play(GameData data, VillageSpec spec, Tally t)
    {
        var ruins = new Queue<(long Tick, int Def)>();
        var defs = new Dictionary<int, int>();
        int firstDisaster = -1, firstNomads = -1;
        var sick = new HashSet<int>();
        int outbreakSize = 0, outbreakDeaths = 0;
        bool outbreak = false;
        var won = new bool[64];
        int ruinsBefore = 0;
        var run = new VillageRun
        {
            Observer = (simulation, i) =>
            {
                int year = i / VillageRun.TicksPerYear;
                // Ruins the village noted (the list is not public: its size going up).
                t.Recorded += Math.Max(0, simulation.Ruins.Count - ruinsBefore);
                ruinsBefore = simulation.Ruins.Count;
                foreach (SimEvent e in simulation.Events.Pending)
                {
                    if (e.Type is SimEventType.FireStarted or SimEventType.TornadoStarted or SimEventType.Blight or SimEventType.LivestockSick)
                    {
                        firstDisaster = firstDisaster < 0 ? year : firstDisaster;
                        t.DisastersInGrace += year < data.Config.Disasters.GraceYears ? 1 : 0;
                    }

                    switch (e.Type)
                    {
                        case SimEventType.FireStarted: t.Fires++; break;
                        case SimEventType.BuildingBurnt:
                            t.Burnt++;
                            ruins.Enqueue((i, e.B));
                            break;
                        case SimEventType.FireOut: t.FireOut++; break;
                        case SimEventType.TornadoStarted: t.Tornadoes++; break;
                        case SimEventType.TornadoEnded:
                            t.TornadoDestroyed += e.A;
                            t.TornadoKills += e.B;
                            break;
                        case SimEventType.Blight: t.Blights++; break;
                        case SimEventType.LivestockSick: t.SickHerds++; break;
                        case SimEventType.RuinRebuilt:
                            t.Rebuilt++;
                            // The oldest waiting fire ruin of the same building, when there is one (tornado ruins give no event).
                            for (int n = ruins.Count; n > 0; n--)
                            {
                                (long tick, int def) = ruins.Dequeue();
                                if (def == e.B && tick >= 0)
                                {
                                    t.RebuildDays.Add((int)((i - tick) / data.Config.Time.TicksPerDay));
                                    for (int rest = n - 1; rest > 0; rest--)
                                    {
                                        ruins.Enqueue(ruins.Dequeue());
                                    }

                                    break;
                                }

                                ruins.Enqueue((tick, def));
                            }

                            break;
                        case SimEventType.Outbreak:
                            t.Outbreaks++;
                            break;
                        case SimEventType.NomadsArrived:
                            t.NomadGroups++;
                            t.NomadsArrived += e.A;
                            firstNomads = firstNomads < 0 ? year : firstNomads;
                            break;
                        case SimEventType.NomadsJoined: t.NomadsJoined += e.A; break;
                        case SimEventType.NomadsLeft: t.NomadGroupsLeft++; break;
                        case SimEventType.MerchantArrived: t.Merchants++; break;
                        case SimEventType.FoodSpoiled:
                            t.SpoiledUnits += e.A;
                            t.SpoilMonths++;
                            break;
                        case SimEventType.AchievementWon:
                            if (!won[e.A])
                            {
                                won[e.A] = true;
                                string id = simulation.Achievements.Def(e.A).Id;
                                if (!t.Achievements.TryGetValue(id, out List<int>? years))
                                {
                                    t.Achievements[id] = years = [];
                                }

                                years.Add(year);
                            }

                            break;
                        case SimEventType.VillagerDied when e.B == (int)DeathCause.Disease:
                            t.DiseaseDeaths++;
                            outbreakDeaths++;
                            break;
                    }
                }

                // An episode of illness lasts while anyone is ill: how many people it reached.
                if (i % 100 == 0)
                {
                    VillagerStore store = simulation.Villagers.Store;
                    int ill = 0;
                    for (int v = 0; v < store.Slots.HighWater; v++)
                    {
                        if (store.Slots.IsAlive(v) && store.Disease[v] != 0)
                        {
                            ill++;
                            outbreakSize += sick.Add((store.FirstName[v] << 16) | store.FamilyName[v]) ? 1 : 0;
                        }
                    }

                    if (ill > 0)
                    {
                        outbreak = true;
                    }
                    else if (outbreak)
                    {
                        t.OutbreakSizes.Add(outbreakSize);
                        t.OutbreakDeaths.Add(outbreakDeaths);
                        outbreak = false;
                        outbreakSize = outbreakDeaths = 0;
                        sick.Clear();
                    }
                }

                if (i % 3000 == 1500)
                {
                    t.FoodSampled += simulation.Statistics.Value(Statistics.StatSeries.Food, simulation.Statistics.Count - 1);
                }
            },
        };
        Simulation end = run.Play(data, spec);
        t.Villages++;
        t.VillageYears += end.Clock.Tick / (double)VillageRun.TicksPerYear;
        if (firstDisaster >= 0)
        {
            t.FirstDisasterYear[Math.Min(39, firstDisaster)]++;
        }

        if (firstNomads >= 0)
        {
            t.NomadFirstYear.Add(firstNomads);
        }

        int streak = 0, best = 0;
        for (int sample = 0; sample < end.Statistics.Count; sample++)
        {
            streak = end.Statistics.Value(Statistics.StatSeries.Population, sample) >= 50 ? streak + 1 : 0;
            best = Math.Max(best, streak);
        }

        t.Kept50For20Years += best >= 240 ? 1 : 0;
        t.RuinsLeft += end.Ruins.Count;
        VillagerStore people = end.Villagers.Store;
        for (int v = 0; v < people.Slots.HighWater; v++)
        {
            if (people.Slots.IsAlive(v) && end.Villagers.AgeOf(v) >= data.Config.Education.StudyUntilAge)
            {
                t.Adults++;
                t.SchooledAdults += people.SchoolTicks[v] >= data.Config.Education.FullSchoolingTicks ? 1 : 0;
                t.SkillSum += people.Skills[(v * VillagerStore.ProfessionKinds) + (int)people.Profession[v]];
            }
        }

        for (int b = 0; b < end.Buildings.Slots.HighWater; b++)
        {
            t.WellsAtEnd += end.Buildings.Slots.IsAlive(b) && end.Buildings.DefOf(b).WaterSource ? 1 : 0;
        }
    }

    private static void Merge(Tally a, Tally b)
    {
        a.Villages += b.Villages;
        a.VillageYears += b.VillageYears;
        for (int y = 0; y < 40; y++)
        {
            a.FirstDisasterYear[y] += b.FirstDisasterYear[y];
        }

        a.DisastersInGrace += b.DisastersInGrace;
        a.Fires += b.Fires;
        a.Burnt += b.Burnt;
        a.FireOut += b.FireOut;
        a.Tornadoes += b.Tornadoes;
        a.TornadoDestroyed += b.TornadoDestroyed;
        a.TornadoKills += b.TornadoKills;
        a.Blights += b.Blights;
        a.SickHerds += b.SickHerds;
        a.Rebuilt += b.Rebuilt;
        a.RuinsLeft += b.RuinsLeft;
        a.Recorded += b.Recorded;
        a.RebuildDays.AddRange(b.RebuildDays);
        a.Outbreaks += b.Outbreaks;
        a.OutbreakSizes.AddRange(b.OutbreakSizes);
        a.OutbreakDeaths.AddRange(b.OutbreakDeaths);
        a.DiseaseDeaths += b.DiseaseDeaths;
        a.NomadGroups += b.NomadGroups;
        a.NomadsArrived += b.NomadsArrived;
        a.NomadsJoined += b.NomadsJoined;
        a.NomadGroupsLeft += b.NomadGroupsLeft;
        a.NomadFirstYear.AddRange(b.NomadFirstYear);
        a.Merchants += b.Merchants;
        foreach ((string id, List<int> years) in b.Achievements)
        {
            if (!a.Achievements.TryGetValue(id, out List<int>? all))
            {
                a.Achievements[id] = all = [];
            }

            all.AddRange(years);
        }

        a.SchooledAdults += b.SchooledAdults;
        a.Adults += b.Adults;
        a.SkillSum += b.SkillSum;
        a.SpoiledUnits += b.SpoiledUnits;
        a.SpoilMonths += b.SpoilMonths;
        a.FoodSampled += b.FoodSampled;
        a.WellsAtEnd += b.WellsAtEnd;
        a.Kept50For20Years += b.Kept50For20Years;
    }

    private static void Print(string difficulty, Tally t, GameData data, List<string> lines)
    {
        static string Quantiles(List<int> values)
        {
            if (values.Count == 0)
            {
                return "none";
            }

            values.Sort();
            return string.Create(CultureInfo.InvariantCulture, $"n {values.Count} mean {values.Average():0.0} median {values[values.Count / 2]} p90 {values[values.Count * 9 / 10]} max {values[^1]}");
        }

        double hundred = 100.0 / Math.Max(1, t.VillageYears);
        lines.Add(string.Create(CultureInfo.InvariantCulture, $"== {difficulty}: {t.Villages} villages, {t.VillageYears:0} village-years"));
        lines.Add($"disasters inside the {data.Config.Disasters.GraceYears} grace years: {t.DisastersInGrace}; first disaster by year: {string.Join(" ", t.FirstDisasterYear.Select((n, y) => n > 0 ? $"y{y}:{n}" : "").Where(s => s.Length > 0))}");
        lines.Add(string.Create(CultureInfo.InvariantCulture, $"per 100 village-years: fires {t.Fires * hundred:0.0}, buildings burnt {t.Burnt * hundred:0.0}, fires put out {t.FireOut * hundred:0.0}, tornadoes {t.Tornadoes * hundred:0.0}, destroyed by tornado {t.TornadoDestroyed * hundred:0.0}, killed by tornado {t.TornadoKills * hundred:0.0}, blighted fields/orchards {t.Blights * hundred:0.0}, sick herds {t.SickHerds * hundred:0.0}"));
        lines.Add($"ruins: rebuilt {t.Rebuilt}, destroyed {t.Burnt + t.TornadoDestroyed}, still waiting at the end {t.RuinsLeft}, noted as ruins {t.Recorded}, given up {t.Recorded - t.Rebuilt - t.RuinsLeft}; days from fire to new site: {Quantiles(t.RebuildDays)}; wells at the end per village {t.WellsAtEnd / (double)t.Villages:0.0}");
        lines.Add($"outbreak events {t.Outbreaks}; episodes (someone ill until nobody): people reached {Quantiles(t.OutbreakSizes)}; deaths per episode {Quantiles(t.OutbreakDeaths)}; disease deaths {t.DiseaseDeaths}");
        lines.Add($"nomads: groups {t.NomadGroups} ({t.NomadsArrived} people), taken in {t.NomadsJoined}, groups that left {t.NomadGroupsLeft}; first group year: {Quantiles(t.NomadFirstYear)}");
        lines.Add(string.Create(CultureInfo.InvariantCulture, $"merchants per 100 village-years {t.Merchants * hundred:0.0}"));
        lines.Add(string.Create(CultureInfo.InvariantCulture, $"school: adults fully schooled at the end {100.0 * t.SchooledAdults / Math.Max(1, t.Adults):0}%, mean skill in own profession {t.SkillSum / (double)Math.Max(1, t.Adults):0}"));
        lines.Add(string.Create(CultureInfo.InvariantCulture, $"spoilage: {t.SpoiledUnits / Math.Max(1.0, t.VillageYears):0} units per village-year; mean monthly loss {100.0 * t.SpoiledUnits / Math.Max(1.0, t.FoodSampled):0.00}% of the food in store"));
        lines.Add($"villages with 50 people or more for 20 years in a row: {t.Kept50For20Years}");
        lines.Add("achievements won (villages, first year median): " + string.Join(", ", t.Achievements.Select(a =>
        {
            a.Value.Sort();
            return $"{a.Key} {a.Value.Count} (y{a.Value[a.Value.Count / 2]})";
        })));
    }
}

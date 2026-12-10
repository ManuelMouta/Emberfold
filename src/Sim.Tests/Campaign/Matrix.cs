using System.Diagnostics;
using System.Globalization;
using Emberfold.Sim.Data;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Tests.Campaign;

/// <summary>
/// Sections A, B and E: the cartesian product of the settings given by
/// environment variables, one CSV row per village. Settings and their defaults:
/// B2_DIFF=easy,medium,hard B2_SKILL=Expert,Average B2_CLIMATE=fair B2_STYLE=Valleys
/// B2_SIZE=256 B2_DIS=0 B2_PER=1 B2_SEEDS=101-140 B2_YEARS=10 B2_STRATEGY=ref
/// B2_NAME=matrix. B2_APPETITE and B2_OUTBREAK override a level's rule for the
/// run only ("hard:130,medium:110"); B2_SOIL overrides the fertility a harvest takes
/// (an experiment); the data files are not touched.
/// </summary>
internal static class Matrix
{
    public static void Run(Action<string> log)
    {
        GameData data = Data();
        var specs = new List<VillageSpec>();
        foreach (string strategy in CampaignOptions.List("B2_STRATEGY", "ref"))
        {
            foreach (string difficulty in CampaignOptions.List("B2_DIFF", "easy,medium,hard"))
            {
                foreach (string skill in CampaignOptions.List("B2_SKILL", "Expert,Average"))
                {
                    foreach (string climate in CampaignOptions.List("B2_CLIMATE", "fair"))
                    {
                        foreach (string style in CampaignOptions.List("B2_STYLE", "Valleys"))
                        {
                            foreach (string size in CampaignOptions.List("B2_SIZE", "256"))
                            {
                                foreach (string disasters in CampaignOptions.List("B2_DIS", "0"))
                                {
                                    foreach (string perishable in CampaignOptions.List("B2_PER", "1"))
                                    {
                                        foreach (ulong seed in CampaignOptions.Seeds("B2_SEEDS", "101-140"))
                                        {
                                            specs.Add(new VillageSpec(
                                                difficulty, Enum.Parse<BotSkill>(skill), climate, Enum.Parse<TerrainStyle>(style, ignoreCase: true),
                                                int.Parse(size, CultureInfo.InvariantCulture), disasters == "1", perishable == "1",
                                                seed, CampaignOptions.Int("B2_YEARS", 10), strategy));
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        string name = CampaignOptions.Get("B2_NAME", "matrix");
        string directory = CampaignOptions.OutputDirectory();
        using var csv = new StreamWriter(Path.Combine(directory, name + ".csv")) { AutoFlush = true };
        using var deaths = new StreamWriter(Path.Combine(directory, name + "-deaths.txt")) { AutoFlush = true };
        csv.WriteLine(VillageRun.Header + ",seconds");
        object gate = new();
        var watch = Stopwatch.StartNew();
        Parallel.ForEach(
            System.Collections.Concurrent.Partitioner.Create(specs, System.Collections.Concurrent.EnumerablePartitionerOptions.NoBuffering),
            CampaignOptions.Parallelism,
            spec =>
            {
                var one = Stopwatch.StartNew();
                string row;
                var run = new VillageRun();
                try
                {
                    row = run.Row(run.Play(data, spec), spec) + string.Create(CultureInfo.InvariantCulture, $",{one.Elapsed.TotalSeconds:0.0}");
                }
                catch (Exception e)
                {
                    row = $"{spec},EXCEPTION {e.ToString().Replace(',', ';').ReplaceLineEndings(" | ")}";
                }

                lock (gate)
                {
                    csv.WriteLine(row);
                    foreach (string line in run.ColdDeaths)
                    {
                        deaths.WriteLine($"{spec} | {line}");
                    }
                }
            });
        log($"{name}: {specs.Count} villages in {watch.Elapsed.TotalSeconds:0} s -> {directory}");
    }

    /// <summary>The game data, with the difficulty overrides of the environment applied to this copy.</summary>
    internal static GameData Data()
    {
        GameData data = GameData.LoadFromDirectory(DataLocator.FindDataDirectory());
        foreach (string rule in CampaignOptions.List("B2_APPETITE", ""))
        {
            string[] parts = rule.Split(':');
            data.Difficulty(parts[0]).AppetitePercent = int.Parse(parts[1], CultureInfo.InvariantCulture);
        }

        foreach (string rule in CampaignOptions.List("B2_OUTBREAK", ""))
        {
            string[] parts = rule.Split(':');
            data.Difficulty(parts[0]).OutbreakPercent = int.Parse(parts[1], CultureInfo.InvariantCulture);
        }

        foreach (string rule in CampaignOptions.List("B2_DISASTER_PERCENT", ""))
        {
            string[] parts = rule.Split(':');
            data.Difficulty(parts[0]).DisasterPercent = int.Parse(parts[1], CultureInfo.InvariantCulture);
        }

        // Climate experiments: "harsh:3" adds degrees to the three winter months, or to the other nine.
        foreach ((string setting, int from, int to) in new[] { ("B2_WARMER_WINTER", 9, 11), ("B2_WARMER_SEASON", 0, 8) })
        {
            foreach (string rule in CampaignOptions.List(setting, ""))
            {
                string[] parts = rule.Split(':');
                float[] months = data.Climate(parts[0]).MonthlyMeanC;
                for (int month = from; month <= to; month++)
                {
                    months[month] += float.Parse(parts[1], CultureInfo.InvariantCulture);
                }
            }
        }

        if (CampaignOptions.Get("B2_SOIL", "") is { Length: > 0 } soil)
        {
            data.Config.Farming.HarvestFertilityCost = int.Parse(soil, CultureInfo.InvariantCulture);
        }

        return data;
    }
}

using System.Globalization;

namespace Emberfold.Sim.Tests.Campaign;

/// <summary>Environment settings shared by the test campaign (docs/08-caderno-de-testes.md).</summary>
internal static class CampaignOptions
{
    public static string Get(string name, string fallback) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : fallback;

    public static string[] List(string name, string fallback) => Get(name, fallback).Split(',', StringSplitOptions.RemoveEmptyEntries);

    public static int Int(string name, int fallback) => int.Parse(Get(name, fallback.ToString(CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);

    /// <summary>"101-140" or "7" or "1,5,9".</summary>
    public static ulong[] Seeds(string name, string fallback)
    {
        var seeds = new List<ulong>();
        foreach (string part in List(name, fallback))
        {
            string[] range = part.Split('-');
            ulong first = ulong.Parse(range[0], CultureInfo.InvariantCulture);
            ulong last = ulong.Parse(range[^1], CultureInfo.InvariantCulture);
            for (ulong seed = first; seed <= last; seed++)
            {
                seeds.Add(seed);
            }
        }

        return [.. seeds];
    }

    /// <summary>Where the campaign writes its files: B2_OUT, or out/campaign in the repository.</summary>
    public static string OutputDirectory()
    {
        string? path = Environment.GetEnvironmentVariable("B2_OUT");
        if (string.IsNullOrEmpty(path))
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Emberfold.sln")))
            {
                directory = directory.Parent;
            }

            path = Path.Combine(directory?.FullName ?? ".", "out", "campaign");
        }

        Directory.CreateDirectory(path);
        return path;
    }

    public static ParallelOptions Parallelism => new() { MaxDegreeOfParallelism = Int("B2_THREADS", Math.Max(1, Environment.ProcessorCount - 1)) };
}

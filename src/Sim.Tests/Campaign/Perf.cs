using System.Diagnostics;
using System.Globalization;
using Emberfold.Sim.Data;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Tests.Campaign;

/// <summary>
/// Section F, what src/Sim.Bench does not cover: crowds of 300 and 500 on a large map
/// over three years, and a played village over 30 years (tick times, allocation, save
/// size and save and load times). Run on an idle machine; one thread.
/// Writes out/campaign/&lt;B2_NAME&gt;.txt.
/// </summary>
internal static class Perf
{
    public static void Run(Action<string> log)
    {
        GameData data = Matrix.Data();
        var lines = new List<string>();
        // Warm-up, so that the first scenario does not pay for compiling the code.
        Simulation warm = Simulation.CreateNew(data, new NewGameParams(new MapGenParams(7), "fair", "easy", "Teste", false, false));
        DevScenarios.AddCrowd(warm, 100, radius: 60, stockpiles: 4);
        warm.Run(3000);
        SaveGame.Save(warm, Stream.Null);

        foreach (int crowd in new[] { 300, 500 })
        {
            Simulation simulation = Simulation.CreateNew(data, new NewGameParams(new MapGenParams(12345), "fair", "easy", "Teste", false, false));
            DevScenarios.AddCrowd(simulation, crowd, radius: 90, stockpiles: 12);
            var bot = (ReferenceBot?)null;
            lines.Add($"== crowd {crowd}, map 512");
            Measure(data, simulation, bot, 3, 1, lines);
        }

        foreach ((int size, int years) in new[] { (256, 30), (512, 30) })
        {
            lines.Add($"== played village, map {size}, difficulty easy, {years} years");
            Simulation simulation = Simulation.CreateNew(data, new NewGameParams(new MapGenParams(401, size, size), "fair", "easy", "Teste", true, true));
            Measure(data, simulation, null, years, 5, lines, new Player(BotSkill.Expert, "competent"));
        }

        string path = Path.Combine(CampaignOptions.OutputDirectory(), CampaignOptions.Get("B2_NAME", "perf") + ".txt");
        File.WriteAllLines(path, lines);
        log($"perf: {path}");
    }

    private static void Measure(GameData data, Simulation simulation, ReferenceBot? bot, int years, int every, List<string> lines, Player? player = null)
    {
        var ticks = new double[VillageRun.TicksPerYear * every];
        for (int block = 0; block < years / every; block++)
        {
            long allocated = 0;
            double worstBot = 0;
            for (int i = 0; i < ticks.Length; i++)
            {
                if (player is not null)
                {
                    long started = Stopwatch.GetTimestamp();
                    player.Update(simulation);
                    worstBot = Math.Max(worstBot, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
                }

                bot?.Update(simulation);
                long before = GC.GetAllocatedBytesForCurrentThread();
                long start = Stopwatch.GetTimestamp();
                simulation.Tick();
                ticks[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds * 1000;
                allocated += GC.GetAllocatedBytesForCurrentThread() - before;
                simulation.Events.Clear();
            }

            Array.Sort(ticks);
            var watch = Stopwatch.StartNew();
            SaveGame.Snapshot snapshot = SaveGame.Capture(simulation);
            double capture = watch.Elapsed.TotalMilliseconds;
            using var stream = new MemoryStream();
            watch.Restart();
            snapshot.WriteTo(stream);
            double write = watch.Elapsed.TotalMilliseconds;
            stream.Position = 0;
            watch.Restart();
            SaveGame.Load(stream, data);
            double load = watch.Elapsed.TotalMilliseconds;
            watch.Restart();
            simulation.ComputeStateHash();
            double hash = watch.Elapsed.TotalMilliseconds;
            lines.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"year {(block + 1) * every,2}: people {simulation.Villagers.Store.Slots.Count,3} buildings {simulation.Buildings.Slots.Count,3} tasks {simulation.Tasks.Slots.Count,5} log {simulation.Commands.Log.Count,6} | tick us mean {ticks.Average():0} p99 {ticks[ticks.Length * 99 / 100]:0} p99.99 {ticks[(int)(ticks.Length * 0.9999)]:0} worst {ticks[^1]:0} | alloc {allocated / 1024.0 / every:0} KB/year, heap {GC.GetTotalMemory(true) / 1048576.0:0} MB | save {stream.Length / 1024} KB copy {capture:0.0} ms write {write:0} ms load {load:0} ms hash {hash:0.0} ms"));
        }
    }
}

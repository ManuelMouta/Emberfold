using System.Globalization;
using System.Runtime.InteropServices;
using Banished2.Sim;
using Banished2.Sim.Data;
using Banished2.Sim.World;

namespace Banished2.Sim.Bench;

/// <summary>
/// State hashes of a few fixed games, to compare two computers: run it on both
/// from the same commit and every line but the first must be equal. This is how
/// the determinism of the simulation across processors (ARM64, x64) is checked.
/// </summary>
internal static class Fingerprint
{
    public static void Print(GameData data)
    {
        Console.WriteLine($"{RuntimeInformation.OSDescription} {RuntimeInformation.ProcessArchitecture}");

        // New games: the map generator is where most of the floating point is.
        foreach (TerrainStyle style in new[] { TerrainStyle.Valleys, TerrainStyle.Mountains })
        {
            foreach (ulong seed in new ulong[] { 1, 12345, 987654321 })
            {
                var parameters = new NewGameParams(new MapGenParams(seed, Style: style), "fair", "hard", "Fingerprint");
                Line($"map {style} {seed}", Simulation.CreateNew(data, parameters));
            }
        }

        // Played games, driven by the reference bot, with disasters and spoiling food.
        foreach ((string climate, string difficulty) in new[] { ("mild", "easy"), ("fair", "medium"), ("harsh", "hard") })
        {
            var parameters = new NewGameParams(new MapGenParams(7, 192, 192), climate, difficulty, "Fingerprint", true, true);
            Play($"play {climate} {difficulty}", Simulation.CreateNew(data, parameters), years: 6);
        }

        // A save written on the development Mac, loaded here and played on.
        string source = Path.GetDirectoryName(Path.GetDirectoryName(DataLocator.FindDataDirectory()))!;
        using FileStream stream = File.OpenRead(Path.Combine(source, "Sim.Tests", "saves", $"v{SaveGame.Version}.b2save"));
        Simulation loaded = SaveGame.Load(stream, data);
        Line($"save v{SaveGame.Version} loaded", loaded);
        Play($"save v{SaveGame.Version}", loaded, years: 3);
    }

    private static void Play(string name, Simulation simulation, int years)
    {
        var bot = new ReferenceBot();
        for (int year = 1; year <= years; year++)
        {
            for (int i = 0; i < simulation.Clock.TicksPerYear; i++)
            {
                bot.Update(simulation);
                simulation.Tick();
                simulation.Events.Clear();
            }

            Line(string.Create(CultureInfo.InvariantCulture, $"{name} +{year}y"), simulation);
        }
    }

    private static void Line(string name, Simulation simulation) =>
        Console.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"{name,-32} {simulation.ComputeStateHash():X16}  people {simulation.Villagers.Store.Slots.Count}"));
}

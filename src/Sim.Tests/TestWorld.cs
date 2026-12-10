using Emberfold.Sim.Data;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Tests;

/// <summary>Shared fixtures: the real game data and small maps that keep tests fast.</summary>
internal static class TestWorld
{
    private static readonly Lazy<GameData> LazyData =
        new(() => GameData.LoadFromDirectory(DataLocator.FindDataDirectory()));

    public static GameData Data => LazyData.Value;

    public static NewGameParams Params(ulong seed = 1, int size = 128, string climate = "fair") =>
        new(new MapGenParams(seed, size, size), climate, "hard");

    public static Simulation NewSimulation(ulong seed = 1, int size = 128, string climate = "fair") =>
        Simulation.CreateNew(Data, Params(seed, size, climate));
}

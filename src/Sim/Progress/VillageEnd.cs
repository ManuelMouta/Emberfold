using Emberfold.Sim.Buildings;
using Emberfold.Sim.Core;
using Emberfold.Sim.Data;

namespace Emberfold.Sim.Progress;

/// <summary>What a village's legacy is made of, in points (task 32.1). Weights live in config.jsonc.</summary>
public readonly record struct LegacyBreakdown(int Population, int Years, int Achievements, int Stock)
{
    public int Total => Population + Years + Achievements + Stock;
}

/// <summary>
/// The end of the game (task 32.1): a village that had people and has none left is lost.
/// Nothing stops when that happens: the simulation keeps running, so the state stays a pure
/// function of the seed and the commands. The flag is what the interface reads to pause the
/// game and show the end screen (play can go on, watching the empty village).
/// </summary>
/// <remarks>
/// Saved state (version 38): the highest population ever, the cause of the latest death (the
/// cause of the end once nobody is left), and, once the end has come, the tick and the
/// legacy score frozen at that moment. Nothing but a village that has had people can end.
/// </remarks>
public sealed class VillageEnd
{
    private readonly LegacyConfig _config;

    public VillageEnd(LegacyConfig config) => _config = config;

    /// <summary>The most people the village has ever had.</summary>
    public int PeakPopulation { get; private set; }

    /// <summary>The <see cref="Villagers.DeathCause"/> of the latest death (0: none yet).</summary>
    public int LastDeathCause { get; private set; }

    public bool Ended => EndedAt >= 0;

    /// <summary>Tick at which the last villager died; -1 while the village lives.</summary>
    public long EndedAt { get; private set; } = -1;

    /// <summary>The legacy at the moment of the end (all zero before it).</summary>
    public LegacyBreakdown Legacy { get; private set; }

    internal void NoteDeath(int cause) => LastDeathCause = cause;

    /// <summary>Every tick, after the villagers: tracks the peak and ends the game when nobody is left.</summary>
    internal bool Check(Simulation simulation)
    {
        int people = simulation.Villagers.Store.Slots.Count;
        if (people > PeakPopulation)
        {
            PeakPopulation = people;
        }

        if (people > 0 || Ended || PeakPopulation == 0)
        {
            return false;
        }

        EndedAt = simulation.Clock.Tick;
        Legacy = Score(simulation, PeakPopulation);
        return true;
    }

    /// <summary>
    /// The legacy of the village as it stands: the people it reached, the years it lasted, the
    /// achievements won and the worth of what is in store (what merchants would count it as).
    /// </summary>
    public LegacyBreakdown Score(Simulation simulation, int people)
    {
        int won = 0;
        for (int i = 0; i < simulation.Achievements.Count; i++)
        {
            won += simulation.Achievements.IsWon(i) ? 1 : 0;
        }

        long stock = 0;
        BuildingStore buildings = simulation.Buildings;
        IReadOnlyList<ResourceDef> resources = simulation.Data.Resources;
        for (int slot = 0; slot < buildings.Slots.HighWater; slot++)
        {
            if (!buildings.Slots.IsAlive(slot) || !buildings.IsComplete(slot))
            {
                continue;
            }

            for (int r = 0; r < resources.Count; r++)
            {
                stock += (long)buildings.AmountOf(slot, r) * resources[r].TradeValue;
            }
        }

        long years = simulation.Clock.Tick / simulation.Clock.TicksPerYear;
        return new LegacyBreakdown(
            people * _config.PerPerson,
            (int)Math.Min(int.MaxValue / 4, years * _config.PerYear),
            won * _config.PerAchievement,
            (int)Math.Min(int.MaxValue / 4, stock / Math.Max(1, _config.StockValuePerPoint)));
    }

    internal void Write(BinaryWriter writer)
    {
        writer.Write(PeakPopulation);
        writer.Write(LastDeathCause);
        writer.Write(EndedAt);
        writer.Write(Legacy.Population);
        writer.Write(Legacy.Years);
        writer.Write(Legacy.Achievements);
        writer.Write(Legacy.Stock);
    }

    internal void Read(BinaryReader reader)
    {
        PeakPopulation = reader.ReadInt32();
        LastDeathCause = reader.ReadInt32();
        EndedAt = reader.ReadInt64();
        Legacy = new LegacyBreakdown(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
        if (PeakPopulation < 0 || LastDeathCause < 0)
        {
            throw new InvalidDataException("Negative end state.");
        }
    }

    internal void AddTo(ref StateHasher hasher)
    {
        hasher.Add(PeakPopulation);
        hasher.Add(LastDeathCause);
        hasher.Add(EndedAt);
        hasher.Add(Legacy.Population);
        hasher.Add(Legacy.Years);
        hasher.Add(Legacy.Achievements);
        hasher.Add(Legacy.Stock);
    }

    /// <summary>
    /// Games saved before the end existed: the peak is what the village has now (what it had
    /// before is not known) and nobody is lost yet.
    /// </summary>
    internal void StartFrom(int people) => PeakPopulation = Math.Max(PeakPopulation, people);
}

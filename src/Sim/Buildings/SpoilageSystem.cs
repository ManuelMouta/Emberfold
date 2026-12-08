using Banished2.Sim.Core;
using Banished2.Sim.Data;

namespace Banished2.Sim.Buildings;

/// <summary>
/// Perishable food (task 14.4), an option chosen when the game starts. Once a
/// month every building loses part of the food it holds: each food at its own
/// rate (<see cref="ResourceDef.SpoilPerMille"/>), slower where the building
/// keeps it well (<see cref="BuildingDef.SpoilagePercent"/>: a barn), and half
/// as fast after a month whose mean temperature was below freezing. A carrier
/// on the way to fetch food takes what is left when it gets there.
/// </summary>
/// <remarks>
/// Whole units only: a small heap may not lose anything in a month. The only
/// state is what was lost last month, kept for the interface.
/// </remarks>
public sealed class SpoilageSystem
{
    private readonly GameData _data;
    private readonly BuildingStore _buildings;
    private readonly ClimateDef _climate;

    public SpoilageSystem(GameData data, BuildingStore buildings, ClimateDef climate, bool enabled)
    {
        _data = data;
        _buildings = buildings;
        _climate = climate;
        Enabled = enabled;
    }

    public bool Enabled { get; }

    internal Progress.SkillTree? Tree { get; set; }

    /// <summary>Food lost across the village at the last turn of the month.</summary>
    public int LostLastMonth { get; private set; }

    /// <summary>
    /// Parts per ten thousand of a food a building loses in a month, in the
    /// month that just ended (for the building panels; 0 when the option is off).
    /// </summary>
    public int RatePer10000(int slot, int resource, int endedMonth)
    {
        ResourceDef food = _data.Resources[resource];
        if (!Enabled || food.Category != ResourceCategory.Food || food.SpoilPerMille <= 0)
        {
            return 0;
        }

        int cold = _climate.MonthlyMeanC[endedMonth] < 0f ? _data.Config.Spoilage.ColdPercent : 100;
        return food.SpoilPerMille * _buildings.DefOf(slot).SpoilagePercent * cold / 1000 * (100 - (Tree?.Of(SkillEffect.Spoilage) ?? 0)) / 100;
    }

    /// <summary>At the start of a month: the month before it is the one that has passed.</summary>
    internal void UpdateMonth(long tick, int month, EventBuffer events)
    {
        if (!Enabled)
        {
            return;
        }

        int ended = (month + 11) % 12;
        int lost = 0;
        for (int slot = 0; slot < _buildings.Slots.HighWater; slot++)
        {
            if (!_buildings.Slots.IsAlive(slot) || !_buildings.IsComplete(slot))
            {
                continue;
            }

            for (int r = 0; r < _data.Resources.Count; r++)
            {
                int free = _buildings.AmountOf(slot, r);
                if (free <= 0)
                {
                    continue;
                }

                int rate = RatePer10000(slot, r, ended);
                int gone = (int)((long)free * rate / 10_000);
                if (gone > 0)
                {
                    lost += _buildings.Withdraw(slot, r, gone);
                }
            }
        }

        LostLastMonth = lost;
        if (lost > 0)
        {
            events.Add(new SimEvent(SimEventType.FoodSpoiled, tick, lost));
        }
    }

    internal void Write(BinaryWriter writer) => writer.Write(LostLastMonth);

    internal void Read(BinaryReader reader) => LostLastMonth = reader.ReadInt32();

    internal void AddTo(ref StateHasher hasher) => hasher.Add(LostLastMonth);
}

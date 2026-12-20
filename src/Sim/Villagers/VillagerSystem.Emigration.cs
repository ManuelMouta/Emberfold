using Emberfold.Sim.Core;
using Emberfold.Sim.Data;

namespace Emberfold.Sim.Villagers;

/// <summary>
/// Unrest and emigration (task 32.4). A grown-up whose happiness stays below a threshold adds a day
/// to a personal count; days of contentment take a little off it. At the start of each month a
/// household with someone past the grace may pack up and leave the village for good, as a whole.
/// Three guards stop a bad spell from emptying the village (doc 05, D77): emigration alone never takes
/// the village below a minimum population or below a share of its peak, no more than a share of it
/// leaves in a month, and the chance is small and scaled by the level.
/// </summary>
public sealed partial class VillagerSystem
{
    private Rng _emigrationRng;
    private int _emigrationPercent = 100;
    private bool[] _familyChecked = [];

    private EmigrationConfig Leaving => _data.Config.Emigration;

    /// <summary>Overrides the level's scale of the emigration chance (tests).</summary>
    internal void SetEmigrationPercent(int percent) => _emigrationPercent = percent;

    /// <summary>Days of sustained unhappiness of a villager (0 for the children).</summary>
    public int UnhappyDaysOf(int slot) => Store.UnhappyDays[slot];

    /// <summary>Whether this villager has been unhappy long enough that their household may leave.</summary>
    public bool WantsToLeave(int slot) => Store.UnhappyDays[slot] >= Leaving.GraceDays;

    /// <summary>The days count, once a day per villager (after the happiness step).</summary>
    private void CountUnhappyDay(int slot)
    {
        VillagerStore store = Store;
        if (AgeOf(slot) < Population.AdultAge)
        {
            store.UnhappyDays[slot] = 0;
            return;
        }

        EmigrationConfig leaving = Leaving;
        store.UnhappyDays[slot] = store.Happiness[slot] < leaving.UnhappyBelow
            ? store.UnhappyDays[slot] + 1
            : Math.Max(0, store.UnhappyDays[slot] - leaving.RecoverPerDay);
    }

    /// <summary>Start of a month: households with someone past the grace may leave.</summary>
    private void MaybeEmigrate(long tick)
    {
        VillagerStore store = Store;
        EmigrationConfig leaving = Leaving;
        int population = store.Slots.Count;
        int peak = End?.PeakPopulation ?? population;
        int floor = Math.Max(leaving.MinPopulation, (int)(((long)peak * leaving.MinPeakPercent) + 99) / 100);
        if (population <= floor)
        {
            return;
        }

        int chance = leaving.MonthlyChancePercent * _emigrationPercent / 100;
        if (chance <= 0)
        {
            return;
        }

        if (_familyChecked.Length < _nextFamily)
        {
            _familyChecked = new bool[Math.Max(_nextFamily, _familyChecked.Length * 2)];
        }

        Array.Clear(_familyChecked, 0, _nextFamily);
        int cap = Math.Max(1, population * leaving.MaxMonthlyPercent / 100);
        int gone = 0;
        int highWater = store.Slots.HighWater;
        for (int slot = 0; slot < highWater; slot++)
        {
            if (!store.Slots.IsAlive(slot) || store.UnhappyDays[slot] < leaving.GraceDays)
            {
                continue;
            }

            int family = store.Family[slot];
            if (family < 0 || _familyChecked[family])
            {
                continue;
            }

            _familyChecked[family] = true;
            int size = 0;
            for (int other = 0; other < highWater; other++)
            {
                size += store.Slots.IsAlive(other) && store.Family[other] == family ? 1 : 0;
            }

            // The floor and the monthly cap; the first household of a month may go even if it is bigger than the cap.
            if (population - size < floor || (gone > 0 && gone + size > cap))
            {
                continue;
            }

            // Hunger and cold keep people where they are: only a household that is fed and warm can pick up and leave.
            // Without this, emigration would be a way out of a famine (doc 05, D77).
            if (InWant(family))
            {
                continue;
            }

            if (_emigrationRng.NextInt(100) >= chance)
            {
                continue;
            }

            Events.Add(new SimEvent(SimEventType.VillagerLeft, tick, (store.FirstName[slot] << 16) | store.FamilyName[slot], size));
            for (int member = 0; member < highWater; member++)
            {
                if (store.Slots.IsAlive(member) && store.Family[member] == family)
                {
                    Depart(member, tick);
                }
            }

            population -= size;
            gone += size;
        }
    }

    /// <summary>Whether anyone in the household is hungry or (in the cold) cold right now.</summary>
    private bool InWant(int family)
    {
        VillagerStore store = Store;
        NeedsConfig needs = Needs;
        for (int other = 0; other < store.Slots.HighWater; other++)
        {
            if (store.Slots.IsAlive(other) && store.Family[other] == family
                && (store.Fullness[other] < needs.HungryAt || (_coldDegrees > 0 && store.Warmth[other] < needs.ColdAt)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Takes someone out of the village without a death: what they carried goes into a store, nobody grieves.</summary>
    private void Depart(int slot, long tick)
    {
        VillagerStore store = Store;
        Abandon(slot, tick);
        if (store.CarryAmount[slot] > 0)
        {
            _buildings.DistributeToStorage(store.CarryResource[slot], store.CarryAmount[slot], store.FromCell[slot]);
            store.CarryAmount[slot] = 0;
            store.CarryResource[slot] = -1;
        }

        store.Remove(slot);
    }

    /// <summary>The average happiness of the grown-ups (the children's follows their parents'); 0 for an empty village.</summary>
    public int AverageHappiness()
    {
        VillagerStore store = Store;
        long sum = 0;
        int count = 0;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            if (store.Slots.IsAlive(slot) && AgeOf(slot) >= Population.AdultAge)
            {
                sum += store.Happiness[slot];
                count++;
            }
        }

        return count == 0 ? 0 : (int)(sum / count);
    }

    private void WriteEmigration(BinaryWriter writer) => _emigrationRng.Write(writer);

    private void ReadEmigration(BinaryReader reader)
    {
        if (SaveFormat.Version >= 39)
        {
            _emigrationRng = Rng.Read(reader);
        }
    }

    private void AddEmigrationTo(ref StateHasher hasher) => _emigrationRng.AddTo(ref hasher);
}

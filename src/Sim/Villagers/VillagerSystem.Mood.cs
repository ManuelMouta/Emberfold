using Emberfold.Sim.Core;
using Emberfold.Sim.Data;
using Emberfold.Sim.Entities;

namespace Emberfold.Sim.Villagers;

/// <summary>
/// Happiness (task 10.1): each villager has a target worked out from their
/// life (hunger, cold, a home, grief and joy in the family, a coat, the diet,
/// a quarry or mine next door), and happiness moves towards it a little every
/// day. Unhappy villagers work slower and stop more often for a pause.
/// </summary>
public sealed partial class VillagerSystem
{
    private Rng _moodRng;

    private HappinessConfig Mood => _data.Config.Happiness;

    /// <summary>Happiness of a villager, 0 to 100.</summary>
    public int HappinessOf(int slot) => Store.Happiness[slot];

    /// <summary>
    /// Moves each villager's happiness towards its target, once a day per
    /// villager, spread over the day by slot so no tick does them all.
    /// </summary>
    private void UpdateHappiness(int slot, long tick)
    {
        int ticksPerDay = _data.Config.Time.TicksPerDay;
        if ((tick + slot) % ticksPerDay != 0)
        {
            return;
        }

        int target = TargetHappiness(slot, tick);
        int step = Mood.StepPerDay;
        int now = Store.Happiness[slot];
        Store.Happiness[slot] = now < target ? Math.Min(target, now + step) : Math.Max(target, now - step);
        CountUnhappyDay(slot);
    }

    /// <summary>What happiness tends to, from the villager's life right now.</summary>
    public int TargetHappiness(int slot, long tick)
    {
        VillagerStore store = Store;
        HappinessConfig mood = Mood;
        NeedsConfig needs = Needs;
        int target = mood.Base;

        target += store.Fullness[slot] < needs.StarvingAt ? mood.Starving
            : store.Fullness[slot] < needs.HungryAt ? mood.Hungry : 0;
        target += _coldDegrees > 0 && store.Warmth[slot] < needs.ColdAt ? mood.Cold : 0;
        target += tick < store.GriefUntil[slot] ? mood.Grief : 0;
        target += tick < store.JoyUntil[slot] ? mood.Joy : 0;
        target += store.Coat[slot] >= 0 ? mood.Coat : 0;
        target += DietGroupsOf(slot) * mood.PerDietGroup;

        target += tick < store.AleUntil[slot] ? mood.Ale : 0;
        target += store.Disease[slot] != 0 ? mood.Sick : 0;
        target += ChapelHappiness();
        target -= DemandPenalty(slot);

        int home = HomeOf(slot);
        target += home >= 0 ? AroundHome(home)
            : AgeOf(slot) >= Population.ChildWorkAge ? mood.Homeless : 0;

        return Math.Clamp(target, 0, 100);
    }

    /// <summary>Whether a quarry or mine spoils the view from the villager's home (for the panel).</summary>
    public bool EyesoreNearHome(int slot) => HomeOf(slot) is int home && home >= 0 && EyesoreNear(home);

    /// <summary>Whether the villager is content: full work and no pauses.</summary>
    public bool IsContent(int slot) => Store.Happiness[slot] >= Mood.ContentFrom;

    /// <summary>A working quarry or mine within the eyesore radius of a house.</summary>
    private bool EyesoreNear(int house)
    {
        (int hx, int hy, int hw, int hh) = _buildings.RectOf(house);
        int radius = Mood.EyesoreRadius;
        for (int b = 0; b < _buildings.Slots.HighWater; b++)
        {
            if (!_buildings.Slots.IsAlive(b) || _buildings.DefOf(b).Extraction is null)
            {
                continue;
            }

            (int x, int y, int w, int h) = _buildings.RectOf(b);
            int dx = Math.Max(0, Math.Max(x - (hx + hw), hx - (x + w)));
            int dy = Math.Max(0, Math.Max(y - (hy + hh), hy - (y + h)));
            if (Math.Max(dx, dy) <= radius)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>How far below content a villager is: 0 when content, 100 at happiness 0.</summary>
    private int Discontent(int slot)
    {
        int content = Math.Max(1, Mood.ContentFrom);
        return Math.Max(0, content - Store.Happiness[slot]) * 100 / content;
    }

    /// <summary>Work done per tick, in percent of a content villager's.</summary>
    private int MoodPercent(int slot) => 100 - ((100 - Mood.ProductivityAtZero) * Discontent(slot) / 100);

    /// <summary>
    /// Before going to work an unhappy villager sometimes stands about for a
    /// while instead (the original's idling). Hunger and cold still interrupt it.
    /// </summary>
    private bool PlanPause(int slot)
    {
        int chance = Mood.PauseChanceAtZero * Discontent(slot) / 100;
        if (chance <= 0 || _moodRng.NextInt(100) >= chance)
        {
            return false;
        }

        Store.Enqueue(slot, ActionType.Rest, Store.FromCell[slot], 0, Mood.PauseTicks);
        return true;
    }

    private void Rest(int slot, int front)
    {
        VillagerStore store = Store;
        if (--store.ActionData1[front] <= 0)
        {
            store.PopFront(slot);
        }
    }

    /// <summary>A wedding or birth: everyone in the family is cheered for a while.</summary>
    private void Rejoice(int family, long tick) => MarkFamily(family, -1, tick + ((long)Mood.JoyDays * _data.Config.Time.TicksPerDay), joy: true);

    /// <summary>A death: the rest of the family grieves for a while (less when the dead could be buried).</summary>
    private void Grieve(int family, int dead, long tick, bool buried)
    {
        long days = (long)Mood.GriefDays * (buried ? Mood.BuriedGriefPercent : 100) / 100;
        MarkFamily(family, dead, tick + (days * _data.Config.Time.TicksPerDay), joy: false);
    }

    private void MarkFamily(int family, int except, long until, bool joy)
    {
        VillagerStore store = Store;
        for (int other = 0; other < store.Slots.HighWater; other++)
        {
            if (other == except || !store.Slots.IsAlive(other) || store.Family[other] != family)
            {
                continue;
            }

            if (joy)
            {
                store.JoyUntil[other] = Math.Max(store.JoyUntil[other], until);
            }
            else
            {
                store.GriefUntil[other] = Math.Max(store.GriefUntil[other], until);
            }
        }
    }

    private void WriteMood(BinaryWriter writer) => _moodRng.Write(writer);

    private void ReadMood(BinaryReader reader)
    {
        if (SaveFormat.Version >= 17)
        {
            _moodRng = Rng.Read(reader);
        }
    }

    private void AddMoodTo(ref StateHasher hasher) => _moodRng.AddTo(ref hasher);
}

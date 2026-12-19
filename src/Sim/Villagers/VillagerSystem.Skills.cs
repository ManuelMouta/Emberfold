using Emberfold.Sim.Data;
using Emberfold.Sim.Entities;

namespace Emberfold.Sim.Villagers;

/// <summary>
/// Skills learnt by practice: a level from 0 to 100 per profession that rises
/// with the work done in it and slowly falls when not practised. It sets
/// productivity (60% to 130%). Workplaces and builders take the most skilled
/// free labourers; newborns start with a little of their parents' skill.
/// </summary>
public sealed partial class VillagerSystem
{
    private SkillConfig Skills => _data.Config.Skills;

    /// <summary>Skill (0-100) of a villager in a profession.</summary>
    public int SkillOf(int slot, Profession profession) => Store.Skills[(slot * VillagerStore.ProfessionKinds) + (int)profession];

    /// <summary>Productivity in its current profession, in percent (rounded).</summary>
    public int ProductivityPercent(int slot)
    {
        SkillConfig skills = Skills;
        int skill = SkillOf(slot, Store.Profession[slot]);
        return skills.MinProductivityPercent + (((skill * (skills.MaxProductivityPercent - skills.MinProductivityPercent)) + 50) / 100);
    }

    private void SetSkill(int slot, Profession profession, int value) =>
        Store.Skills[(slot * VillagerStore.ProfessionKinds) + (int)profession] = (byte)Math.Clamp(value, 0, 100);

    /// <summary>Every skill at the same level (settlers arrive experienced).</summary>
    private void SetAllSkills(int slot, int value)
    {
        for (int p = 0; p < VillagerStore.ProfessionKinds; p++)
        {
            SetSkill(slot, (Profession)p, value);
        }
    }

    private void Practise(int slot, int units)
    {
        VillagerStore store = Store;
        // In hundredths of a work unit: schooling makes each unit of work teach more (task 12.1).
        store.Practice[slot] += units * LearnPercent(slot);
        int perPoint = Skills.WorkUnitsPerPoint * 100;
        if (store.Practice[slot] < perPoint)
        {
            return;
        }

        store.Practice[slot] -= perPoint;
        Profession profession = store.Profession[slot];
        SetSkill(slot, profession, SkillOf(slot, profession) + 1);
    }

    /// <summary>Skills not practised fade: one point every few days, staggered by villager. Run daily.</summary>
    private void FadeSkills(long tick)
    {
        long day = tick / _data.Config.Time.TicksPerDay;
        int every = Skills.DecayEveryDays;
        VillagerStore store = Store;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            if (!store.Slots.IsAlive(slot) || (day + slot) % every != 0)
            {
                continue;
            }

            for (int p = 0; p < VillagerStore.ProfessionKinds; p++)
            {
                int index = (slot * VillagerStore.ProfessionKinds) + p;
                if (p != (int)store.Profession[slot] && store.Skills[index] > 0)
                {
                    store.Skills[index]--;
                }
            }
        }
    }

    /// <summary>A newborn's head start: a share of each parent's skill in that parent's profession.</summary>
    private void Inherit(int baby, int mother)
    {
        int father = SpouseOf(mother);
        foreach (int parent in (ReadOnlySpan<int>)[mother, father])
        {
            if (parent < 0)
            {
                continue;
            }

            Profession profession = Store.Profession[parent];
            int bonus = SkillOf(parent, profession) * Skills.InheritedPercent / 100;
            SetSkill(baby, profession, Math.Max(SkillOf(baby, profession), bonus));
        }
    }

    /// <summary>The free working-age labourer most skilled in a profession (ties: lowest slot), or -1.</summary>
    /// <param name="workplace">When given, only labourers who can walk to this building count (task 30.5).</param>
    private int MostSkilledLaborer(Profession profession, int workplace = -1)
    {
        VillagerStore store = Store;
        int best = -1;
        int bestSkill = -1;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            if (store.Slots.IsAlive(slot)
                && store.Profession[slot] == Profession.Laborer
                && IsWorkingAdult(slot)
                && SkillOf(slot, profession) > bestSkill
                && (workplace < 0 || _buildings.AccessCell(workplace, store.FromCell[slot]) >= 0))
            {
                bestSkill = SkillOf(slot, profession);
                best = slot;
            }
        }

        return best;
    }
}

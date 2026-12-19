using Emberfold.Sim.Data;
using Emberfold.Sim.Entities;

namespace Emberfold.Sim.Villagers;

/// <summary>
/// School (task 12.1): young people from 10 to 15 with a place at a staffed
/// school go to lessons instead of work. Lessons add up to their schooling,
/// which makes every later day of work teach more (up to half again as much,
/// in proportion), and now and then raise every skill a point. Without a
/// teacher there are no lessons; what was learnt is kept.
/// </summary>
public sealed partial class VillagerSystem
{
    /// <summary>
    /// The school of each pupil (-1: none), worked out at most once a tick from
    /// ages and staffing. Derived and never saved; the answer depends on when it
    /// was asked, so it is forgotten with the other caches (ForgetTickCaches).
    /// </summary>
    private int[] _pupilSchool = [];
    private long _pupilsTick = -1;

    private EducationConfig Education => _data.Config.Education;

    /// <summary>Schooling, 0 to 100.</summary>
    public int SchoolingOf(int slot) => Math.Min(100, (int)((long)Store.SchoolTicks[slot] * 100 / Math.Max(1, FullSchooling)));

    /// <summary>Ticks of lessons a full schooling takes (task 21.8: fewer with quicker pupils).</summary>
    private int FullSchooling => Education.FullSchoolingTicks * 100 / (100 + Bonus(SkillEffect.Schooling));

    /// <summary>How much a unit of work teaches, in percent: 100, more with schooling.</summary>
    public int LearnPercent(int slot) => 100 + (Education.LearnBonusPercent * SchoolingOf(slot) / 100);

    /// <summary>Whether the villager has a place at a staffed school today.</summary>
    public bool IsPupil(int slot) => SchoolOf(slot) >= 0;

    /// <summary>The school the villager goes to today, or -1.</summary>
    public int SchoolOf(int slot)
    {
        EnsurePupils();
        return slot < _pupilSchool.Length ? _pupilSchool[slot] : -1;
    }

    /// <summary>The village's people: adults (working age and older, not at school), pupils and children.</summary>
    public (int Adults, int Students, int Children) CountByStage()
    {
        int adults = 0;
        int students = 0;
        int children = 0;
        for (int slot = 0; slot < Store.Slots.HighWater; slot++)
        {
            if (!Store.Slots.IsAlive(slot))
            {
                continue;
            }

            if (AgeOf(slot) < Population.AdultAge)
            {
                children++;
            }
            else if (IsPupil(slot))
            {
                students++;
            }
            else
            {
                adults++;
            }
        }

        return (adults, students, children);
    }

    /// <summary>Pupils of a school today.</summary>
    public int PupilsAt(int school)
    {
        EnsurePupils();
        int count = 0;
        for (int slot = 0; slot < Store.Slots.HighWater; slot++)
        {
            count += Store.Slots.IsAlive(slot) && _pupilSchool[slot] == school ? 1 : 0;
        }

        return count;
    }

    /// <summary>
    /// Places at school, at most once a tick: young people of school age, in slot order,
    /// to the staffed schools in slot order until their places are full.
    /// </summary>
    private void EnsurePupils()
    {
        VillagerStore store = Store;
        if (_pupilsTick == _now && _pupilSchool.Length >= store.Slots.HighWater)
        {
            return;
        }

        _pupilsTick = _now;
        if (_pupilSchool.Length < store.Slots.HighWater)
        {
            _pupilSchool = new int[Math.Max(store.Slots.HighWater, _pupilSchool.Length * 2)];
        }

        Array.Fill(_pupilSchool, -1);
        int school = NextSchool(-1);
        int left = school >= 0 ? _buildings.DefOf(school).Pupils : 0;
        for (int slot = 0; slot < store.Slots.HighWater && school >= 0; slot++)
        {
            if (!store.Slots.IsAlive(slot))
            {
                continue;
            }

            int age = AgeOf(slot);
            if (age < Population.AdultAge || age >= Education.StudyUntilAge)
            {
                continue;
            }

            _pupilSchool[slot] = school;
            if (--left == 0)
            {
                school = NextSchool(school);
                left = school >= 0 ? _buildings.DefOf(school).Pupils : 0;
            }
        }
    }

    private int NextSchool(int after)
    {
        for (int b = after + 1; b < _buildings.Slots.HighWater; b++)
        {
            if (_buildings.Slots.IsAlive(b) && _buildings.IsComplete(b) && _buildings.DefOf(b).Pupils > 0 && IsStaffed(b))
            {
                return b;
            }
        }

        return -1;
    }

    /// <summary>A pupil goes to a lesson.</summary>
    private bool PlanSchool(int slot, int cell)
    {
        int school = SchoolOf(slot);
        int access = school < 0 ? -1 : _buildings.AccessCell(school, cell);
        if (access < 0)
        {
            return false;
        }

        Store.Enqueue(slot, ActionType.MoveTo, access, 0);
        Store.Enqueue(slot, ActionType.Study, school, _buildings.Slots.IdOf(school).Generation, Education.LessonTicks);
        return true;
    }

    /// <summary>A tick of a lesson: schooling grows, and every so often every skill a point.</summary>
    private void Study(int slot, int front)
    {
        VillagerStore store = Store;
        int school = store.ActionTarget[front];
        if (!_buildings.Slots.IsAlive(new EntityId(school, store.ActionArg[front])) || !IsStaffed(school))
        {
            store.PopFront(slot);
            return;
        }

        if (store.SchoolTicks[slot] < FullSchooling)
        {
            store.SchoolTicks[slot]++;
            int every = Education.SkillPointEveryTicks * 100 / (100 + Bonus(SkillEffect.Schooling));
            if (store.SchoolTicks[slot] % every == 0)
            {
                for (int p = 0; p < VillagerStore.ProfessionKinds; p++)
                {
                    SetSkill(slot, (Profession)p, SkillOf(slot, (Profession)p) + 1);
                }
            }
        }

        if (--store.ActionData1[front] <= 0)
        {
            store.PopFront(slot);
        }
    }
}

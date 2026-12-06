using Banished2.Sim.Data;
using Banished2.Sim.Villagers;

namespace Banished2.Sim.Tests;

/// <summary>Task 12.1: pupils go to school; schooling speeds up learning by practice, in proportion.</summary>
public class SchoolTests
{
    private static (Simulation Simulation, int School) WithSchool(bool teacher)
    {
        Simulation simulation = Scenario.Flat();
        BuildingDef def = simulation.Data.Building("school");
        int school = simulation.Buildings.Add(def, 30, 30, def.Width, def.Height).Slot;
        Scenario.Villager(simulation, 25, 25); // the teacher, if wanted
        Scenario.NoBuilders(simulation);
        simulation.Commands.Enqueue(new SetWorkersCommand(school, simulation.Buildings.Slots.IdOf(school).Generation, teacher ? 1 : 0));
        simulation.Run(simulation.Data.Config.Time.TicksPerDay);
        return (simulation, school);
    }

    [Fact]
    public void APupilSpendsTheDayAtSchoolInsteadOfWorking()
    {
        (Simulation simulation, int school) = WithSchool(teacher: true);
        Assert.Equal(1, simulation.Villagers.WorkersAt(school));
        int pupil = simulation.Villagers.SpawnPerson(0, simulation.Grid.Index(20, 20), simulation.Clock.Tick, -1, Sex.Female, 12).Slot;
        simulation.Run(simulation.Data.Config.Time.TicksPerDay * 3);

        Assert.True(simulation.Villagers.IsPupil(pupil));
        Assert.False(simulation.Villagers.IsWorkingAdult(pupil));
        Assert.True(simulation.Villagers.Store.SchoolTicks[pupil] > 0, "lessons had");
    }

    [Fact]
    public void WithoutATeacherThereAreNoLessons()
    {
        (Simulation simulation, int _) = WithSchool(teacher: false);
        int pupil = simulation.Villagers.SpawnPerson(0, simulation.Grid.Index(20, 20), simulation.Clock.Tick, -1, Sex.Male, 12).Slot;
        simulation.Run(simulation.Data.Config.Time.TicksPerDay * 2);
        Assert.False(simulation.Villagers.IsPupil(pupil));
        Assert.Equal(0, simulation.Villagers.Store.SchoolTicks[pupil]);
        Assert.True(simulation.Villagers.IsWorkingAdult(pupil));
    }

    [Fact]
    public void ASchoolTakesItsPlacesAndNoMore()
    {
        (Simulation simulation, int school) = WithSchool(teacher: true);
        for (int i = 0; i < 25; i++)
        {
            simulation.Villagers.SpawnPerson(0, simulation.Grid.Index(10 + (i % 10), 40 + (i / 10)), simulation.Clock.Tick, -1, Sex.Male, 11);
        }

        simulation.Run(simulation.Data.Config.Time.TicksPerDay);
        Assert.Equal(simulation.Data.Building("school").Pupils, simulation.Villagers.PupilsAt(school));
    }

    [Fact]
    public void SchoolingSpeedsUpLearningInProportion()
    {
        Simulation simulation = Scenario.Flat();
        int a = Scenario.Villager(simulation, 20, 20);
        EducationConfig education = simulation.Data.Config.Education;
        VillagerSystem villagers = simulation.Villagers;
        Assert.Equal(100, villagers.LearnPercent(a));
        villagers.Store.SchoolTicks[a] = education.FullSchoolingTicks / 2;
        Assert.Equal(100 + (education.LearnBonusPercent / 2), villagers.LearnPercent(a));
        villagers.Store.SchoolTicks[a] = education.FullSchoolingTicks;
        Assert.Equal(100 + education.LearnBonusPercent, villagers.LearnPercent(a));
    }

    /// <summary>Skill points a wood cutter gains in some days, with this much schooling.</summary>
    private static int SkillGainedWith(int schoolTicks)
    {
        Simulation simulation = Scenario.Flat();
        BuildingDef def = simulation.Data.Building("wood_cutter");
        int cutter = simulation.Buildings.Add(def, 20, 10, def.Width, def.Height).Slot;
        simulation.Buildings.Deposit(cutter, simulation.Data.Resource("log").Index, 200);
        int villager = Scenario.Villager(simulation, 15, 15);
        Scenario.NoBuilders(simulation);
        simulation.Villagers.Store.SchoolTicks[villager] = schoolTicks;
        simulation.Run(200);
        int before = simulation.Villagers.SkillOf(villager, Profession.WoodCutter);
        simulation.Run(8000);
        return simulation.Villagers.SkillOf(villager, Profession.WoodCutter) - before;
    }

    [Fact]
    public void ASchooledWorkerLearnsFaster()
    {
        int unschooled = SkillGainedWith(0);
        int schooled = SkillGainedWith(TestWorld.Data.Config.Education.FullSchoolingTicks);
        Assert.True(unschooled > 0, "practice teaches");
        Assert.InRange(schooled * 100 / unschooled, 130, 170); // about half again as much
    }

    /// <summary>
    /// A pupil turns 16 mid-day, then the game is saved the same day: the loaded
    /// game must treat them exactly as the running one does.
    /// </summary>
    [Fact]
    public void APupilComingOfAgeJustAfterASaveStaysInStep()
    {
        (Simulation original, int _) = WithSchool(teacher: true);
        int pupil = original.Villagers.SpawnPerson(0, original.Grid.Index(20, 20), original.Clock.Tick, -1, Sex.Male, 12).Slot;
        original.Run((original.Data.Config.Time.TicksPerDay * 2) + 37); // mid-day
        Assert.True(original.Villagers.IsPupil(pupil));

        // They turn 16 ten ticks from now, after this day's places were handed out.
        long ticksPerAge = (long)original.Clock.TicksPerYear / original.Data.Config.Population.AgesPerYear;
        original.Villagers.Store.BirthTick[pupil] = original.Clock.Tick + 10 - (original.Data.Config.Education.StudyUntilAge * ticksPerAge);
        original.Run(20); // now 16, same day
        original.Villagers.Store.ClearPlan(pupil); // they decide again right away

        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
        original.Run(original.Data.Config.Time.TicksPerDay);
        loaded.Run(loaded.Data.Config.Time.TicksPerDay);
        Assert.False(original.Villagers.IsPupil(pupil));
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
    }
}

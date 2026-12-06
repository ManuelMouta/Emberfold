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
}

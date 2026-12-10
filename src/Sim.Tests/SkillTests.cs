using Emberfold.Sim.Data;
using Emberfold.Sim.Villagers;

namespace Emberfold.Sim.Tests;

public class SkillTests
{
    private static int TicksToWork(int skill)
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        int villager = Scenario.Villager(simulation, 15, 14);
        Scenario.NoBuilders(simulation);
        simulation.Villagers.Store.Skills[(villager * VillagerStore.ProfessionKinds) + (int)Profession.Laborer] = (byte)skill;
        VillagerStore store = simulation.Villagers.Store;
        store.Enqueue(villager, ActionType.Work, 0, 100);
        int ticks = 0;
        while (store.ActionCount[villager] > 0)
        {
            simulation.Tick();
            ticks++;
        }

        return ticks;
    }

    [Fact]
    public void ProductivityGoesFrom60To130PercentWithSkill()
    {
        SkillConfig skills = TestWorld.Data.Config.Skills;
        Assert.Equal(100, TicksToWork(skills.StartingSkill));
        Assert.InRange(TicksToWork(0), 165, 168);    // 100 / 60%
        Assert.InRange(TicksToWork(100), 76, 78);    // 100 / 130%
    }

    [Fact]
    public void PractiseRaisesTheSkillAndOtherSkillsFade()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        int villager = Scenario.Villager(simulation, 15, 14);
        Scenario.NoBuilders(simulation);
        VillagerStore store = simulation.Villagers.Store;
        int laborer = simulation.Villagers.SkillOf(villager, Profession.Laborer);
        int farmer = simulation.Villagers.SkillOf(villager, Profession.Farmer);
        int perPoint = simulation.Data.Config.Skills.WorkUnitsPerPoint;
        store.Enqueue(villager, ActionType.Work, 0, perPoint * 3);
        simulation.Run((perPoint * 4) + 3100); // past a whole fading period (30 days)

        Assert.Equal(laborer + 3, simulation.Villagers.SkillOf(villager, Profession.Laborer));
        Assert.True(simulation.Villagers.SkillOf(villager, Profession.Farmer) < farmer);
    }

    [Fact]
    public void WorkplacesTakeTheMostSkilledLabourer()
    {
        Simulation simulation = Scenario.Flat();
        BuildingDef cutter = simulation.Data.Building("wood_cutter");
        simulation.Buildings.Add(cutter, 20, 10, cutter.Width, cutter.Height);
        int first = Scenario.Villager(simulation, 15, 15);
        int expert = Scenario.Villager(simulation, 16, 15);
        simulation.Villagers.Store.Skills[(expert * VillagerStore.ProfessionKinds) + (int)Profession.WoodCutter] = 90;
        Scenario.NoBuilders(simulation);
        simulation.Run(100);

        Assert.Equal(Profession.WoodCutter, simulation.Villagers.Store.Profession[expert]);
        Assert.Equal(Profession.Laborer, simulation.Villagers.Store.Profession[first]);
    }

    [Fact]
    public void ChildrenInheritALittleOfTheirParentsSkill()
    {
        Simulation simulation = Scenario.Flat(climate: "mild");
        int cart = simulation.Buildings.BuildingAt(simulation.Grid.Index(2, 61));
        simulation.Buildings.Deposit(cart, simulation.Data.Resource("firewood").Index, 500);
        BuildingDef house = simulation.Data.Building("wooden_house");
        simulation.Buildings.Add(house, 20, 20, house.Width, house.Height);
        int family = simulation.Villagers.NewFamily();
        int wife = simulation.Villagers.SpawnPerson(0, simulation.Grid.Index(10, 10), 0, family, Sex.Female, 20).Slot;
        int husband = simulation.Villagers.SpawnPerson(0, simulation.Grid.Index(11, 10), 0, family, Sex.Male, 22).Slot;
        simulation.Villagers.Marry(wife, husband);
        Scenario.NoBuilders(simulation);
        simulation.Villagers.Store.Skills[(husband * VillagerStore.ProfessionKinds) + (int)Profession.Laborer] = 100;

        int baby = -1;
        for (int i = 0; i < 36000 && baby < 0; i++)
        {
            simulation.Tick();
            foreach (SimEvent e in simulation.Events.Pending)
            {
                if (e.Type == SimEventType.VillagerBorn)
                {
                    baby = simulation.Villagers.Store.Slots.HighWater - 1;
                }
            }

            simulation.Events.Clear();
        }

        Assert.True(baby >= 0, "a baby should have been born");
        int inherited = simulation.Data.Config.Skills.InheritedPercent;
        Assert.InRange(simulation.Villagers.SkillOf(baby, Profession.Laborer), inherited - 2, inherited);
        Assert.Equal(0, simulation.Villagers.SkillOf(baby, Profession.Farmer));
    }
}

using Emberfold.Sim.Data;
using Emberfold.Sim.Villagers;

namespace Emberfold.Sim.Tests;

/// <summary>Task 19.2 (finding F-020): goods where nobody works or lives are carried to storage.</summary>
public class AbandonedGoodsTests
{
    private static int Berries(Simulation simulation) => simulation.Data.Resource("berries").Index;

    private static int Add(Simulation simulation, string id, int x, int y)
    {
        BuildingDef def = simulation.Data.Building(id);
        return simulation.Buildings.Add(def, x, y, def.Width, def.Height).Slot;
    }

    [Theory]
    [InlineData("fishing_dock")]
    [InlineData("tavern")]
    [InlineData("wooden_house")]
    public void FoodWhereNobodyWorksOrLivesIsCarriedToTheBarn(string id)
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        int barn = Add(simulation, "storage_barn", 5, 5);
        int stranded = Add(simulation, id, 30, 30);
        simulation.Buildings.Deposit(stranded, Berries(simulation), 60);
        if (simulation.Buildings.IsWorkplace(stranded))
        {
            simulation.Commands.Enqueue(new SetWorkersCommand(stranded, simulation.Buildings.Slots.IdOf(stranded).Generation, 0));
        }

        int villager = Scenario.Villager(simulation, 12, 12);
        Scenario.NoBuilders(simulation);
        if (id == "wooden_house")
        {
            // The only villager lives elsewhere.
            int home = Add(simulation, "wooden_house", 12, 30);
            simulation.Villagers.Store.Home[villager] = home;
            simulation.Villagers.Store.HomeGeneration[villager] = simulation.Buildings.Slots.IdOf(home).Generation;
        }

        simulation.Run(3000);

        Assert.Equal(0, simulation.Buildings.AmountOf(stranded, Berries(simulation)));
        Assert.True(simulation.Buildings.AmountOf(barn, Berries(simulation)) > 0);
    }

    [Fact]
    public void AWorkplaceWithWorkersKeepsItsGoodsForThem()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        Add(simulation, "storage_barn", 5, 5);
        int tavern = Add(simulation, "tavern", 30, 30);
        int wheat = simulation.Data.Resource("wheat").Index;
        Scenario.Villager(simulation, 28, 28);
        Scenario.Villager(simulation, 12, 12);
        Scenario.NoBuilders(simulation);
        simulation.Run(200); // workers are given out at the start of a day
        simulation.Buildings.Deposit(tavern, wheat, 60);

        simulation.Run(100);

        Assert.True(simulation.Villagers.WorkersAt(tavern) > 0, "someone works at the tavern");
        Assert.True(simulation.Buildings.AmountOf(tavern, wheat) > 0, $"wheat left: {simulation.Buildings.AmountOf(tavern, wheat)}");
    }
}

using Emberfold.Sim.Data;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Tests;

/// <summary>Task 10.2: herbs from under grown trees, and what a herb does for health.</summary>
public class HerbalistTests
{
    private static int Resource(Simulation simulation, string id) => simulation.Data.Resource(id).Index;

    /// <summary>Herbs gathered in some days by one herbalist with a forest of this many grown trees around.</summary>
    private static int HerbsWith(int trees)
    {
        Simulation simulation = Scenario.Flat();
        int barn = Scenario.Stockpile(simulation, 2, 2); // unused: herbs go to a barn
        BuildingDef barnDef = simulation.Data.Building("storage_barn");
        int store = simulation.Buildings.Add(barnDef, 8, 30, barnDef.Width, barnDef.Height).Slot;
        BuildingDef def = simulation.Data.Building("herbalist");
        int hut = simulation.Buildings.Add(def, 28, 28, def.Width, def.Height).Slot;
        int placed = 0;
        for (int y = 5; y < 60 && placed < trees; y += 2)
        {
            for (int x = 36; x < 60 && placed < trees; x += 2)
            {
                simulation.Grid.SetFeature(x, y, FeatureKind.Broadleaf, 180);
                placed++;
            }
        }

        simulation.Navigation.InvalidateRegions();
        Scenario.Villager(simulation, 20, 20);
        Scenario.NoBuilders(simulation);
        simulation.Commands.Enqueue(new SetWorkersCommand(hut, simulation.Buildings.Slots.IdOf(hut).Generation, 1));
        simulation.Run(30 * simulation.Data.Config.Time.TicksPerDay);
        _ = barn;
        int herbs = Resource(simulation, "herbs");
        return simulation.Buildings.AmountOf(hut, herbs) + simulation.Buildings.AmountOf(store, herbs)
            + (simulation.Villagers.Store.CarryResource[0] == herbs ? simulation.Villagers.Store.CarryAmount[0] : 0);
    }

    [Fact]
    public void ThickerForestGivesMoreHerbs()
    {
        int dense = HerbsWith(200);
        int sparse = HerbsWith(50);
        int none = HerbsWith(0);
        Assert.True(dense > 0, "herbs gathered");
        Assert.True(sparse * 100 < dense * 50, $"herbs: dense {dense}, sparse {sparse}");
        Assert.Equal(0, none);
    }

    [Fact]
    public void AnAilingVillagerTakesAHerbAndFeelsBetter()
    {
        Simulation simulation = Scenario.Flat();
        BuildingDef barnDef = simulation.Data.Building("storage_barn");
        int store = simulation.Buildings.Add(barnDef, 10, 10, barnDef.Width, barnDef.Height).Slot;
        simulation.Buildings.Deposit(store, Resource(simulation, "herbs"), 5);
        int villager = Scenario.Villager(simulation, 20, 20);
        Scenario.NoBuilders(simulation);
        NeedsConfig needs = simulation.Data.Config.Needs;
        int groups = simulation.Villagers.DietGroupsOf(villager);
        simulation.Villagers.Store.Health[villager] = needs.MaxHealth / 2;
        for (int g = 0; g < Villagers.VillagerStore.FoodGroups; g++)
        {
            simulation.Villagers.Store.LastAte[(villager * Villagers.VillagerStore.FoodGroups) + g] = g == 0 ? 0 : int.MinValue; // grain only
        }

        groups = simulation.Villagers.DietGroupsOf(villager);
        simulation.Villagers.Store.ClearPlan(villager);
        simulation.Run(300);

        Assert.Equal(4, simulation.Buildings.AmountOf(store, Resource(simulation, "herbs")));
        Assert.True(simulation.Villagers.Store.Health[villager] >= (needs.MaxHealth / 2) + needs.HerbHeal - 5);
        Assert.Equal(Math.Min(4, groups + 1), simulation.Villagers.DietGroupsOf(villager));
    }
}

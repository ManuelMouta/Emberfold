using Emberfold.Sim.Data;
using Emberfold.Sim.Villagers;

namespace Emberfold.Sim.Tests;

/// <summary>Phase 8 fixes found by the five-year bot: starving with food in hand, and hunger against the cold.</summary>
public class NeedsPriorityTests
{
    [Fact]
    public void AStarvingVillagerEatsTheFoodItCarries()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        int villager = Scenario.Villager(simulation, 20, 20);
        Scenario.NoBuilders(simulation);
        VillagerStore store = simulation.Villagers.Store;
        store.Fullness[villager] = 0;
        store.CarryResource[villager] = simulation.Data.Resource("berries").Index;
        store.CarryAmount[villager] = 50;
        int health = store.Health[villager];

        simulation.Tick();

        NeedsConfig needs = simulation.Data.Config.Needs;
        Assert.True(store.Fullness[villager] > 0, "ate a meal from the berries in hand");
        Assert.Equal(50 - needs.MealSize, store.CarryAmount[villager]);
        Assert.True(store.Health[villager] >= health, "no starvation damage");
    }

    [Fact]
    public void ANearlyStarvedVillagerEatsBeforeFetchingFirewood()
    {
        Simulation simulation = Scenario.Flat(pantry: true);
        BuildingDef def = simulation.Data.Building("wooden_house");
        int house = simulation.Buildings.Add(def, 40, 20, def.Width, def.Height).Slot;
        int cart = -1;
        for (int b = 0; b < simulation.Buildings.Slots.HighWater; b++)
        {
            cart = simulation.Buildings.Slots.IsAlive(b) && simulation.Buildings.DefOf(b).Id == GameData.SettlersCartId ? b : cart;
        }

        Assert.True(cart >= 0);
        simulation.Buildings.Deposit(cart, simulation.Data.Resource("firewood").Index, 500);
        int villager = Scenario.Villager(simulation, 40, 26);
        Scenario.NoBuilders(simulation);
        simulation.Run(200); // gets the house

        Assert.Equal(house, simulation.Villagers.HomeOf(villager));
        NeedsConfig needs = simulation.Data.Config.Needs;
        VillagerStore store = simulation.Villagers.Store;
        store.ClearPlan(villager);
        store.Fullness[villager] = needs.StarvingAt - 1;
        store.Warmth[villager] = needs.ColdAt - 100; // cold, far from freezing

        // A freezing day: the house has no firewood, the cart has firewood and berries.
        long tick = simulation.Clock.Tick;
        for (int i = 1; i <= 5; i++)
        {
            simulation.Villagers.Tick(tick + i, false, -10f);
        }

        Assert.Equal(Activity.GoingToEat, simulation.Villagers.ActivityOf(villager));
    }
}

using Banished2.Sim.Data;
using Banished2.Sim.Villagers;

namespace Banished2.Sim.Tests;

/// <summary>Task 8.6: four food groups; people seek variety, and a poor diet lowers their highest health.</summary>
public class DietTests
{
    private const int Days = 130; // past the diet window (newcomers start with every group)

    /// <summary>A flat world whose pantry (the settlers' cart) holds the given foods, and one villager.</summary>
    private static (Simulation Simulation, int Villager, int Pantry) Pantry(params string[] foods)
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        BuildingDef cart = simulation.Data.Building(GameData.SettlersCartId);
        int pantry = simulation.Buildings.Add(cart, 1, 64 - cart.Height - 1, cart.Width, cart.Height).Slot;
        foreach (string food in foods)
        {
            simulation.Buildings.Deposit(pantry, simulation.Data.Resource(food).Index, 3000);
        }

        int villager = Scenario.Villager(simulation, 20, 20);
        Scenario.NoBuilders(simulation);
        return (simulation, villager, pantry);
    }

    [Fact]
    public void OnlyBerriesLowerTheHighestHealth()
    {
        (Simulation simulation, int villager, _) = Pantry("berries");
        simulation.Run(Days * simulation.Data.Config.Time.TicksPerDay);

        NeedsConfig needs = simulation.Data.Config.Needs;
        int cap = needs.MaxHealth * (needs.DietBasePercent + needs.DietPercentPerGroup) / 100;
        Assert.Equal(1, simulation.Villagers.DietGroupsOf(villager));
        Assert.Equal(cap, simulation.Villagers.HealthCapOf(villager));
        Assert.True(simulation.Villagers.Store.Health[villager] <= cap, $"health {simulation.Villagers.Store.Health[villager]} above the cap {cap}");
    }

    [Fact]
    public void AllFourGroupsKeepFullHealthAndMealsRotate()
    {
        (Simulation simulation, int villager, int pantry) = Pantry("berries", "wheat", "cabbage", "fish");
        simulation.Run(Days * simulation.Data.Config.Time.TicksPerDay);

        Assert.Equal(4, simulation.Villagers.DietGroupsOf(villager));
        Assert.Equal(simulation.Data.Config.Needs.MaxHealth, simulation.Villagers.Store.Health[villager]);

        // People pick the group they ate longest ago, so every food went down.
        foreach (string food in (ReadOnlySpan<string>)["berries", "wheat", "cabbage", "fish"])
        {
            Assert.True(simulation.Buildings.AmountOf(pantry, simulation.Data.Resource(food).Index) < 3000, $"{food} was eaten");
        }
    }

    [Fact]
    public void OldSavesCountAsWellFed()
    {
        string saves = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "saves", "v10.b2save");
        using FileStream stream = File.OpenRead(saves);
        Simulation simulation = SaveGame.Load(stream, TestWorld.Data);
        VillagerStore store = simulation.Villagers.Store;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            if (store.Slots.IsAlive(slot))
            {
                Assert.Equal(4, simulation.Villagers.DietGroupsOf(slot));
            }
        }
    }
}

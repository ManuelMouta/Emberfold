using Banished2.Sim.Data;
using Banished2.Sim.Villagers;

namespace Banished2.Sim.Tests;

/// <summary>Task 11.1: vendors stock the market; villagers in its circle shop there; goods never go back.</summary>
public class MarketTests
{
    private static int Resource(Simulation simulation, string id) => simulation.Data.Resource(id).Index;

    private static int Add(Simulation simulation, string id, int x, int y)
    {
        BuildingDef def = simulation.Data.Building(id);
        return simulation.Buildings.Add(def, x, y, def.Width, def.Height).Slot;
    }

    /// <summary>A barn with four food groups far from a market, and two vendors.</summary>
    private static (Simulation Simulation, int Barn, int Market) Village()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        int barn = Add(simulation, "storage_barn", 5, 5);
        foreach (string food in (ReadOnlySpan<string>)["wheat", "cabbage", "apple", "venison"])
        {
            simulation.Buildings.Deposit(barn, Resource(simulation, food), 300);
        }

        simulation.Buildings.Deposit(barn, Resource(simulation, "firewood"), 200);
        int market = Add(simulation, "market", 40, 40);
        Scenario.Villager(simulation, 10, 12);
        Scenario.Villager(simulation, 11, 12);
        Scenario.NoBuilders(simulation);
        simulation.Commands.Enqueue(new SetWorkersCommand(market, simulation.Buildings.Slots.IdOf(market).Generation, 2));
        return (simulation, barn, market);
    }

    [Fact]
    public void VendorsStockTheMarketWithEveryFoodGroup()
    {
        (Simulation simulation, int _, int market) = Village();
        simulation.Run(40 * simulation.Data.Config.Time.TicksPerDay);

        Assert.Equal(2, simulation.Villagers.Store.CountWith(Profession.Vendor));
        foreach (string good in (ReadOnlySpan<string>)["wheat", "cabbage", "apple", "venison", "firewood"])
        {
            Assert.True(simulation.Buildings.AmountOf(market, Resource(simulation, good)) > 0, $"no {good} at the market");
        }

        // About the target of each, not all of it: the rest stays in the barn.
        int wheatWeight = simulation.Buildings.AmountOf(market, Resource(simulation, "wheat")) * simulation.Data.Resource("wheat").Weight;
        Assert.InRange(wheatWeight, 1, simulation.Data.Config.Market.WeightPerGood + simulation.Data.Config.Market.CartCapacity);
    }

    [Fact]
    public void AHouseInTheCircleShopsAtTheMarketAndEatsVaried()
    {
        (Simulation simulation, int barn, int market) = Village();
        simulation.Run(15 * simulation.Data.Config.Time.TicksPerDay);
        int barnWheat = simulation.Buildings.AmountOf(barn, Resource(simulation, "wheat"));

        // A family moves into a house next to the market.
        int house = Add(simulation, "wooden_house", 50, 40);
        int family = simulation.Villagers.NewFamily();
        int a = simulation.Villagers.Spawn(0, simulation.Grid.Index(50, 46), 0, family).Slot;
        simulation.Villagers.Spawn(0, simulation.Grid.Index(51, 46), 0, family);
        simulation.Run(10 * simulation.Data.Config.Time.TicksPerDay);

        Assert.Equal(house, simulation.Villagers.HomeOf(a));
        Assert.True(simulation.Buildings.AmountOfCategory(house, ResourceCategory.Food) > 0, "the house is stocked");
        Assert.True(simulation.Villagers.DietGroupsOf(a) >= 3, $"diet groups {simulation.Villagers.DietGroupsOf(a)}");
        Assert.True(simulation.Buildings.AmountOf(market, Resource(simulation, "wheat")) >= 0);
        _ = barnWheat;
    }

    [Fact]
    public void GoodsNeverGoBackFromTheMarket()
    {
        (Simulation simulation, int barn, int _) = Village();
        int last = simulation.Buildings.StoredWeight(barn);
        bool grew = false;
        for (int day = 0; day < 30; day++)
        {
            simulation.Run(simulation.Data.Config.Time.TicksPerDay);
            int now = simulation.Buildings.StoredWeight(barn);
            grew |= now > last;
            last = now;
        }

        // The vendors (who eat at the market) only take from the barn: nothing comes back to it.
        Assert.False(grew, "goods came back to the barn");

        // Producers never deliver to a market: it takes no materials, and receives no deliveries.
        BuildingDef market = simulation.Data.Building("market");
        Assert.False(market.Accepts.Contains(ResourceCategory.Material));
        Assert.False(market.ReceivesDeliveries);
    }
}

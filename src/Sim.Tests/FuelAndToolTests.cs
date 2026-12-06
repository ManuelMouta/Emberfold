using Banished2.Sim.Data;
using Banished2.Sim.Villagers;

namespace Banished2.Sim.Tests;

/// <summary>Task 9.4: coal burnt only without firewood, steel tools that last twice as long, the blacksmith's choice of recipe.</summary>
public class FuelAndToolTests
{
    private static int Resource(Simulation simulation, string id) => simulation.Data.Resource(id).Index;

    [Fact]
    public void HousesBurnAndFetchFirewoodBeforeCoal()
    {
        Simulation simulation = Scenario.Flat();
        BuildingDef house = simulation.Data.Building("wooden_house");
        int home = simulation.Buildings.Add(house, 20, 20, house.Width, house.Height).Slot;
        simulation.Buildings.Deposit(home, Resource(simulation, "firewood"), 5);
        simulation.Buildings.Deposit(home, Resource(simulation, "coal"), 10); // more of it than firewood
        Assert.Equal(5, simulation.Buildings.AmountOf(home, Resource(simulation, "firewood")));
        Assert.Equal(Resource(simulation, "firewood"), simulation.Buildings.PreferredFuel(home));

        simulation.Buildings.Withdraw(home, Resource(simulation, "firewood"), 5);
        Assert.Equal(Resource(simulation, "coal"), simulation.Buildings.PreferredFuel(home)); // only when the firewood is gone
    }

    [Fact]
    public void AVillagerTakesTheSteelToolAndItLastsTwiceAsLong()
    {
        Simulation simulation = Scenario.Flat();
        BuildingDef barn = simulation.Data.Building("storage_barn");
        int store = simulation.Buildings.Add(barn, 10, 10, barn.Width, barn.Height).Slot;
        simulation.Buildings.Deposit(store, Resource(simulation, "tool"), 5);
        simulation.Buildings.Deposit(store, Resource(simulation, "steel_tool"), 5);
        int villager = Scenario.Villager(simulation, 20, 20, tool: false);
        Scenario.NoBuilders(simulation);
        simulation.Run(600);

        int ironTool = simulation.Data.Config.Villagers.ToolDurabilityTicks;
        Assert.True(simulation.Villagers.Store.ToolWear[villager] > ironTool, $"tool wear {simulation.Villagers.Store.ToolWear[villager]}");
        Assert.Equal(4, simulation.Buildings.AmountOf(store, Resource(simulation, "steel_tool")));
        Assert.Equal(5, simulation.Buildings.AmountOf(store, Resource(simulation, "tool")));
        Assert.Equal(2 * ironTool, simulation.Data.Resource("steel_tool").ToolDurabilityTicks);
    }

    [Fact]
    public void ABlacksmithToldToMakeSteelUsesCoal()
    {
        Simulation simulation = Scenario.Flat();
        BuildingDef def = simulation.Data.Building("blacksmith");
        int smithy = simulation.Buildings.Add(def, 20, 20, def.Width, def.Height).Slot;
        foreach (string input in (ReadOnlySpan<string>)["iron", "log", "coal"])
        {
            simulation.Buildings.Deposit(smithy, Resource(simulation, input), 5);
        }

        simulation.Commands.Enqueue(new ChooseCropCommand(smithy, simulation.Buildings.Slots.IdOf(smithy).Generation, 1));
        Scenario.Villager(simulation, 15, 15);
        Scenario.NoBuilders(simulation);
        simulation.Run(20 * simulation.Data.Config.Time.TicksPerDay);

        Assert.Equal(Profession.Blacksmith, simulation.Villagers.Store.Profession[0]);
        int steel = simulation.Buildings.TotalStock(Resource(simulation, "steel_tool")) + simulation.Buildings.AmountOf(smithy, Resource(simulation, "steel_tool"));
        Assert.True(steel > 0, "steel tools made");
        Assert.True(simulation.Buildings.AmountOf(smithy, Resource(simulation, "coal")) < 5, "coal used");
        Assert.Equal(0, simulation.Buildings.AmountOf(smithy, Resource(simulation, "tool")));
    }
}

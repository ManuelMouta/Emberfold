using Emberfold.Sim.Data;
using Emberfold.Sim.Villagers;

namespace Emberfold.Sim.Tests;

public class WorkTests
{
    private static int Resource(Simulation simulation, string id) => simulation.Data.Resource(id).Index;

    private static int Finished(Simulation simulation, string id, int x, int y)
    {
        BuildingDef def = simulation.Data.Building(id);
        return simulation.Buildings.Add(def, x, y, def.Width, def.Height).Slot;
    }

    private static int Total(Simulation simulation, string id)
    {
        int resource = Resource(simulation, id);
        int total = 0;
        for (int b = 0; b < simulation.Buildings.Slots.HighWater; b++)
        {
            total += simulation.Buildings.Slots.IsAlive(b) ? simulation.Buildings.AmountOf(b, resource) : 0;
        }

        VillagerStore store = simulation.Villagers.Store;
        for (int v = 0; v < store.Slots.HighWater; v++)
        {
            total += store.Slots.IsAlive(v) && store.CarryResource[v] == resource ? store.CarryAmount[v] : 0;
        }

        return total;
    }

    [Fact]
    public void TheWoodCutterTurnsLogsIntoFirewoodAndStoresIt()
    {
        Simulation simulation = Scenario.Flat();
        int pile = Scenario.Stockpile(simulation, 10, 10);
        simulation.Buildings.Deposit(pile, Resource(simulation, "log"), 30);
        int cutter = Finished(simulation, "wood_cutter", 20, 10);
        Scenario.Villager(simulation, 15, 15);
        Scenario.Villager(simulation, 16, 15);
        Scenario.NoBuilders(simulation);
        simulation.Run(100); // start of day: workers are assigned

        Assert.Equal(1, simulation.Villagers.WorkersAt(cutter));
        Assert.Equal(1, simulation.Villagers.Store.CountWith(Profession.WoodCutter));

        simulation.Run(8000);

        int firewoodStored = simulation.Buildings.AmountOf(pile, Resource(simulation, "firewood"));
        Assert.True(firewoodStored >= 30, $"firewood in the stockpile: {firewoodStored}");

        // Nothing is created or lost: every log used made exactly 3 firewood.
        int logsUsed = 30 - Total(simulation, "log");
        Assert.Equal(logsUsed * 3, Total(simulation, "firewood"));
    }

    [Fact]
    public void TheBlacksmithMakesToolsFromIronAndLogs()
    {
        Simulation simulation = Scenario.Flat();
        int pile = Scenario.Stockpile(simulation, 10, 10);
        simulation.Buildings.Deposit(pile, Resource(simulation, "log"), 20);
        simulation.Buildings.Deposit(pile, Resource(simulation, "iron"), 20);
        Finished(simulation, "storage_barn", 30, 30);
        Finished(simulation, "blacksmith", 20, 10);
        Scenario.Villager(simulation, 15, 15);
        Scenario.NoBuilders(simulation);
        simulation.Run(100);
        Assert.Equal(1, simulation.Villagers.Store.CountWith(Profession.Blacksmith));

        simulation.Run(12_000);

        int tools = Total(simulation, "tool");
        Assert.True(tools >= 5, $"tools made: {tools}");
        Assert.Equal(20 - tools, Total(simulation, "iron"));
        Assert.Equal(20 - tools, Total(simulation, "log"));
    }

    [Fact]
    public void WorkerLimitsAreRespected()
    {
        Simulation simulation = Scenario.Flat();
        int cutter = Finished(simulation, "wood_cutter", 20, 10);
        Scenario.Villager(simulation, 15, 15);
        Scenario.Villager(simulation, 16, 15);
        Scenario.NoBuilders(simulation);
        int generation = simulation.Buildings.Slots.IdOf(cutter).Generation;

        simulation.Commands.Enqueue(new SetWorkersCommand(cutter, generation, 0));
        simulation.Run(150);
        Assert.Equal(0, simulation.Villagers.WorkersAt(cutter));
        Assert.Equal(0, simulation.Villagers.ProfessionTarget(Profession.WoodCutter));

        simulation.Commands.Enqueue(new SetProfessionCommand(Profession.WoodCutter, 5));
        simulation.Tick();
        Assert.Equal(1, simulation.Villagers.WorkersAt(cutter)); // the building takes only one
        Assert.Equal(1, simulation.Villagers.ProfessionCapacity(Profession.WoodCutter));

        // Demolishing the workplace makes its worker a labourer again.
        simulation.Commands.Enqueue(new DemolishCommand(cutter, generation));
        simulation.Run(100);
        Assert.Equal(0, simulation.Villagers.Store.CountWith(Profession.WoodCutter));
    }

    [Fact]
    public void VillagersTakeAToolAndWearItOut()
    {
        Simulation simulation = Scenario.Flat();
        int cart = simulation.Buildings.BuildingAt(simulation.Grid.Index(2, 61));
        simulation.Buildings.Deposit(cart, Resource(simulation, "tool"), 3);
        int villager = Scenario.Villager(simulation, 10, 50, tool: false);

        simulation.Run(200);
        VillagerStore store = simulation.Villagers.Store;
        Assert.Equal(2, simulation.Buildings.AmountOf(cart, Resource(simulation, "tool")));
        Assert.Equal(simulation.Data.Config.Villagers.ToolDurabilityTicks, store.ToolWear[villager]);

        int pile = Scenario.Stockpile(simulation, 10, 10);
        Scenario.Tree(simulation, 20, 20);
        simulation.Commands.Enqueue(new MarkGatherCommand(20, 20, 20, 20));
        Scenario.RunUntilIdle(simulation, 5000);
        Assert.True(store.ToolWear[villager] < simulation.Data.Config.Villagers.ToolDurabilityTicks);
        Assert.True(Scenario.Logs(simulation, pile) > 0);
    }

    [Fact]
    public void WithoutAToolWorkTakesTwiceAsLong()
    {
        Assert.Equal(100, TicksToWork(tool: true));
        Assert.InRange(TicksToWork(tool: false), 199, 201);

        static int TicksToWork(bool tool)
        {
            Simulation simulation = Scenario.Flat(pantry: false);
            int villager = Scenario.Villager(simulation, 15, 14, tool);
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
    }

    [Fact]
    public void SavingMidCraftContinuesExactly()
    {
        Simulation simulation = Scenario.Flat();
        int pile = Scenario.Stockpile(simulation, 10, 10);
        simulation.Buildings.Deposit(pile, Resource(simulation, "log"), 30);
        Finished(simulation, "wood_cutter", 20, 10);
        int villager = Scenario.Villager(simulation, 15, 15);
        Scenario.NoBuilders(simulation);
        for (int i = 0; i < 5000 && simulation.Villagers.Store.FrontKind(villager) != ActionType.Craft; i++)
        {
            simulation.Tick();
        }

        Assert.Equal(ActionType.Craft, simulation.Villagers.Store.FrontKind(villager));
        using var stream = new MemoryStream();
        SaveGame.Save(simulation, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        simulation.Run(2000);
        loaded.Run(2000);
        Assert.Equal(simulation.ComputeStateHash(), loaded.ComputeStateHash());
    }
}

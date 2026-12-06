using Banished2.Sim.Data;
using Banished2.Sim.Villagers;

namespace Banished2.Sim.Tests;

/// <summary>Task 9.2: the stone house saves firewood; the boarding house shelters several families until they get a house.</summary>
public class HousingTests
{
    private static int Resource(Simulation simulation, string id) => simulation.Data.Resource(id).Index;

    /// <summary>Firewood a family of two burns in a year of harsh winter in this kind of house.</summary>
    private static int BurntInAYear(string houseId)
    {
        Simulation simulation = Scenario.Flat(climate: "harsh");
        int cart = simulation.Buildings.BuildingAt(simulation.Grid.Index(2, 61));
        simulation.Buildings.Deposit(cart, Resource(simulation, "firewood"), 200);
        BuildingDef def = simulation.Data.Building(houseId);
        int house = simulation.Buildings.Add(def, 20, 50, def.Width, def.Height).Slot;
        int family = simulation.Villagers.NewFamily();
        simulation.Villagers.Spawn(0, simulation.Grid.Index(10, 50), 0, family);
        simulation.Villagers.Spawn(0, simulation.Grid.Index(11, 50), 0, family);
        for (int i = 0; i < simulation.Clock.TicksPerYear; i++)
        {
            simulation.Tick();
            simulation.Events.Clear();
        }

        return 200 - simulation.Buildings.AmountOf(cart, Resource(simulation, "firewood"))
            - simulation.Buildings.AmountOf(house, Resource(simulation, "firewood"));
    }

    [Fact]
    public void AStoneHouseBurnsAboutHalfTheFirewood()
    {
        int wooden = BurntInAYear("wooden_house");
        int stone = BurntInAYear("stone_house");
        Assert.True(wooden > 10, $"wooden house burnt {wooden}");
        Assert.InRange(stone * 100 / wooden, 35, 75); // 55% by the data, give or take a log
    }

    [Fact]
    public void ABoardingHouseSheltersFamiliesUntilAHouseIsFree()
    {
        Simulation simulation = Scenario.Flat();
        BuildingDef boarding = simulation.Data.Building("boarding_house");
        int inn = simulation.Buildings.Add(boarding, 20, 20, boarding.Width, boarding.Height).Slot;
        VillagerSystem villagers = simulation.Villagers;
        var families = new List<int>();
        for (int f = 0; f < 3; f++)
        {
            int family = villagers.NewFamily();
            villagers.SpawnPerson(0, simulation.Grid.Index(10 + f, 40), 0, family, Sex.Male, 25);
            villagers.SpawnPerson(0, simulation.Grid.Index(10 + f, 41), 0, family, Sex.Female, 25);
            families.Add(family);
        }

        // A single man and a single woman: a room in the boarding house is no reason to marry.
        int man = villagers.SpawnPerson(0, simulation.Grid.Index(20, 40), 0, -1, Sex.Male, 20).Slot;
        int woman = villagers.SpawnPerson(0, simulation.Grid.Index(21, 40), 0, -1, Sex.Female, 20).Slot;
        Scenario.NoBuilders(simulation);
        simulation.Run(100);

        Assert.Equal(8, villagers.ResidentsOf(inn));
        Assert.Equal(-1, villagers.SpouseOf(man));
        Assert.Equal(-1, villagers.SpouseOf(woman));

        // A house goes up: one whole family moves out the next morning.
        BuildingDef def = simulation.Data.Building("wooden_house");
        int house = simulation.Buildings.Add(def, 40, 20, def.Width, def.Height).Slot;
        simulation.Run(simulation.Data.Config.Time.TicksPerDay + 10);

        Assert.Equal(2, villagers.ResidentsOf(house));
        Assert.Equal(6, villagers.ResidentsOf(inn));
        VillagerStore store = villagers.Store;
        int moved = -1;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            moved = store.Slots.IsAlive(slot) && villagers.HomeOf(slot) == house ? store.Family[slot] : moved;
        }

        Assert.Contains(moved, families);
    }

    [Fact]
    public void NoBabiesAreBornInABoardingHouse()
    {
        Simulation simulation = Scenario.Flat();
        BuildingDef boarding = simulation.Data.Building("boarding_house");
        int inn = simulation.Buildings.Add(boarding, 20, 20, boarding.Width, boarding.Height).Slot;
        var wives = new List<int>();
        for (int f = 0; f < 3; f++)
        {
            int family = simulation.Villagers.NewFamily();
            int husband = simulation.Villagers.SpawnPerson(0, simulation.Grid.Index(10 + f, 40), 0, family, Sex.Male, 22).Slot;
            int wife = simulation.Villagers.SpawnPerson(0, simulation.Grid.Index(10 + f, 41), 0, family, Sex.Female, 22).Slot;
            simulation.Villagers.Marry(wife, husband);
            wives.Add(wife);
        }

        Scenario.NoBuilders(simulation);
        int cart = simulation.Buildings.BuildingAt(simulation.Grid.Index(2, 61));
        simulation.Buildings.Deposit(cart, Resource(simulation, "berries"), 3000);
        simulation.Buildings.Deposit(cart, Resource(simulation, "firewood"), 300);
        for (int i = 0; i < simulation.Clock.TicksPerYear; i++)
        {
            simulation.Tick();
            simulation.Events.Clear();
            foreach (int wife in wives)
            {
                Assert.False(simulation.Villagers.IsExpecting(wife), "expecting in a boarding house");
            }
        }

        Assert.Equal(6, simulation.Villagers.ResidentsOf(inn));
    }
}

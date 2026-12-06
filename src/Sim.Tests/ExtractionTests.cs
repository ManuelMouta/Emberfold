using Banished2.Sim.Buildings;
using Banished2.Sim.Data;
using Banished2.Sim.Navigation;
using Banished2.Sim.Villagers;
using Banished2.Sim.World;

namespace Banished2.Sim.Tests;

/// <summary>Task 9.3: quarries and mines dig a finite deposit, mines sit by a mountain, both leave a pit.</summary>
public class ExtractionTests
{
    /// <summary>A flat world with a mountain ridge along its west edge, a pantry and a barn.</summary>
    private static (Simulation Simulation, int Barn) Valley()
    {
        var grid = new WorldGrid(64, 64);
        Array.Fill(grid.Fertility, (byte)50);
        for (int y = 0; y < 64; y++)
        {
            for (int x = 0; x < 6; x++)
            {
                grid.Terrain[grid.Index(x, y)] = (byte)TerrainType.Mountain;
            }
        }

        Simulation simulation = Simulation.CreateEmpty(TestWorld.Data, grid);
        BuildingDef cart = simulation.Data.Building(GameData.SettlersCartId);
        int pantry = simulation.Buildings.Add(cart, 30, 58, cart.Width, cart.Height).Slot;
        simulation.Buildings.Deposit(pantry, simulation.Data.Resource("berries").Index, 20_000);
        BuildingDef barn = simulation.Data.Building("storage_barn");
        return (simulation, simulation.Buildings.Add(barn, 20, 30, barn.Width, barn.Height).Slot);
    }

    private static int Total(Simulation simulation, string resource)
    {
        int index = simulation.Data.Resource(resource).Index;
        int total = 0;
        for (int b = 0; b < simulation.Buildings.Slots.HighWater; b++)
        {
            total += simulation.Buildings.Slots.IsAlive(b) ? simulation.Buildings.AmountOf(b, index) : 0;
        }

        VillagerStore store = simulation.Villagers.Store;
        for (int v = 0; v < store.Slots.HighWater; v++)
        {
            total += store.Slots.IsAlive(v) && store.CarryResource[v] == index ? store.CarryAmount[v] : 0;
        }

        return total;
    }

    [Fact]
    public void AMineMustStandAgainstAMountain()
    {
        (Simulation simulation, _) = Valley();
        BuildingDef mine = simulation.Data.Building("mine");
        Assert.Equal(PlacementResult.Ok, simulation.Buildings.CheckPlacement(mine, 6, 10, mine.Width, mine.Height));
        Assert.Equal(PlacementResult.NeedsMountain, simulation.Buildings.CheckPlacement(mine, 40, 10, mine.Width, mine.Height));
    }

    [Fact]
    public void AQuarryDigsUntilItsStoneRunsOut()
    {
        (Simulation simulation, _) = Valley();
        BuildingDef def = simulation.Data.Building("quarry");
        int quarry = simulation.Buildings.Add(def, 30, 10, def.Width, def.Height).Slot;
        simulation.Buildings.SetReserve(quarry, 40); // 20 cycles of 2 stone
        Scenario.Villager(simulation, 30, 20);
        Scenario.Villager(simulation, 31, 20);
        Scenario.NoBuilders(simulation);
        simulation.Run(120 * simulation.Data.Config.Time.TicksPerDay);

        Assert.Equal(Profession.Stonecutter, simulation.Villagers.Store.Profession[0]);
        Assert.True(simulation.Buildings.ReserveOf(quarry) == 0, $"left {simulation.Buildings.ReserveOf(quarry)}, stone {Total(simulation, "stone")}, at quarry {simulation.Buildings.AmountOf(quarry, simulation.Data.Resource("stone").Index)}, professions {simulation.Villagers.Store.Profession[0]}/{simulation.Villagers.Store.Profession[1]}, activities {simulation.Villagers.ActivityOf(0)}/{simulation.Villagers.ActivityOf(1)}");
        Assert.Equal(40, Total(simulation, "stone"));
    }

    [Fact]
    public void AMineDigsCoalWhenToldTo()
    {
        (Simulation simulation, _) = Valley();
        BuildingDef def = simulation.Data.Building("mine");
        int mine = simulation.Buildings.Add(def, 6, 10, def.Width, def.Height).Slot;
        simulation.Commands.Enqueue(new ChooseCropCommand(mine, simulation.Buildings.Slots.IdOf(mine).Generation, 1));
        Scenario.Villager(simulation, 12, 20);
        Scenario.NoBuilders(simulation);
        simulation.Run(20 * simulation.Data.Config.Time.TicksPerDay);

        Assert.Equal(Profession.Miner, simulation.Villagers.Store.Profession[0]);
        Assert.True(Total(simulation, "coal") > 0, "coal dug");
        Assert.Equal(0, Total(simulation, "iron"));
        Assert.True(simulation.Buildings.ReserveOf(mine) < def.Extraction!.Reserve);
    }

    [Fact]
    public void ARemovedQuarryLeavesAPitForever()
    {
        (Simulation simulation, _) = Valley();
        BuildingDef def = simulation.Data.Building("quarry");
        int quarry = simulation.Buildings.Add(def, 30, 10, def.Width, def.Height).Slot;
        simulation.Commands.Enqueue(new DemolishCommand(quarry, simulation.Buildings.Slots.IdOf(quarry).Generation));
        simulation.Tick();

        int cell = simulation.Grid.Index(32, 12);
        Assert.Equal((byte)TerrainType.Pit, simulation.Grid.Terrain[cell]);
        Assert.Equal(NavMap.Blocked, simulation.Navigation.CostAt(cell));
        BuildingDef house = simulation.Data.Building("wooden_house");
        Assert.Equal(PlacementResult.Pit, simulation.Buildings.CheckPlacement(house, 30, 10, house.Width, house.Height));
    }

    [Fact]
    public void AccidentsAreRareAndCountedAsSuch()
    {
        (Simulation simulation, _) = Valley();
        BuildingDef def = simulation.Data.Building("mine");
        simulation.Buildings.Add(def, 6, 10, def.Width, def.Height);
        for (int i = 0; i < 6; i++)
        {
            Scenario.Villager(simulation, 12 + i, 20);
        }

        Scenario.NoBuilders(simulation);
        int accidents = 0;
        int others = 0;
        for (int i = 0; i < simulation.Clock.TicksPerYear; i++)
        {
            simulation.Tick();
            foreach (SimEvent e in simulation.Events.Pending)
            {
                if (e.Type == SimEventType.VillagerDied)
                {
                    accidents += e.B == (int)DeathCause.Accident ? 1 : 0;
                    others += e.B == (int)DeathCause.Accident ? 0 : 1;
                }
            }

            simulation.Events.Clear();
        }

        Assert.InRange(accidents, 0, 3); // six miners for a year: rare
    }
}

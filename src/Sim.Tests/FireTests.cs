using Banished2.Sim.Data;
using Banished2.Sim.World;

namespace Banished2.Sim.Tests;

/// <summary>Task 13.1: fires start, burn, jump and are put out with water.</summary>
public class FireTests
{
    private static int House(Simulation simulation, int x, int y, string id = "wooden_house")
    {
        BuildingDef def = simulation.Data.Building(id);
        return simulation.Buildings.Add(def, x, y, def.Width, def.Height).Slot;
    }

    private static int Ignite(Simulation simulation, int slot)
    {
        Assert.True(simulation.Fire.Ignite(slot, simulation.Clock.Tick, simulation.Events));
        return slot;
    }

    private static int Events(Simulation simulation, SimEventType type, int slot)
    {
        int count = 0;
        foreach (SimEvent e in simulation.Events.Pending)
        {
            count += e.Type == type && e.A == slot ? 1 : 0;
        }

        return count;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FiresStartByChanceOnlyWithDisasters(bool disasters)
    {
        Simulation simulation = Scenario.Flat(128, disasters: disasters);
        for (int i = 0; i < 30; i++)
        {
            House(simulation, 4 + ((i % 6) * 20), 4 + ((i / 6) * 20));
        }

        int fires = 0;
        for (int day = 0; day < 3000; day++)
        {
            simulation.Fire.UpdateDay(day * 100L, simulation.Events);
            foreach (SimEvent e in simulation.Events.Pending)
            {
                fires += e.Type == SimEventType.FireStarted ? 1 : 0;
            }

            simulation.Events.Clear();
        }

        // 30 houses, 3000 days, 6 in 100 000 a day: about 5 when disasters are on.
        Assert.Equal(disasters, fires > 0);
        Assert.InRange(fires, 0, 15);
    }

    [Fact]
    public void WithoutWaterABuildingBurnsDownAndItsFamilyIsHomeless()
    {
        Simulation simulation = Scenario.Flat();
        int house = House(simulation, 30, 30);
        int villager = Scenario.Villager(simulation, 20, 20);
        simulation.Run(simulation.Data.Config.Time.TicksPerDay); // moves in
        Assert.Equal(house, simulation.Villagers.HomeOf(villager));

        Ignite(simulation, house);
        int burnt = 0;
        for (int i = 0; i < simulation.Data.Config.Fire.BurnTicks + 10; i++)
        {
            simulation.Tick();
            burnt += Events(simulation, SimEventType.BuildingBurnt, house);
            simulation.Events.Clear();
        }

        Assert.Equal(1, burnt);
        Assert.False(simulation.Buildings.Slots.IsAlive(house));
        Assert.Equal(0, simulation.Fire.Count);
        Assert.True(simulation.Villagers.HomeOf(villager) < 0, "homeless");
    }

    [Fact]
    public void StoneBurnsSlowerThanWood()
    {
        Simulation simulation = Scenario.Flat();
        int wood = Ignite(simulation, House(simulation, 10, 10));
        int stone = Ignite(simulation, House(simulation, 40, 40, "stone_house"));
        simulation.Run(simulation.Data.Config.Fire.BurnTicks + 10);
        Assert.False(simulation.Buildings.Slots.IsAlive(wood));
        Assert.True(simulation.Buildings.Slots.IsAlive(stone));
        Assert.True(simulation.Fire.IsBurning(stone));
    }

    [Fact]
    public void VillagersPutOutAFireWithWaterFromAWellNearby()
    {
        Simulation simulation = Scenario.Flat();
        int house = House(simulation, 30, 30);
        BuildingDef well = simulation.Data.Building("well");
        simulation.Buildings.Add(well, 36, 31, well.Width, well.Height);
        for (int i = 0; i < 10; i++)
        {
            Scenario.Villager(simulation, 20 + i, 20);
        }

        simulation.Run(20);
        Ignite(simulation, house);
        int putOut = 0;
        int fighting = 0;
        for (int i = 0; i < simulation.Data.Config.Fire.BurnTicks; i++)
        {
            simulation.Tick();
            putOut += Events(simulation, SimEventType.FireOut, house);
            simulation.Events.Clear();
            for (int v = 0; v < simulation.Villagers.Store.Slots.HighWater; v++)
            {
                fighting = Math.Max(fighting, simulation.Villagers.ActivityOf(v) == Villagers.Activity.FightingFire ? v + 1 : 0);
            }
        }

        Assert.True(fighting > 0, "villagers fought the fire");
        Assert.Equal(1, putOut);
        Assert.True(simulation.Buildings.Slots.IsAlive(house));
        Assert.False(simulation.Fire.IsBurning(house));
        for (int v = 0; v < simulation.Villagers.Store.Slots.HighWater; v++)
        {
            Assert.Equal(-1, simulation.Villagers.Store.FireTarget[v]);
        }
    }

    [Fact]
    public void FireJumpsToCloseNeighboursOnly()
    {
        Simulation simulation = Scenario.Flat(96);
        int burning = House(simulation, 40, 40);
        int[] close = [House(simulation, 45, 40), House(simulation, 35, 40), House(simulation, 40, 45), House(simulation, 40, 35)];
        int far = House(simulation, 70, 70);
        Ignite(simulation, burning);
        var caught = new HashSet<int>();
        for (int i = 0; i < simulation.Data.Config.Fire.BurnTicks * 4; i++)
        {
            simulation.Tick();
            foreach (SimEvent e in simulation.Events.Pending)
            {
                if (e.Type == SimEventType.FireStarted)
                {
                    caught.Add(e.A);
                }
            }

            simulation.Events.Clear();
        }

        Assert.Contains(caught, slot => Array.IndexOf(close, slot) >= 0);
        Assert.DoesNotContain(far, caught);
        Assert.True(simulation.Buildings.Slots.IsAlive(far));
    }

    [Fact]
    public void AForestFireBurnsOutWithinItsLimit()
    {
        Simulation simulation = Scenario.Flat(96);
        int trees = 0;
        for (int y = 20; y < 70; y++)
        {
            for (int x = 20; x < 70; x++)
            {
                Scenario.Tree(simulation, x, y);
                trees++;
            }
        }

        Assert.True(simulation.Fire.IgniteTree(simulation.Grid.Index(45, 45)));
        simulation.Run(20_000);
        int left = 0;
        for (int i = 0; i < simulation.Grid.CellCount; i++)
        {
            left += Features.IsTree((FeatureKind)simulation.Grid.Feature[i]) ? 1 : 0;
        }

        int burnt = trees - left;
        Assert.Equal(0, simulation.Fire.BurningTrees);
        Assert.InRange(burnt, 5, simulation.Data.Config.Fire.MaxTreesPerFire);
    }

    [Fact]
    public void AGameSavedDuringAFireLoadsAndRunsTheSame()
    {
        Simulation original = Scenario.Flat();
        int house = House(original, 30, 30);
        House(original, 36, 30);
        BuildingDef well = original.Data.Building("well");
        original.Buildings.Add(well, 30, 38, well.Width, well.Height);
        for (int i = 0; i < 6; i++)
        {
            Scenario.Villager(original, 20 + i, 20);
        }

        for (int y = 25; y < 29; y++)
        {
            for (int x = 28; x < 40; x++)
            {
                Scenario.Tree(original, x, y);
            }
        }

        original.Run(20);
        Ignite(original, house);
        original.Fire.IgniteTree(original.Grid.Index(30, 27));
        original.Run(120);
        Assert.True(original.Fire.Count + original.Fire.BurningTrees > 0);

        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
        original.Run(1500);
        loaded.Run(1500);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
    }
}

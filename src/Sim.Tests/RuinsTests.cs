using Emberfold.Sim.Data;

namespace Emberfold.Sim.Tests;

/// <summary>Task 17.1: no disasters in the first years. Task 17.2: what a disaster destroys is rebuilt.</summary>
public class RuinsTests
{
    private static int House(Simulation simulation, int x, int y)
    {
        BuildingDef def = simulation.Data.Building("wooden_house");
        return simulation.Buildings.Add(def, x, y, def.Width, def.Height).Slot;
    }

    /// <summary>A barn holding everything a wooden house costs, four times over.</summary>
    private static void Materials(Simulation simulation)
    {
        BuildingDef barn = simulation.Data.Building("storage_barn");
        int stockpile = simulation.Buildings.Add(barn, 70, 70, barn.Width, barn.Height).Slot;
        foreach ((string id, int amount) in simulation.Data.Building("wooden_house").Cost.Items)
        {
            simulation.Buildings.Deposit(stockpile, simulation.Data.Resource(id).Index, amount * 4);
        }
    }

    private static void BurnDown(Simulation simulation, int house)
    {
        Assert.True(simulation.Fire.Ignite(house, simulation.Clock.Tick, simulation.Events));
        for (int i = 0; i < 5000 && simulation.Buildings.Slots.IsAlive(house); i++)
        {
            simulation.Tick();
            simulation.Events.Clear();
        }

        Assert.False(simulation.Buildings.Slots.IsAlive(house), "the house burnt down");
    }

    private static bool WoodenHouseAt(Simulation simulation, int x, int y)
    {
        int slot = simulation.Buildings.BuildingAt(simulation.Grid.Index(x, y));
        return slot >= 0 && simulation.Buildings.DefOf(slot).Id == "wooden_house";
    }

    [Fact]
    public void ABurntHouseIsRebuiltOnTheSameSpot()
    {
        Simulation simulation = Scenario.Flat(128, disasters: true);
        int house = House(simulation, 30, 30);
        BurnDown(simulation, house);
        Assert.Equal(1, simulation.Ruins.Count);
        Materials(simulation);

        int rebuilt = 0;
        for (int i = 0; i < 3 * simulation.Data.Config.Time.TicksPerDay; i++)
        {
            simulation.Tick();
            foreach (SimEvent e in simulation.Events.Pending)
            {
                rebuilt += e.Type == SimEventType.RuinRebuilt ? 1 : 0;
            }

            simulation.Events.Clear();
        }

        Assert.Equal(1, rebuilt);
        Assert.Equal(0, simulation.Ruins.Count);
        Assert.True(WoodenHouseAt(simulation, 30, 30), "a new house site stands where it burnt");
    }

    [Fact]
    public void WithoutMaterialsARuinWaitsAndThenIsRebuilt()
    {
        Simulation simulation = Scenario.Flat(128, disasters: true);
        int house = House(simulation, 30, 30);
        BurnDown(simulation, house);

        simulation.Run(20 * simulation.Data.Config.Time.TicksPerDay);
        Assert.Equal(1, simulation.Ruins.Count);
        Assert.False(WoodenHouseAt(simulation, 30, 30));

        Materials(simulation);
        BuildingDef wooden = simulation.Data.Building("wooden_house");
        foreach ((string id, int amount) in wooden.Cost.Items)
        {
            Assert.True(simulation.Buildings.TotalStock(simulation.Data.Resource(id).Index) >= amount, $"stock of {id}: {simulation.Buildings.TotalStock(simulation.Data.Resource(id).Index)}");
        }

        Assert.Equal(Emberfold.Sim.Buildings.PlacementResult.Ok, simulation.Buildings.CheckPlacement(wooden, 30, 30, wooden.Width, wooden.Height));
        simulation.Run(3 * simulation.Data.Config.Time.TicksPerDay);
        Assert.Equal(0, simulation.Ruins.Count);
        Assert.True(WoodenHouseAt(simulation, 30, 30));
    }

    [Fact]
    public void ARuinThatCannotBeRebuiltIsGivenUp()
    {
        Simulation simulation = Scenario.Flat(128, disasters: true);
        int house = House(simulation, 30, 30);
        BurnDown(simulation, house);

        simulation.Run((simulation.Data.Config.Disasters.Ruins.GiveUpDays + 5) * simulation.Data.Config.Time.TicksPerDay);
        Assert.Equal(0, simulation.Ruins.Count);
        Assert.False(WoodenHouseAt(simulation, 30, 30));
    }

    [Fact]
    public void RuinsAreSavedAndTheGameContinuesTheSame()
    {
        Simulation original = Scenario.Flat(128, disasters: true);
        int house = House(original, 30, 30);
        BurnDown(original, house);
        Assert.Equal(1, original.Ruins.Count);

        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Assert.Equal(1, loaded.Ruins.Count);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());

        // Materials arrive in both; both rebuild alike.
        foreach (Simulation simulation in new[] { original, loaded })
        {
            Materials(simulation);
            simulation.Run(3 * simulation.Data.Config.Time.TicksPerDay);
        }

        Assert.Equal(0, loaded.Ruins.Count);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
    }

    [Fact]
    public void NoFireStartsByItselfInTheGraceYearsButOneDoesAfterThem()
    {
        Simulation simulation = Scenario.Flat(128, disasters: true);
        for (int i = 0; i < 30; i++)
        {
            House(simulation, 4 + ((i % 6) * 20), 4 + ((i / 6) * 20));
        }

        TimeConfig time = simulation.Data.Config.Time;
        long grace = simulation.Data.Config.Disasters.GraceTicks(time);
        int inGrace = 0;
        int after = 0;
        for (int day = 0; day < 3000; day++)
        {
            long tick = day * (long)time.TicksPerDay;
            simulation.Fire.UpdateDay(tick, simulation.Events);
            foreach (SimEvent e in simulation.Events.Pending)
            {
                if (e.Type == SimEventType.FireStarted)
                {
                    inGrace += tick < grace ? 1 : 0;
                    after += tick >= grace ? 1 : 0;
                }
            }

            simulation.Events.Clear();
        }

        Assert.Equal(0, inGrace);
        Assert.True(after > 0, "fires start after the grace years");
    }

    [Fact]
    public void NoTornadoStartsInTheGraceYearsButOneDoesAfterThem()
    {
        Simulation simulation = Scenario.Flat(128, disasters: true);
        TimeConfig time = simulation.Data.Config.Time;
        long grace = simulation.Data.Config.Disasters.GraceTicks(time);
        int inGrace = 0;
        int after = 0;
        for (int day = 0; day < 40_000; day++)
        {
            long tick = day * (long)time.TicksPerDay;
            simulation.Tornado.UpdateDay(tick, simulation.Events);
            foreach (SimEvent e in simulation.Events.Pending)
            {
                if (e.Type == SimEventType.TornadoStarted)
                {
                    inGrace += tick < grace ? 1 : 0;
                    after += tick >= grace ? 1 : 0;
                }
            }

            simulation.Events.Clear();
        }

        Assert.Equal(0, inGrace);
        Assert.True(after > 0, "tornadoes start after the grace years");
    }
}

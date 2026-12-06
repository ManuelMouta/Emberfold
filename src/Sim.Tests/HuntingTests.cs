using Banished2.Sim.Animals;
using Banished2.Sim.Data;
using Banished2.Sim.Villagers;
using Banished2.Sim.World;

namespace Banished2.Sim.Tests;

public class DeerTests
{
    [Fact]
    public void ANewMapHasHerdsAwayFromTheSettlers()
    {
        Simulation simulation = TestWorld.NewSimulation(seed: 7, size: 256);
        DeerSystem deer = simulation.Deer;
        Assert.True(deer.HerdCount >= 4, $"herds: {deer.HerdCount}");
        Assert.InRange(deer.Slots.Count, deer.HerdCount * 3, deer.HerdCount * 6);

        int start = simulation.SettlementCell;
        for (int slot = 0; slot < deer.Slots.HighWater; slot++)
        {
            int cell = deer.Cell[slot];
            int distance = Math.Max(
                Math.Abs((cell % simulation.Grid.Width) - (start % simulation.Grid.Width)),
                Math.Abs((cell / simulation.Grid.Width) - (start / simulation.Grid.Width)));
            Assert.True(distance >= 28, $"deer {slot} is {distance} cells from the settlers");
        }
    }

    [Fact]
    public void DeerWanderButStayWithTheirHerdAndOffBuildings()
    {
        Simulation simulation = TestWorld.NewSimulation(seed: 7, size: 256);
        DeerSystem deer = simulation.Deer;
        int[] before = deer.Cell[..deer.Slots.HighWater];
        simulation.Run(2000);

        int moved = 0;
        for (int slot = 0; slot < deer.Slots.HighWater; slot++)
        {
            moved += deer.Cell[slot] != before[slot] ? 1 : 0;
            int cell = deer.Cell[slot];
            int center = deer.HerdCenter(deer.Herd[slot]);
            int distance = Math.Max(
                Math.Abs((cell % simulation.Grid.Width) - (center % simulation.Grid.Width)),
                Math.Abs((cell / simulation.Grid.Width) - (center / simulation.Grid.Width)));
            Assert.True(distance <= simulation.Data.Config.Deer.HerdRadius + simulation.Data.Config.Deer.RelocateDistance + 2);
            Assert.Equal(0, simulation.Buildings.Occupancy[cell]);
        }

        Assert.True(moved > deer.Slots.Count / 2, $"only {moved} deer moved");
    }

    [Fact]
    public void DeerSurviveSavingAndLoading()
    {
        Simulation simulation = TestWorld.NewSimulation(seed: 8, size: 128);
        simulation.Run(700);
        using var stream = new MemoryStream();
        SaveGame.Save(simulation, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        simulation.Run(1500);
        loaded.Run(1500);
        Assert.Equal(simulation.ComputeStateHash(), loaded.ComputeStateHash());
    }
}

public class HunterTests
{
    private static int Finished(Simulation simulation, string id, int x, int y)
    {
        BuildingDef def = simulation.Data.Building(id);
        return simulation.Buildings.Add(def, x, y, def.Width, def.Height).Slot;
    }

    [Fact]
    public void HuntersKillOneDeerPerCooldownAndStoreTheMeat()
    {
        Simulation simulation = Scenario.Flat();
        int barn = Finished(simulation, "storage_barn", 10, 10);
        int cabin = Finished(simulation, "hunting_cabin", 30, 30);
        for (int i = 0; i < 12; i++)
        {
            simulation.Grid.SetFeature(36 + (i % 4), 40 + (i / 4), FeatureKind.Conifer, 200);
        }

        int herd = simulation.Deer.AddHerd(simulation.Grid.Index(40, 42));
        for (int i = 0; i < 4; i++)
        {
            simulation.Deer.Add(simulation.Grid.Index(40 + i, 42), herd);
        }

        Scenario.Villager(simulation, 20, 20);
        Scenario.Villager(simulation, 21, 20);
        Scenario.NoBuilders(simulation);
        simulation.Run(100);
        Assert.Equal(2, simulation.Villagers.WorkersAt(cabin));

        HuntDef hunt = simulation.Data.Building("hunting_cabin").Hunt!;
        simulation.Run(hunt.CooldownTicks);

        // Exactly one kill: the cabin waits for its cooldown before the next.
        // Counted by the leather (nobody eats it; deer also die of old age and winters).
        Assert.Equal(1, Kills(simulation, cabin, hunt));
        int venison = simulation.Data.Resource("venison").Index;
        int stored = simulation.Buildings.AmountOf(barn, venison);
        int atCabin = simulation.Buildings.AmountOf(cabin, venison);
        Assert.True(stored >= hunt.Amount / 2, $"venison in the barn: {stored}, at the cabin: {atCabin}");

        simulation.Run(hunt.CooldownTicks);
        Assert.Equal(2, Kills(simulation, cabin, hunt));
    }

    /// <summary>Kills so far, from the leather at the cabin, in storage and in hand.</summary>
    private static int Kills(Simulation simulation, int cabin, HuntDef hunt)
    {
        int leather = simulation.Buildings.AmountOf(cabin, hunt.HideIndex) + simulation.Buildings.TotalStock(hunt.HideIndex);
        for (int v = 0; v < simulation.Villagers.Store.Slots.HighWater; v++)
        {
            leather += simulation.Villagers.Store.Slots.IsAlive(v) && simulation.Villagers.Store.CarryResource[v] == hunt.HideIndex
                ? simulation.Villagers.Store.CarryAmount[v] : 0;
        }

        return leather / hunt.HideAmount;
    }
}

using Emberfold.Sim.Data;
using Emberfold.Sim.Villagers;

namespace Emberfold.Sim.Tests;

/// <summary>Task 9.1: coats keep out part of the cold, wear out, are fetched from storage, and the tailor makes them.</summary>
public class CoatTests
{
    private static int Resource(Simulation simulation, string id) => simulation.Data.Resource(id).Index;

    /// <summary>Villager ticks alone on a freezing day (-10 C), as if outdoors.</summary>
    private static void Freeze(Simulation simulation, int ticks)
    {
        long tick = simulation.Clock.Tick;
        for (int i = 1; i <= ticks; i++)
        {
            simulation.Villagers.Tick(tick + i, false, -10f);
        }
    }

    [Fact]
    public void ACoatKeepsOutPartOfTheColdAndWearsOut()
    {
        Simulation simulation = Scenario.Flat(pantry: false);
        int bare = Scenario.Villager(simulation, 20, 20);
        int coated = Scenario.Villager(simulation, 22, 20);
        Scenario.NoBuilders(simulation);
        VillagerStore store = simulation.Villagers.Store;
        int coat = Resource(simulation, "hide_coat");
        store.Coat[coated] = coat;
        store.CoatWear[coated] = simulation.Data.Resources[coat].CoatDurabilityTicks;
        store.Warmth[bare] = store.Warmth[coated] = 20000;

        Freeze(simulation, 500);
        int lostBare = 20000 - store.Warmth[bare];
        int lostCoated = 20000 - store.Warmth[coated];
        Assert.True(lostBare > 0);
        Assert.InRange(lostCoated * 100 / lostBare, 55, 75); // the coat lets through about 65%

        store.CoatWear[coated] = 3;
        Freeze(simulation, 10);
        Assert.Equal(-1, store.Coat[coated]); // worn out and thrown away
    }

    [Fact]
    public void VillagersPutOnTheWarmestCoatInStore()
    {
        Simulation simulation = Scenario.Flat();
        BuildingDef barn = simulation.Data.Building("storage_barn");
        int store = simulation.Buildings.Add(barn, 10, 10, barn.Width, barn.Height).Slot;
        simulation.Buildings.Deposit(store, Resource(simulation, "hide_coat"), 3);
        simulation.Buildings.Deposit(store, Resource(simulation, "warm_coat"), 1);
        int first = Scenario.Villager(simulation, 20, 20);
        int second = Scenario.Villager(simulation, 21, 20);
        Scenario.NoBuilders(simulation);
        simulation.Run(800);

        VillagerStore villagers = simulation.Villagers.Store;
        var worn = new[] { villagers.Coat[first], villagers.Coat[second] };
        Assert.Contains(Resource(simulation, "warm_coat"), worn);
        Assert.Contains(Resource(simulation, "hide_coat"), worn);
        Assert.Equal(0, simulation.Buildings.AmountOf(store, Resource(simulation, "warm_coat")));
    }

    [Fact]
    public void TheTailorMakesCoatsFromLeather()
    {
        Simulation simulation = Scenario.Flat();
        BuildingDef def = simulation.Data.Building("tailor");
        int tailor = simulation.Buildings.Add(def, 20, 20, def.Width, def.Height).Slot;
        simulation.Buildings.Deposit(tailor, Resource(simulation, "leather"), 10);
        Scenario.Villager(simulation, 15, 15);
        Scenario.NoBuilders(simulation);
        simulation.Run(15 * simulation.Data.Config.Time.TicksPerDay);

        Assert.Equal(Profession.Tailor, simulation.Villagers.Store.Profession[0]);
        int coats = simulation.Buildings.AmountOf(tailor, Resource(simulation, "hide_coat")) + simulation.Buildings.TotalStock(Resource(simulation, "hide_coat"));
        int worn = simulation.Villagers.Store.Coat[0] == Resource(simulation, "hide_coat") ? 1 : 0;
        Assert.True(coats + worn > 0, "hide coats made");
    }
}

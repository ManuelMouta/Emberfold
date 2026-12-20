using Emberfold.Sim.Data;
using Emberfold.Sim.Villagers;

namespace Emberfold.Sim.Tests;

/// <summary>Task 32.3: waterborne illnesses are caught more where there is no well and in crowded houses; nothing of it is stored.</summary>
public class SanitationTests
{
    private static int Index(Simulation simulation, string id) =>
        Array.FindIndex(simulation.Data.Config.Disease.Diseases, d => d.Id == id);

    /// <summary>A house with a family of <paramref name="people"/> living in it (after the morning's assignment).</summary>
    private static (int House, int[] People) Household(Simulation simulation, int x, int y, int people)
    {
        BuildingDef def = simulation.Data.Building("wooden_house");
        int house = simulation.Buildings.Add(def, x, y, def.Width, def.Height).Slot;
        int family = simulation.Villagers.NewFamily();
        var members = new int[people];
        for (int i = 0; i < people; i++)
        {
            members[i] = simulation.Villagers.Spawn(0, simulation.Grid.Index(x + (i % 4), y + def.Height + 1), simulation.Clock.Tick, family).Slot;
        }

        return (house, members);
    }

    private static Simulation Village()
    {
        Simulation simulation = Scenario.Flat(size: 224);
        Scenario.NoBuilders(simulation);
        return simulation;
    }

    private static void Settle(Simulation simulation) => simulation.Run(simulation.Data.Config.Time.TicksPerDay + 5);

    [Fact]
    public void TheDiseasesTheDataCallsWaterborneAreTheDirtyOnes()
    {
        Simulation simulation = Village();
        DiseaseDef[] diseases = simulation.Data.Config.Disease.Diseases;
        Assert.True(diseases[Index(simulation, "cholera")].Waterborne);
        Assert.True(diseases[Index(simulation, "dysentery")].Waterborne);
        Assert.False(diseases[Index(simulation, "influenza")].Waterborne);
        Assert.False(diseases[Index(simulation, "plague")].Waterborne);
    }

    [Fact]
    public void AWellNearbyAndSpareRoomMakeAHomeSafer()
    {
        Simulation simulation = Village();
        SanitationConfig rules = simulation.Data.Config.Disease.Sanitation;
        (int _, int[] pair) = Household(simulation, 100, 50, 2);
        (int _, int[] full) = Household(simulation, 100, 80, 8);
        Settle(simulation);
        VillagerSystem villagers = simulation.Villagers;

        int bare = villagers.SanitationPercentOf(pair[0]);
        int bareFull = villagers.SanitationPercentOf(full[0]);
        Assert.True(bareFull > bare, $"a full house ({bareFull}) is worse than one with room ({bare})");
        Assert.Equal(rules.NoWellPercent * rules.CrowdedPercent / 100, bareFull); // 8 of 8: the crowded end of the scale

        // A well within reach of the first house only.
        BuildingDef well = simulation.Data.Building("well");
        simulation.Buildings.Add(well, 85, 50, well.Width, well.Height);
        int withWell = villagers.SanitationPercentOf(pair[0]);
        Assert.True(withWell < bare, $"with a well {withWell}, without {bare}");
        Assert.Equal(bareFull, villagers.SanitationPercentOf(full[0])); // the other house is out of reach
        int expected = bare * rules.WellPercent / rules.NoWellPercent;
        Assert.InRange(withWell, expected - 1, expected + 1);

        // Nobody is worse off than someone with no home at all.
        Settle(simulation);
        int homeless = Scenario.Villager(simulation, 10, 10);
        Assert.Equal(bareFull, villagers.SanitationPercentOf(homeless));
    }

    [Fact]
    public void AWellNearbyHasItsOwnReach()
    {
        Simulation simulation = Village();
        (int house, int[] _) = Household(simulation, 100, 50, 2);
        Settle(simulation);
        BuildingDef well = simulation.Data.Building("well");
        int reach = well.HappinessRadius;
        int slot = simulation.Buildings.Add(well, 100 - reach - well.Width, 50, well.Width, well.Height).Slot;

        Assert.True(simulation.Villagers.HasWellNear(house), "a well right at the edge of its reach covers the house");
        simulation.Buildings.Remove(slot);
        simulation.Buildings.Add(well, 100 - reach - well.Width - 1, 50, well.Width, well.Height);
        Assert.False(simulation.Villagers.HasWellNear(house), "one cell further does not");
    }

    /// <summary>Catches among the residents of two homes (one with a well near, one without) from a patient between them.</summary>
    private static (int WithWell, int WithoutWell) Catches(string disease)
    {
        Simulation simulation = Village();
        (int _, int[] near) = Household(simulation, 100, 50, 4);
        (int _, int[] far) = Household(simulation, 114, 50, 4);
        BuildingDef well = simulation.Data.Building("well");
        simulation.Buildings.Add(well, 100 - well.HappinessRadius + 2, 54, well.Width, well.Height);
        Settle(simulation);
        Assert.True(simulation.Villagers.HasWellNear(simulation.Villagers.HomeOf(near[0])));
        Assert.False(simulation.Villagers.HasWellNear(simulation.Villagers.HomeOf(far[0])));

        VillagerSystem villagers = simulation.Villagers;
        VillagerStore store = villagers.Store;
        int patient = Scenario.Villager(simulation, 107, 56);
        int sick = Index(simulation, disease);
        villagers.Infect(patient, sick, simulation.Clock.Tick);
        int withWell = 0, without = 0;
        for (int round = 0; round < 300; round++)
        {
            foreach (int v in near.Concat(far))
            {
                store.Disease[v] = 0;
                store.Health[v] = 100; // weak: the usual chance is high enough to count
                store.ImmuneTo[v] = 0;
                int home = villagers.HomeOf(v);
                (int hx, int hy, int _, int _) = simulation.Buildings.RectOf(home);
                store.FromCell[v] = simulation.Grid.Index(hx + 1, hy + 1);
            }

            villagers.SpreadFrom(patient, simulation.Clock.Tick);
            withWell += near.Count(v => store.Disease[v] != 0);
            without += far.Count(v => store.Disease[v] != 0);
        }

        return (withWell, without);
    }

    [Fact]
    public void CholeraIsCaughtMoreWhereThereIsNoWell()
    {
        (int withWell, int without) = Catches("cholera");
        Assert.True(withWell > 0, "it is still caught with a well");
        Assert.True(without > withWell * 2, $"with a well {withWell}, without {without}");
    }

    [Fact]
    public void InfluenzaDoesNotCareAboutTheWell()
    {
        (int withWell, int without) = Catches("influenza");
        Assert.InRange(without * 100 / Math.Max(1, withWell), 65, 155); // the same chance in both, give or take the draws
    }

    [Fact]
    public void SanitationAddsNoStateToTheSave()
    {
        Simulation simulation = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new World.MapGenParams(5, 128, 128), "fair", "medium"));
        var bot = new ReferenceBot();
        for (int i = 0; i < simulation.Clock.TicksPerYear; i++)
        {
            bot.Update(simulation);
            simulation.Tick();
            simulation.Events.Clear();
        }

        ulong before = simulation.ComputeStateHash();
        for (int slot = 0; slot < simulation.Villagers.Store.Slots.HighWater; slot++)
        {
            if (simulation.Villagers.Store.Slots.IsAlive(slot))
            {
                simulation.Villagers.SanitationPercentOf(slot); // asking changes nothing
            }
        }

        Assert.Equal(before, simulation.ComputeStateHash());
    }
}

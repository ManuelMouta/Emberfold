using Emberfold.Sim.Data;
using Emberfold.Sim.Villagers;

namespace Emberfold.Sim.Tests;

/// <summary>Task 10.3: illness spreads to the near and the weak; the hospital saves lives and stops the spread.</summary>
public class DiseaseTests
{
    private static int Index(Simulation simulation, string id) =>
        Array.FindIndex(simulation.Data.Config.Disease.Diseases, d => d.Id == id);

    [Fact]
    public void ItSpreadsToTheNearAndMoreToTheWeak()
    {
        Simulation simulation = Scenario.Flat();
        VillagerSystem villagers = simulation.Villagers;
        VillagerStore store = villagers.Store;
        int flu = Index(simulation, "influenza");
        int radius = simulation.Data.Config.Disease.Diseases[flu].Radius;
        int patient = Scenario.Villager(simulation, 30, 30);
        villagers.Infect(patient, flu, 0);
        var strong = new List<int>();
        var weak = new List<int>();
        var far = new List<int>();
        for (int i = 0; i < 10; i++)
        {
            strong.Add(Scenario.Villager(simulation, 28 + (i % 5), 32));
            weak.Add(Scenario.Villager(simulation, 28 + (i % 5), 28));
            far.Add(Scenario.Villager(simulation, 30 + radius + 4, 10 + (i * 3)));
        }

        int caughtStrong = 0, caughtWeak = 0, caughtFar = 0;
        for (int round = 0; round < 40; round++)
        {
            foreach (int v in strong.Concat(weak).Concat(far))
            {
                store.Disease[v] = 0;
                store.Health[v] = weak.Contains(v) ? 100 : simulation.Data.Config.Needs.MaxHealth;
            }

            villagers.SpreadFrom(patient, 0);
            caughtStrong += strong.Count(v => store.Disease[v] != 0);
            caughtWeak += weak.Count(v => store.Disease[v] != 0);
            caughtFar += far.Count(v => store.Disease[v] != 0);
        }

        Assert.Equal(0, caughtFar);
        Assert.True(caughtStrong > 0, "the healthy catch it now and then");
        Assert.True(caughtWeak > caughtStrong * 2, $"weak {caughtWeak}, healthy {caughtStrong}");
    }

    /// <summary>Deaths among 30 villagers who all fall ill with the plague, with or without a staffed hospital.</summary>
    private static int PlagueDeaths(bool hospital)
    {
        Simulation simulation = Scenario.Flat();
        if (hospital)
        {
            BuildingDef def = simulation.Data.Building("hospital");
            int slot = simulation.Buildings.Add(def, 30, 30, def.Width, def.Height).Slot;
            Scenario.Villager(simulation, 25, 25); // the physician
            Scenario.NoBuilders(simulation);
            simulation.Commands.Enqueue(new SetWorkersCommand(slot, simulation.Buildings.Slots.IdOf(slot).Generation, 1));
            simulation.Run(simulation.Data.Config.Time.TicksPerDay);
            Assert.Equal(1, simulation.Villagers.WorkersAt(slot));
        }
        else
        {
            Scenario.NoBuilders(simulation);
        }

        VillagerSystem villagers = simulation.Villagers;
        int plague = Index(simulation, "plague");
        var patients = new List<int>();
        for (int i = 0; i < 30; i++)
        {
            int v = Scenario.Villager(simulation, 10 + (i % 10), 40 + (i / 10));
            villagers.Infect(v, plague, simulation.Clock.Tick);
            villagers.Store.Health[v] = simulation.Data.Config.Needs.MaxHealth / 2; // very ill: hospital if there is one
            patients.Add(v);
        }

        int deaths = 0;
        for (int i = 0; i < (simulation.Data.Config.Disease.SickDays + 2) * simulation.Data.Config.Time.TicksPerDay; i++)
        {
            simulation.Tick();
            foreach (SimEvent e in simulation.Events.Pending)
            {
                deaths += e.Type == SimEventType.VillagerDied && e.B == (int)DeathCause.Disease ? 1 : 0;
            }

            simulation.Events.Clear();
        }

        return deaths;
    }

    [Fact]
    public void AHospitalSavesLives()
    {
        int atHome = PlagueDeaths(hospital: false);
        int inHospital = PlagueDeaths(hospital: true);
        Assert.True(atHome >= 5, $"plague at home killed {atHome} of 30");
        Assert.True(inHospital * 10 < atHome * 7, $"deaths: at home {atHome}, with a hospital {inHospital}");
    }

    [Fact]
    public void PatientsInHospitalDoNotSpreadIt()
    {
        Simulation simulation = Scenario.Flat();
        BuildingDef def = simulation.Data.Building("hospital");
        int hospital = simulation.Buildings.Add(def, 30, 30, def.Width, def.Height).Slot;
        Scenario.Villager(simulation, 25, 25);
        Scenario.NoBuilders(simulation);
        simulation.Commands.Enqueue(new SetWorkersCommand(hospital, simulation.Buildings.Slots.IdOf(hospital).Generation, 1));
        simulation.Run(simulation.Data.Config.Time.TicksPerDay);

        VillagerSystem villagers = simulation.Villagers;
        int patient = Scenario.Villager(simulation, 33, 37);
        villagers.Infect(patient, Index(simulation, "influenza"), simulation.Clock.Tick);
        villagers.Store.Health[patient] = 300;
        simulation.Run(100);
        Assert.True(villagers.InHospital(patient), $"in hospital ({villagers.ActivityOf(patient)})");

        // Weak neighbours right outside for two spreading intervals: nobody catches it.
        var neighbours = new List<int>();
        for (int i = 0; i < 10; i++)
        {
            int v = Scenario.Villager(simulation, 30 + i, 37);
            villagers.Store.Health[v] = 100;
            neighbours.Add(v);
        }

        simulation.Run(16 * simulation.Data.Config.Time.TicksPerDay);
        Assert.True(villagers.InHospital(patient) || villagers.Store.Disease[patient] == 0);
        Assert.Equal(0, neighbours.Count(v => villagers.Store.Slots.IsAlive(v) && villagers.Store.Disease[v] != 0));
    }

    [Fact]
    public void AnIllVillagerStopsWorkingAndRestsAtHome()
    {
        Simulation simulation = Scenario.Flat();
        BuildingDef house = simulation.Data.Building("wooden_house");
        int home = simulation.Buildings.Add(house, 20, 20, house.Width, house.Height).Slot;
        int villager = Scenario.Villager(simulation, 40, 40);
        Scenario.NoBuilders(simulation);
        simulation.Run(110);
        Assert.Equal(home, simulation.Villagers.HomeOf(villager));

        simulation.Villagers.Infect(villager, Index(simulation, "mumps"), simulation.Clock.Tick);
        simulation.Villagers.Store.ClearPlan(villager);
        simulation.Run(300);
        Assert.Equal(Activity.Ill, simulation.Villagers.ActivityOf(villager));
        int door = simulation.Buildings.AccessCell(home, simulation.Villagers.Store.FromCell[villager]);
        Assert.Equal(door, simulation.Villagers.Store.FromCell[villager]);
    }
}

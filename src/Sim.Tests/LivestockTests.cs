using Emberfold.Sim.Data;
using Emberfold.Sim.Farming;
using Emberfold.Sim.Villagers;

namespace Emberfold.Sim.Tests;

/// <summary>Tasks 8.4 and 8.5: herds that breed to the pasture's size, herders who slaughter and gather, manure for the fields.</summary>
public class LivestockTests
{
    private static LivestockConfig Config => TestWorld.Data.Config.Livestock;

    private static int Pasture(Simulation simulation, int x, int y, int size, string animal, bool known = true)
    {
        BuildingDef def = simulation.Data.Building("pasture");
        int pasture = simulation.Buildings.Add(def, x, y, size, size).Slot;
        int index = Config.AnimalIndexOf(animal);
        if (known)
        {
            simulation.Seeds.LearnAnimal(index);
        }

        simulation.Buildings.ChooseCrop(pasture, index);
        return pasture;
    }

    [Fact]
    public void AHerdGrowsFromItsBreedingPairToThePasturesSize()
    {
        Simulation simulation = Scenario.Flat();
        int pasture = Pasture(simulation, 20, 20, 10, "chicken");
        int capacity = LivestockSystem.Capacity(simulation.Buildings, Config, pasture);
        simulation.Run(simulation.Data.Config.Time.TicksPerDay);
        Assert.Equal(Config.BreedingStock, simulation.Buildings.AnimalsIn(pasture));

        simulation.Run(200 * simulation.Data.Config.Time.TicksPerDay);
        int animals = simulation.Buildings.AnimalsIn(pasture);
        Assert.InRange(animals, capacity - 2, capacity + 1); // no herder: breeding stops once full
    }

    [Fact]
    public void APastureOfAKindTheVillageLacksStaysEmpty()
    {
        Simulation simulation = Scenario.Flat();
        int pasture = Pasture(simulation, 20, 20, 10, "cow", known: false);
        simulation.Run(30 * simulation.Data.Config.Time.TicksPerDay);
        Assert.Equal(0, simulation.Buildings.AnimalsIn(pasture));
    }

    [Fact]
    public void AHerderSlaughtersTheSurplusAndGathersTheEggs()
    {
        Simulation simulation = Scenario.Flat();
        BuildingDef barn = simulation.Data.Building("storage_barn");
        int store = simulation.Buildings.Add(barn, 4, 4, barn.Width, barn.Height).Slot;
        int pasture = Pasture(simulation, 20, 20, 10, "chicken");
        Scenario.Villager(simulation, 15, 15);
        Scenario.NoBuilders(simulation);
        simulation.Run(240 * simulation.Data.Config.Time.TicksPerDay);

        Assert.Equal(Profession.Herder, simulation.Villagers.Store.Profession[0]);
        int Amount(string resource) =>
            simulation.Buildings.AmountOf(store, simulation.Data.Resource(resource).Index) + simulation.Buildings.AmountOf(pasture, simulation.Data.Resource(resource).Index);
        Assert.True(Amount("eggs") > 0, "eggs gathered");
        Assert.True(Amount("chicken") > 0, "surplus slaughtered");
        Assert.True(simulation.Buildings.AnimalsIn(pasture) <= LivestockSystem.Capacity(simulation.Buildings, Config, pasture));
    }

    [Fact]
    public void SwitchingKindMeansSlaughteringTheOldHerdFirst()
    {
        Simulation simulation = Scenario.Flat();
        int pasture = Pasture(simulation, 20, 20, 10, "chicken");
        simulation.Run(40 * simulation.Data.Config.Time.TicksPerDay);
        int sheep = Config.AnimalIndexOf("sheep");
        simulation.Seeds.LearnAnimal(sheep);
        simulation.Commands.Enqueue(new ChooseCropCommand(pasture, simulation.Buildings.Slots.IdOf(pasture).Generation, sheep));
        simulation.Tick();
        Assert.Equal(Config.AnimalIndexOf("chicken"), simulation.Buildings.CropOf(pasture)); // the hens are still there

        Scenario.Villager(simulation, 15, 15);
        Scenario.NoBuilders(simulation);
        simulation.Run(60 * simulation.Data.Config.Time.TicksPerDay);
        Assert.Equal(sheep, simulation.Buildings.CropOf(pasture));
        Assert.True(simulation.Buildings.AnimalsIn(pasture) >= Config.BreedingStock);
    }

    [Fact]
    public void ManureKeepsTheFieldsNearAPastureFertile()
    {
        Simulation simulation = Scenario.Flat(64);
        Pasture(simulation, 4, 4, 10, "cow");
        BuildingDef fieldDef = simulation.Data.Building("crop_field");
        int near = simulation.Buildings.Add(fieldDef, 16, 4, 5, 5).Slot;
        int far = simulation.Buildings.Add(fieldDef, 50, 50, 5, 5).Slot;
        foreach (int field in (ReadOnlySpan<int>)[near, far])
        {
            for (int number = 0; number < 25; number++)
            {
                simulation.Grid.SetFertility(simulation.Buildings.FieldCell(field, number), 50);
            }
        }

        simulation.Run(simulation.Data.Config.Time.TicksPerDay); // the breeding pair arrives
        LivestockSystem.UpdateDay(simulation.Buildings, simulation.Grid, simulation.Data.Config, simulation.Seeds, startOfYear: true);

        Assert.Equal(50 + Config.ManureRecovery, simulation.Grid.Fertility[simulation.Buildings.FieldCell(near, 12)]);
        Assert.Equal(50, simulation.Grid.Fertility[simulation.Buildings.FieldCell(far, 12)]);
    }
}

public class LeftoverGoodsTests
{
    [Fact]
    public void AfterSwitchingKindTheOldGoodsAreCarriedAway()
    {
        Simulation simulation = Scenario.Flat();
        BuildingDef barn = simulation.Data.Building("storage_barn");
        simulation.Buildings.Add(barn, 4, 4, barn.Width, barn.Height);
        LivestockConfig config = simulation.Data.Config.Livestock;
        BuildingDef def = simulation.Data.Building("pasture");
        int pasture = simulation.Buildings.Add(def, 20, 20, 10, 10).Slot;
        int hens = config.AnimalIndexOf("chicken");
        int sheep = config.AnimalIndexOf("sheep");
        simulation.Seeds.LearnAnimal(hens);
        simulation.Seeds.LearnAnimal(sheep);
        simulation.Buildings.ChooseCrop(pasture, hens);
        simulation.Run(60 * simulation.Data.Config.Time.TicksPerDay); // a full henhouse, eggs laid
        simulation.Commands.Enqueue(new ChooseCropCommand(pasture, simulation.Buildings.Slots.IdOf(pasture).Generation, sheep));
        Scenario.Villager(simulation, 15, 15);
        Scenario.Villager(simulation, 16, 15);
        Scenario.NoBuilders(simulation);
        simulation.Run(90 * simulation.Data.Config.Time.TicksPerDay);

        Assert.Equal(sheep, simulation.Buildings.CropOf(pasture));

        // Whatever of the old kind is still there (the last hen's meat, eggs) goes to storage too.
        simulation.Buildings.Deposit(pasture, simulation.Data.Resource("chicken").Index, 40);
        simulation.Buildings.Deposit(pasture, simulation.Data.Resource("eggs").Index, 30);
        simulation.Run(20 * simulation.Data.Config.Time.TicksPerDay);
        Assert.Equal(0, simulation.Buildings.AmountOf(pasture, simulation.Data.Resource("chicken").Index));
        Assert.Equal(0, simulation.Buildings.AmountOf(pasture, simulation.Data.Resource("eggs").Index));
    }
}

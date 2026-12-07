using Banished2.Sim.Data;

namespace Banished2.Sim.Tests;

/// <summary>Task 14.4: perishable food, an option chosen when the game starts.</summary>
public class SpoilageTests
{
    private const int WarmMonthEnded = 5; // the month that starts: May ended (22 °C in the fair climate)
    private const int ColdMonthEnded = 11; // November ended (-5 °C)

    private static (Simulation Simulation, int Pile, int Barn) Village(bool perishable)
    {
        Simulation simulation = Scenario.Flat(64, pantry: false, climate: "fair", perishable: perishable);
        int pile = Scenario.Stockpile(simulation, 10, 10);
        BuildingDef barnDef = simulation.Data.Building("storage_barn");
        int barn = simulation.Buildings.Add(barnDef, 30, 30, barnDef.Width, barnDef.Height).Slot;
        foreach (int building in (ReadOnlySpan<int>)[pile, barn])
        {
            simulation.Buildings.Deposit(building, simulation.Data.Resource("venison").Index, 1000);
            simulation.Buildings.Deposit(building, simulation.Data.Resource("wheat").Index, 1000);
            simulation.Buildings.Deposit(building, simulation.Data.Resource("log").Index, 100);
        }

        return (simulation, pile, barn);
    }

    private static int Amount(Simulation simulation, int building, string id) => simulation.Buildings.AmountOf(building, simulation.Data.Resource(id).Index);

    [Fact]
    public void WithoutTheOptionNothingSpoils()
    {
        (Simulation simulation, int pile, int _) = Village(perishable: false);
        for (int month = 0; month < 24; month++)
        {
            simulation.Spoilage.UpdateMonth(month, month % 12, simulation.Events);
        }

        Assert.Equal(1000, Amount(simulation, pile, "venison"));
        Assert.Equal(0, simulation.Spoilage.LostLastMonth);
    }

    [Fact]
    public void EachFoodSpoilsAtItsRateSlowerInABarnAndInTheCold()
    {
        (Simulation simulation, int pile, int barn) = Village(perishable: true);
        int meat = simulation.Data.Resource("venison").SpoilPerMille;
        int grain = simulation.Data.Resource("wheat").SpoilPerMille;
        Assert.True(meat > grain, "meat goes off faster than grain");

        simulation.Spoilage.UpdateMonth(0, WarmMonthEnded, simulation.Events);
        Assert.Equal(1000 - meat, Amount(simulation, pile, "venison"));
        Assert.Equal(1000 - grain, Amount(simulation, pile, "wheat"));
        Assert.Equal(1000 - (meat / 2), Amount(simulation, barn, "venison"));
        Assert.Equal(100, Amount(simulation, pile, "log")); // only food
        Assert.Equal(meat + grain + (meat / 2) + (grain / 2), simulation.Spoilage.LostLastMonth);
        Assert.Contains(simulation.Events.Pending.ToArray(), e => e.Type == SimEventType.FoodSpoiled && e.A == simulation.Spoilage.LostLastMonth);

        int before = Amount(simulation, pile, "venison");
        simulation.Spoilage.UpdateMonth(0, ColdMonthEnded, simulation.Events);
        Assert.Equal(before - (before * meat / 2 / 1000), Amount(simulation, pile, "venison"));
    }

    [Fact]
    public void AVillageWithPerishableFoodSavesLoadsAndReplaysExactly()
    {
        Simulation original = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new World.MapGenParams(2, 256, 256), "fair", "medium", "Teste", PerishableFood: true));
        var bot = new ReferenceBot();
        int lost = 0;
        for (int i = 0; i < original.Clock.TicksPerYear * 2; i++)
        {
            bot.Update(original);
            original.Tick();
            foreach (SimEvent e in original.Events.Pending)
            {
                lost += e.Type == SimEventType.FoodSpoiled ? e.A : 0;
            }

            original.Events.Clear();
        }

        Assert.True(lost > 0, "food spoiled in two years");
        Simulation replayed = Simulation.Replay(TestWorld.Data, original.Params, original.Commands.Log, original.Clock.Tick);
        Assert.Equal(original.ComputeStateHash(), replayed.ComputeStateHash());

        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Assert.True(loaded.Params.PerishableFood);
        Assert.Equal(original.Spoilage.LostLastMonth, loaded.Spoilage.LostLastMonth);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
        for (int i = 0; i < original.Clock.TicksPerYear / 2; i++)
        {
            original.Tick();
            loaded.Tick();
        }

        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
    }
}

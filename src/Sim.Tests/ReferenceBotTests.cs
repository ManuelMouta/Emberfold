using Banished2.Sim.Data;
using Banished2.Sim.Villagers;

namespace Banished2.Sim.Tests;

public class ReferenceBotTests
{
    private const int TicksPerYear = 100 * 30 * 12;

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    [InlineData(12UL)] // dense forest: stone has to be marked on its own
    [InlineData(20UL)] // the first stockpile's site must be cleared with goods in hand
    public void FourFamiliesSurviveTheFirstWinterWithTheReferencePlan(ulong seed)
    {
        Simulation simulation = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new World.MapGenParams(seed, 256, 256), "fair", "hard"));
        var bot = new ReferenceBot();
        int deaths = 0;
        for (int i = 0; i <= TicksPerYear; i++)
        {
            bot.Update(simulation);
            simulation.Tick();
            foreach (SimEvent e in simulation.Events.Pending)
            {
                deaths += e.Type == SimEventType.VillagerDied ? 1 : 0;
            }

            simulation.Events.Clear();
        }

        Assert.Equal(0, deaths);
        Assert.Equal(8, simulation.Villagers.Store.Slots.Count);

        int houses = 0;
        int gatherers = simulation.Villagers.Store.CountWith(Profession.Gatherer);
        for (int b = 0; b < simulation.Buildings.Slots.HighWater; b++)
        {
            houses += simulation.Buildings.Slots.IsAlive(b) && simulation.Buildings.IsHouse(b) ? 1 : 0;
        }

        Assert.Equal(4, houses);
        Assert.True(gatherers > 0, "The gatherer's hut should be working.");
        int firewood = simulation.Data.Resource("firewood").Index;
        Assert.True(simulation.Buildings.TotalStock(firewood) + HouseFirewood(simulation) > 0, "Firewood ran out.");
    }

    /// <summary>
    /// Phase 5 criterion: a village with a field, gatherers and a hunter gets
    /// through three years, including a harsh winter (these seeds roll one,
    /// which the test checks).
    /// </summary>
    [Theory]
    [InlineData(6UL)]
    [InlineData(13UL)]
    [InlineData(20UL)]
    public void AVillageWithFieldsGetsThroughThreeYearsIncludingAHarshWinter(ulong seed)
    {
        Simulation simulation = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new World.MapGenParams(seed, 256, 256), "fair", "hard"));
        var bot = new ReferenceBot();
        int deaths = 0;
        bool harshWinter = false;
        int wheat = simulation.Data.Resource("wheat").Index;
        int lastWheat = 0;
        int wheatIn = 0;
        int venison = simulation.Data.Resource("venison").Index;
        int lastVenison = 0;
        int venisonIn = 0;
        for (int i = 0; i <= 3 * TicksPerYear; i++)
        {
            bot.Update(simulation);
            simulation.Tick();
            harshWinter |= simulation.Clock.Month >= 9 && simulation.Climate.Winter == Climate.WinterSeverity.Harsh;
            int stock = simulation.Buildings.TotalStock(wheat);
            wheatIn += Math.Max(0, stock - lastWheat);
            lastWheat = stock;
            int meat = simulation.Buildings.TotalStock(venison);
            venisonIn += Math.Max(0, meat - lastVenison);
            lastVenison = meat;
            foreach (SimEvent e in simulation.Events.Pending)
            {
                deaths += e.Type == SimEventType.VillagerDied ? 1 : 0;
            }

            simulation.Events.Clear();
        }

        Assert.True(harshWinter, "This seed should have rolled a harsh winter.");
        Assert.Equal(0, deaths);
        Assert.Equal(8, simulation.Villagers.Store.Slots.Count);
        Assert.True(wheatIn > 600, $"wheat harvested: {wheatIn}");
        Assert.True(simulation.Villagers.Store.CountWith(Profession.Gatherer) > 0);
        Assert.True(venisonIn > 0, "The hunter should have brought in meat.");
    }

    private static int HouseFirewood(Simulation simulation)
    {
        int total = 0;
        for (int b = 0; b < simulation.Buildings.Slots.HighWater; b++)
        {
            if (simulation.Buildings.Slots.IsAlive(b) && simulation.Buildings.IsHouse(b))
            {
                total += simulation.Buildings.AmountOfCategory(b, ResourceCategory.Fuel);
            }
        }

        return total;
    }
}

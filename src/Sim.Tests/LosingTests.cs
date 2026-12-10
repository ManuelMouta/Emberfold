using Emberfold.Sim.Villagers;

namespace Emberfold.Sim.Tests;

/// <summary>
/// Task 7.9, the other half of the MVP criterion (doc 04): a badly run village
/// must be able to die. The reference bot proves a well run one survives
/// (<see cref="ReferenceBotTests"/>); these prove neglect is punished.
/// </summary>
public class LosingTests
{
    /// <summary>
    /// Doing nothing at all: no houses, no firewood. The first winter kills, by cold
    /// or (on Hard, where people eat more, task 16.1) by hunger first.
    /// </summary>
    [Theory]
    [InlineData("hard", 2UL)]
    [InlineData("medium", 2UL)]
    public void AVillageLeftAloneDiesInItsFirstWinter(string difficulty, ulong seed)
    {
        Simulation simulation = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new World.MapGenParams(seed, 128, 128), "fair", difficulty));
        (int cold, int hunger, int people) = Deaths(simulation, simulation.Clock.TicksPerYear);

        Assert.True(cold + hunger >= people / 2, $"{cold + hunger} of {people} died");
    }

    /// <summary>
    /// Houses but no food: the easy start comes with houses, firewood and food,
    /// and still starves within a few years if nobody gathers, hunts or farms.
    /// </summary>
    [Fact]
    public void AVillageWithoutFoodProductionStarves()
    {
        Simulation simulation = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new World.MapGenParams(3, 128, 128), "fair", "easy"));
        (int cold, int hunger, int people) = Deaths(simulation, 3 * simulation.Clock.TicksPerYear);

        Assert.True(hunger > 0, $"hunger deaths: {hunger}, cold: {cold}");
        Assert.True(cold + hunger >= people / 2, $"{cold + hunger} of {people} died");
    }

    private static (int Cold, int Hunger, int People) Deaths(Simulation simulation, int ticks)
    {
        int people = simulation.Villagers.Store.Slots.Count;
        int cold = 0;
        int hunger = 0;
        for (int i = 0; i < ticks; i++)
        {
            simulation.Tick();
            foreach (SimEvent e in simulation.Events.Pending)
            {
                if (e.Type == SimEventType.VillagerDied)
                {
                    cold += e.B == (int)DeathCause.Cold ? 1 : 0;
                    hunger += e.B == (int)DeathCause.Starvation ? 1 : 0;
                }
                else if (e.Type == SimEventType.VillagerBorn)
                {
                    people++;
                }
            }

            simulation.Events.Clear();
        }

        return (cold, hunger, people);
    }
}

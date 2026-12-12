using Emberfold.Sim.Buildings;
using Emberfold.Sim.Data;
using Emberfold.Sim.Villagers;

namespace Emberfold.Sim.Statistics;

/// <summary>
/// How the village stands right now, in the few figures that matter most (task 22.4).
/// Worked out from the state when asked; nothing here is kept, saved or used by the rules.
/// </summary>
/// <remarks>Averages and shares are whole percentages, 0 to 100.</remarks>
public readonly record struct VillageOverview
{
    /// <summary>Firewood a house burns in a hard winter (25 to 40 measured, doc 05, D17).</summary>
    public const int FirewoodPerHousePerWinter = 40;

    public int People { get; init; }

    public int Adults { get; init; }

    public int Students { get; init; }

    public int Children { get; init; }

    /// <summary>Average fullness, and how many are hungry enough to drop their work.</summary>
    public int Fullness { get; init; }

    public int Hungry { get; init; }

    public int Warmth { get; init; }

    public int Cold { get; init; }

    public int Health { get; init; }

    public int Sick { get; init; }

    public int Happiness { get; init; }

    public int Unhappy { get; init; }

    public int Homeless { get; init; }

    /// <summary>Adults who work, how many of them carry a tool, and how many have no trade of their own.</summary>
    public int Workers { get; init; }

    public int WithTool { get; init; }

    public int Laborers { get; init; }

    public int WithCoat { get; init; }

    /// <summary>All the food in the village, and how many months it feeds the people there are now.</summary>
    public int Food { get; init; }

    public int FoodMonths { get; init; }

    /// <summary>All the firewood and coal, and what the lived-in houses burn in a hard winter.</summary>
    public int Fuel { get; init; }

    public int FuelForWinter { get; init; }

    /// <summary>A part of a whole as a percentage, at most 100; a village with nobody lacks nothing.</summary>
    public static int Share(int part, int whole) => whole <= 0 ? 100 : (int)Math.Clamp(part * 100L / whole, 0, 100);

    public static VillageOverview Of(Simulation simulation)
    {
        VillagerSystem villagers = simulation.Villagers;
        VillagerStore store = villagers.Store;
        NeedsConfig needs = simulation.Data.Config.Needs;
        long fullness = 0, warmth = 0, health = 0, happiness = 0;
        int people = 0, hungry = 0, cold = 0, sick = 0, unhappy = 0, homeless = 0, workers = 0, withTool = 0, laborers = 0, withCoat = 0;
        for (int slot = 0; slot < store.Slots.HighWater; slot++)
        {
            if (!store.Slots.IsAlive(slot))
            {
                continue;
            }

            people++;
            fullness += store.Fullness[slot];
            warmth += store.Warmth[slot];
            health += store.Health[slot];
            happiness += store.Happiness[slot];
            hungry += store.Fullness[slot] < needs.HungryAt ? 1 : 0;
            cold += store.Warmth[slot] < needs.ColdAt ? 1 : 0;
            sick += villagers.DiseaseOf(slot) >= 0 ? 1 : 0;
            unhappy += villagers.IsContent(slot) ? 0 : 1;
            homeless += villagers.HomeOf(slot) < 0 ? 1 : 0;
            withCoat += store.Coat[slot] >= 0 ? 1 : 0;
            if (villagers.IsWorkingAdult(slot))
            {
                workers++;
                withTool += store.ToolWear[slot] > 0 ? 1 : 0;
                laborers += store.Profession[slot] == Profession.Laborer ? 1 : 0;
            }
        }

        BuildingStore buildings = simulation.Buildings;
        int food = 0, fuel = 0, homes = 0;
        for (int slot = 0; slot < buildings.Slots.HighWater; slot++)
        {
            if (buildings.Slots.IsAlive(slot) && buildings.IsComplete(slot))
            {
                food += buildings.AmountOfCategory(slot, ResourceCategory.Food);
                fuel += buildings.AmountOfCategory(slot, ResourceCategory.Fuel);
                homes += buildings.IsHouse(slot) && villagers.ResidentsOf(slot) > 0 ? 1 : 0;
            }
        }

        // What one person eats in a year, at this difficulty and with the village's skills.
        long appetite = simulation.Data.Difficulty(simulation.Params.DifficultyId).AppetitePercent * (100L - simulation.SkillTree.Of(SkillEffect.Appetite)) / 100;
        long eatenInAYear = people * (simulation.Clock.TicksPerYear * needs.MealSize / needs.MealTicks) * appetite / 100;

        (int adults, int students, int children) = villagers.CountByStage();
        return new VillageOverview
        {
            People = people,
            Adults = adults,
            Students = students,
            Children = children,
            Fullness = Average(fullness, people, needs.MaxFullness),
            Hungry = hungry,
            Warmth = Average(warmth, people, needs.MaxWarmth),
            Cold = cold,
            Health = Average(health, people, needs.MaxHealth),
            Sick = sick,
            Happiness = Average(happiness, people, 100),
            Unhappy = unhappy,
            Homeless = homeless,
            Workers = workers,
            WithTool = withTool,
            Laborers = laborers,
            WithCoat = withCoat,
            Food = food,
            FoodMonths = eatenInAYear <= 0 ? 0 : (int)Math.Min(999, food * 12L / eatenInAYear),
            Fuel = fuel,
            FuelForWinter = homes * FirewoodPerHousePerWinter,
        };
    }

    private static int Average(long sum, int people, int max) =>
        people == 0 ? 0 : (int)Math.Clamp(sum * 100 / ((long)people * Math.Max(1, max)), 0, 100);
}

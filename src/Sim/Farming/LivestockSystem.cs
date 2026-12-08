using Banished2.Sim.Buildings;
using Banished2.Sim.Data;
using Banished2.Sim.World;

namespace Banished2.Sim.Farming;

/// <summary>
/// Pastures, once a day (task 8.4): animals breed until the pasture is full,
/// hens lay and sheep grow wool, and a pasture of a kind the village has gets
/// its breeding pair. Herders (see VillagerSystem) slaughter the surplus and
/// gather the products. At the turn of the year the manure of every pasture
/// with animals feeds the fields around it (task 8.5).
/// </summary>
/// <remarks>
/// Animals are counted per pasture, not simulated one by one. Breeding and
/// products accumulate deterministically (no dice): a pasture of ten cows with
/// a rate of 40 in ten thousand per animal and day gets a calf every 25 days;
/// products are kept in month-fractions (units × days per month).
/// Holds no state: it lives in <see cref="BuildingStore"/> (count, breeding,
/// products; the crop indices hold this year's and the chosen kind).
/// </remarks>
public static class LivestockSystem
{
    /// <summary>Animals a pasture of this size holds.</summary>
    public static int Capacity(AnimalDef animal, int width, int height) => Math.Max(1, width * height / animal.CellsPerAnimal);

    public static int Capacity(BuildingStore buildings, LivestockConfig config, int pasture)
    {
        (_, _, int width, int height) = buildings.RectOf(pasture);
        return Capacity(config.Animals[buildings.CropOf(pasture)], width, height);
    }

    /// <summary>
    /// How many animals the herders keep: the pasture's capacity, or none
    /// while the player has switched it to another kind (they slaughter the old herd first).
    /// </summary>
    public static int Keep(BuildingStore buildings, LivestockConfig config, int pasture) =>
        buildings.NextCropOf(pasture) != buildings.CropOf(pasture) ? 0 : Capacity(buildings, config, pasture);

    public static void UpdateDay(BuildingStore buildings, WorldGrid grid, SimConfig config, SeedBank seeds, bool startOfYear, Progress.SkillTree? tree = null)
    {
        LivestockConfig livestock = config.Livestock;
        if (livestock.Animals.Length == 0)
        {
            return;
        }

        for (int pasture = 0; pasture < buildings.Slots.HighWater; pasture++)
        {
            if (!buildings.Slots.IsAlive(pasture) || !buildings.IsComplete(pasture) || !buildings.DefOf(pasture).IsPasture)
            {
                continue;
            }

            int animals = buildings.AnimalsIn(pasture);
            int breeding = buildings.BreedingOf(pasture);
            int products = buildings.ProductsOf(pasture);
            if (animals == 0)
            {
                // Empty: take the chosen kind (or, if the village has none of it, the first kind it has),
                // and its breeding pair.
                if (!seeds.KnowsAnimal(buildings.NextCropOf(pasture)))
                {
                    for (int other = 0; other < livestock.Animals.Length; other++)
                    {
                        if (seeds.KnowsAnimal(other))
                        {
                            buildings.ChooseCrop(pasture, other);
                            break;
                        }
                    }
                }

                buildings.StartCropYear(pasture);
                int kind = buildings.CropOf(pasture);
                animals = seeds.KnowsAnimal(kind) ? livestock.BreedingStock : 0;
                breeding = 0;
            }

            AnimalDef animal = livestock.Animals[buildings.CropOf(pasture)];
            (_, _, int width, int height) = buildings.RectOf(pasture);
            if (animals > 0 && animals <= Capacity(animal, width, height) && buildings.NextCropOf(pasture) == buildings.CropOf(pasture))
            {
                breeding += animals * animal.BreedPer10000PerDay * (100 + (tree?.Of(SkillEffect.Breeding) ?? 0)) / 100;
                if (breeding >= 10000)
                {
                    breeding -= 10000;
                    animals++;
                }
            }

            if (animal.ProductIndex >= 0)
            {
                products += animals * animal.ProductPerAnimalPerMonth * (100 + (tree?.Of(SkillEffect.PastureYield) ?? 0)) / 100;
            }

            buildings.SetLivestock(pasture, animals, breeding, products);
            if (startOfYear && animals > 0)
            {
                Manure(buildings, grid, livestock, pasture);
            }
        }
    }

    /// <summary>Every field within the manure radius of the pasture gets back some fertility on all its cells.</summary>
    private static void Manure(BuildingStore buildings, WorldGrid grid, LivestockConfig livestock, int pasture)
    {
        (int px, int py, int pw, int ph) = buildings.RectOf(pasture);
        int radius = livestock.ManureRadius;
        for (int field = 0; field < buildings.Slots.HighWater; field++)
        {
            if (!buildings.Slots.IsAlive(field) || !buildings.IsComplete(field) || !buildings.DefOf(field).IsField)
            {
                continue;
            }

            // Gap between the two rectangles, cell by cell along each axis.
            (int fx, int fy, int fw, int fh) = buildings.RectOf(field);
            int gapX = Math.Max(0, Math.Max(fx - (px + pw), px - (fx + fw)));
            int gapY = Math.Max(0, Math.Max(fy - (py + ph), py - (fy + fh)));
            if ((gapX * gapX) + (gapY * gapY) > radius * radius)
            {
                continue;
            }

            for (int number = 0; number < buildings.Area(field); number++)
            {
                int cell = buildings.FieldCell(field, number);
                grid.SetFertility(cell, grid.Fertility[cell] + livestock.ManureRecovery);
            }
        }
    }
}

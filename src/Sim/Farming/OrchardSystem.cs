using Emberfold.Sim.Buildings;
using Emberfold.Sim.Climate;
using Emberfold.Sim.Data;

namespace Emberfold.Sim.Farming;

/// <summary>
/// The years of every orchard (task 8.2), once a day. Farmers plant the
/// trees (see VillagerSystem); from then on the orchard ages: no fruit for the
/// first years, a growing crop to its prime, a falling one in old age, and at
/// the end the trees die and are planted again. Within a year the fruit ripens
/// with the warmth like a field crop, and frost spoils fruit left on the trees.
/// </summary>
/// <remarks>
/// Holds no state: it lives in <see cref="BuildingStore"/> (the crop arrays
/// count trees planted and picked; the crop index is the kind of tree). Every
/// tree of an orchard shares the orchard's age, counted from the first planting.
/// </remarks>
public static class OrchardSystem
{
    /// <summary>Days in a game year (from the calendar in the data).</summary>
    public static int DaysPerYear(SimConfig config) => config.Time.DaysPerMonth * Time.SimClock.MonthsPerYear;

    /// <summary>Trees in an orchard of this size: one every SpacingX cells across, every SpacingY down.</summary>
    public static int TreeCount(OrchardConfig config, int width, int height) =>
        ((width + config.SpacingX - 1) / config.SpacingX) * ((height + config.SpacingY - 1) / config.SpacingY);

    /// <summary>Cell of the <paramref name="number"/>-th tree of an orchard.</summary>
    public static int TreeCell(BuildingStore buildings, OrchardConfig config, int orchard, int number)
    {
        (int x, int y, int width, _) = buildings.RectOf(orchard);
        int columns = (width + config.SpacingX - 1) / config.SpacingX;
        int offset = (width - 1 - ((columns - 1) * config.SpacingX)) / 2; // centred across the width
        return buildings.FieldCellAt(x + offset + (number % columns * config.SpacingX), y + (number / columns * config.SpacingY));
    }

    /// <summary>How much of a full crop trees of this age bear, in percent.</summary>
    public static int MaturityPercent(SimConfig simConfig, int ageDays)
    {
        OrchardConfig config = simConfig.Orchard;
        int years = ageDays / DaysPerYear(simConfig);
        if (years < config.YearsToFruit)
        {
            return 0;
        }

        if (years < config.YearsToFullYield)
        {
            return 100 * (years - config.YearsToFruit + 1) / (config.YearsToFullYield - config.YearsToFruit + 1);
        }

        if (years < config.OldAgeYears)
        {
            return 100;
        }

        int span = Math.Max(1, config.MaxAgeYears - config.OldAgeYears);
        return 100 - ((100 - config.OldYieldPercent) * (years - config.OldAgeYears) / span);
    }

    /// <summary>Fruit one tree gives when picked now.</summary>
    public static int TreeYield(SimConfig config, FruitTreeDef tree, int ageDays, int health, SummerKind summer)
    {
        FarmingConfig farming = config.Farming;
        int summerPercent = summer switch
        {
            SummerKind.Dry => farming.DrySummerYieldPercent,
            SummerKind.Wet => farming.WetSummerYieldPercent,
            _ => 100,
        };

        return (int)((long)tree.FruitPerTree * MaturityPercent(config, ageDays) * health * summerPercent / (100L * 100 * 100));
    }

    public static void UpdateDay(BuildingStore buildings, SimConfig config, SeedBank seeds, bool startOfYear, int temperatureC)
    {
        OrchardConfig orchard = config.Orchard;
        for (int slot = 0; slot < buildings.Slots.HighWater; slot++)
        {
            if (!buildings.Slots.IsAlive(slot) || !buildings.IsComplete(slot) || !buildings.DefOf(slot).IsOrchard || orchard.Trees.Length == 0)
            {
                continue;
            }

            int planted = buildings.CropPlanted(slot);
            if (planted == 0 && !seeds.KnowsTree(buildings.NextCropOf(slot)))
            {
                // Nothing planted and no saplings of the chosen tree: take the first tree the village has.
                for (int kind = 0; kind < orchard.Trees.Length; kind++)
                {
                    if (seeds.KnowsTree(kind))
                    {
                        buildings.ChooseCrop(slot, kind);
                        break;
                    }
                }
            }

            int age = planted > 0 ? buildings.OrchardAgeDays(slot) + 1 : 0;
            if (age >= orchard.MaxAgeYears * DaysPerYear(config))
            {
                // The trees die of old age: the farmers plant them again (the chosen kind, if changed).
                buildings.SetOrchardAge(slot, 0);
                buildings.StartCropYear(slot);
                buildings.SetCrop(slot, CropStage.Waiting, 0, 0, 0, 100);
                continue;
            }

            buildings.SetOrchardAge(slot, age);
            FruitTreeDef tree = orchard.Trees[buildings.CropOf(slot)];
            CropStage stage = buildings.CropStageOf(slot);
            int growth = buildings.CropGrowth(slot);
            int harvested = buildings.CropHarvested(slot);
            int health = buildings.CropHealth(slot);
            bool bearing = planted > 0 && MaturityPercent(config, age) > 0;
            if (startOfYear)
            {
                // A new year: last year's fruit is gone; bearing trees start a new crop.
                stage = bearing ? CropStage.Growing : CropStage.Waiting;
                growth = 0;
                harvested = 0;
                health = 100;
            }
            else if (stage == CropStage.Waiting && bearing)
            {
                stage = CropStage.Growing;
            }

            if (stage == CropStage.Growing)
            {
                growth += Math.Max(0, temperatureC - config.Farming.GrowthBaseC);
                stage = growth >= tree.DegreeDaysToRipe ? CropStage.Ripe : stage;
            }

            if (stage == CropStage.Ripe && temperatureC <= tree.FrostC)
            {
                health = Math.Max(0, health - config.Farming.RipeFrostDamage);
                stage = health == 0 ? CropStage.Done : stage;
            }

            buildings.SetCrop(slot, stage, growth, planted, harvested, health);
        }
    }
}

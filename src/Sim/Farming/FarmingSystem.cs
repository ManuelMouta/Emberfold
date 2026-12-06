using Banished2.Sim.Buildings;
using Banished2.Sim.Climate;
using Banished2.Sim.Data;
using Banished2.Sim.World;

namespace Banished2.Sim.Farming;

/// <summary>
/// The year of every crop field, once a day: sowing opens in spring, sown
/// crops gather degree-days until they are ripe, frost hurts (and can kill)
/// what stands in the field, and each new year the fields start again, fallow
/// ones restoring the soil. Farmers do the sowing and reaping
/// (see VillagerSystem); this class only moves the fields through the year.
/// </summary>
/// <remarks>Holds no state: everything lives in <see cref="BuildingStore"/>.</remarks>
public static class FarmingSystem
{
    public static void UpdateDay(BuildingStore buildings, WorldGrid grid, FarmingConfig config, int month, bool startOfYear, int temperatureC)
    {
        for (int field = 0; field < buildings.Slots.HighWater; field++)
        {
            if (!buildings.Slots.IsAlive(field) || !buildings.IsComplete(field) || !buildings.DefOf(field).IsField)
            {
                continue;
            }

            if (startOfYear)
            {
                StartYear(buildings, grid, config, field);
            }

            UpdateField(buildings, config, field, month, temperatureC);
        }
    }

    /// <summary>Yield of one cell when reaped now (before the soil pays for it).</summary>
    public static int CellYield(FarmingConfig config, CropDef crop, int fertility, int health, SummerKind summer)
    {
        int summerPercent = summer switch
        {
            SummerKind.Dry => config.DrySummerYieldPercent,
            SummerKind.Wet => config.WetSummerYieldPercent,
            _ => 100,
        };

        long units = (long)crop.YieldPerCell * fertility * health * summerPercent;
        return (int)(units / ((long)config.ReferenceFertility * 100 * 100));
    }

    public static bool InSowingSeason(FarmingConfig config, int month) =>
        month >= config.PlantFromMonth && month <= config.PlantUntilMonth;

    private static void StartYear(BuildingStore buildings, WorldGrid grid, FarmingConfig config, int field)
    {
        if (buildings.IsFallow(field))
        {
            for (int number = 0; number < buildings.Area(field); number++)
            {
                int cell = buildings.FieldCell(field, number);
                grid.SetFertility(cell, grid.Fertility[cell] + config.FallowRecovery);
            }
        }

        // What is still in the field at the turn of the year is lost (winter killed it).
        buildings.StartCropYear(field);
        buildings.SetCrop(field, buildings.IsFallow(field) ? CropStage.Done : CropStage.Waiting, 0, 0, 0, 100);
    }

    private static void UpdateField(BuildingStore buildings, FarmingConfig config, int field, int month, int temperatureC)
    {
        CropDef crop = config.Crops[buildings.CropOf(field)];
        CropStage stage = buildings.CropStageOf(field);
        int growth = buildings.CropGrowth(field);
        int planted = buildings.CropPlanted(field);
        int harvested = buildings.CropHarvested(field);
        int health = buildings.CropHealth(field);

        if (stage == CropStage.Waiting && !buildings.IsFallow(field) && InSowingSeason(config, month))
        {
            stage = CropStage.Sowing;
        }

        if (stage == CropStage.Sowing && month > config.PlantUntilMonth)
        {
            // The sowing season is over: what was sown grows, an empty field waits for next year.
            stage = planted > 0 ? CropStage.Growing : CropStage.Done;
        }

        bool standing = planted > harvested && stage is CropStage.Sowing or CropStage.Growing or CropStage.Ripe;
        if (standing)
        {
            if (stage != CropStage.Ripe)
            {
                growth += Math.Max(0, temperatureC - config.GrowthBaseC);
                if (growth >= crop.DegreeDaysToRipe && stage == CropStage.Growing)
                {
                    stage = CropStage.Ripe;
                }
            }

            if (temperatureC <= crop.FrostC)
            {
                health = Math.Max(0, health - (stage == CropStage.Ripe ? config.RipeFrostDamage : config.FrostDamage));
                if (health == 0)
                {
                    stage = CropStage.Done; // the frost killed the crop
                }
            }
        }

        buildings.SetCrop(field, stage, growth, planted, harvested, health);
    }
}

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

    /// <summary>Average fertility over the cells of a field.</summary>
    public static int AverageFertility(BuildingStore buildings, WorldGrid grid, int field)
    {
        ArgumentNullException.ThrowIfNull(buildings);
        ArgumentNullException.ThrowIfNull(grid);
        int area = buildings.Area(field);
        int sum = 0;
        for (int number = 0; number < area; number++)
        {
            sum += grid.Fertility[buildings.FieldCell(field, number)];
        }

        return sum / Math.Max(1, area);
    }

    /// <summary>
    /// The soil warning (task 18.3), once a year after the harvest and in time
    /// to change what rests next spring: how many fields should rest, and how
    /// many resting ones have recovered (the fallow order does not end by itself).
    /// </summary>
    /// <summary>
    /// In the soil warning month, the fields set to rest by themselves are left
    /// fallow when worn and sown again when rested, from the next year (task 20.3).
    /// </summary>
    public static void RestFieldsByThemselves(BuildingStore buildings, WorldGrid grid, FarmingConfig config)
    {
        ArgumentNullException.ThrowIfNull(buildings);
        ArgumentNullException.ThrowIfNull(config);
        for (int field = 0; field < buildings.Slots.HighWater; field++)
        {
            if (!buildings.Slots.IsAlive(field) || !buildings.IsComplete(field) || !buildings.IsAutoFallow(field))
            {
                continue;
            }

            int fertility = AverageFertility(buildings, grid, field);
            if (buildings.IsFallow(field) ? fertility >= config.RestedFertility : fertility < config.TiredFertility)
            {
                buildings.SetFallow(field, !buildings.IsFallow(field));
            }
        }
    }

    public static void WarnAboutSoil(BuildingStore buildings, WorldGrid grid, FarmingConfig config, long tick, EventBuffer events)
    {
        ArgumentNullException.ThrowIfNull(buildings);
        ArgumentNullException.ThrowIfNull(events);
        int tired = 0;
        int rested = 0;
        for (int field = 0; field < buildings.Slots.HighWater; field++)
        {
            if (!buildings.Slots.IsAlive(field) || !buildings.IsComplete(field) || !buildings.DefOf(field).IsField
                || buildings.IsAutoFallow(field))
            {
                continue; // fields that rest by themselves need no word
            }

            int fertility = AverageFertility(buildings, grid, field);
            if (buildings.IsFallow(field))
            {
                rested += fertility >= config.RestedFertility ? 1 : 0;
            }
            else
            {
                tired += fertility < config.TiredFertility ? 1 : 0;
            }
        }

        if (tired > 0 || rested > 0)
        {
            events.Add(new SimEvent(SimEventType.SoilWarning, tick, tired, rested));
        }
    }

    /// <summary>
    /// How many people one farmer's cells of ordinary soil feed in a typical
    /// year at a difficulty's appetite: the figure the help gives.
    /// </summary>
    public static int PeopleFedPerFarmer(SimConfig config, int cellsPerWorker, int appetitePercent)
    {
        ArgumentNullException.ThrowIfNull(config);
        FarmingConfig farming = config.Farming;
        int harvest = CellYield(farming, farming.Crops[0], farming.ReferenceFertility, 100, SummerKind.Normal) * cellsPerWorker;
        int ticksPerYear = config.Time.TicksPerDay * config.Time.DaysPerMonth * 12;
        int eatenByOne = ticksPerYear * config.Needs.MealSize / config.Needs.MealTicks * appetitePercent / 100;
        int typical = harvest * farming.TypicalHarvestPercent / 100;
        return (typical + (eatenByOne / 2)) / Math.Max(1, eatenByOne);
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

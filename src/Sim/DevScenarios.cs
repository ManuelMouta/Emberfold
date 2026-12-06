using Banished2.Sim.Buildings;
using Banished2.Sim.Data;
using Banished2.Sim.Navigation;

namespace Banished2.Sim;

/// <summary>
/// Development set-ups shared by the benchmarks (headless and rendering).
/// Not reachable from normal play: these bypass the command queue on purpose,
/// to build a stress scenario quickly at the start of a run.
/// </summary>
public static class DevScenarios
{
    /// <summary>
    /// Fills the settlement up to <paramref name="villagers"/> labourers, adds
    /// stockpiles around the start and marks every feature within
    /// <paramref name="radius"/> cells for gathering.
    /// </summary>
    /// <returns>The number of stockpiles placed.</returns>
    public static int AddCrowd(Simulation simulation, int villagers = 300, int radius = 90, int stockpiles = 12)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        int startX = simulation.StartX;
        int startY = simulation.StartY;
        int start = simulation.SettlementCell;
        NavMap nav = simulation.Navigation;

        // Stockpiles spread around the start, on clear ground, well apart.
        BuildingDef pile = simulation.Data.Building(GameData.StockpileId);
        int placed = 0;
        for (int y = startY - 70; y < startY + 70 && placed < stockpiles; y++)
        {
            for (int x = startX - 70; x < startX + 70 && placed < stockpiles; x++)
            {
                // 10 x 10 cells x 250 = 25 000 weight each: room for a year of work.
                if (simulation.Buildings.CheckPlacement(pile, x, y, 10, 10) != PlacementResult.Ok
                    || !IsClear(simulation, x, y, 10, 10)
                    || !nav.Reachable(start, simulation.Grid.Index(x, y))
                    || TooClose(simulation, x, y, 24))
                {
                    continue;
                }

                simulation.Buildings.Add(pile, x, y, 10, 10);
                placed++;
            }
        }

        int spawned = simulation.Villagers.Store.Slots.Count;
        for (int r = 1; spawned < villagers && r < 80; r++)
        {
            for (int dy = -r; dy <= r && spawned < villagers; dy++)
            {
                for (int dx = -r; dx <= r && spawned < villagers; dx += 3)
                {
                    int x = startX + dx;
                    int y = startY + dy;
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r || !simulation.Grid.InBounds(x, y))
                    {
                        continue;
                    }

                    int cell = simulation.Grid.Index(x, y);
                    if (nav.CostAt(cell) != NavMap.Blocked && nav.Reachable(start, cell))
                    {
                        simulation.Villagers.Spawn(spawned % simulation.Data.Names.FamilyNames.Length, cell, simulation.Clock.Tick);
                        spawned++;
                    }
                }
            }
        }

        simulation.Commands.Enqueue(new MarkGatherCommand(startX - radius, startY - radius, startX + radius, startY + radius));
        return placed;
    }

    /// <summary>
    /// Places one finished copy of every buildable building in a row on clear
    /// ground near the start, to look at the models. Returns the centre of the row.
    /// </summary>
    public static (int X, int Y) AddShowcase(Simulation simulation)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        int startX = simulation.StartX;
        int startY = simulation.StartY;
        int placed = 0;
        int sumX = 0;
        int sumY = 0;
        foreach (BuildingDef def in simulation.Data.Buildings)
        {
            if (!def.Buildable || def.Shape != PlacementShape.Area)
            {
                continue;
            }

            int width = def.Resizable ? Math.Clamp(5, def.MinSize, def.MaxSize) : def.Width;
            int height = def.Resizable ? Math.Clamp(5, def.MinSize, def.MaxSize) : def.Height;
            bool done = false;
            for (int r = 6; r < 80 && !done; r++)
            {
                for (int dx = -r; dx <= r && !done; dx++)
                {
                    int x = startX + dx;
                    int y = startY + r;
                    if (simulation.Buildings.CheckPlacement(def, x, y, width, height) == PlacementResult.Ok
                        && IsClear(simulation, x, y, width, height))
                    {
                        simulation.Buildings.Add(def, x, y, width, height);
                        sumX += x + (width / 2);
                        sumY += y + (height / 2);
                        placed++;
                        done = true;
                    }
                }
            }
        }

        return placed == 0 ? (startX, startY) : (sumX / placed, sumY / placed);
    }

    private static bool IsClear(Simulation simulation, int x, int y, int width, int height)
    {
        for (int cy = y; cy < y + height; cy++)
        {
            for (int cx = x; cx < x + width; cx++)
            {
                if (simulation.Grid.Feature[simulation.Grid.Index(cx, cy)] != 0)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool TooClose(Simulation simulation, int x, int y, int distance)
    {
        BuildingStore buildings = simulation.Buildings;
        for (int slot = 0; slot < buildings.Slots.HighWater; slot++)
        {
            if (buildings.Slots.IsAlive(slot))
            {
                (int bx, int by, _, _) = buildings.RectOf(slot);
                if (Math.Max(Math.Abs(bx - x), Math.Abs(by - y)) < distance)
                {
                    return true;
                }
            }
        }

        return false;
    }
}

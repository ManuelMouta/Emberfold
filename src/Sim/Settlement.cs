using Emberfold.Sim.Buildings;
using Emberfold.Sim.Data;
using Emberfold.Sim.Navigation;
using Emberfold.Sim.World;

namespace Emberfold.Sim;

/// <summary>
/// Sets up the arrival of the settlers: their cart with the starting goods,
/// the buildings the difficulty starts with, and the families: married
/// couples with the children spread over them. Deterministic: positions are
/// found by scanning outwards from the start cell in a fixed order.
/// </summary>
internal static class Settlement
{
    private const int SearchRadius = 60;

    public static void Arrive(Simulation simulation)
    {
        GameData data = simulation.Data;
        DifficultyDef difficulty = data.Difficulty(simulation.Params.DifficultyId);
        BuildingDef cartDef = data.Building(GameData.SettlersCartId);
        WorldGrid grid = simulation.Grid;

        (int cartX, int cartY) = FindSpot(simulation, cartDef);
        int cart = simulation.Buildings.Add(cartDef, cartX, cartY, cartDef.Width, cartDef.Height).Slot;

        // Sorted by resource index so the result never depends on the order of the JSON keys.
        foreach ((string resourceId, int amount) in difficulty.Resources.OrderBy(r => data.Resource(r.Key).Index))
        {
            simulation.Buildings.Deposit(cart, data.Resource(resourceId).Index, amount);
        }

        int anchor = simulation.Buildings.NearestFreeCell(cart, grid.Index(simulation.StartX, simulation.StartY));
        if (anchor < 0)
        {
            anchor = grid.Index(simulation.StartX, simulation.StartY);
        }

        // Buildings the difficulty starts with (easy: houses, a barn, a stockpile), finished, around the cart.
        foreach (string id in difficulty.Buildings)
        {
            DevScenarios.PlaceCleared(simulation, data.Building(id), cartX, cartY, anchor);
        }

        // Couples, with the children spread over the families.
        int[] cells = FindStandingCells(simulation, anchor, (difficulty.Families * 2) + difficulty.Children);
        int next = 0;
        PopulationConfig population = data.Config.Population;
        Villagers.VillagerSystem villagers = simulation.Villagers;
        long tick = simulation.Clock.Tick;
        var familyNames = new int[difficulty.Families];
        var households = new int[difficulty.Families];
        for (int family = 0; family < difficulty.Families && next + 1 < cells.Length; family++)
        {
            familyNames[family] = villagers.PickFamilyName();
            households[family] = villagers.NewFamily();
            int wife = villagers.SpawnPerson(familyNames[family], cells[next++], tick, households[family], Villagers.Sex.Female, villagers.RollAge(population.SettlerMinAge, population.SettlerMaxAge)).Slot;
            int husband = villagers.SpawnPerson(familyNames[family], cells[next++], tick, households[family], Villagers.Sex.Male, villagers.RollAge(population.SettlerMinAge, population.SettlerMaxAge)).Slot;
            villagers.Marry(wife, husband);
        }

        for (int child = 0; child < difficulty.Children && next < cells.Length && difficulty.Families > 0; child++)
        {
            int family = child % difficulty.Families;
            Villagers.Sex sex = child % 2 == 0 ? Villagers.Sex.Male : Villagers.Sex.Female;
            villagers.SpawnPerson(familyNames[family], cells[next++], tick, households[family], sex, villagers.RollAge(1, population.SettlerChildMaxAge));
        }

        villagers.Rebalance();
    }

    private static (int X, int Y) FindSpot(Simulation simulation, BuildingDef def)
    {
        int startX = simulation.StartX;
        int startY = simulation.StartY;
        for (int radius = 0; radius <= SearchRadius; radius++)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius)
                    {
                        continue;
                    }

                    int x = startX + dx;
                    int y = startY + dy;

                    // The cart arrives finished: its ground must already be clear.
                    if (simulation.Buildings.CheckPlacement(def, x, y, def.Width, def.Height, allowUnbuildable: true) == PlacementResult.Ok
                        && IsClear(simulation.Grid, x, y, def.Width, def.Height))
                    {
                        return (x, y);
                    }
                }
            }
        }

        // Nothing clear nearby (very dense forest): clear the start area.
        for (int y = startY; y < startY + def.Height; y++)
        {
            for (int x = startX; x < startX + def.Width; x++)
            {
                simulation.Grid.ClearFeature(x, y);
            }
        }

        return (startX, startY);
    }

    private static bool IsClear(WorldGrid grid, int x, int y, int width, int height)
    {
        for (int cy = y; cy < y + height; cy++)
        {
            for (int cx = x; cx < x + width; cx++)
            {
                if (grid.Feature[grid.Index(cx, cy)] != (byte)FeatureKind.None)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static int[] FindStandingCells(Simulation simulation, int anchor, int count)
    {
        WorldGrid grid = simulation.Grid;
        NavMap nav = simulation.Navigation;
        var cells = new List<int>(count);
        int anchorX = anchor % grid.Width;
        int anchorY = anchor / grid.Width;

        for (int radius = 0; radius <= SearchRadius && cells.Count < count; radius++)
        {
            for (int dy = -radius; dy <= radius && cells.Count < count; dy++)
            {
                for (int dx = -radius; dx <= radius && cells.Count < count; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius || !grid.InBounds(anchorX + dx, anchorY + dy))
                    {
                        continue;
                    }

                    int cell = grid.Index(anchorX + dx, anchorY + dy);
                    if (nav.CostAt(cell) != NavMap.Blocked && nav.Reachable(anchor, cell))
                    {
                        cells.Add(cell);
                    }
                }
            }
        }

        return [.. cells];
    }
}

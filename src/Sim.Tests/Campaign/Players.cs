using Banished2.Sim.Buildings;
using Banished2.Sim.Data;
using Banished2.Sim.World;

namespace Banished2.Sim.Tests.Campaign;

/// <summary>
/// A player for the campaign: the reference bot, optionally with a habit laid on
/// top of it (section B: weak players and extreme strategies). Habits only use
/// commands, like the interface.
/// </summary>
/// <remarks>
/// The reference bot's opening waits for the first houses and the first barn to
/// be finished before it goes on, so a habit never removes those before the
/// stage that depends on them has passed.
/// </remarks>
internal sealed class Player
{
    private const int TicksPerYear = 36_000;
    private readonly ReferenceBot _bot;
    private readonly string _strategy;
    private bool _pastOpening;
    private bool _scripted;

    public Player(BotSkill skill, string strategy)
    {
        _bot = new ReferenceBot(skill);
        _strategy = strategy;
    }

    public static readonly string[] Strategies =
    [
        "ref", "nothing", "openonly", "fieldsonly", "nofirewood", "nonewhouses", "nohouses",
        "nohealth", "nobarn", "nofields", "morefields", "moregatherers", "housesrush", "nomadsall",
        "nomadsnone", "nowells", "fallow", "smith", "farms", "competent",
    ];

    public void Update(Simulation simulation)
    {
        long tick = simulation.Clock.Tick;
        switch (_strategy)
        {
            case "nothing":
                return;

            case "openonly":
                if (tick < TicksPerYear)
                {
                    _bot.Update(simulation);
                }

                return;

            case "nohouses":
                NoHouses(simulation);
                return;
        }

        _bot.Update(simulation);
        if (tick % 50 != 7)
        {
            return;
        }

        BuildingStore buildings = simulation.Buildings;
        _pastOpening = _pastOpening || Has(simulation, "crop_field") || Has(simulation, "hunting_cabin") || tick > TicksPerYear;

        switch (_strategy)
        {
            case "fieldsonly":
                // Every other food source closed once a field exists; twice the fields.
                Ban(simulation, "hunting_cabin", "fishing_dock", "orchard", "pasture");
                if (Has(simulation, "crop_field"))
                {
                    SetStaff(simulation, "gatherers_hut", 0);
                    KeepFields(simulation, 1 + (simulation.Villagers.Store.Slots.Count / 5));
                }

                break;

            case "fallow":
                RestTiredFields(simulation, 10);
                break;

            case "smith":
                KeepTools(simulation);
                break;

            case "farms":
                // A field for every six villagers, not every ten.
                if (Has(simulation, "storage_barn") && tick > TicksPerYear / 2)
                {
                    KeepFields(simulation, 1 + (simulation.Villagers.Store.Slots.Count / 6));
                }

                break;

            case "competent":
                // What the help screen and the field panel ask for: tools, resting soil and food for everyone.
                KeepTools(simulation);
                if (Has(simulation, "storage_barn") && tick > TicksPerYear / 2)
                {
                    RestTiredFields(simulation, 7);
                }

                break;

            case "nofirewood":
                SetStaff(simulation, "wood_cutter", 0);
                break;

            case "nonewhouses":
                if (tick > TicksPerYear)
                {
                    BanSites(simulation, "wooden_house", "stone_house", "boarding_house");
                }

                break;

            case "nohealth":
                Ban(simulation, "hospital", "herbalist");
                break;

            case "nobarn":
                // Only after the first year: until then the bot waits for a finished barn before it goes on.
                if (tick > TicksPerYear)
                {
                    Ban(simulation, "storage_barn");
                }

                break;

            case "nofields":
                Ban(simulation, "crop_field");
                break;

            case "morefields":
                if (tick > TicksPerYear / 2 && Has(simulation, "storage_barn"))
                {
                    KeepFields(simulation, 2 + (simulation.Villagers.Store.Slots.Count / 5));
                }

                break;

            case "moregatherers":
                if (Has(simulation, "gatherers_hut") && tick % 1500 == 7)
                {
                    int huts = 1 + (simulation.Villagers.Store.Slots.Count / 15);
                    if (CountOf(simulation, "gatherers_hut") < huts)
                    {
                        PlaceNear(simulation, "gatherers_hut", 12, 60);
                    }

                    SetStaff(simulation, "gatherers_hut", 4);
                }

                break;

            case "housesrush":
                // Three houses always standing empty: families form as fast as they can.
                if (_pastOpening && tick % 500 == 7 && EmptyHouses(simulation) < 3)
                {
                    PlaceNear(simulation, "wooden_house", 4, 40);
                }

                break;

            case "nomadsall":
                if (simulation.Nomads.Waiting > 0)
                {
                    simulation.Commands.Enqueue(new Villagers.AcceptNomadsCommand());
                }

                break;

            case "nomadsnone":
                if (simulation.Nomads.Waiting > 0)
                {
                    simulation.Commands.Enqueue(new Villagers.RefuseNomadsCommand());
                }

                break;

            case "nowells":
                Ban(simulation, "well");
                break;
        }
    }

    /// <summary>Never builds a home: stockpile, wood cutter, gatherers, barn and fields only.</summary>
    private void NoHouses(Simulation simulation)
    {
        long tick = simulation.Clock.Tick;
        if (tick % 100 == 0 && tick > 0)
        {
            int center = simulation.SettlementCell;
            int x = center % simulation.Grid.Width;
            int y = center / simulation.Grid.Width;
            if (simulation.Buildings.TotalStock(simulation.Data.Resource("log").Index) < 60)
            {
                simulation.Commands.Enqueue(new MarkGatherCommand(x - 25, y - 25, x + 25, y + 25, GatherFilter.Trees | GatherFilter.Stone));
            }
        }

        if (_scripted || tick < 1)
        {
            return;
        }

        _scripted = true;
        int cell = simulation.SettlementCell;
        int cx = cell % simulation.Grid.Width;
        int cy = cell / simulation.Grid.Width;
        simulation.Commands.Enqueue(new MarkGatherCommand(cx - 20, cy - 20, cx + 20, cy + 20));
        var taken = new List<(int X, int Y, int W, int H)>();
        PlaceNear(simulation, "wood_cutter", 4, 30, taken);
        PlaceNear(simulation, "gatherers_hut", 10, 50, taken);
        PlaceNear(simulation, "storage_barn", 4, 30, taken);
        PlaceNear(simulation, "crop_field", 6, 30, taken);
    }

    private static bool Has(Simulation simulation, string id)
    {
        BuildingStore buildings = simulation.Buildings;
        for (int b = 0; b < buildings.Slots.HighWater; b++)
        {
            if (buildings.Slots.IsAlive(b) && buildings.IsComplete(b) && buildings.DefOf(b).Id == id)
            {
                return true;
            }
        }

        return false;
    }

    private static int CountOf(Simulation simulation, string id)
    {
        BuildingStore buildings = simulation.Buildings;
        int count = 0;
        for (int b = 0; b < buildings.Slots.HighWater; b++)
        {
            count += buildings.Slots.IsAlive(b) && buildings.DefOf(b).Id == id ? 1 : 0;
        }

        return count;
    }

    private static int EmptyHouses(Simulation simulation)
    {
        BuildingStore buildings = simulation.Buildings;
        int count = 0;
        for (int b = 0; b < buildings.Slots.HighWater; b++)
        {
            count += buildings.Slots.IsAlive(b) && buildings.DefOf(b).IsHouse
                && (!buildings.IsComplete(b) || simulation.Villagers.ResidentsOf(b) == 0) ? 1 : 0;
        }

        return count;
    }

    private static void Ban(Simulation simulation, params string[] ids)
    {
        BuildingStore buildings = simulation.Buildings;
        for (int b = 0; b < buildings.Slots.HighWater; b++)
        {
            if (buildings.Slots.IsAlive(b) && Array.IndexOf(ids, buildings.DefOf(b).Id) >= 0)
            {
                simulation.Commands.Enqueue(new DemolishCommand(b, buildings.Slots.IdOf(b).Generation));
            }
        }
    }

    private static void BanSites(Simulation simulation, params string[] ids)
    {
        BuildingStore buildings = simulation.Buildings;
        for (int b = 0; b < buildings.Slots.HighWater; b++)
        {
            if (buildings.Slots.IsAlive(b) && !buildings.IsComplete(b) && Array.IndexOf(ids, buildings.DefOf(b).Id) >= 0)
            {
                simulation.Commands.Enqueue(new DemolishCommand(b, buildings.Slots.IdOf(b).Generation));
            }
        }
    }

    private static void SetStaff(Simulation simulation, string id, int staff)
    {
        BuildingStore buildings = simulation.Buildings;
        for (int b = 0; b < buildings.Slots.HighWater; b++)
        {
            if (buildings.Slots.IsAlive(b) && buildings.IsComplete(b) && buildings.DefOf(b).Id == id
                && buildings.WorkerLimit(b) != Math.Min(staff, buildings.MaxWorkers(b)))
            {
                simulation.Commands.Enqueue(new SetWorkersCommand(b, buildings.Slots.IdOf(b).Generation, staff));
            }
        }
    }

    /// <summary>A blacksmith as soon as there is iron for one, with the ore around the village marked.</summary>
    private static void KeepTools(Simulation simulation)
    {
        long tick = simulation.Clock.Tick;
        if (tick % 6000 == 1007 && simulation.Buildings.TotalStock(simulation.Data.Resource("iron").Index) < 40)
        {
            int center = simulation.SettlementCell;
            int x = center % simulation.Grid.Width;
            int y = center / simulation.Grid.Width;
            int radius = tick < TicksPerYear * 3 ? 60 : 100;
            simulation.Commands.Enqueue(new MarkGatherCommand(x - radius, y - radius, x + radius, y + radius, GatherFilter.Iron));
        }

        if (tick % 1500 == 7 && Has(simulation, "wood_cutter") && CountOf(simulation, "blacksmith") == 0
            && simulation.Buildings.TotalStock(simulation.Data.Resource("iron").Index) >= simulation.Data.Building("blacksmith").Cost.Items.GetValueOrDefault("iron"))
        {
            PlaceNear(simulation, "blacksmith", 5, 40);
        }
    }

    /// <summary>
    /// A player who watches the soil: a field below the fertility of ordinary grass is left
    /// to rest (the order holds until it has recovered), and one more field is kept for it.
    /// </summary>
    private static void RestTiredFields(Simulation simulation, int peoplePerField)
    {
        BuildingStore buildings = simulation.Buildings;
        int fields = 0;
        int resting = 0;
        for (int b = 0; b < buildings.Slots.HighWater; b++)
        {
            if (!buildings.Slots.IsAlive(b) || !buildings.IsComplete(b) || !buildings.DefOf(b).IsField)
            {
                continue;
            }

            (int x, int y, int width, int height) = buildings.RectOf(b);
            int fertility = 0;
            for (int fy = y; fy < y + height; fy++)
            {
                for (int fx = x; fx < x + width; fx++)
                {
                    fertility += simulation.Grid.Fertility[simulation.Grid.Index(fx, fy)];
                }
            }

            fertility /= width * height;
            bool fallow = buildings.IsFallow(b) ? fertility < 50 : fertility < 35;
            fields++;
            resting += fallow ? 1 : 0;
            if (fallow != buildings.IsFallow(b))
            {
                simulation.Commands.Enqueue(new SetFallowCommand(b, buildings.Slots.IdOf(b).Generation, fallow));
            }
        }

        // As many working fields as the bot's rule asks for, over and above the resting ones.
        if (fields > 0 && simulation.Clock.Tick % 1500 == 7 && fields - resting < 1 + (simulation.Villagers.Store.Slots.Count / peoplePerField))
        {
            PlaceNear(simulation, "crop_field", 6, 45);
        }
    }

    private static void KeepFields(Simulation simulation, int wanted)
    {
        if (simulation.Clock.Tick % 1500 == 7 && CountOf(simulation, "crop_field") < wanted)
        {
            PlaceNear(simulation, "crop_field", 6, 45);
        }
    }

    /// <summary>The first free reachable spot on rings around the village.</summary>
    internal static bool PlaceNear(Simulation simulation, string id, int minRadius, int maxRadius, List<(int X, int Y, int W, int H)>? taken = null)
    {
        BuildingDef def = simulation.Data.Building(id);
        int width = def.Id == "crop_field" ? 8 : def.Width;
        int height = def.Id == "crop_field" ? 7 : def.Height;
        WorldGrid grid = simulation.Grid;
        int center = simulation.SettlementCell;
        int cx = center % grid.Width;
        int cy = center / grid.Width;
        for (int r = minRadius; r <= maxRadius; r++)
        {
            for (int dy = -r; dy <= r; dy += 2)
            {
                for (int dx = -r; dx <= r; dx += 2)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) < r - 1)
                    {
                        continue;
                    }

                    int x = cx + dx;
                    int y = cy + dy;
                    if (simulation.Buildings.CheckPlacement(def, x, y, width, height) != PlacementResult.Ok
                        || !grid.InBounds(x - 1, y - 1)
                        || !simulation.Navigation.Reachable(center, grid.Index(x - 1, y - 1))
                        || (taken is not null && taken.Exists(t => x < t.X + t.W + 1 && t.X < x + width + 1 && y < t.Y + t.H + 1 && t.Y < y + height + 1)))
                    {
                        continue;
                    }

                    taken?.Add((x, y, width, height));
                    simulation.Commands.Enqueue(new PlaceBuildingCommand(id, x, y, width, height));
                    return true;
                }
            }
        }

        return false;
    }
}

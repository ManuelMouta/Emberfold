using Banished2.Sim.Buildings;
using Banished2.Sim.Data;
using Banished2.Sim.Trade;
using Banished2.Sim.Villagers;
using Banished2.Sim.World;

namespace Banished2.Sim.Tests;

/// <summary>Tasks 11.2 and 11.3: the trading post, merchants, barter, seeds, livestock and orders.</summary>
public class TradeTests
{
    private static int Resource(Simulation simulation, string id) => simulation.Data.Resource(id).Index;

    private static int Merchant(Simulation simulation, string id) => Array.FindIndex(simulation.Data.Config.Trade.Merchants, m => m.Id == id);

    /// <summary>A flat map with a big river along its east side (joined to the edge) and a small pond.</summary>
    private static Simulation RiverMap()
    {
        Simulation simulation = Scenario.Flat();
        WorldGrid grid = simulation.Grid;
        for (int y = 0; y < grid.Height; y++)
        {
            for (int x = 38; x < grid.Width; x++)
            {
                grid.Terrain[grid.Index(x, y)] = (byte)TerrainType.Water;
            }
        }

        for (int y = 44; y < 60; y++)
        {
            for (int x = 10; x < 14; x++)
            {
                grid.Terrain[grid.Index(x, y)] = (byte)TerrainType.Water;
            }
        }

        simulation.Navigation.InvalidateRegions();
        return simulation;
    }

    private static int Post(Simulation simulation)
    {
        BuildingDef def = simulation.Data.Building("trading_post");
        Assert.Equal(PlacementResult.Ok, simulation.Buildings.CheckPlacement(def, 32, 20, def.Width, def.Height));
        return simulation.Buildings.Add(def, 32, 20, def.Width, def.Height).Slot;
    }

    private static int Generation(Simulation simulation, int slot) => simulation.Buildings.Slots.IdOf(slot).Generation;

    private static int LineOf(Simulation simulation, int post, OfferKind kind, int index = -1)
    {
        for (int line = 0; line < TradeSystem.MaxOffers; line++)
        {
            if (simulation.Trade.OfferKindOf(post, line) == kind && (index < 0 || simulation.Trade.OfferIndex(post, line) == index)
                && simulation.Trade.OfferAmount(post, line) > 0)
            {
                return line;
            }
        }

        return -1;
    }

    [Fact]
    public void APostOnlyStandsOnABigRiver()
    {
        Simulation simulation = RiverMap();
        Assert.True(simulation.Data.Config.Trade.BigRiverCells <= 26 * simulation.Grid.Height, "the test river is big enough");
        BuildingDef def = simulation.Data.Building("trading_post");
        Assert.Equal(PlacementResult.Ok, simulation.Buildings.CheckPlacement(def, 32, 20, def.Width, def.Height));
        Assert.Equal(PlacementResult.NeedsBigRiver, simulation.Buildings.CheckPlacement(def, 14, 48, def.Width, def.Height)); // by the pond
        Assert.Equal(PlacementResult.NeedsShore, simulation.Buildings.CheckPlacement(def, 20, 20, def.Width, def.Height));
        Assert.False(def.IsStorage, "a post is not storage: nobody takes from it or delivers to it");
    }

    [Fact]
    public void NarrowTributariesAndTheLakesBehindThemBringNoBoats()
    {
        Simulation simulation = RiverMap();
        WorldGrid grid = simulation.Grid;
        for (int y = 29; y < 32; y++)
        {
            for (int x = 12; x < 38; x++)
            {
                grid.Terrain[grid.Index(x, y)] = (byte)TerrainType.Water; // a tributary, three cells wide, into the river
            }
        }

        for (int y = 20; y < 32; y++)
        {
            for (int x = 2; x < 12; x++)
            {
                grid.Terrain[grid.Index(x, y)] = (byte)TerrainType.Water; // a wide lake at its head
            }
        }

        simulation.Navigation.InvalidateRegions();
        BuildingDef def = simulation.Data.Building("trading_post");
        Assert.Equal(PlacementResult.NeedsBigRiver, simulation.Buildings.CheckPlacement(def, 18, 32, def.Width, def.Height)); // by the tributary
        Assert.Equal(PlacementResult.NeedsBigRiver, simulation.Buildings.CheckPlacement(def, 3, 14, def.Width, def.Height)); // by the lake
        Assert.Equal(PlacementResult.Ok, simulation.Buildings.CheckPlacement(def, 32, 10, def.Width, def.Height)); // the river itself
    }

    [Fact]
    public void TradersFillThePostUpToTheTarget()
    {
        Simulation simulation = RiverMap();
        int post = Post(simulation);
        BuildingDef barnDef = simulation.Data.Building("storage_barn");
        int pile = Scenario.Stockpile(simulation, 10, 10);
        int firewood = Resource(simulation, "firewood");
        simulation.Buildings.Deposit(pile, firewood, 400);
        Scenario.Villager(simulation, 20, 20);
        Scenario.NoBuilders(simulation);
        simulation.Commands.Enqueue(new SetWorkersCommand(post, Generation(simulation, post), 1));
        simulation.Commands.Enqueue(new SetTradeTargetCommand(post, Generation(simulation, post), firewood, 150));
        simulation.Run(40 * simulation.Data.Config.Time.TicksPerDay);

        Assert.Equal(150, simulation.Trade.TargetOf(post, firewood));
        Assert.Equal(150, simulation.Buildings.AmountOf(post, firewood));
        Assert.Equal(250, simulation.Buildings.AmountOf(pile, firewood));

        // Lowering the target sends the extra back to storage.
        simulation.Commands.Enqueue(new SetTradeTargetCommand(post, Generation(simulation, post), firewood, 50));
        simulation.Run(30 * simulation.Data.Config.Time.TicksPerDay);
        Assert.Equal(50, simulation.Buildings.AmountOf(post, firewood));
        _ = barnDef;
    }

    [Fact]
    public void AMerchantCallsStaysASeasonAndLeaves()
    {
        Simulation simulation = RiverMap();
        int post = Post(simulation);
        TradeConfig trade = simulation.Data.Config.Trade;
        int day = simulation.Data.Config.Time.TicksPerDay;
        var arrived = new List<int>();
        var left = new List<int>();
        for (int i = 0; i < (trade.FirstVisitDays + trade.StayDays + 5) * day; i++)
        {
            simulation.Tick();
            foreach (SimEvent e in simulation.Events.Pending)
            {
                if (e.Type == SimEventType.MerchantArrived)
                {
                    arrived.Add(i);
                }
                else if (e.Type == SimEventType.MerchantLeft)
                {
                    left.Add(i);
                }
            }

            simulation.Events.Clear();
            if (arrived.Count == 1 && left.Count == 0 && i == arrived[0] + day)
            {
                Assert.True(simulation.Trade.MerchantAt(post) >= 0);
                Assert.True(LineOf(simulation, post, OfferKind.Goods) >= 0 || LineOf(simulation, post, OfferKind.Seeds) >= 0
                    || LineOf(simulation, post, OfferKind.Animals) >= 0, "the merchant offers something");
            }
        }

        Assert.Single(arrived);
        Assert.InRange(arrived[0], (trade.FirstVisitDays - 1) * day, (trade.FirstVisitDays + 1) * day);
        Assert.Single(left);
        Assert.InRange(left[0] - arrived[0], (trade.StayDays - 1) * day, (trade.StayDays + 1) * day);
        Assert.Equal(-1, simulation.Trade.MerchantAt(post));
        Assert.True(simulation.Trade.NextVisit(post) >= simulation.Clock.Tick + ((trade.VisitEveryDaysMin - 6) * day));
    }

    [Fact]
    public void ATradeOnlyGoesThroughWhenTheValueIsCovered()
    {
        Simulation simulation = RiverMap();
        int post = Post(simulation);
        int coat = Resource(simulation, "hide_coat");
        simulation.Buildings.Deposit(post, coat, 20); // worth 20 x 15 = 300
        simulation.Trade.Moor(post, Merchant(simulation, "general"), simulation.Clock.Tick, simulation.Data.Config.Time.TicksPerDay, simulation.Seeds, simulation.Events);
        int line = -1;
        for (int l = 0; l < TradeSystem.MaxOffers && line < 0; l++)
        {
            line = simulation.Trade.OfferKindOf(post, l) == OfferKind.Goods && simulation.Trade.OfferIndex(post, l) != coat ? l : -1;
        }

        Assert.True(line >= 0);
        int bought = simulation.Trade.OfferIndex(post, line);
        int value = simulation.Data.Resources[bought].TradeValue;
        int offered = simulation.Trade.OfferAmount(post, line);
        int affordable = Math.Min(offered, 300 / value);
        int generation = Generation(simulation, post);

        // More than the coats are worth: refused, nothing changes.
        if ((300 / value) + 1 <= offered)
        {
            Assert.Equal(TradeCommands.Refusal.TooLittle, TradeCommands.Check(simulation, post, generation, [coat], [20], [line], [(300 / value) + 1]));
            simulation.Commands.Enqueue(new TradeCommand(post, generation, [coat], [20], [line], [(300 / value) + 1]));
            simulation.Tick();
            Assert.Equal(20, simulation.Buildings.AmountOf(post, coat));
            Assert.Equal(offered, simulation.Trade.OfferAmount(post, line));
        }

        // Covered: the coats go, the goods come into the post, the offer shrinks.
        simulation.Commands.Enqueue(new TradeCommand(post, generation, [coat], [20], [line], [affordable]));
        simulation.Tick();
        Assert.Equal(0, simulation.Buildings.AmountOf(post, coat));
        Assert.Equal(affordable, simulation.Buildings.AmountOf(post, bought));
        Assert.Equal(offered - affordable, simulation.Trade.OfferAmount(post, line));
        Assert.Equal(20L * simulation.Data.Resources[coat].TradeValue, simulation.Achievements.ValueTraded); // task 14.3: counted for the achievements

        // A seed merchant takes no food.
        simulation.Trade.Dismiss(post, simulation.Clock.Tick, simulation.Events);
        simulation.Trade.Moor(post, Merchant(simulation, "seeds"), simulation.Clock.Tick, simulation.Data.Config.Time.TicksPerDay, simulation.Seeds, simulation.Events);
        Assert.False(simulation.Trade.Buys(post, Resource(simulation, "wheat")));
        Assert.True(simulation.Trade.Buys(post, Resource(simulation, "firewood")));
    }

    [Fact]
    public void BuyingSeedsTeachesTheCropAndAnimalsGoToAPasture()
    {
        Simulation simulation = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new MapGenParams(3, 128, 128), "fair", "hard"));
        BuildingDef def = simulation.Data.Building("trading_post");
        int post = simulation.Buildings.Add(def, 4, 4, def.Width, def.Height).Slot; // placement is not the point here
        int iron = Resource(simulation, "steel_tool"); // the payment: worth 10 each
        simulation.Buildings.Deposit(post, iron, 1500);
        Assert.Equal(1500, simulation.Buildings.AmountOf(post, iron));
        int day = simulation.Data.Config.Time.TicksPerDay;

        simulation.Trade.Moor(post, Merchant(simulation, "seeds"), simulation.Clock.Tick, day, simulation.Seeds, simulation.Events);
        int line = LineOf(simulation, post, OfferKind.Seeds);
        Assert.True(line >= 0, "a hard village lacks seeds the merchant sells");
        int crop = simulation.Trade.OfferIndex(post, line);
        Assert.False(simulation.Seeds.Knows(crop));
        simulation.Commands.Enqueue(new TradeCommand(post, Generation(simulation, post), [iron], [250], [line], [1]));
        simulation.Tick();
        Assert.True(simulation.Seeds.Knows(crop));

        // Livestock: refused without a pasture, then put in one.
        simulation.Trade.Dismiss(post, simulation.Clock.Tick, simulation.Events);
        simulation.Trade.Moor(post, Merchant(simulation, "livestock"), simulation.Clock.Tick, day, simulation.Seeds, simulation.Events);
        line = LineOf(simulation, post, OfferKind.Animals);
        int animal = simulation.Trade.OfferIndex(post, line);
        Assert.Equal(TradeCommands.Refusal.NoPasture, TradeCommands.Check(simulation, post, Generation(simulation, post), [iron], [200], [line], [2]));
        BuildingDef pastureDef = simulation.Data.Building("pasture");
        int pasture = simulation.Buildings.Add(pastureDef, 30, 30, 10, 10).Slot;
        Assert.Null(TradeCommands.Check(simulation, post, Generation(simulation, post), [iron], [200], [line], [2]));
        simulation.Commands.Enqueue(new TradeCommand(post, Generation(simulation, post), [iron], [200], [line], [2]));
        simulation.Tick();
        Assert.True(simulation.Seeds.KnowsAnimal(animal));
        Assert.Equal(animal, simulation.Buildings.CropOf(pasture));
        Assert.True(simulation.Buildings.AnimalsIn(pasture) >= 2);
    }

    [Fact]
    public void AnOrderComesWithTheNextVisitAndCostsMore()
    {
        Simulation simulation = RiverMap();
        int post = Post(simulation);
        int coat = Resource(simulation, "warm_coat");
        int day = simulation.Data.Config.Time.TicksPerDay;
        simulation.Commands.Enqueue(new PlaceOrderCommand(post, Generation(simulation, post), OfferKind.Goods, coat, 10));
        simulation.Tick();
        Assert.Equal((OfferKind.Goods, coat, 10), simulation.Trade.OrderAt(post));

        simulation.Trade.Moor(post, Merchant(simulation, "food"), simulation.Clock.Tick, day, simulation.Seeds, simulation.Events);
        int line = LineOf(simulation, post, OfferKind.Goods, coat);
        Assert.True(line >= 0, "the food merchant brings the coats ordered");
        Assert.True(simulation.Trade.OfferIsOrder(post, line));
        Assert.Equal(10, simulation.Trade.OfferAmount(post, line));
        int value = simulation.Data.Resources[coat].TradeValue;
        Assert.Equal(value * 125 / 100, simulation.Trade.UnitValue(OfferKind.Goods, coat, ordered: true));
        Assert.Equal(OfferKind.None, simulation.Trade.OrderAt(post).Kind); // delivered: the order is spent
    }

    [Fact]
    public void TradeCommandsReplayExactly()
    {
        Simulation original = RiverMap();
        int post = Post(original);
        int firewood = Resource(original, "firewood");
        original.Buildings.Deposit(post, firewood, 100);
        Scenario.Villager(original, 20, 20);
        Scenario.NoBuilders(original);
        int generation = Generation(original, post);
        original.Commands.Enqueue(new SetTradeTargetCommand(post, generation, firewood, 60));
        original.Commands.Enqueue(new PlaceOrderCommand(post, generation, OfferKind.Goods, Resource(original, "herbs"), 20));
        original.Run((original.Data.Config.Trade.FirstVisitDays + 2) * original.Data.Config.Time.TicksPerDay);
        Assert.True(original.Trade.MerchantAt(post) >= 0);
        int line = LineOf(original, post, OfferKind.Goods);
        original.Commands.Enqueue(new TradeCommand(post, generation, [firewood], [original.Buildings.AmountOf(post, firewood)], [line], [1]));
        original.Commands.Enqueue(new DismissMerchantCommand(post, generation));
        original.Run(10);
        Assert.Equal(-1, original.Trade.MerchantAt(post));

        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
        Assert.Contains(loaded.Commands.Log, logged => logged.Command is TradeCommand);
        Assert.Contains(loaded.Commands.Log, logged => logged.Command is DismissMerchantCommand);
        _ = typeof(VillagerStore);
    }
}

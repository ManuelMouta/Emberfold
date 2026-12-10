using Emberfold.Sim.Trade;

namespace Emberfold.Sim.Tests;

/// <summary>
/// The state added in Phase 11 (vendors and a stocked market, a trading post
/// with targets, a merchant's offer and an order) saved and loaded with real
/// values, and the game replayed from its saved log.
/// </summary>
public class Phase11DeterminismTests
{
    [Fact]
    public void AVillageThatTradesSavesLoadsAndReplaysExactly()
    {
        // A seed whose village has a stocked market and a trading post by year 4 (re-picked in tasks 15.2, 15.3, 18.4 and 19.2, doc 05, D37, D45, D48).
        Simulation original = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new World.MapGenParams(14, 256, 256), "fair", "easy"));
        var bot = new ReferenceBot();
        // Four years: long enough for a market with vendors on the maps with lakes and tributaries (task 14.1).
        for (int i = 0; i < original.Clock.TicksPerYear * 4; i++)
        {
            bot.Update(original);
            original.Tick();
            original.Events.Clear();
        }

        int market = -1;
        int post = -1;
        for (int b = 0; b < original.Buildings.Slots.HighWater; b++)
        {
            if (original.Buildings.Slots.IsAlive(b) && original.Buildings.IsComplete(b))
            {
                market = original.Buildings.DefOf(b).IsMarket ? b : market;
                post = original.Buildings.DefOf(b).IsTradingPost ? b : post;
            }
        }

        Assert.True(market >= 0 && original.Buildings.StoredWeight(market) > 0, "a stocked market");
        Assert.True(post >= 0, "a trading post");
        Assert.Contains(original.Commands.Log, logged => logged.Command is SetTradeTargetCommand);
        Assert.True(original.Villagers.Store.CountWith(Villagers.Profession.Vendor) > 0);

        // The saved log replays to the same game.
        Simulation replayed = Simulation.Replay(TestWorld.Data, original.Params, original.Commands.Log, original.Clock.Tick);
        Assert.Equal(original.ComputeStateHash(), replayed.ComputeStateHash());

        // A merchant moored with an offer, and an order for the next visit, before saving.
        DevScenarios.MoorMerchant(original, post, "seeds");
        original.Commands.Enqueue(new PlaceOrderCommand(post, original.Buildings.Slots.IdOf(post).Generation, OfferKind.Goods, original.Data.Resource("ale").Index, 30));
        original.Tick();
        Assert.True(original.Trade.MerchantAt(post) >= 0);

        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
        Assert.Equal(original.Trade.OrderAt(post), loaded.Trade.OrderAt(post));

        original.Run(original.Clock.TicksPerYear / 2);
        loaded.Run(loaded.Clock.TicksPerYear / 2);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
    }
}

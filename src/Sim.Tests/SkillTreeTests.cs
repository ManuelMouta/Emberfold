using Emberfold.Sim.Buildings;
using Emberfold.Sim.Data;
using Emberfold.Sim.Progress;

namespace Emberfold.Sim.Tests;

/// <summary>Task 21.8: the village's skill tree: tokens from growth, the rules for taking nodes, and their bonuses.</summary>
public class SkillTreeTests
{
    private static Simulation Game(ulong seed = 81, string difficulty = "medium") =>
        Simulation.CreateNew(TestWorld.Data, TestWorld.Params(seed) with { DifficultyId = difficulty });

    private static int Node(Simulation simulation, string id) =>
        Array.FindIndex(simulation.Data.Config.SkillTree.Nodes, n => n.Id == id);

    /// <summary>As if the village had grown enough for this many tokens.</summary>
    private static void Tokens(Simulation simulation, int tokens)
    {
        int start = simulation.SkillTree.PeopleForNextToken - simulation.SkillTree.PeoplePerToken;
        simulation.SkillTree.UpdateDay(start + (tokens * simulation.SkillTree.PeoplePerToken), 1, null);
        Assert.Equal(tokens, simulation.SkillTree.TokensEarned);
    }

    private static void Buy(Simulation simulation, params string[] ids)
    {
        foreach (string id in ids)
        {
            simulation.Commands.Enqueue(new BuySkillCommand(Node(simulation, id)));
        }

        simulation.ApplyCommands();
    }

    private static bool Owns(Simulation simulation, string id) => simulation.SkillTree.IsOwned(Node(simulation, id));

    [Fact]
    public void EveryPathFromARootToTheLastLevelCostsTwelve()
    {
        SkillNodeDef[] nodes = TestWorld.Data.Config.SkillTree.Nodes;
        int leaves = 0;
        for (int i = 0; i < nodes.Length; i++)
        {
            if (nodes[i].Level != 6)
            {
                continue;
            }

            leaves++;
            int cost = 0;
            for (int n = i; n >= 0; n = nodes[n].ParentIndex)
            {
                cost += nodes[n].Cost;
            }

            Assert.Equal(12, cost);
        }

        Assert.Equal(8, leaves);
        Assert.Equal(2, nodes.Count(n => n.ParentIndex < 0));
        Assert.Equal(nodes.Length, nodes.Select(n => n.Effect).Distinct().Count());
    }

    [Fact]
    public void GrowthEarnsATokenForEveryEightPeopleAndLosingThemKeepsIt()
    {
        Simulation simulation = Game(); // Medium: 5 families and 5 children
        SkillTree tree = simulation.SkillTree;
        Assert.Equal(0, tree.TokensEarned);
        Assert.Equal(23, tree.PeopleForNextToken);

        tree.UpdateDay(22, 1, simulation.Events);
        Assert.Equal(0, tree.TokensEarned);
        tree.UpdateDay(31, 2, simulation.Events);
        Assert.Equal(2, tree.TokensEarned);
        Assert.Contains(simulation.Events.Pending.ToArray(), e => e.Type == SimEventType.SkillTokenEarned && e.A == 2);

        tree.UpdateDay(10, 3, simulation.Events);
        Assert.Equal(2, tree.TokensEarned);
    }

    [Fact]
    public void OnlyOneRootCanEverBeTaken()
    {
        Simulation simulation = Game();
        Tokens(simulation, 20);

        Buy(simulation, "a1", "b1", "b2p");

        Assert.True(Owns(simulation, "a1"));
        Assert.False(Owns(simulation, "b1"));
        Assert.False(Owns(simulation, "b2p"));
        Assert.Equal(SkillBuyResult.OtherBranch, simulation.SkillTree.CanBuy(Node(simulation, "b1")));
        Assert.Equal(SkillBuyResult.OtherBranch, simulation.SkillTree.CanBuy(Node(simulation, "b2c")));
    }

    [Fact]
    public void ANodeNeedsItsParentAndTheTokens()
    {
        Simulation simulation = Game();
        Tokens(simulation, 3);

        Assert.Equal(SkillBuyResult.NeedsParent, simulation.SkillTree.CanBuy(Node(simulation, "a2l")));
        Buy(simulation, "a1", "a2l");
        Assert.Equal(1, simulation.SkillTree.TokensFree);
        Assert.Equal(SkillBuyResult.NotEnoughTokens, simulation.SkillTree.CanBuy(Node(simulation, "a3l"))); // costs 2
    }

    [Fact]
    public void ASecondPathOpensOnlyAfterOneIsComplete()
    {
        Simulation simulation = Game();
        Tokens(simulation, 20);

        Buy(simulation, "a1", "a2l");
        Assert.Equal(SkillBuyResult.FinishAPathFirst, simulation.SkillTree.CanBuy(Node(simulation, "a2f")));
        Buy(simulation, "a3l", "a4g");
        Assert.Equal(SkillBuyResult.FinishAPathFirst, simulation.SkillTree.CanBuy(Node(simulation, "a4c")));
        Buy(simulation, "a5g", "a6g");
        Assert.Equal(20 - 12, simulation.SkillTree.TokensFree);
        Assert.Equal(SkillBuyResult.Ok, simulation.SkillTree.CanBuy(Node(simulation, "a4c")));
        Assert.Equal(SkillBuyResult.Ok, simulation.SkillTree.CanBuy(Node(simulation, "a2f")));
        Assert.Equal(SkillBuyResult.OtherBranch, simulation.SkillTree.CanBuy(Node(simulation, "b1")));
    }

    [Fact]
    public void EachNodeGivesExactlyItsOwnBonus()
    {
        SkillNodeDef[] nodes = TestWorld.Data.Config.SkillTree.Nodes;
        for (int i = 0; i < nodes.Length; i++)
        {
            Simulation simulation = Scenario.Flat();
            simulation.SkillTree.Grant(i);
            foreach (SkillEffect effect in Enum.GetValues<SkillEffect>())
            {
                Assert.Equal(effect == nodes[i].Effect ? nodes[i].Amount : 0, simulation.SkillTree.Of(effect));
            }
        }
    }

    [Fact]
    public void SmallAmountsKeepTheirPercentOnAverage()
    {
        long total = 0;
        for (int salt = 0; salt < 100; salt++)
        {
            total += SkillTree.Spread(2, 115, salt);
        }

        Assert.Equal(230, total);
    }

    [Fact]
    public void BarnsHoldMoreButMarketsAndCartsDoNot()
    {
        Simulation simulation = Scenario.Flat();
        BuildingDef def = simulation.Data.Building("storage_barn");
        int barn = simulation.Buildings.Add(def, 10, 10, def.Width, def.Height).Slot;
        BuildingDef marketDef = simulation.Data.Building("market");
        int market = simulation.Buildings.Add(marketDef, 30, 30, marketDef.Width, marketDef.Height).Slot;
        int plain = simulation.Buildings.Capacity(barn);
        int marketPlain = simulation.Buildings.Capacity(market);

        simulation.SkillTree.Grant(Node(simulation, "a5c"));

        Assert.Equal(plain * 125 / 100, simulation.Buildings.Capacity(barn));
        Assert.Equal(marketPlain, simulation.Buildings.Capacity(market));
        Assert.Equal(simulation.Buildings.Capacity(barn), simulation.Buildings.FreeWeight(barn));
    }

    [Fact]
    public void BuildingTakesLessMaterialAndStillGetsFinished()
    {
        Simulation simulation = Scenario.Flat();
        int stockpile = Scenario.Stockpile(simulation, 10, 10);
        simulation.Buildings.Deposit(stockpile, simulation.Data.Resource("log").Index, 60);
        simulation.Buildings.Deposit(stockpile, simulation.Data.Resource("stone").Index, 40);
        Scenario.Villager(simulation, 15, 15);
        simulation.SkillTree.Grant(Node(simulation, "b5o"));
        simulation.Commands.Enqueue(new PlaceBuildingCommand("wooden_house", 20, 20, 4, 4));
        simulation.Tick();
        int house = simulation.Buildings.BuildingAt(simulation.Grid.Index(20, 20));

        Assert.Equal(13, simulation.Buildings.RequiredAmount(house, simulation.Data.Resource("log").Index)); // 16 less 20%, rounded up
        simulation.Run(20 * simulation.Data.Config.Time.TicksPerDay);

        Assert.True(simulation.Buildings.IsComplete(house));
        Assert.Equal(60 - 13, simulation.Buildings.AmountOf(stockpile, simulation.Data.Resource("log").Index));
    }

    [Fact]
    public void PeopleCarryMore()
    {
        Simulation simulation = Scenario.Flat();
        int villager = Scenario.Villager(simulation, 10, 10);
        int plain = simulation.Villagers.CarryOf(villager);

        simulation.SkillTree.Grant(Node(simulation, "b2c"));

        Assert.Equal(plain * 120 / 100, simulation.Villagers.CarryOf(villager));
    }

    [Fact]
    public void FieldsStopCatchingBlight()
    {
        Simulation simulation = Scenario.Flat();
        simulation.SkillTree.Grant(Node(simulation, "a6c"));

        (int field, int pasture) = DevScenarios.StartBlight(simulation);

        Assert.False(simulation.Blight.IsBlighted(field));
        Assert.True(simulation.Blight.IsSick(pasture)); // livestock sickness is another thing
    }

    [Fact]
    public void ToolsLastLonger()
    {
        Simulation simulation = Scenario.Flat();
        int stockpile = Scenario.Stockpile(simulation, 10, 10);
        BuildingDef barn = simulation.Data.Building("storage_barn");
        int store = simulation.Buildings.Add(barn, 20, 10, barn.Width, barn.Height).Slot;
        simulation.Buildings.Deposit(store, simulation.Data.Resource("tool").Index, 1);
        int villager = Scenario.Villager(simulation, 15, 15, tool: false);
        Scenario.NoBuilders(simulation);
        simulation.SkillTree.Grant(Node(simulation, "b5f"));

        simulation.Run(600);

        int plain = simulation.Data.Config.Villagers.ToolDurabilityTicks;
        Assert.True(simulation.Villagers.Store.ToolWear[villager] > plain, $"tool wear {simulation.Villagers.Store.ToolWear[villager]}");
        Assert.True(stockpile >= 0);
    }

    [Fact]
    public void PricesFallAndOrdersLoseTheirSurcharge()
    {
        Simulation simulation = Scenario.Flat();
        int tool = simulation.Data.Resource("steel_tool").Index; // worth 10
        Assert.Equal(10, simulation.Trade.UnitValue(Trade.OfferKind.Goods, tool, ordered: false));

        simulation.SkillTree.Grant(Node(simulation, "b5m"));
        Assert.Equal(9, simulation.Trade.UnitValue(Trade.OfferKind.Goods, tool, ordered: false)); // 8.5, rounded up
        int surcharged = simulation.Trade.UnitValue(Trade.OfferKind.Goods, tool, ordered: true);

        simulation.SkillTree.Grant(Node(simulation, "b6m"));
        Assert.True(surcharged > 9);
        Assert.Equal(9, simulation.Trade.UnitValue(Trade.OfferKind.Goods, tool, ordered: true));
    }

    [Fact]
    public void ADepositLastsLonger()
    {
        long Left(bool bonus)
        {
            Simulation simulation = Scenario.Flat();
            BuildingDef quarry = simulation.Data.Building("quarry");
            int site = simulation.Buildings.Add(quarry, 20, 20, quarry.Width, quarry.Height).Slot;
            BuildingDef barn = simulation.Data.Building("storage_barn");
            simulation.Buildings.Add(barn, 40, 20, barn.Width, barn.Height);
            Scenario.Villager(simulation, 15, 15);
            Scenario.NoBuilders(simulation);
            if (bonus)
            {
                simulation.SkillTree.Grant(Node(simulation, "b3p"));
            }

            simulation.Run(40 * simulation.Data.Config.Time.TicksPerDay);
            int stone = simulation.Data.Resource("stone").Index;
            int dug = simulation.Buildings.TotalStock(stone) + simulation.Buildings.AmountOf(site, stone);
            Assert.True(dug > 0, "stone dug");
            return (long)(quarry.Extraction!.Reserve - simulation.Buildings.ReserveOf(site)) * 1000 / dug;
        }

        Assert.True(Left(bonus: true) < Left(bonus: false) * 85 / 100, "less of the deposit used for each stone");
    }

    [Fact]
    public void TheTreeSurvivesSavingAndReplayWithOrdersGivenWhilePaused()
    {
        Simulation original = Game(seed: 82);
        original.Run(200);
        original.SkillTree.UpdateDay(60, original.Clock.Tick, null);
        ulong before = original.ComputeStateHash();
        Buy(original, "a1", "a2f");
        Assert.NotEqual(before, original.ComputeStateHash());

        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Assert.True(Owns(loaded, "a2f"));
        SkillNodeDef held = loaded.SkillTree.Content(Node(loaded, "a2f"));
        Assert.Equal(held.Amount, loaded.SkillTree.Of(held.Effect));
        Assert.Equal(original.SkillTree.TokensFree, loaded.SkillTree.TokensFree);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
        Assert.Contains(loaded.Commands.Log, c => c.Command is BuySkillCommand);

        Simulation played = Game(seed: 82);
        played.Run(100);
        Buy(played, "a1"); // no tokens: refused, but logged
        played.Run(100);
        Simulation replayed = Simulation.Replay(TestWorld.Data, played.Params, played.Commands.Log, played.Clock.Tick);
        Assert.Equal(played.ComputeStateHash(), replayed.ComputeStateHash());
    }

    [Fact]
    public void EveryNewGameShufflesTheTreeWithinEachRootAndLevel()
    {
        Simulation first = Game(seed: 83);
        Simulation again = Game(seed: 83);
        SkillTree tree = first.SkillTree;
        int differentGames = 0;
        for (ulong seed = 84; seed < 90; seed++)
        {
            Simulation other = Game(seed);
            for (int i = 0; i < tree.Count; i++)
            {
                if (other.SkillTree.Content(i) != tree.Content(i))
                {
                    differentGames++;
                    break;
                }
            }
        }

        Assert.Equal(6, differentGames); // another map, another tree
        var held = new HashSet<string>();
        for (int i = 0; i < tree.Count; i++)
        {
            SkillNodeDef place = tree.Node(i);
            SkillNodeDef skill = tree.Content(i);
            Assert.Same(skill, again.SkillTree.Content(i)); // the same seed, the same tree
            Assert.Equal(place.Level, skill.Level);
            Assert.Equal(place.Cost, skill.Cost);
            Assert.Equal(tree.RootOf(i), tree.RootOf(Array.IndexOf(first.Data.Config.SkillTree.Nodes, skill)));
            Assert.True(held.Add(skill.Id), $"{skill.Id} twice");
            if (place.ParentIndex < 0)
            {
                Assert.Same(place, skill); // the roots stay
            }
        }
    }

    [Fact]
    public void BuyingAPlaceGivesTheSkillItHoldsInThisGame()
    {
        Simulation simulation = Game(seed: 85);
        Tokens(simulation, 3);
        Buy(simulation, "a1", "a2l");
        SkillNodeDef held = simulation.SkillTree.Content(Node(simulation, "a2l"));

        Assert.Equal(held.Amount, simulation.SkillTree.Of(held.Effect));

        using var stream = new MemoryStream();
        SaveGame.Save(simulation, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Assert.Same(held, loaded.SkillTree.Content(Node(loaded, "a2l")));
    }

    [Fact]
    public void APairPaysExtraOnlyWithBothSkills()
    {
        Simulation simulation = Scenario.Flat();
        SkillTree tree = simulation.SkillTree;
        SkillComboDef combo = tree.Combo(0); // good seed + preserves
        tree.Grant(combo.FirstIndex);
        Assert.False(tree.ComboActive(0));
        int alone = tree.Of(combo.Effect);

        tree.Grant(combo.SecondIndex);

        Assert.True(tree.ComboActive(0));
        int second = tree.Content(combo.SecondIndex).Effect == combo.Effect ? tree.Content(combo.SecondIndex).Amount : 0;
        Assert.Equal(alone + second + combo.Amount, tree.Of(combo.Effect));
    }

    [Fact]
    public void EveryPairIsWithinOneRootAndBothRootsHaveAsMany()
    {
        Simulation simulation = Scenario.Flat();
        SkillTree tree = simulation.SkillTree;
        var perRoot = new Dictionary<int, int>();
        for (int c = 0; c < tree.ComboCount; c++)
        {
            SkillComboDef combo = tree.Combo(c);
            int root = tree.RootOf(combo.FirstIndex);
            Assert.Equal(root, tree.RootOf(combo.SecondIndex));
            perRoot[root] = perRoot.GetValueOrDefault(root) + 1;
        }

        Assert.Equal(2, perRoot.Count);
        Assert.Single(perRoot.Values.Distinct());
    }

    /// <summary>The point of the pairs: from the same start, some paths of a game hold more of them than others.</summary>
    [Fact]
    public void SomePathsArePaidBetterThanOthers()
    {
        int gamesWithADifference = 0;
        for (ulong seed = 90; seed < 100; seed++)
        {
            SkillTree tree = Game(seed).SkillTree;
            var pairsPerPath = new List<int>();
            for (int leaf = 0; leaf < tree.Count; leaf++)
            {
                if (tree.Node(leaf).Level != 6 || tree.RootOf(leaf) != 0)
                {
                    continue;
                }

                int pairs = 0;
                for (int c = 0; c < tree.ComboCount; c++)
                {
                    int first = tree.PlaceOf(tree.Combo(c).FirstIndex);
                    int second = tree.PlaceOf(tree.Combo(c).SecondIndex);
                    pairs += tree.RootOf(first) == 0 && tree.OnOnePath(first, leaf) && tree.OnOnePath(second, leaf) ? 1 : 0;
                }

                pairsPerPath.Add(pairs);
            }

            gamesWithADifference += pairsPerPath.Max() > pairsPerPath.Min() ? 1 : 0;
        }

        Assert.True(gamesWithADifference >= 7, $"{gamesWithADifference} of 10 games");
    }

    [Fact]
    public void AnOldSaveEarnsTokensForTheGrowthItAlreadyHas()
    {
        using FileStream stream = File.OpenRead(Path.Combine(CompatibilityTests.SavesDirectory(), "v35.b2save"));
        Simulation simulation = SaveGame.Load(stream, TestWorld.Data);

        DifficultyDef level = simulation.Data.Difficulty(simulation.Params.DifficultyId);
        int grown = Math.Max(0, simulation.Villagers.Store.Slots.Count - ((level.Families * 2) + level.Children));
        Assert.Equal(grown / simulation.SkillTree.PeoplePerToken, simulation.SkillTree.TokensEarned);
    }
}

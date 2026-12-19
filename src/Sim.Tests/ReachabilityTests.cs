using Emberfold.Sim.Buildings;
using Emberfold.Sim.Data;
using Emberfold.Sim.Villagers;
using Emberfold.Sim.World;

namespace Emberfold.Sim.Tests;

/// <summary>
/// Task 30.1 (doc 13, F-030 and F-032 to F-035): a door, a storehouse or a load of
/// materials only counts when the villager can walk to it. Most maps here are cut
/// in two by a river with no bridge; the village is on the west bank.
/// </summary>
public class ReachabilityTests
{
    private const int River = 32;

    private static Simulation TwoBanks()
    {
        var grid = new WorldGrid(64, 64);
        Array.Fill(grid.Fertility, (byte)50);
        for (int y = 0; y < 64; y++)
        {
            for (int x = River; x < River + 3; x++)
            {
                grid.SetTerrain(x, y, TerrainType.Water);
            }
        }

        return Simulation.CreateEmpty(TestWorld.Data, grid, "mild");
    }

    private static int Add(Simulation simulation, string id, int x, int y, int width = 0, int height = 0)
    {
        BuildingDef def = simulation.Data.Building(id);
        return simulation.Buildings.Add(def, x, y, width > 0 ? width : def.Width, height > 0 ? height : def.Height).Slot;
    }

    private static int R(Simulation simulation, string id) => simulation.Data.Resource(id).Index;

    private static int Barn(Simulation simulation, int x, int y)
    {
        int barn = Add(simulation, "storage_barn", x, y);
        simulation.Buildings.Deposit(barn, R(simulation, "berries"), 400);
        return barn;
    }

    private static int Hungry(Simulation simulation, int x, int y)
    {
        int villager = Scenario.Villager(simulation, x, y);
        simulation.Tick();
        simulation.Villagers.Store.Fullness[villager] = simulation.Data.Config.Needs.StarvingAt - 1;
        return villager;
    }

    // --- The door (F-030) ---------------------------------------------------------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AClosedGapBesideABarnIsNotItsDoor(bool gap)
    {
        var grid = new WorldGrid(64, 64);
        Array.Fill(grid.Fertility, (byte)50);
        Simulation simulation = Simulation.CreateEmpty(TestWorld.Data, grid, "mild");
        int barn = Barn(simulation, 30, 30);
        if (gap)
        {
            // (29,29), by the barn's corner, is free ground closed in on every side.
            foreach ((int x, int y) in new[] { (28, 29), (29, 28), (29, 30), (30, 29) })
            {
                grid.SetTerrain(x, y, TerrainType.Water);
            }
        }

        simulation.Navigation.InvalidateRegions();
        int villager = Hungry(simulation, 22, 31);
        int from = simulation.Villagers.Store.FromCell[villager];

        int door = simulation.Buildings.AccessCell(barn, from);
        Assert.True(simulation.Navigation.Reachable(from, door));

        simulation.Run(6000);
        Assert.True(simulation.Villagers.Store.Slots.IsAlive(villager));
        Assert.True(simulation.Buildings.AmountOf(barn, R(simulation, "berries")) < 400);
    }

    [Fact]
    public void ABuildingOnTheOtherBankHasNoDoor()
    {
        Simulation simulation = TwoBanks();
        int barn = Barn(simulation, 40, 30);
        int field = Add(simulation, "crop_field", 48, 10, 8, 7);
        int here = simulation.Grid.Index(20, 30);

        Assert.Equal(-1, simulation.Buildings.AccessCell(barn, here));
        Assert.Equal(-1, simulation.Buildings.AccessCell(field, here));
        Assert.True(simulation.Buildings.AccessCell(barn, simulation.Grid.Index(50, 30)) >= 0);
    }

    // --- Choosing a storehouse (F-032) --------------------------------------------

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(6)]
    public void FoodInReachIsFoundPastFullBarnsAcrossTheRiver(int barnsAcross)
    {
        Simulation simulation = TwoBanks();
        int mine = Barn(simulation, 2, 28);
        for (int i = 0; i < barnsAcross; i++)
        {
            Barn(simulation, 36, 6 + (i * 9));
        }

        int villager = Hungry(simulation, 28, 30);
        simulation.Run(6000);

        Assert.True(simulation.Villagers.Store.Slots.IsAlive(villager));
        Assert.True(simulation.Buildings.AmountOf(mine, R(simulation, "berries")) < 400);
    }

    [Fact]
    public void LogsGoToTheStockpileInReachPastEmptyOnesAcrossTheRiver()
    {
        Simulation simulation = TwoBanks();
        int cart = Add(simulation, GameData.SettlersCartId, 1, 58);
        simulation.Buildings.Deposit(cart, R(simulation, "berries"), 20_000);
        int mine = Add(simulation, "stockpile", 2, 26, 8, 8);
        for (int i = 0; i < 4; i++)
        {
            Add(simulation, "stockpile", 36, 18 + (i * 7), 5, 5);
        }

        for (int i = 0; i < 8; i++)
        {
            Scenario.Tree(simulation, 29, 24 + i);
        }

        Scenario.Villager(simulation, 27, 28);
        Scenario.NoBuilders(simulation);
        simulation.Commands.Enqueue(new MarkGatherCommand(26, 20, 31, 36, GatherFilter.Trees));
        simulation.Run(30_000);

        Assert.Equal(0, simulation.Tasks.Slots.Count);
        Assert.Equal(0, simulation.Buildings.AmountOf(cart, R(simulation, "log")));
        Assert.True(simulation.Buildings.AmountOf(mine, R(simulation, "log")) > 0);
    }

    [Fact]
    public void AMarketAcrossTheRiverDoesNotHideTheBarn()
    {
        Simulation simulation = TwoBanks();
        int mine = Barn(simulation, 2, 28);
        int market = Add(simulation, "market", 37, 26);
        simulation.Buildings.Deposit(market, R(simulation, "berries"), 400);
        int villager = Hungry(simulation, 28, 30);

        simulation.Run(6000);

        Assert.True(simulation.Villagers.Store.Slots.IsAlive(villager));
        Assert.True(simulation.Buildings.AmountOf(mine, R(simulation, "berries")) < 400);
    }

    [Fact]
    public void AVendorWaitsWhenTheGoodsAreOnlyAcrossTheRiver()
    {
        Simulation simulation = TwoBanks();
        Add(simulation, "market", 8, 26);
        int across = Add(simulation, "stockpile", 40, 28, 5, 5);
        simulation.Buildings.Deposit(across, R(simulation, "firewood"), 100);
        Scenario.Villager(simulation, 20, 30);
        Scenario.NoBuilders(simulation);

        simulation.Run(1500);

        Assert.Equal(100, simulation.Buildings.AmountOf(across, R(simulation, "firewood")));
    }

    [Fact]
    public void ATraderWaitsWhenTheGoodsAreOnlyAcrossTheRiver()
    {
        Simulation simulation = TwoBanks();
        int post = Add(simulation, "trading_post", 20, 26);
        int across = Add(simulation, "stockpile", 40, 28, 5, 5);
        simulation.Buildings.Deposit(across, R(simulation, "firewood"), 100);
        Scenario.Villager(simulation, 12, 30);
        Scenario.NoBuilders(simulation);
        simulation.Commands.Enqueue(new SetTradeTargetCommand(post, simulation.Buildings.Slots.IdOf(post).Generation, R(simulation, "firewood"), 50));

        simulation.Run(1500);

        Assert.Equal(100, simulation.Buildings.AmountOf(across, R(simulation, "firewood")));
    }

    // --- Materials for sites (F-033) ----------------------------------------------

    private static int HouseSite(Simulation simulation, int x, int y) =>
        simulation.Buildings.Add(simulation.Data.Building("wooden_house"), x, y, 4, 4, 0, complete: false).Slot;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASiteGetsItsStoneWhileItsLogsAreOutOfReach(bool logsAcross)
    {
        Simulation simulation = TwoBanks();
        int cart = Add(simulation, GameData.SettlersCartId, 1, 58);
        simulation.Buildings.Deposit(cart, R(simulation, "berries"), 20_000);
        int mine = Add(simulation, "stockpile", 2, 26, 8, 8);
        simulation.Buildings.Deposit(mine, R(simulation, "stone"), 200);
        if (logsAcross)
        {
            int across = Add(simulation, "stockpile", 40, 28, 5, 5);
            simulation.Buildings.Deposit(across, R(simulation, "log"), 5);
        }

        int site = HouseSite(simulation, 16, 28);
        Scenario.Villager(simulation, 14, 30);
        Scenario.NoBuilders(simulation);
        simulation.Run(20_000);

        int stone = R(simulation, "stone");
        Assert.Equal(simulation.Buildings.RequiredAmount(site, stone), simulation.Buildings.DeliveredAmount(site, stone));
    }

    [Fact]
    public void AFartherSiteIsServedWhileTheNearestOneWaits()
    {
        Simulation simulation = TwoBanks();
        int mine = Add(simulation, "stockpile", 2, 26, 8, 8);
        int across = Add(simulation, "stockpile", 40, 28, 5, 5);
        simulation.Buildings.Deposit(across, R(simulation, "log"), 50);

        // The nearest site has its stone already and only lacks logs, which are across the river.
        int stone = R(simulation, "stone");
        int near = HouseSite(simulation, 14, 28);
        simulation.Buildings.SetState(near, BuildState.Building);
        simulation.Buildings.Deliver(near, stone, simulation.Buildings.RequiredAmount(near, stone));
        int far = HouseSite(simulation, 24, 50);
        simulation.Buildings.Deposit(mine, stone, 200);
        Barn(simulation, 2, 50);
        Scenario.Villager(simulation, 12, 30);
        Scenario.NoBuilders(simulation);
        simulation.Run(20_000);

        Assert.Equal(simulation.Buildings.RequiredAmount(far, stone), simulation.Buildings.DeliveredAmount(far, stone));
    }

    // --- Goods handed back (F-034) ------------------------------------------------

    [Fact]
    public void WhatADemolitionReturnsStaysOnThisBank()
    {
        Simulation simulation = TwoBanks();
        int mine = Add(simulation, "stockpile", 26, 28, 4, 4);
        simulation.Buildings.Deposit(mine, R(simulation, "log"), 300);
        int far = Add(simulation, "stockpile", 4, 28, 8, 8);
        int across = Add(simulation, "stockpile", 36, 28, 8, 8);

        simulation.Commands.Enqueue(new DemolishCommand(mine, simulation.Buildings.Slots.IdOf(mine).Generation));
        simulation.ApplyCommands();

        Assert.Equal(300, simulation.Buildings.AmountOf(far, R(simulation, "log")));
        Assert.Equal(0, simulation.Buildings.AmountOf(across, R(simulation, "log")));
    }

    [Fact]
    public void WithOnlyTheCartOnThisBankTheCartTakesThem()
    {
        Simulation simulation = TwoBanks();
        int cart = Add(simulation, GameData.SettlersCartId, 4, 50);
        int mine = Add(simulation, "stockpile", 26, 28, 4, 4);
        simulation.Buildings.Deposit(mine, R(simulation, "log"), 100);
        int across = Add(simulation, "stockpile", 36, 28, 8, 8);

        simulation.Commands.Enqueue(new DemolishCommand(mine, simulation.Buildings.Slots.IdOf(mine).Generation));
        simulation.ApplyCommands();

        Assert.Equal(100, simulation.Buildings.AmountOf(cart, R(simulation, "log")));
        Assert.Equal(0, simulation.Buildings.AmountOf(across, R(simulation, "log")));
    }

    [Fact]
    public void WithNothingOnThisBankTheyAreNotLost()
    {
        Simulation simulation = TwoBanks();
        int mine = Add(simulation, "stockpile", 26, 28, 4, 4);
        simulation.Buildings.Deposit(mine, R(simulation, "log"), 100);
        int across = Add(simulation, "stockpile", 36, 28, 8, 8);

        simulation.Commands.Enqueue(new DemolishCommand(mine, simulation.Buildings.Slots.IdOf(mine).Generation));
        simulation.ApplyCommands();

        Assert.Equal(100, simulation.Buildings.AmountOf(across, R(simulation, "log")));
    }

    // --- Gathering (F-035) --------------------------------------------------------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TreesStayStandingWithNoRoomInReach(bool emptyPileAcross)
    {
        Simulation simulation = TwoBanks();
        Barn(simulation, 2, 28);
        if (emptyPileAcross)
        {
            Add(simulation, "stockpile", 40, 28, 5, 5);
        }

        for (int i = 0; i < 8; i++)
        {
            Scenario.Tree(simulation, 22, 24 + i);
        }

        Scenario.Villager(simulation, 18, 28);
        Scenario.NoBuilders(simulation);
        simulation.Commands.Enqueue(new MarkGatherCommand(20, 20, 25, 36, GatherFilter.Trees));
        simulation.Run(8_000);

        Assert.Equal(8, simulation.Tasks.Slots.Count);
    }

    // --- Workplaces out of reach (F-037, task 30.5) -------------------------------

    [Fact]
    public void AFieldAcrossTheRiverTakesNobodyAndSaysWhy()
    {
        Simulation simulation = TwoBanks();
        Barn(simulation, 2, 28);
        Add(simulation, "stockpile", 2, 40, 8, 8);
        int field = Add(simulation, "crop_field", 40, 24, 8, 7);
        int villager = Scenario.Villager(simulation, 18, 28);
        Scenario.NoBuilders(simulation);
        simulation.Run(1000);

        Assert.Equal(Profession.Laborer, simulation.Villagers.Store.Profession[villager]);
        Assert.Equal(StopReason.OutOfReach, simulation.Villagers.StopOf(field, 0).Reason);

        for (int i = 0; i < 8; i++)
        {
            Scenario.Tree(simulation, 22, 24 + i);
        }

        simulation.Commands.Enqueue(new MarkGatherCommand(20, 20, 25, 36, GatherFilter.Trees));
        simulation.Run(6000);
        Assert.Equal(0, simulation.Tasks.Slots.Count);
    }

    [Fact]
    public void AWorkplaceInReachIsStaffedPastOneThatIsNot()
    {
        Simulation simulation = TwoBanks();
        Barn(simulation, 2, 28);
        int across = Add(simulation, "crop_field", 40, 24, 8, 7);
        int here = Add(simulation, "crop_field", 16, 44, 8, 7);
        Scenario.Villager(simulation, 18, 28);
        Scenario.NoBuilders(simulation);
        simulation.Run(300);

        Assert.Equal(0, simulation.Villagers.WorkersAt(across));
        Assert.Equal(1, simulation.Villagers.WorkersAt(here));
    }

    [Fact]
    public void AWorkerCutOffFromTheirWorkplaceIsLetGo()
    {
        var grid = new WorldGrid(64, 64);
        Array.Fill(grid.Fertility, (byte)50);
        Simulation simulation = Simulation.CreateEmpty(TestWorld.Data, grid, "mild");
        Barn(simulation, 2, 28);
        int field = Add(simulation, "crop_field", 48, 24, 8, 7);
        int villager = Scenario.Villager(simulation, 14, 28);
        Scenario.NoBuilders(simulation);
        simulation.Run(300);
        Assert.Equal(field, simulation.Villagers.Store.Workplace[villager]);

        for (int y = 0; y < 64; y++)
        {
            grid.SetTerrain(40, y, TerrainType.Water);
        }

        simulation.Navigation.InvalidateRegions();
        VillagerStore store = simulation.Villagers.Store;
        store.ClearPlan(villager);
        store.FromCell[villager] = store.ToCell[villager] = grid.Index(14, 28);
        store.Progress[villager] = 0;
        simulation.Run(200);

        Assert.Equal(-1, store.Workplace[villager]);
    }

    // --- No plan thrown away every tick (the trap of D42) -------------------------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NeedsThatOnlyTheOtherBankCouldMeetDoNotReplanEveryTick(bool cold)
    {
        Simulation simulation = TwoBanks();
        if (cold)
        {
            var grid = simulation.Grid;
            simulation = Simulation.CreateEmpty(TestWorld.Data, grid, "harsh");
            simulation.Clock.Tick = 30_500; // deep winter
            simulation.Climate.UpdateDay(simulation.Clock);
        }

        Add(simulation, "stockpile", 2, 26, 8, 8);
        int barn = Add(simulation, "storage_barn", 40, 28);
        simulation.Buildings.Deposit(barn, R(simulation, "berries"), 400);
        int pile = Add(simulation, "stockpile", 40, 40, 5, 5);
        simulation.Buildings.Deposit(pile, R(simulation, "firewood"), 400);
        int house = Add(simulation, "wooden_house", 14, 40);
        for (int i = 0; i < 6; i++)
        {
            Scenario.Tree(simulation, 24, 20 + i);
        }

        int villager = Scenario.Villager(simulation, 20, 30);
        VillagerStore store = simulation.Villagers.Store;
        store.Home[villager] = house;
        store.HomeGeneration[villager] = simulation.Buildings.Slots.IdOf(house).Generation;
        Scenario.NoBuilders(simulation);
        simulation.Commands.Enqueue(new MarkGatherCommand(20, 18, 28, 30, GatherFilter.Trees));
        simulation.Run(150);
        if (cold)
        {
            store.Warmth[villager] = simulation.Data.Config.Needs.FreezingAt + 400;
        }
        else
        {
            store.Fullness[villager] = simulation.Data.Config.Needs.StarvingAt + 100;
        }

        int inARow = 0;
        int worst = 0;
        for (int i = 0; i < 1500 && store.Slots.IsAlive(villager); i++)
        {
            simulation.Tick();
            bool replanned = store.Slots.IsAlive(villager) && store.ActionCount[villager] > 0 && store.NextDecisionTick[villager] == simulation.Clock.Tick;
            inARow = replanned ? inARow + 1 : 0;
            worst = Math.Max(worst, inARow);
        }

        Assert.True(worst < 20, $"replanned {worst} ticks in a row");
    }
}

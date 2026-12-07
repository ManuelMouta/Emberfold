using Banished2.Sim.Buildings;
using Banished2.Sim.World;

namespace Banished2.Sim.Tests;

/// <summary>
/// The state touched in Phase 9 (coats worn and wearing out, quarry and mine
/// reserves, stone houses, stone roads, coal and steel) saved and loaded with
/// real values, and the game replayed from its saved log.
/// </summary>
public class Phase9DeterminismTests
{
    [Fact]
    public void AStoneAgeVillageSavesLoadsAndReplaysExactly()
    {
        Simulation original = Simulation.CreateNew(TestWorld.Data, new NewGameParams(new MapGenParams(5, 256, 256), "fair", "easy"));
        var bot = new ReferenceBot();
        bool roadPlaced = false;
        Data.BuildingDef road = original.Data.Building("stone_road");
        // Four years: long enough for a stone house on the maps with lakes and tributaries (task 14.1).
        for (int i = 0; i < original.Clock.TicksPerYear * 4; i++)
        {
            bot.Update(original);

            // A stone road from the village centre, once there is stone to spare.
            if (!roadPlaced && i > original.Clock.TicksPerYear * 2)
            {
                int centre = original.SettlementCell;
                for (int dy = -12; dy <= 12 && !roadPlaced; dy++)
                {
                    int x = (centre % original.Grid.Width) - 6;
                    int y = (centre / original.Grid.Width) + dy;
                    if (original.Buildings.CheckPlacement(road, x, y, 12, 1) == PlacementResult.Ok)
                    {
                        original.Commands.Enqueue(new PlaceBuildingCommand("stone_road", x, y, 12, 1));
                        roadPlaced = true;
                    }
                }
            }

            original.Tick();
            original.Events.Clear();
        }

        int coats = 0;
        for (int v = 0; v < original.Villagers.Store.Slots.HighWater; v++)
        {
            coats += original.Villagers.Store.Slots.IsAlive(v) && original.Villagers.Store.Coat[v] >= 0 ? 1 : 0;
        }

        bool quarryDug = false;
        bool stoneHouse = false;
        for (int b = 0; b < original.Buildings.Slots.HighWater; b++)
        {
            if (original.Buildings.Slots.IsAlive(b) && original.Buildings.IsComplete(b))
            {
                Data.BuildingDef def = original.Buildings.DefOf(b);
                quarryDug |= def.Extraction is not null && original.Buildings.ReserveOf(b) < def.Extraction.Reserve;
                stoneHouse |= def.Id == "stone_house";
            }
        }

        Assert.True(coats > 0, "villagers wearing coats");
        Assert.True(quarryDug, "a quarry or mine being worked");
        Assert.True(stoneHouse, "a stone house");
        Assert.True(original.Grid.StoneRoadCellCount > 0, "a stone road");

        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
        Assert.Equal(original.Grid.StoneRoadCellCount, loaded.Grid.StoneRoadCellCount);

        Simulation replayed = Simulation.Replay(TestWorld.Data, loaded.Params, loaded.Commands.Log, loaded.Clock.Tick);
        Assert.Equal(original.ComputeStateHash(), replayed.ComputeStateHash());

        original.Run(original.Clock.TicksPerYear / 2);
        loaded.Run(loaded.Clock.TicksPerYear / 2);
        Assert.Equal(original.ComputeStateHash(), loaded.ComputeStateHash());
    }
}

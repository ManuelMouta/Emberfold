using Emberfold.Sim.Buildings;
using Emberfold.Sim.Data;

namespace Emberfold.Sim.Tests;

/// <summary>Task 21.4: buildings open with the size of the village and what it has built, scaled by the level.</summary>
public class UnlockTests
{
    private static Simulation Game(string difficulty, ulong seed = 71) =>
        Simulation.CreateNew(TestWorld.Data, TestWorld.Params(seed) with { DifficultyId = difficulty });

    private static int Index(Simulation simulation, string id) => simulation.Data.Building(id).Index;

    [Fact]
    public void ANewGameHasTheBasicsButNotTheBigBuildings()
    {
        Simulation simulation = Game("medium");

        Assert.True(simulation.Unlocks.IsOpen(Index(simulation, "wooden_house")));
        Assert.True(simulation.Unlocks.IsOpen(Index(simulation, "blacksmith")));
        Assert.False(simulation.Unlocks.IsOpen(Index(simulation, "chapel")));
        Assert.False(simulation.Unlocks.IsOpen(Index(simulation, "stone_house")));
    }

    [Fact]
    public void ALockedBuildingIsRefused()
    {
        Simulation simulation = Game("medium");
        int before = simulation.Buildings.Slots.Count;

        simulation.Commands.Enqueue(new PlaceBuildingCommand("chapel", simulation.StartX + 20, simulation.StartY + 20, 6, 6));
        simulation.Tick();

        Assert.Equal(before, simulation.Buildings.Slots.Count);
        Assert.Contains(simulation.Events.Pending.ToArray(), e => e.Type == SimEventType.PlacementRejected && e.A == (int)PlacementResult.Locked);
    }

    [Fact]
    public void HardNeedsMorePeopleThanEasy()
    {
        BuildingDef chapel = TestWorld.Data.Building("chapel");

        Assert.Equal(30, Game("easy").Unlocks.PeopleFor(chapel));
        Assert.Equal(40, Game("medium").Unlocks.PeopleFor(chapel));
        Assert.Equal(50, Game("hard").Unlocks.PeopleFor(chapel));
    }

    [Fact]
    public void EnoughPeopleAndTheBuildingsNamedOpenItForGood()
    {
        Simulation simulation = Game("medium");
        int stoneHouse = Index(simulation, "stone_house");
        int people = simulation.Unlocks.PeopleFor(simulation.Data.Building("stone_house"));

        simulation.Unlocks.UpdateDay(people, 1, simulation.Events);
        Assert.False(simulation.Unlocks.IsOpen(stoneHouse)); // no quarry yet

        BuildingDef quarry = simulation.Data.Building("quarry");
        simulation.Buildings.Add(quarry, 5, 5, quarry.Width, quarry.Height);
        simulation.Unlocks.UpdateDay(people - 1, 2, simulation.Events);
        Assert.False(simulation.Unlocks.IsOpen(stoneHouse)); // one person short

        simulation.Unlocks.UpdateDay(people, 3, simulation.Events);
        Assert.True(simulation.Unlocks.IsOpen(stoneHouse));
        Assert.Contains(simulation.Events.Pending.ToArray(), e => e.Type == SimEventType.BuildingUnlocked && e.A == stoneHouse);

        simulation.Unlocks.UpdateDay(1, 4, simulation.Events);
        Assert.True(simulation.Unlocks.IsOpen(stoneHouse)); // the village shrank: it stays open
    }

    [Fact]
    public void UnlocksSurviveSavingAndReplay()
    {
        Simulation original = Game("easy", seed: 72);
        original.Unlocks.UpdateDay(200, 0, null);
        ulong opened = original.ComputeStateHash();
        Assert.True(original.Unlocks.IsOpen(Index(original, "chapel")));

        using var stream = new MemoryStream();
        SaveGame.Save(original, stream);
        stream.Position = 0;
        Simulation loaded = SaveGame.Load(stream, TestWorld.Data);
        Assert.True(loaded.Unlocks.IsOpen(Index(loaded, "chapel")));
        Assert.Equal(opened, loaded.ComputeStateHash());

        Simulation played = Game("easy", seed: 72);
        played.Run(300);
        Simulation replayed = Simulation.Replay(TestWorld.Data, played.Params, played.Commands.Log, played.Clock.Tick);
        Assert.Equal(played.ComputeStateHash(), replayed.ComputeStateHash());
    }

    [Fact]
    public void AnOldSaveKeepsWhatItHasBuilt()
    {
        using FileStream stream = File.OpenRead(Path.Combine(CompatibilityTests.SavesDirectory(), "v34.b2save"));
        Simulation simulation = SaveGame.Load(stream, TestWorld.Data);

        for (int slot = 0; slot < simulation.Buildings.Slots.HighWater; slot++)
        {
            if (simulation.Buildings.Slots.IsAlive(slot))
            {
                Assert.True(simulation.Unlocks.IsOpen(simulation.Buildings.DefOf(slot).Index), simulation.Buildings.DefOf(slot).Id);
            }
        }
    }
}

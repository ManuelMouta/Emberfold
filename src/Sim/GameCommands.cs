using Banished2.Sim.Buildings;
using Banished2.Sim.Data;
using Banished2.Sim.Tasks;
using Banished2.Sim.World;

namespace Banished2.Sim;

/// <summary>Which natural features a gather order covers.</summary>
[Flags]
public enum GatherFilter : byte
{
    None = 0,
    Trees = 1,
    Stone = 2,
    Iron = 4,
    All = Trees | Stone | Iron,
}

/// <summary>
/// Marks trees, rocks and ore inside a rectangle (inclusive bounds) for the
/// labourers to harvest. Cells already marked or covered by a building are skipped.
/// </summary>
public sealed record MarkGatherCommand(int MinX, int MinY, int MaxX, int MaxY, GatherFilter Filter = GatherFilter.All) : SimCommand
{
    public override CommandType Type => CommandType.MarkGather;

    public static bool Matches(FeatureKind kind, GatherFilter filter) => kind switch
    {
        FeatureKind.Conifer or FeatureKind.Broadleaf => (filter & GatherFilter.Trees) != 0,
        FeatureKind.Stone => (filter & GatherFilter.Stone) != 0,
        FeatureKind.IronOre => (filter & GatherFilter.Iron) != 0,
        _ => false,
    };

    internal override void Apply(Simulation simulation)
    {
        WorldGrid grid = simulation.Grid;
        int marked = 0;
        foreach (int index in Rect.Cells(grid, MinX, MinY, MaxX, MaxY))
        {
            var kind = (FeatureKind)grid.Feature[index];
            if (Matches(kind, Filter)
                && simulation.Data.Feature(kind) is not null
                && simulation.Buildings.Occupancy[index] == 0
                && simulation.Tasks.Create(TaskType.Gather, index, simulation.Clock.Tick))
            {
                marked++;
            }
        }

        simulation.Events.Add(new SimEvent(SimEventType.GatherMarked, simulation.Clock.Tick, marked));
    }

    internal override void WriteBody(BinaryWriter writer)
    {
        Rect.Write(writer, MinX, MinY, MaxX, MaxY);
        writer.Write((byte)Filter);
    }

    internal static MarkGatherCommand ReadBody(BinaryReader reader) =>
        new(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), (GatherFilter)reader.ReadByte());
}

/// <summary>Removes gather orders inside a rectangle (inclusive bounds).</summary>
public sealed record CancelGatherCommand(int MinX, int MinY, int MaxX, int MaxY) : SimCommand
{
    public override CommandType Type => CommandType.CancelGather;

    internal override void Apply(Simulation simulation)
    {
        foreach (int index in Rect.Cells(simulation.Grid, MinX, MinY, MaxX, MaxY))
        {
            simulation.Tasks.RemoveAt(index);
        }
    }

    internal override void WriteBody(BinaryWriter writer) => Rect.Write(writer, MinX, MinY, MaxX, MaxY);

    internal static CancelGatherCommand ReadBody(BinaryReader reader) =>
        new(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
}

/// <summary>Places a building with its top-left cell at (X, Y). Rejected (with an event) when it does not fit.</summary>
public sealed record PlaceBuildingCommand(string BuildingId, int X, int Y, int Width, int Height) : SimCommand
{
    public override CommandType Type => CommandType.PlaceBuilding;

    internal override void Apply(Simulation simulation)
    {
        long tick = simulation.Clock.Tick;
        if (!simulation.Data.Buildings.Any(b => b.Id == BuildingId))
        {
            simulation.Events.Add(new SimEvent(SimEventType.PlacementRejected, tick, (int)PlacementResult.NotBuildable));
            return;
        }

        BuildingDef def = simulation.Data.Building(BuildingId);
        PlacementResult result = simulation.Buildings.CheckPlacement(def, X, Y, Width, Height);
        if (result != PlacementResult.Ok)
        {
            simulation.Events.Add(new SimEvent(SimEventType.PlacementRejected, tick, (int)result));
            return;
        }

        int slot = simulation.Buildings.Add(def, X, Y, Width, Height).Slot;
        simulation.Events.Add(new SimEvent(SimEventType.BuildingPlaced, tick, slot));
    }

    internal override void WriteBody(BinaryWriter writer)
    {
        writer.Write(BuildingId);
        writer.Write(X);
        writer.Write(Y);
        writer.Write(Width);
        writer.Write(Height);
    }

    internal static PlaceBuildingCommand ReadBody(BinaryReader reader) =>
        new(reader.ReadString(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
}

/// <summary>Rectangle helpers shared by area commands.</summary>
internal static class Rect
{
    public static IEnumerable<int> Cells(WorldGrid grid, int minX, int minY, int maxX, int maxY)
    {
        int x0 = Math.Max(Math.Min(minX, maxX), 0);
        int y0 = Math.Max(Math.Min(minY, maxY), 0);
        int x1 = Math.Min(Math.Max(minX, maxX), grid.Width - 1);
        int y1 = Math.Min(Math.Max(minY, maxY), grid.Height - 1);
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                yield return grid.Index(x, y);
            }
        }
    }

    public static void Write(BinaryWriter writer, int minX, int minY, int maxX, int maxY)
    {
        writer.Write(minX);
        writer.Write(minY);
        writer.Write(maxX);
        writer.Write(maxY);
    }
}

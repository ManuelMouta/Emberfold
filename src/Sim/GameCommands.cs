using Emberfold.Sim.Buildings;
using Emberfold.Sim.Data;
using Emberfold.Sim.Tasks;
using Emberfold.Sim.World;

namespace Emberfold.Sim;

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

/// <summary>
/// Places a construction site with its top-left cell at (X, Y); the footprint
/// is already rotated (Width and Height swapped for odd rotations). Rejected
/// (with an event) when it does not fit.
/// </summary>
public sealed record PlaceBuildingCommand(string BuildingId, int X, int Y, int Width, int Height, int Rotation = 0) : SimCommand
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
        PlacementResult result = simulation.Unlocks.IsOpen(def.Index) ? simulation.Buildings.CheckPlacement(def, X, Y, Width, Height) : PlacementResult.Locked;
        if (result != PlacementResult.Ok)
        {
            simulation.Events.Add(new SimEvent(SimEventType.PlacementRejected, tick, (int)result));
            return;
        }

        int slot = simulation.Buildings.Add(def, X, Y, Width, Height, Rotation, complete: false).Slot;
        simulation.Events.Add(new SimEvent(SimEventType.BuildingPlaced, tick, slot));
        simulation.Construction.OnPlaced(slot, tick);
    }

    internal override void WriteBody(BinaryWriter writer)
    {
        writer.Write(BuildingId);
        writer.Write(X);
        writer.Write(Y);
        writer.Write(Width);
        writer.Write(Height);
        writer.Write(Rotation);
    }

    internal static PlaceBuildingCommand ReadBody(BinaryReader reader) =>
        new(reader.ReadString(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
}

/// <summary>Demolishes a building or cancels a construction site (refunds go to storage).</summary>
public sealed record DemolishCommand(int Slot, int Generation) : SimCommand
{
    public override CommandType Type => CommandType.Demolish;

    internal override void Apply(Simulation simulation)
    {
        if (simulation.Buildings.Slots.IsAlive(new Entities.EntityId(Slot, Generation))
            && simulation.Buildings.DefOf(Slot).Buildable)
        {
            simulation.Construction.Demolish(Slot, simulation.Clock.Tick);
        }
    }

    internal override void WriteBody(BinaryWriter writer)
    {
        writer.Write(Slot);
        writer.Write(Generation);
    }

    internal static DemolishCommand ReadBody(BinaryReader reader) => new(reader.ReadInt32(), reader.ReadInt32());
}

/// <summary>Pauses or resumes work on a construction site.</summary>
public sealed record SetPausedCommand(int Slot, int Generation, bool Paused) : SimCommand
{
    public override CommandType Type => CommandType.SetPaused;

    internal override void Apply(Simulation simulation)
    {
        if (simulation.Buildings.Slots.IsAlive(new Entities.EntityId(Slot, Generation)))
        {
            simulation.Buildings.SetPaused(Slot, Paused);
        }
    }

    internal override void WriteBody(BinaryWriter writer)
    {
        writer.Write(Slot);
        writer.Write(Generation);
        writer.Write(Paused);
    }

    internal static SetPausedCommand ReadBody(BinaryReader reader) => new(reader.ReadInt32(), reader.ReadInt32(), reader.ReadBoolean());
}

/// <summary>Sets how many villagers should have a profession (the rest are labourers).</summary>
public sealed record SetProfessionCommand(Villagers.Profession Profession, int Count) : SimCommand
{
    public override CommandType Type => CommandType.SetProfession;

    internal override void Apply(Simulation simulation) => simulation.Villagers.SetProfessionTarget(Profession, Count);

    internal override void WriteBody(BinaryWriter writer)
    {
        writer.Write((byte)Profession);
        writer.Write(Count);
    }

    internal static SetProfessionCommand ReadBody(BinaryReader reader) => new((Villagers.Profession)reader.ReadByte(), reader.ReadInt32());
}

/// <summary>Sets how many people should work at a workplace (at most its maximum).</summary>
public sealed record SetWorkersCommand(int Slot, int Generation, int Count) : SimCommand
{
    public override CommandType Type => CommandType.SetWorkers;

    internal override void Apply(Simulation simulation)
    {
        if (simulation.Buildings.Slots.IsAlive(new Entities.EntityId(Slot, Generation))
            && simulation.Buildings.DefOf(Slot).IsWorkplace)
        {
            simulation.Villagers.SetWorkerLimit(Slot, Count);
        }
    }

    internal override void WriteBody(BinaryWriter writer)
    {
        writer.Write(Slot);
        writer.Write(Generation);
        writer.Write(Count);
    }

    internal static SetWorkersCommand ReadBody(BinaryReader reader) => new(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
}

/// <summary>
/// Leaves a field to rest (fallow) or brings it back into use. Takes effect
/// at the start of the next year: this year's crop is not abandoned.
/// </summary>
public sealed record SetFallowCommand(int Slot, int Generation, bool Fallow) : SimCommand
{
    public override CommandType Type => CommandType.SetFallow;

    internal override void Apply(Simulation simulation)
    {
        if (simulation.Buildings.Slots.IsAlive(new Entities.EntityId(Slot, Generation))
            && simulation.Buildings.DefOf(Slot).IsField)
        {
            simulation.Buildings.SetFallow(Slot, Fallow);
        }
    }

    internal override void WriteBody(BinaryWriter writer)
    {
        writer.Write(Slot);
        writer.Write(Generation);
        writer.Write(Fallow);
    }

    internal static SetFallowCommand ReadBody(BinaryReader reader) => new(reader.ReadInt32(), reader.ReadInt32(), reader.ReadBoolean());
}

/// <summary>
/// Lets a field rest and be sown again by itself (task 20.3): in the soil
/// warning month it is left fallow when its soil is worn and sown again once
/// it has recovered, both from the next year, like <see cref="SetFallowCommand"/>.
/// </summary>
public sealed record SetAutoFallowCommand(int Slot, int Generation, bool Auto) : SimCommand
{
    public override CommandType Type => CommandType.SetAutoFallow;

    internal override void Apply(Simulation simulation)
    {
        if (simulation.Buildings.Slots.IsAlive(new Entities.EntityId(Slot, Generation))
            && simulation.Buildings.DefOf(Slot).IsField)
        {
            simulation.Buildings.SetAutoFallow(Slot, Auto);
        }
    }

    internal override void WriteBody(BinaryWriter writer)
    {
        writer.Write(Slot);
        writer.Write(Generation);
        writer.Write(Auto);
    }

    internal static SetAutoFallowCommand ReadBody(BinaryReader reader) => new(reader.ReadInt32(), reader.ReadInt32(), reader.ReadBoolean());
}

/// <summary>Takes a node of the skill tree (task 21.8), if the rules allow it.</summary>
public sealed record BuySkillCommand(int Node) : SimCommand
{
    public override CommandType Type => CommandType.BuySkill;

    internal override void Apply(Simulation simulation)
    {
        if (Node >= 0 && Node < simulation.SkillTree.Count)
        {
            simulation.SkillTree.Buy(Node);
        }
    }

    internal override void WriteBody(BinaryWriter writer) => writer.Write(Node);

    internal static BuySkillCommand ReadBody(BinaryReader reader) => new(reader.ReadInt32());
}

/// <summary>Sets how much of a category of goods the village wants in store (0: no limit).</summary>
public sealed record SetProductionLimitCommand(int Group, int Limit) : SimCommand
{
    public override CommandType Type => CommandType.SetProductionLimit;

    internal override void Apply(Simulation simulation)
    {
        if (Group >= 0 && Group < simulation.Limits.Count)
        {
            simulation.Limits.Set(Group, Limit);
        }
    }

    internal override void WriteBody(BinaryWriter writer)
    {
        writer.Write(Group);
        writer.Write(Limit);
    }

    internal static SetProductionLimitCommand ReadBody(BinaryReader reader) => new(reader.ReadInt32(), reader.ReadInt32());
}

/// <summary>
/// Chooses the crop a field sows (task 8.1), or the tree an orchard grows
/// (task 8.2), or the animals a pasture keeps (task 8.4: the herders slaughter
/// the old herd first). Only what the village has seeds, saplings or stock of; it takes effect
/// at once while nothing is planted, otherwise next year (fields) or when the
/// trees are replanted (orchards).
/// </summary>
public sealed record ChooseCropCommand(int Slot, int Generation, int Crop) : SimCommand
{
    public override CommandType Type => CommandType.ChooseCrop;

    internal override void Apply(Simulation simulation)
    {
        if (!simulation.Buildings.Slots.IsAlive(new Entities.EntityId(Slot, Generation)) || Crop < 0)
        {
            return;
        }

        // Fields take a crop the village has seeds for; orchards a tree it has saplings of
        // (for a planted orchard the new kind waits until the trees are replanted).
        Data.BuildingDef def = simulation.Buildings.DefOf(Slot);
        bool known = def.IsField
            ? Crop < simulation.Data.Config.Farming.Crops.Length && simulation.Seeds.Knows(Crop)
            : def.IsOrchard
                ? Crop < simulation.Data.Config.Orchard.Trees.Length && simulation.Seeds.KnowsTree(Crop)
                : def.IsPasture
                    ? Crop < simulation.Data.Config.Livestock.Animals.Length && simulation.Seeds.KnowsAnimal(Crop)
                    : def.Extraction is { } extraction
                        ? Crop < extraction.Outputs.Length // a mine digs iron or coal
                        : Crop < def.Recipes.Length; // a blacksmith or tailor makes one of its recipes
        if (known)
        {
            simulation.Buildings.ChooseCrop(Slot, Crop);
        }
    }

    internal override void WriteBody(BinaryWriter writer)
    {
        writer.Write(Slot);
        writer.Write(Generation);
        writer.Write(Crop);
    }

    internal static ChooseCropCommand ReadBody(BinaryReader reader) => new(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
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

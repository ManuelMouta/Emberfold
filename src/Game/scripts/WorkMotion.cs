using Emberfold.Sim;
using Emberfold.Sim.Villagers;
using Emberfold.Sim.World;

namespace Emberfold.Game;

/// <summary>What a villager's hands are doing, for the work animation and the work sounds.</summary>
public enum WorkMotion
{
    None = 0,

    /// <summary>Overhead swing with an axe: felling trees, splitting firewood, slaughtering.</summary>
    Chop = 1,

    /// <summary>Overhead swing with a pick: quarrying stone and ore.</summary>
    Pick = 2,

    /// <summary>Quick short strokes: building.</summary>
    Hammer = 3,

    /// <summary>Hammer on an anvil: the blacksmith.</summary>
    Anvil = 4,

    /// <summary>Bent over, hands low: gathering, sowing, planting, tending animals.</summary>
    Gather = 5,

    /// <summary>Wide side sweep: reaping with a scythe.</summary>
    Reap = 6,

    /// <summary>The rod drawn back over the shoulder, then cast forward: fishing.</summary>
    Cast = 7,

    /// <summary>The bow held out and the string drawn, slowly: the hunter stalking a deer.</summary>
    Aim = 8,

    /// <summary>Standing, hands busy in front: crafts without a big tool (tailor, brewer).</summary>
    Handwork = 9,
}

/// <summary>What a villager holds while working, drawn by <see cref="VillagerView"/> (task 25.2).</summary>
public enum HeldTool
{
    None = 0,
    Axe = 1,
    Pick = 2,
    Hammer = 3,
    Scythe = 4,
    Rod = 5,
    Bow = 6,

    /// <summary>On the ground beside the worker, not in the hands.</summary>
    Basket = 7,

    /// <summary>On the ground beside the worker.</summary>
    SeedBag = 8,

    /// <summary>On the ground beside the worker.</summary>
    Pail = 9,

    /// <summary>The herder's knife for slaughter.</summary>
    Cleaver = 10,
}

/// <summary>
/// Reads from the simulation what kind of work a villager is doing right now.
/// Read-only; safe to call every frame for the villagers on screen.
/// </summary>
public static class WorkMotions
{
    public const int MotionCount = (int)WorkMotion.Handwork + 1;

    public static WorkMotion Of(Simulation simulation, int slot) => Read(simulation, slot).Motion;

    /// <summary>The motion of the hands and the tool that goes with it.</summary>
    public static (WorkMotion Motion, HeldTool Tool) Read(Simulation simulation, int slot)
    {
        VillagerStore store = simulation.Villagers.Store;
        ActionType front = store.FrontKind(slot);
        switch (front)
        {
            case ActionType.Construct:
            case ActionType.Repair:
                return (WorkMotion.Hammer, HeldTool.Hammer);
            case ActionType.Craft:
                return store.Profession[slot] switch
                {
                    Profession.Blacksmith => (WorkMotion.Anvil, HeldTool.Hammer),
                    Profession.WoodCutter => (WorkMotion.Chop, HeldTool.Axe),
                    _ => (WorkMotion.Handwork, HeldTool.None),
                };
            case ActionType.Forage:
            case ActionType.Herb:
            case ActionType.PickFruit:
                return (WorkMotion.Gather, HeldTool.Basket);
            case ActionType.Sow:
                return (WorkMotion.Gather, HeldTool.SeedBag);
            case ActionType.Plant:
            case ActionType.PlantFruitTree:
                return (WorkMotion.Gather, HeldTool.None);
            case ActionType.Reap:
                return (WorkMotion.Reap, HeldTool.Scythe);
            case ActionType.Fell:
                return (WorkMotion.Chop, HeldTool.Axe);
            case ActionType.Slaughter:
                return (WorkMotion.Chop, HeldTool.Cleaver);
            case ActionType.Fish:
                return (WorkMotion.Cast, HeldTool.Rod);
            case ActionType.Tend:
                return (WorkMotion.Gather, HeldTool.Pail);
            case ActionType.Extract:
                return (WorkMotion.Pick, HeldTool.Pick);
            case ActionType.Hunt:
                return (WorkMotion.Aim, HeldTool.Bow);
            case ActionType.Work:
                break;
            default:
                return (WorkMotion.None, HeldTool.None);
        }

        // A plain "work on the spot": what for is the next action (the time is spent here, the next one is instant).
        switch (store.NextKind(slot))
        {
            case ActionType.Harvest:
                break;
            case ActionType.Forage:
                return (WorkMotion.Gather, HeldTool.Basket);
            case ActionType.Fell:
                return (WorkMotion.Chop, HeldTool.Axe);
            case ActionType.Plant:
                return (WorkMotion.Gather, HeldTool.None);
            default:
                return (WorkMotion.Hammer, HeldTool.Hammer);
        }

        int next = (slot * VillagerStore.MaxActions) + ((store.ActionHead[slot] + 1) % VillagerStore.MaxActions);
        int task = store.ActionTarget[next];
        if (!simulation.Tasks.Slots.IsAlive(task))
        {
            return (WorkMotion.None, HeldTool.None);
        }

        var kind = (FeatureKind)simulation.Grid.Feature[simulation.Tasks.CellOf(task)];
        return kind switch
        {
            _ when Features.IsTree(kind) => (WorkMotion.Chop, HeldTool.Axe),
            FeatureKind.Stone or FeatureKind.IronOre => (WorkMotion.Pick, HeldTool.Pick),
            _ => (WorkMotion.Gather, HeldTool.Basket),
        };
    }

    /// <summary>The tool of each motion, for the photographs where everyone shows a pose.</summary>
    public static HeldTool ShowcaseTool(WorkMotion motion) => motion switch
    {
        WorkMotion.Chop => HeldTool.Axe,
        WorkMotion.Pick => HeldTool.Pick,
        WorkMotion.Hammer or WorkMotion.Anvil => HeldTool.Hammer,
        WorkMotion.Gather => HeldTool.Basket,
        WorkMotion.Reap => HeldTool.Scythe,
        WorkMotion.Cast => HeldTool.Rod,
        WorkMotion.Aim => HeldTool.Bow,
        _ => HeldTool.None,
    };

    /// <summary>
    /// Iron tools only show in the hands of someone who has one (the rest work
    /// bare-handed, as the "no tool" icon says); rods, bows and baskets always show.
    /// </summary>
    public static bool NeedsIron(HeldTool tool) => tool is HeldTool.Axe or HeldTool.Pick or HeldTool.Hammer or HeldTool.Scythe or HeldTool.Cleaver;

    /// <summary>
    /// What flies off a blow, as the colour of the chips (chips.gdshader), or
    /// transparent when nothing does: wood from an axe, grit from a pick, sparks from the anvil.
    /// </summary>
    public static Godot.Color ChipsOf(WorkMotion motion, HeldTool tool) => (motion, tool) switch
    {
        (WorkMotion.Chop, HeldTool.Axe) => new Godot.Color(0.86f, 0.70f, 0.45f),
        (WorkMotion.Pick, HeldTool.Pick) => new Godot.Color(0.62f, 0.61f, 0.58f),
        (WorkMotion.Anvil, HeldTool.Hammer) => new Godot.Color(1f, 0.58f, 0.18f),
        _ => new Godot.Color(0f, 0f, 0f, 0f),
    };
}

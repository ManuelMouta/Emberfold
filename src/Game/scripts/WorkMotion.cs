using Emberfold.Sim;
using Emberfold.Sim.Villagers;
using Emberfold.Sim.World;

namespace Emberfold.Game;

/// <summary>What a villager's hands are doing, for the work animation and the work sounds.</summary>
public enum WorkMotion
{
    None = 0,

    /// <summary>Overhead swing with an axe: felling trees, splitting firewood.</summary>
    Chop = 1,

    /// <summary>Overhead swing with a pick: quarrying stone and ore.</summary>
    Pick = 2,

    /// <summary>Quick short strokes: building.</summary>
    Hammer = 3,

    /// <summary>Hammer on an anvil: the blacksmith.</summary>
    Anvil = 4,

    /// <summary>Bent over, hands low: gathering, sowing, planting.</summary>
    Gather = 5,

    /// <summary>Wide side sweep: reaping with a sickle.</summary>
    Reap = 6,

    /// <summary>Both arms back, then a throw forward: casting a net.</summary>
    Cast = 7,
}

/// <summary>
/// Reads from the simulation what kind of work a villager is doing right now.
/// Read-only; safe to call every frame for the villagers on screen.
/// </summary>
public static class WorkMotions
{
    public static WorkMotion Of(Simulation simulation, int slot)
    {
        VillagerStore store = simulation.Villagers.Store;
        ActionType front = store.FrontKind(slot);
        switch (front)
        {
            case ActionType.Construct:
                return WorkMotion.Hammer;
            case ActionType.Craft:
                return store.Profession[slot] == Profession.Blacksmith ? WorkMotion.Anvil : WorkMotion.Chop;
            case ActionType.Forage:
            case ActionType.Sow:
            case ActionType.Plant:
                return WorkMotion.Gather;
            case ActionType.Reap:
                return WorkMotion.Reap;
            case ActionType.Fell:
                return WorkMotion.Chop;
            case ActionType.Fish:
                return WorkMotion.Cast;
            case ActionType.Tend:
                return WorkMotion.Gather;
            case ActionType.Slaughter:
                return WorkMotion.Chop;
            case ActionType.Extract:
                return WorkMotion.Pick;
            case ActionType.Work:
                break;
            default:
                return WorkMotion.None;
        }

        // A plain "work on the spot": what for is the next action.
        if (store.NextKind(slot) != ActionType.Harvest)
        {
            return WorkMotion.Hammer;
        }

        int next = (slot * VillagerStore.MaxActions) + ((store.ActionHead[slot] + 1) % VillagerStore.MaxActions);
        int task = store.ActionTarget[next];
        if (!simulation.Tasks.Slots.IsAlive(task))
        {
            return WorkMotion.None;
        }

        var kind = (FeatureKind)simulation.Grid.Feature[simulation.Tasks.CellOf(task)];
        return kind switch
        {
            _ when Features.IsTree(kind) => WorkMotion.Chop,
            FeatureKind.Stone or FeatureKind.IronOre => WorkMotion.Pick,
            _ => WorkMotion.Gather,
        };
    }
}

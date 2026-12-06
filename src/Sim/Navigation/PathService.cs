namespace Banished2.Sim.Navigation;

public enum PathResult
{
    Found,
    Unreachable,

    /// <summary>The path budget of this tick is spent; ask again next tick.</summary>
    Deferred,
}

/// <summary>
/// Shared A* with a per-tick budget, so a crowd of villagers asking for paths
/// at the same moment can never stall a frame. The budget counts node
/// expansions, never time: a time budget would make results depend on the
/// speed of the computer and break determinism.
/// </summary>
public sealed class PathService
{
    private readonly NavMap _nav;
    private readonly PathFinder _finder;
    private readonly int _budgetPerTick;
    private int _used;

    public PathService(NavMap nav, int budgetPerTick)
    {
        _nav = nav;
        _budgetPerTick = budgetPerTick;
        _finder = new PathFinder(nav.Grid.CellCount);
    }

    /// <summary>Node expansions used in the current tick (diagnostics).</summary>
    public int UsedThisTick => _used;

    /// <summary>Searches completed since the game started (diagnostics, not state).</summary>
    public long SearchCount { get; private set; }

    public void BeginTick() => _used = 0;

    /// <summary>
    /// Finds a path unless the budget is spent. A search that starts within
    /// budget always completes, so even a very long path is never starved.
    /// </summary>
    public PathResult TryFind(int from, int to, List<int> path)
    {
        if (_used >= _budgetPerTick)
        {
            return PathResult.Deferred;
        }

        bool found = _finder.FindPath(_nav, from, to, path);
        _used += Math.Max(1, _finder.LastExpansions);
        SearchCount++;
        return found ? PathResult.Found : PathResult.Unreachable;
    }
}

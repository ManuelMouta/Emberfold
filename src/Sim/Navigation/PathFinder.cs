namespace Emberfold.Sim.Navigation;

/// <summary>
/// A* over the cell grid, 8 directions, no corner cutting.
/// </summary>
/// <remarks>
/// Built for many queries per second without garbage:
/// <list type="bullet">
/// <item>All working memory is allocated once and reused.</item>
/// <item>A generation counter invalidates old searches, so nothing is cleared between queries.</item>
/// <item>Costs are integers, which keeps results identical on every run.</item>
/// <item>Ties are broken towards nodes closer to the goal, which cuts expansions on open ground.</item>
/// </list>
/// One instance must only be used by one thread at a time.
/// </remarks>
public sealed class PathFinder
{
    // 181/128 approximates sqrt(2); 53/128 approximates sqrt(2) - 1.
    private const int DiagonalNumerator = 181;
    private const int DiagonalExtraNumerator = 53;
    private const int FixedShift = 7;

    private static readonly int[] OffsetX = [1, -1, 0, 0, 1, 1, -1, -1];
    private static readonly int[] OffsetY = [0, 0, 1, -1, 1, -1, 1, -1];

    private readonly int[] _cost;
    private readonly int[] _parent;
    private readonly uint[] _seen;
    private readonly uint[] _closed;
    private uint _generation;

    private long[] _heapKeys = new long[1024];
    private int[] _heapNodes = new int[1024];
    private int _heapCount;

    public PathFinder(int cellCount)
    {
        _cost = new int[cellCount];
        _parent = new int[cellCount];
        _seen = new uint[cellCount];
        _closed = new uint[cellCount];
    }

    /// <summary>Cells expanded by the last search. Useful for profiling.</summary>
    public int LastExpansions { get; private set; }

    /// <summary>
    /// Finds the cheapest path. On success <paramref name="path"/> holds the
    /// cell indices from start to goal, both included.
    /// </summary>
    public bool FindPath(NavMap nav, int start, int goal, List<int> path)
    {
        ArgumentNullException.ThrowIfNull(nav);
        ArgumentNullException.ThrowIfNull(path);

        path.Clear();
        LastExpansions = 0;

        if (!nav.Reachable(start, goal))
        {
            return false;
        }

        if (start == goal)
        {
            path.Add(start);
            return true;
        }

        NextGeneration();
        uint generation = _generation;
        int width = nav.Grid.Width;
        int height = nav.Grid.Height;
        int goalX = goal % width;
        int goalY = goal / width;
        int minCost = nav.MinCost;

        _heapCount = 0;
        _cost[start] = 0;
        _parent[start] = -1;
        _seen[start] = generation;
        Push(start, 0, Heuristic(start % width, start / width, goalX, goalY, minCost));

        while (_heapCount > 0)
        {
            int node = Pop();
            if (_closed[node] == generation)
            {
                continue;
            }

            _closed[node] = generation;
            LastExpansions++;

            if (node == goal)
            {
                BuildPath(goal, path);
                return true;
            }

            int x = node % width;
            int y = node / width;
            int nodeCost = _cost[node];

            for (int direction = 0; direction < 8; direction++)
            {
                int dx = OffsetX[direction];
                int dy = OffsetY[direction];
                int nx = x + dx;
                int ny = y + dy;
                if ((uint)nx >= (uint)width || (uint)ny >= (uint)height)
                {
                    continue;
                }

                int neighbour = (ny * width) + nx;
                if (_closed[neighbour] == generation)
                {
                    continue;
                }

                int cellCost = nav.CostAt(neighbour);
                if (cellCost == NavMap.Blocked)
                {
                    continue;
                }

                int step = cellCost;
                if (direction >= 4)
                {
                    // Diagonal: both orthogonal neighbours must be free.
                    if (nav.CostAt(node + dx) == NavMap.Blocked || nav.CostAt(node + (dy * width)) == NavMap.Blocked)
                    {
                        continue;
                    }

                    step = (cellCost * DiagonalNumerator) >> FixedShift;
                }

                int newCost = nodeCost + step;
                if (_seen[neighbour] == generation && newCost >= _cost[neighbour])
                {
                    continue;
                }

                _cost[neighbour] = newCost;
                _parent[neighbour] = node;
                _seen[neighbour] = generation;
                Push(neighbour, newCost, Heuristic(nx, ny, goalX, goalY, minCost));
            }
        }

        return false;
    }

    private static int Heuristic(int x, int y, int goalX, int goalY, int minCost)
    {
        int dx = Math.Abs(x - goalX);
        int dy = Math.Abs(y - goalY);
        int straight = Math.Max(dx, dy);
        int diagonal = Math.Min(dx, dy);
        return (minCost * straight) + ((minCost * DiagonalExtraNumerator * diagonal) >> FixedShift);
    }

    private void BuildPath(int goal, List<int> path)
    {
        for (int node = goal; node != -1; node = _parent[node])
        {
            path.Add(node);
        }

        path.Reverse();
    }

    private void NextGeneration()
    {
        _generation++;
        if (_generation == 0)
        {
            Array.Clear(_seen);
            Array.Clear(_closed);
            _generation = 1;
        }
    }

    /// <summary>Binary min-heap ordered by total estimate, then by larger cost so far.</summary>
    private void Push(int node, int costSoFar, int estimate)
    {
        if (_heapCount == _heapKeys.Length)
        {
            Array.Resize(ref _heapKeys, _heapCount * 2);
            Array.Resize(ref _heapNodes, _heapCount * 2);
        }

        long key = ((long)(costSoFar + estimate) << 32) | (uint)(int.MaxValue - costSoFar);
        int i = _heapCount++;
        while (i > 0)
        {
            int parent = (i - 1) >> 1;
            if (_heapKeys[parent] <= key)
            {
                break;
            }

            _heapKeys[i] = _heapKeys[parent];
            _heapNodes[i] = _heapNodes[parent];
            i = parent;
        }

        _heapKeys[i] = key;
        _heapNodes[i] = node;
    }

    private int Pop()
    {
        int result = _heapNodes[0];
        int last = --_heapCount;
        if (last > 0)
        {
            long key = _heapKeys[last];
            int node = _heapNodes[last];
            int i = 0;
            while (true)
            {
                int child = (i << 1) + 1;
                if (child >= last)
                {
                    break;
                }

                if (child + 1 < last && _heapKeys[child + 1] < _heapKeys[child])
                {
                    child++;
                }

                if (_heapKeys[child] >= key)
                {
                    break;
                }

                _heapKeys[i] = _heapKeys[child];
                _heapNodes[i] = _heapNodes[child];
                i = child;
            }

            _heapKeys[i] = key;
            _heapNodes[i] = node;
        }

        return result;
    }
}

namespace Banished2.Sim.Navigation;

/// <summary>
/// A small graph that estimates walking distances quickly, for decisions such
/// as "which task is closest" or "which stockpile". Each 32x32 chunk is split
/// into its connected areas (nodes); nodes in neighbouring chunks that touch
/// are linked. A* over a few hundred nodes is far cheaper than over 262 144
/// cells, and unlike a straight line it knows to go round a river or a hill.
/// </summary>
/// <remarks>
/// It depends only on the ground and on buildings (never on trees or rocks),
/// so it is a pure function of the map's topology: rebuilding it after loading
/// a game gives exactly the same graph as in the game that was saved. It is
/// therefore not saved. It rebuilds itself when <see cref="NavMap.TopologyVersion"/> changes.
/// </remarks>
public sealed class CoarseGraph
{
    // 181/128 approximates sqrt(2); 53/128 approximates sqrt(2) - 1.
    private const int DiagonalExtraNumerator = 53;
    private const int FixedShift = 7;

    private readonly NavMap _nav;
    private readonly int _width;
    private readonly int _height;
    private readonly int[] _nodeOfCell;
    private readonly int[] _queue;
    private readonly List<int> _centroidX = [];
    private readonly List<int> _centroidY = [];
    private readonly List<int> _averageCost = [];

    // A passable cell of each node, close to its centre (the centre itself may
    // be in water when the area is curved).
    private readonly List<int> _representative = [];
    private readonly List<int> _route = [];
    private int[] _parent = [];
    private readonly List<int> _edgeStart = [];
    private readonly List<int> _edgeTarget = [];
    private readonly List<int> _edgeWeight = [];
    private int _builtForVersion = -1;

    // A* working memory, reused between queries.
    private int[] _cost = [];
    private uint[] _seen = [];
    private uint[] _closed = [];
    private uint _generation;
    private long[] _heapKeys = new long[256];
    private int[] _heapNodes = new int[256];
    private int _heapCount;

    public CoarseGraph(NavMap nav)
    {
        _nav = nav;
        _width = nav.Grid.Width;
        _height = nav.Grid.Height;
        _nodeOfCell = new int[nav.Grid.CellCount];
        _queue = new int[World.WorldGrid.CellsPerChunk];
    }

    public int NodeCount => _centroidX.Count;

    public int EdgeCount => _edgeTarget.Count;

    /// <summary>
    /// Estimated cost of walking between two cells, in the same units as
    /// <see cref="PathFinder"/> (<see cref="NavMap.BaseCost"/> per cell of open ground). Returns
    /// <see cref="int.MaxValue"/> when the cells are not connected.
    /// </summary>
    public int Estimate(int fromCell, int toCell)
    {
        EnsureBuilt();
        if (!_nav.Reachable(fromCell, toCell))
        {
            return int.MaxValue;
        }

        int fromX = fromCell % _width;
        int fromY = fromCell / _width;
        int toX = toCell % _width;
        int toY = toCell / _width;

        // Close by, a straight line is as good as anything.
        int chunkDistance = Math.Max(
            Math.Abs((fromX >> World.WorldGrid.ChunkShift) - (toX >> World.WorldGrid.ChunkShift)),
            Math.Abs((fromY >> World.WorldGrid.ChunkShift) - (toY >> World.WorldGrid.ChunkShift)));
        int start = _nodeOfCell[fromCell];
        int goal = _nodeOfCell[toCell];
        if (chunkDistance <= 1 || start == goal || LineOfSight(fromCell, toCell))
        {
            return Octile(fromX, fromY, toX, toY) * NavMap.BaseCost;
        }

        if (!Search(start, goal, fromX, fromY, toX, toY))
        {
            // Connected at cell level only through corner contacts between chunks.
            return Octile(fromX, fromY, toX, toY) * NavMap.BaseCost;
        }

        return PulledLength(fromCell, toCell, goal);
    }

    /// <summary>
    /// Length of the coarse route after "string pulling": starting from the
    /// origin, jump to the farthest waypoint still in straight sight. Without
    /// this, zig-zagging through every chunk's centre overestimates distances
    /// by a third.
    /// </summary>
    private int PulledLength(int fromCell, int toCell, int goal)
    {
        _route.Clear();
        _route.Add(toCell);
        for (int node = goal; node >= 0; node = _parent[node])
        {
            _route.Add(_representative[node]);
        }

        _route.Add(fromCell);
        _route.Reverse();

        int total = 0;
        int current = 0;
        while (current < _route.Count - 1)
        {
            int next = current + 1;
            for (int candidate = _route.Count - 1; candidate > current + 1; candidate--)
            {
                if (LineOfSight(_route[current], _route[candidate]))
                {
                    next = candidate;
                    break;
                }
            }

            int a = _route[current];
            int b = _route[next];
            total += Octile(a % _width, a / _width, b % _width, b / _width) * NavMap.BaseCost;
            current = next;
        }

        return total;
    }

    /// <summary>True when the straight line between two cells crosses no impassable ground.</summary>
    private bool LineOfSight(int fromCell, int toCell)
    {
        int x0 = fromCell % _width;
        int y0 = fromCell / _width;
        int x1 = toCell % _width;
        int y1 = toCell / _width;
        int dx = Math.Abs(x1 - x0);
        int dy = -Math.Abs(y1 - y0);
        int sx = x0 < x1 ? 1 : -1;
        int sy = y0 < y1 ? 1 : -1;
        int error = dx + dy;
        while (true)
        {
            if (_nav.GroundCostAt((y0 * _width) + x0) == NavMap.Blocked)
            {
                return false;
            }

            if (x0 == x1 && y0 == y1)
            {
                return true;
            }

            int doubled = 2 * error;
            if (doubled >= dy)
            {
                error += dy;
                x0 += sx;
            }

            if (doubled <= dx)
            {
                error += dx;
                y0 += sy;
            }
        }
    }

    /// <summary>Straight-line (8 directions) distance in cells, scaled by 1 per straight step.</summary>
    public static int Octile(int x0, int y0, int x1, int y1)
    {
        int dx = Math.Abs(x0 - x1);
        int dy = Math.Abs(y0 - y1);
        return Math.Max(dx, dy) + ((Math.Min(dx, dy) * DiagonalExtraNumerator) >> FixedShift);
    }

    private void EnsureBuilt()
    {
        if (_builtForVersion != _nav.TopologyVersion)
        {
            Build();
            _builtForVersion = _nav.TopologyVersion;
        }
    }

    private void Build()
    {
        Array.Fill(_nodeOfCell, -1);
        _centroidX.Clear();
        _centroidY.Clear();
        _averageCost.Clear();
        _representative.Clear();
        _edgeStart.Clear();
        _edgeTarget.Clear();
        _edgeWeight.Clear();

        const int Size = World.WorldGrid.ChunkSize;
        int chunksX = _width / Size;
        int chunksY = _height / Size;

        // 1. Nodes: connected areas inside each chunk, numbered in chunk order.
        for (int chunkY = 0; chunkY < chunksY; chunkY++)
        {
            for (int chunkX = 0; chunkX < chunksX; chunkX++)
            {
                int x0 = chunkX * Size;
                int y0 = chunkY * Size;
                for (int y = y0; y < y0 + Size; y++)
                {
                    for (int x = x0; x < x0 + Size; x++)
                    {
                        int cell = (y * _width) + x;
                        if (_nodeOfCell[cell] < 0 && _nav.GroundCostAt(cell) != NavMap.Blocked)
                        {
                            FloodChunk(cell, x0, y0, _centroidX.Count);
                        }
                    }
                }
            }
        }

        // 2. Edges: nodes that touch across a chunk border, found in cell order.
        var neighbours = new List<int>[NodeCount];
        for (int i = 0; i < neighbours.Length; i++)
        {
            neighbours[i] = [];
        }

        for (int y = 0; y < _height; y++)
        {
            for (int x = 0; x < _width; x++)
            {
                int node = _nodeOfCell[(y * _width) + x];
                if (node < 0)
                {
                    continue;
                }

                if (x + 1 < _width && ((x + 1) % Size) == 0)
                {
                    Link(node, _nodeOfCell[(y * _width) + x + 1]);
                }

                if (y + 1 < _height && ((y + 1) % Size) == 0)
                {
                    Link(node, _nodeOfCell[((y + 1) * _width) + x]);
                }
            }
        }

        // 3. Flatten into compact arrays (adjacency in insertion order).
        for (int node = 0; node < NodeCount; node++)
        {
            _edgeStart.Add(_edgeTarget.Count);
            foreach (int other in neighbours[node])
            {
                _edgeTarget.Add(other);
                int distance = Octile(_centroidX[node], _centroidY[node], _centroidX[other], _centroidY[other]);
                _edgeWeight.Add(distance * (_averageCost[node] + _averageCost[other]) / 2);
            }
        }

        _edgeStart.Add(_edgeTarget.Count);

        _cost = new int[NodeCount];
        _parent = new int[NodeCount];
        _seen = new uint[NodeCount];
        _closed = new uint[NodeCount];
        _generation = 0;

        void Link(int a, int b)
        {
            if (b < 0 || a == b || neighbours[a].Contains(b))
            {
                return;
            }

            neighbours[a].Add(b);
            neighbours[b].Add(a);
        }
    }

    private void FloodChunk(int startCell, int x0, int y0, int node)
    {
        const int Size = World.WorldGrid.ChunkSize;
        int head = 0;
        int tail = 0;
        long sumX = 0;
        long sumY = 0;
        long sumCost = 0;
        _queue[tail++] = startCell;
        _nodeOfCell[startCell] = node;

        while (head < tail)
        {
            int cell = _queue[head++];
            int x = cell % _width;
            int y = cell / _width;
            sumX += x;
            sumY += y;
            sumCost += _nav.GroundCostAt(cell);

            if (x > x0)
            {
                Visit(cell - 1);
            }

            if (x < x0 + Size - 1)
            {
                Visit(cell + 1);
            }

            if (y > y0)
            {
                Visit(cell - _width);
            }

            if (y < y0 + Size - 1)
            {
                Visit(cell + _width);
            }
        }

        int centreX = (int)(sumX / tail);
        int centreY = (int)(sumY / tail);
        int representative = startCell;
        int bestDistance = int.MaxValue;
        for (int i = 0; i < tail; i++)
        {
            int cell = _queue[i];
            int distance = Octile(cell % _width, cell / _width, centreX, centreY);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                representative = cell;
            }
        }

        _centroidX.Add(representative % _width);
        _centroidY.Add(representative / _width);
        _representative.Add(representative);
        _averageCost.Add((int)(sumCost / tail));

        void Visit(int neighbour)
        {
            if (_nodeOfCell[neighbour] < 0 && _nav.GroundCostAt(neighbour) != NavMap.Blocked)
            {
                _nodeOfCell[neighbour] = node;
                _queue[tail++] = neighbour;
            }
        }
    }

    private bool Search(int start, int goal, int fromX, int fromY, int toX, int toY)
    {
        _generation++;
        if (_generation == 0)
        {
            Array.Clear(_seen);
            Array.Clear(_closed);
            _generation = 1;
        }

        uint generation = _generation;
        _heapCount = 0;
        int startCost = Octile(fromX, fromY, _centroidX[start], _centroidY[start]) * _averageCost[start];
        _cost[start] = startCost;
        _parent[start] = -1;
        _seen[start] = generation;
        Push(start, startCost + Heuristic(start, toX, toY));

        while (_heapCount > 0)
        {
            int node = Pop();
            if (_closed[node] == generation)
            {
                continue;
            }

            _closed[node] = generation;
            if (node == goal)
            {
                return true;
            }

            for (int e = _edgeStart[node]; e < _edgeStart[node + 1]; e++)
            {
                int other = _edgeTarget[e];
                if (_closed[other] == generation)
                {
                    continue;
                }

                int cost = _cost[node] + _edgeWeight[e];
                if (_seen[other] == generation && cost >= _cost[other])
                {
                    continue;
                }

                _cost[other] = cost;
                _parent[other] = node;
                _seen[other] = generation;
                Push(other, cost + Heuristic(other, toX, toY));
            }
        }

        return false;
    }

    private int Heuristic(int node, int toX, int toY) =>
        Octile(_centroidX[node], _centroidY[node], toX, toY) * NavMap.BaseCost;

    private void Push(int node, int priority)
    {
        if (_heapCount == _heapKeys.Length)
        {
            Array.Resize(ref _heapKeys, _heapCount * 2);
            Array.Resize(ref _heapNodes, _heapCount * 2);
        }

        long key = ((long)priority << 32) | (uint)node;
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

using System.Numerics;
using DotRecast.Core.Numerics;
using DotRecast.Detour;

/// <summary>
/// Our own path search and corner finder over the library's mesh. All of its working
/// space is made once, when the level loads, and nothing in it outlives a search.
/// </summary>
sealed class OwnSearch : DtNavMeshQuery
{
    struct Node { public long Polygon; public int Parent, HeapAt, Stamp; public float Cost, Total; public RcVec3f Position; }

    readonly DtNavMesh _mesh;
    readonly int[] _firstInTile;
    readonly Node[] _nodes;
    readonly int[] _heap;
    int _heapCount, _stamp;
    public int Visited { get; private set; }

    public OwnSearch(DtNavMesh mesh) : base(mesh)
    {
        _mesh = mesh;
        _firstInTile = new int[mesh.GetMaxTiles() + 1];
        for (int i = 0; i < mesh.GetMaxTiles(); i++) _firstInTile[i + 1] = _firstInTile[i] + (mesh.GetTile(i).data?.header.polyCount ?? 0);
        _nodes = new Node[_firstInTile[^1]];
        _heap = new int[_nodes.Length];
    }

    int IndexOf(long polygon) => _firstInTile[DtDetour.DecodePolyIdTile(polygon)] + DtDetour.DecodePolyIdPoly(polygon);

    /// <summary>Finds a path without jumps, giving up after looking at <paramref name="limit"/> places. Returns its length.</summary>
    public int FindWalking(long from, long to, RcVec3f start, RcVec3f goal, Span<long> path, int limit, out bool partial)
    {
        _stamp++;
        _heapCount = Visited = 0;
        int best = IndexOf(from), last = IndexOf(to);
        float nearest = RcVec3f.Distance(start, goal);
        _nodes[best] = new Node { Polygon = from, Parent = -1, HeapAt = -1, Stamp = _stamp, Position = start, Total = nearest };
        Push(best);
        while (_heapCount > 0 && Visited < limit)
        {
            int current = Pop();
            Visited++;
            if (current == last) { best = current; break; }
            ref Node node = ref _nodes[current];
            long parent = node.Parent < 0 ? 0 : _nodes[node.Parent].Polygon;
            _mesh.GetTileAndPolyByRefUnsafe(node.Polygon, out DtMeshTile tile, out DtPoly polygon);
            for (int link = polygon.firstLink; link != DtDetour.DT_NULL_LINK; link = tile.links[link].next)
            {
                long neighbour = tile.links[link].refs;
                if (neighbour == 0 || neighbour == parent) continue;
                int index = IndexOf(neighbour);
                ref Node next = ref _nodes[index];
                if (next.Stamp != _stamp)
                {
                    _mesh.GetTileAndPolyByRefUnsafe(neighbour, out DtMeshTile nextTile, out DtPoly nextPolygon);
                    if (nextPolygon.GetPolyType() == DtPolyTypes.DT_POLYTYPE_OFFMESH_CONNECTION) continue;
                    next = new Node { Polygon = neighbour, HeapAt = -1, Stamp = _stamp, Cost = float.MaxValue, Total = float.MaxValue };
                    GetEdgeMidPoint(node.Polygon, polygon, tile, neighbour, nextPolygon, nextTile, ref next.Position);
                }

                float cost = node.Cost + RcVec3f.Distance(node.Position, next.Position), left = 0;
                if (index == last) cost += RcVec3f.Distance(next.Position, goal);
                else left = RcVec3f.Distance(next.Position, goal);
                if (cost + left >= next.Total) continue;
                (next.Parent, next.Cost, next.Total) = (current, cost, cost + left);
                if (next.HeapAt < 0) Push(index); else Rise(next.HeapAt);
                if (left < nearest) (nearest, best) = (left, index);
            }
        }

        partial = best != last;
        int length = 1;
        for (int i = best; _nodes[i].Parent >= 0; i = _nodes[i].Parent) length++;
        int at = length;
        for (int i = best; i >= 0; i = _nodes[i].Parent) if (--at < path.Length) path[at] = _nodes[i].Polygon;
        return Math.Min(length, path.Length);
    }

    // Equal costs are settled by index, so the order never depends on earlier searches.
    bool Before(int a, int b) => _nodes[a].Total < _nodes[b].Total || (_nodes[a].Total == _nodes[b].Total && a < b);
    void Put(int at, int node) { _heap[at] = node; _nodes[node].HeapAt = at; }
    void Push(int node) { Put(_heapCount, node); Rise(_heapCount++); }

    void Rise(int at)
    {
        int node = _heap[at];
        for (int up = (at - 1) / 2; at > 0 && Before(node, _heap[up]); at = up, up = (at - 1) / 2) Put(at, _heap[up]);
        Put(at, node);
    }

    int Pop()
    {
        int top = _heap[0], node = _heap[--_heapCount], at = 0;
        _nodes[top].HeapAt = -1;
        if (_heapCount == 0) return top;
        while (at * 2 + 1 < _heapCount)
        {
            int child = at * 2 + 1;
            if (child + 1 < _heapCount && Before(_heap[child + 1], _heap[child])) child++;
            if (!Before(_heap[child], node)) break;
            Put(at, _heap[child]);
            at = child;
        }

        Put(at, node);
        return top;
    }

    /// <summary>
    /// Turns a path without jumps into as few straight legs as possible. An edge that
    /// touches the current corner is skipped, because it says nothing about direction.
    /// </summary>
    public int Straighten(RcVec3f start, RcVec3f goal, ReadOnlySpan<long> path, Span<Vector3> corners)
    {
        Vector3 apex = World.From(start), left = apex, right = apex;
        int count = 0, leftAt = 0, rightAt = 0;
        bool open = false;
        corners[count++] = apex;
        for (int i = 0; i < path.Length && count < corners.Length; i++)
        {
            Vector3 l = World.From(goal), r = l;
            if (i + 1 < path.Length)
            {
                GetPortalPoints(path[i], path[i + 1], out RcVec3f a, out RcVec3f b, out _, out _);
                (l, r) = (World.From(a), World.From(b));
                if (Touches(l, apex) || Touches(r, apex)) continue;
            }

            if (!open) { (left, right, leftAt, rightAt, open) = (l, r, i, i, true); continue; }
            if (Side(apex, right, r) <= 0)
            {
                if (Side(apex, left, r) <= 0) { Turn(left, leftAt, corners); continue; }
                (right, rightAt) = (r, i);
            }

            if (Side(apex, left, l) >= 0)
            {
                // The goal itself has no width, so it may lie exactly along the right side.
                double past = Side(apex, right, l);
                if (past > 0 || (past == 0 && l != r)) { Turn(right, rightAt, corners); continue; }
                (left, leftAt) = (l, i);
            }

            void Turn(Vector3 at, int index, Span<Vector3> corners) { corners[count++] = apex = at; open = false; i = index; }
        }

        if (count < corners.Length) corners[count++] = World.From(goal);
        return count;
    }

    static bool Touches(Vector3 a, Vector3 b) { float x = a.X - b.X, z = a.Z - b.Z; return x * x + z * z < 1e-6f; }
    static double Side(Vector3 a, Vector3 b, Vector3 c) => ((double)c.X - a.X) * ((double)b.Z - a.Z) - ((double)b.X - a.X) * ((double)c.Z - a.Z);
}

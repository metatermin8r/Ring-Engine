using System.Numerics;
using DotRecast.Core.Numerics;
using DotRecast.Detour;

namespace Engine.Core.Navigation;

/// <summary>Where a found path stops.</summary>
public enum PathEnd
{
    /// <summary>Partway, because there was no room for the rest. Search again from there.</summary>
    More,
    Goal,
    /// <summary>As near to the goal as anyone can get.</summary>
    Nearest,
}

/// <param name="IsJump">True if the next corner is reached by jumping from this one.</param>
/// <param name="Lift">If the next corner is reached by riding a lift from this one, the lift's place among the level's machines. Otherwise -1.</param>
public readonly record struct PathCorner(Vector3 Position, bool IsJump, int Lift = -1);

/// <param name="Length">How far it is to the end of the whole path, not just the corners that fitted.</param>
/// <param name="Reaches">True if the way gets to the goal, even if not all of its corners fitted.</param>
internal readonly record struct FoundPath(int CornerCount, PathEnd End, float Length, bool Reaches = false);

/// <summary>
/// Something no path may cross, such as a shut door: a rectangle seen from above,
/// between two heights. The navmesh is never cut for these. The search just will not
/// lead across one.
/// </summary>
/// <param name="Center">Its middle, as x and z.</param>
/// <param name="Across">Which way its width runs, as x and z, 1 long.</param>
internal readonly record struct PathBlock(Vector2 Center, Vector2 Across, float HalfWidth, float HalfDepth, float Bottom, float Top);

/// <summary>
/// Finds the way from one place to another. The library is only asked simple
/// questions. Its own search is slow on big levels, allocates memory, and can lead
/// people through walls: see /spikes/pathfinding-determinism. All working space is
/// made up front, and nothing in it outlives a search, so none of it is game state.
/// </summary>
internal sealed class PathFinder : DtNavMeshQuery
{
    /// <summary>Added to the length of each jump, so that walking is preferred when it is nearly as quick.</summary>
    private const float JumpCost = 2;

    /// <summary>What riding a lift costs, in meters of walking: the wait for it and the ride.</summary>
    private const float LiftCost = 12;

    /// <summary>The most pieces one search can lead through. Past that it stops partway.</summary>
    private const int MaxPieces = 2048;

    private readonly DtNavMesh _mesh;
    private readonly DtQueryDefaultFilter _filter = new();
    private readonly int[] _firstInTile;
    private readonly Node[] _nodes;
    private readonly int[] _open;
    private readonly long[] _path = new long[MaxPieces];
    private readonly long[] _crossed = new long[16];
    private readonly PathBlock[] _blocks = new PathBlock[Simulation.GameState.MaxDevices];
    private int _blockCount;
    private readonly int[] _closedLifts = new int[Simulation.GameState.MaxDevices];
    private int _closedLiftCount;
    private float _narrowest;
    private int _openCount;
    private int _search;

    public PathFinder(Navmesh mesh) : base(mesh.Mesh)
    {
        Navmesh = mesh;
        _mesh = mesh.Mesh;
        _firstInTile = new int[_mesh.GetMaxTiles() + 1];
        for (int i = 0; i < _mesh.GetMaxTiles(); i++)
        {
            _firstInTile[i + 1] = _firstInTile[i] + _mesh.GetTile(i).data.header.polyCount;
        }

        _nodes = new Node[_firstInTile[^1]];
        _open = new int[_nodes.Length];
    }

    public Navmesh Navmesh { get; }

    /// <summary>How many pieces the last search looked at, which is nearly all of what it costs.</summary>
    public int Visited { get; private set; }

    /// <summary>Says what no path may cross from now on. It is asked again every tick, because doors open and shut.</summary>
    public void SetBlocks(ReadOnlySpan<PathBlock> blocks)
    {
        _blockCount = Math.Min(blocks.Length, _blocks.Length);
        blocks[.._blockCount].CopyTo(_blocks);
    }

    /// <summary>Says which lifts whoever the next search is for cannot take, by each one's place among the level's machines.</summary>
    public void SetClosedLifts(ReadOnlySpan<int> machines)
    {
        _closedLiftCount = Math.Min(machines.Length, _closedLifts.Length);
        machines[.._closedLiftCount].CopyTo(_closedLifts);
    }

    /// <summary>
    /// Says how wide an edge between two pieces has to be for whoever the next search is
    /// for to go through it. 0 for anyone the navmesh was made to fit, who fits everywhere.
    /// </summary>
    /// <remarks>
    /// This is how someone wider than the navmesh was made for is kept out of gaps they
    /// would wedge in. The navmesh keeps no room for size, as Halo 2's does not, so the
    /// width of the edge crossed stands in for the width of the gap. An edge that crosses
    /// a gap at a slant is longer than the gap is wide, so now and then a gap is still
    /// tried that does not fit.
    /// </remarks>
    public void SetNarrowest(float width) => _narrowest = Math.Max(width, 0);

    /// <summary>True if the edge between two pieces of ground is too short for whoever this search is for.</summary>
    private bool IsTooNarrow(long from, long to)
    {
        GetPortalPoints(from, to, out RcVec3f left, out RcVec3f right, out int fromType, out int toType);
        if (fromType == DtPolyTypes.DT_POLYTYPE_OFFMESH_CONNECTION || toType == DtPolyTypes.DT_POLYTYPE_OFFMESH_CONNECTION)
        {
            // A jump or a lift has no width.
            return false;
        }

        float x = left.X - right.X;
        float z = left.Z - right.Z;
        return x * x + z * z < _narrowest * _narrowest;
    }

    /// <summary>
    /// True if walking straight from one place to another would cross something that
    /// is in the way. Starting inside it does not count, so that whoever is standing
    /// in a doorway as it shuts can still leave.
    /// </summary>
    private bool IsBlocked(Vector3 from, Vector3 to)
    {
        for (int i = 0; i < _blockCount; i++)
        {
            ref readonly PathBlock block = ref _blocks[i];
            if (Math.Max(from.Y, to.Y) < block.Bottom || Math.Min(from.Y, to.Y) > block.Top)
            {
                continue;
            }

            // Measured along and across the rectangle, where it is upright and centered.
            var deep = new Vector2(-block.Across.Y, block.Across.X);
            Vector2 start = new Vector2(from.X, from.Z) - block.Center;
            Vector2 end = new Vector2(to.X, to.Z) - block.Center;
            (float startAcross, float startDeep) = (Vector2.Dot(start, block.Across), Vector2.Dot(start, deep));
            (float endAcross, float endDeep) = (Vector2.Dot(end, block.Across), Vector2.Dot(end, deep));
            if (MathF.Abs(startAcross) < block.HalfWidth && MathF.Abs(startDeep) < block.HalfDepth)
            {
                continue;
            }

            // The part of the step that is between each pair of sides. If the two parts overlap, it goes through.
            float enter = 0;
            float leave = 1;
            if (Clip(startAcross, endAcross - startAcross, block.HalfWidth, ref enter, ref leave)
                && Clip(startDeep, endDeep - startDeep, block.HalfDepth, ref enter, ref leave))
            {
                return true;
            }
        }

        return false;

        static bool Clip(float start, float step, float half, ref float enter, ref float leave)
        {
            if (MathF.Abs(step) < 1e-6f)
            {
                return MathF.Abs(start) < half;
            }

            float a = (-half - start) / step;
            float b = (half - start) / step;
            enter = Math.Max(enter, Math.Min(a, b));
            leave = Math.Min(leave, Math.Max(a, b));
            return enter <= leave;
        }
    }

    /// <summary>Finds the nearest place to stand.</summary>
    /// <param name="piece">Which piece of the mesh it is on. Only means anything until the mesh changes.</param>
    public bool TryFindNearest(Vector3 point, Vector3 reach, out long piece, out Vector3 place)
    {
        FindNearestPoly(Navmesh.ToRecast(point), Navmesh.ToRecast(reach), _filter, out piece, out RcVec3f nearest, out _);
        place = Navmesh.ToNumerics(nearest);
        return piece != 0;
    }

    /// <summary>How much of a straight step can be walked before meeting a wall or a drop, from 0 to 1.</summary>
    public float FindClearPart(long piece, Vector3 from, Vector3 step)
    {
        Raycast(piece, Navmesh.ToRecast(from), Navmesh.ToRecast(from + step), _filter,
            out float part, out _, _crossed, out _, _crossed.Length);
        return Math.Min(part, 1);
    }

    /// <summary>Finds a path, as the corners to walk to one after another. Where it starts is not one of them.</summary>
    /// <param name="corners">Filled in from the start. The result says how many were used.</param>
    public FoundPath Find(long fromPiece, Vector3 from, long toPiece, Vector3 to, Span<PathCorner> corners)
    {
        int last = Search(fromPiece, from, toPiece, to, out bool reachesGoal);
        float length = _nodes[last].Cost;
        int count = CopyPath(last, out bool isWhole);
        if (!reachesGoal || !isWhole)
        {
            ClosestPointOnPoly(_path[count - 1], Navmesh.ToRecast(to), out RcVec3f nearest, out _);
            to = Navmesh.ToNumerics(nearest);
        }

        int cornerCount = 0;
        int legStart = 0;
        for (int i = 1; i < count; i++)
        {
            if (!IsJump(_path[i]))
            {
                continue;
            }

            // Walk to where the jump starts, then carry on from where it lands.
            GetPortalPoints(_path[i - 1], _path[i], out RcVec3f start, out _, out _, out _);
            GetPortalPoints(_path[i], _path[i + 1], out RcVec3f end, out _, out _, out _);
            if (!AddLeg(from, Navmesh.ToNumerics(start), _path.AsSpan(legStart..i), corners[..^1], ref cornerCount))
            {
                return new FoundPath(cornerCount, PathEnd.More, length, reachesGoal && isWhole);
            }

            from = Navmesh.ToNumerics(end);
            int lift = FindLift(_path[i]);
            corners[cornerCount - 1] = corners[cornerCount - 1] with { IsJump = lift < 0, Lift = lift };
            corners[cornerCount++] = new PathCorner(from, false);
            legStart = i + 1;
        }

        bool fits = AddLeg(from, to, _path.AsSpan(legStart..count), corners, ref cornerCount);
        return new FoundPath(cornerCount, !fits || !isWhole ? PathEnd.More : reachesGoal ? PathEnd.Goal : PathEnd.Nearest, length, reachesGoal && isWhole);
    }

    private bool IsJump(long piece)
    {
        _mesh.GetTileAndPolyByRefUnsafe(piece, out _, out DtPoly found);
        return found.GetPolyType() == DtPolyTypes.DT_POLYTYPE_OFFMESH_CONNECTION;
    }

    /// <summary>Which lift a link is a ride on: its place among the level's machines, or -1 if the link is a jump.</summary>
    private int FindLift(long piece)
    {
        _mesh.GetTileAndPolyByRefUnsafe(piece, out DtMeshTile tile, out DtPoly found);
        return (found.flags & Navmesh.LiftFlag) == 0
            ? -1
            : tile.data.offMeshCons[DtDetour.DecodePolyIdPoly(piece) - tile.data.header.offMeshBase].userId;
    }

    // ---- Which pieces to go through: an A* search ----

    private int IndexOf(long piece) => _firstInTile[DtDetour.DecodePolyIdTile(piece)] + DtDetour.DecodePolyIdPoly(piece);

    /// <summary>Returns the last piece of the way to the goal, or of the way to the nearest place to it.</summary>
    private int Search(long from, Vector3 start, long to, Vector3 goal, out bool reachesGoal)
    {
        _search++;
        _openCount = 0;
        Visited = 0;
        int last = IndexOf(to);
        int best = IndexOf(from);
        float nearest = Vector3.Distance(start, goal);
        _nodes[best] = new Node { Piece = from, Parent = -1, Search = _search, Position = start, Total = nearest };
        Open(best);
        while (_openCount > 0)
        {
            int current = TakeBest();
            Visited++;
            if (current == last)
            {
                reachesGoal = true;
                return current;
            }

            Node node = _nodes[current];
            long cameFrom = node.Parent < 0 ? 0 : _nodes[node.Parent].Piece;
            _mesh.GetTileAndPolyByRefUnsafe(node.Piece, out DtMeshTile tile, out DtPoly piece);
            for (int link = piece.firstLink; link != DtDetour.DT_NULL_LINK; link = tile.links[link].next)
            {
                long neighbor = tile.links[link].refs;
                if (neighbor == 0 || neighbor == cameFrom)
                {
                    continue;
                }

                // Out of the piece it starts in, any edge will do: it is there already, however it got there.
                if (_narrowest > 0 && node.Parent >= 0 && IsTooNarrow(node.Piece, neighbor))
                {
                    continue;
                }

                int index = IndexOf(neighbor);
                ref Node next = ref _nodes[index];
                if (next.Search != _search)
                {
                    // Every piece is judged by the middle of the edge it was first reached through.
                    _mesh.GetTileAndPolyByRefUnsafe(neighbor, out DtMeshTile nextTile, out DtPoly nextPiece);
                    RcVec3f middle = default;
                    GetEdgeMidPoint(node.Piece, piece, tile, neighbor, nextPiece, nextTile, ref middle);
                    Vector3 position = Navmesh.ToNumerics(middle);
                    // A lift's own shaft is in nobody's way when the lift is what they are taking.
                    bool isLift = (nextPiece.flags & Navmesh.LiftFlag) != 0;
                    if (isLift && _closedLiftCount > 0 && _closedLifts.AsSpan(0, _closedLiftCount).Contains(FindLift(neighbor)))
                    {
                        // It cannot take this lift, so the lift leads nowhere.
                        continue;
                    }

                    if (_blockCount > 0 && !isLift && !node.IsLift && (IsBlocked(node.Position, position) || (index == last && IsBlocked(position, goal))))
                    {
                        // A shut door is in the way of coming in by this edge. The piece is left as if it had
                        // not been seen, so that it is judged afresh if it is reached by another edge.
                        continue;
                    }

                    next = new Node
                    {
                        Piece = neighbor,
                        Parent = -1,
                        OpenAt = -1,
                        Search = _search,
                        IsJump = nextPiece.GetPolyType() == DtPolyTypes.DT_POLYTYPE_OFFMESH_CONNECTION,
                        IsLift = isLift,
                        Position = position,
                        Cost = float.MaxValue,
                        Total = float.MaxValue,
                    };
                }
                else if (_blockCount > 0 && !next.IsLift && !node.IsLift && IsBlocked(node.Position, next.Position))
                {
                    continue;
                }

                float cost = node.Cost + Vector3.Distance(node.Position, next.Position) + (next.IsLift ? LiftCost : next.IsJump ? JumpCost : 0);
                float left = Vector3.Distance(next.Position, goal);
                if (index == last)
                {
                    cost += left;
                    left = 0;
                }

                if (cost + left >= next.Total)
                {
                    continue;
                }

                next.Parent = current;
                next.Cost = cost;
                next.Total = cost + left;
                if (next.OpenAt < 0)
                {
                    Open(index);
                }
                else
                {
                    Rise(next.OpenAt);
                }

                if (left < nearest && !next.IsJump)
                {
                    nearest = left;
                    best = index;
                }
            }
        }

        reachesGoal = false;
        return best;
    }

    /// <summary>Lists the pieces from the start to the given one. If there is no room for all of them, leaves off the end.</summary>
    private int CopyPath(int last, out bool isWhole)
    {
        int length = 0;
        for (int i = last; i >= 0; i = _nodes[i].Parent)
        {
            length++;
        }

        isWhole = length <= _path.Length;
        int at = length;
        for (int i = last; i >= 0; i = _nodes[i].Parent)
        {
            if (--at < _path.Length)
            {
                _path[at] = _nodes[i].Piece;
            }
        }

        length = Math.Min(length, _path.Length);
        return IsJump(_path[length - 1]) ? length - 1 : length;
    }

    // Equal costs are settled by number, so the order never depends on earlier searches.
    private bool IsBetter(int a, int b) =>
        _nodes[a].Total < _nodes[b].Total || (_nodes[a].Total == _nodes[b].Total && a < b);

    private void Put(int at, int node)
    {
        _open[at] = node;
        _nodes[node].OpenAt = at;
    }

    private void Open(int node)
    {
        Put(_openCount, node);
        Rise(_openCount++);
    }

    private void Rise(int at)
    {
        int node = _open[at];
        while (at > 0 && IsBetter(node, _open[(at - 1) / 2]))
        {
            Put(at, _open[(at - 1) / 2]);
            at = (at - 1) / 2;
        }

        Put(at, node);
    }

    private int TakeBest()
    {
        int best = _open[0];
        int moved = _open[--_openCount];
        _nodes[best].OpenAt = -1;
        if (_openCount == 0)
        {
            return best;
        }

        int at = 0;
        while (at * 2 + 1 < _openCount)
        {
            int child = at * 2 + 1;
            if (child + 1 < _openCount && IsBetter(_open[child + 1], _open[child]))
            {
                child++;
            }

            if (!IsBetter(_open[child], moved))
            {
                break;
            }

            Put(at, _open[child]);
            at = child;
        }

        Put(at, moved);
        return best;
    }

    // ---- Which corners to turn at: pulling the path tight, like a string ----

    /// <summary>
    /// Adds the corners of a path with no jumps in it, ending with its goal. Keeps
    /// the widest view from the last corner through the edges ahead, and turns
    /// wherever that view closes. Returns false if there was no room for all of them.
    /// </summary>
    private bool AddLeg(Vector3 from, Vector3 to, ReadOnlySpan<long> pieces, Span<PathCorner> corners, ref int count)
    {
        Vector3 corner = from;
        Vector3 left = from;
        Vector3 right = from;
        int leftAt = 0;
        int rightAt = 0;
        bool hasView = false;
        for (int i = 0; i < pieces.Length; i++)
        {
            if (count == corners.Length)
            {
                return false;
            }

            Vector3 nextLeft = to;
            Vector3 nextRight = to;
            bool isGoal = i == pieces.Length - 1;
            if (!isGoal)
            {
                GetPortalPoints(pieces[i], pieces[i + 1], out RcVec3f a, out RcVec3f b, out _, out _);
                nextLeft = Navmesh.ToNumerics(a);
                nextRight = Navmesh.ToNumerics(b);
                if (IsSamePlace(nextLeft, corner) || IsSamePlace(nextRight, corner))
                {
                    // An edge that touches the corner says nothing about which way to go. Neighboring
                    // tiles round it differently, and that tiny gap must not be taken for a direction.
                    continue;
                }
            }

            if (!hasView)
            {
                (left, right, leftAt, rightAt, hasView) = (nextLeft, nextRight, i, i, true);
                continue;
            }

            if (Side(corner, right, nextRight) <= 0)
            {
                // The goal has no width, so it may lie exactly along either side, and where two pieces meet
                // it is often a hair beyond one. That must not send anyone round the end of the edge and back.
                double over = Side(corner, left, nextRight);
                if (isGoal ? over < -GoalSlack * Flat(left - corner) : over <= 0)
                {
                    corners[count++] = new PathCorner(left, false);
                    (corner, i, hasView) = (left, leftAt, false);
                    continue;
                }

                (right, rightAt) = (nextRight, i);
            }

            if (Side(corner, left, nextLeft) >= 0)
            {
                double past = Side(corner, right, nextLeft);
                if (isGoal ? past > GoalSlack * Flat(right - corner) : past >= 0)
                {
                    corners[count++] = new PathCorner(right, false);
                    (corner, i, hasView) = (right, rightAt, false);
                    continue;
                }

                (left, leftAt) = (nextLeft, i);
            }
        }

        if (count == corners.Length)
        {
            return false;
        }

        corners[count++] = new PathCorner(to, false);
        return true;
    }

    /// <summary>How far outside the view from the last corner a goal may be and still be walked straight to.</summary>
    private const double GoalSlack = 0.002;

    /// <summary>How long something is, seen from above.</summary>
    private static double Flat(Vector3 value) => Math.Sqrt((double)value.X * value.X + (double)value.Z * value.Z);

    private static bool IsSamePlace(Vector3 a, Vector3 b)
    {
        float x = a.X - b.X;
        float z = a.Z - b.Z;
        return x * x + z * z < 1e-6f;
    }

    /// <summary>Which side of the line from a to b a point is on, seen from above. Below 0 is the left.</summary>
    private static double Side(Vector3 a, Vector3 b, Vector3 point) =>
        ((double)point.X - a.X) * ((double)b.Z - a.Z) - ((double)b.X - a.X) * ((double)point.Z - a.Z);

    /// <summary>What a search knows about one piece of the mesh.</summary>
    private struct Node
    {
        public long Piece;

        /// <summary>The piece it was reached from, or -1 for the start.</summary>
        public int Parent;

        /// <summary>Its place in the list of pieces still to look at, or -1.</summary>
        public int OpenAt;

        /// <summary>The search this belongs to. Anything older is as good as blank.</summary>
        public int Search;

        public bool IsJump;

        /// <summary>True for a jump that is really a ride on a lift.</summary>
        public bool IsLift;
        public Vector3 Position;
        public float Cost;

        /// <summary>The cost so far plus the least that could be left.</summary>
        public float Total;
    }
}

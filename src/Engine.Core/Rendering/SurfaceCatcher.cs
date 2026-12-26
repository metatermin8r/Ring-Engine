using System.Numerics;

namespace Engine.Core.Rendering;

/// <summary>One corner of a piece of a mark, laid on a surface.</summary>
/// <param name="Position">Where it is in the level.</param>
/// <param name="Place">Where it is across the mark: -1 to 1 each way, from the middle.</param>
internal readonly record struct SurfaceCorner(Vector3 Position, Vector2 Place);

/// <summary>
/// The surfaces that never move: a level's walls and floors and its scenery. A mark
/// such as a bullet hole lies on them, so it finds the surfaces under a mark and cuts
/// them to the mark's square. And a shadow stops at them, so it finds the ones in the
/// box a shadow is cast through. It is only for drawing, and is never changed once made.
/// </summary>
internal sealed class SurfaceCatcher
{
    /// <summary>A surface turned further than this from the way a mark faces is not part of what the mark lies on: 60 degrees.</summary>
    private const float MarkFacing = 0.5f;

    private readonly Vector3[] _corners;
    private readonly Vector3[] _normals;
    private readonly int[]? _owners;
    private readonly TriangleTree _tree;
    private readonly List<int> _found = [];

    /// <summary>A corner of a surface while it is being cut: where it is, and where that is measured from the mark.</summary>
    private struct Piece
    {
        public Vector3 Position;

        /// <summary>Across, up, and how far behind the mark, from its middle.</summary>
        public Vector3 Mark;
    }

    /// <param name="corners">Three for each triangle.</param>
    /// <param name="owners">For each triangle, a number for the thing it is part of, or -1 for the level itself. Null if none of that matters.</param>
    public SurfaceCatcher(List<Vector3> corners, List<int>? owners = null)
    {
        _corners = [.. corners];
        _owners = owners is null ? null : [.. owners];
        _normals = new Vector3[_corners.Length / 3];
        for (int i = 0; i < _normals.Length; i++)
        {
            Vector3 cross = Vector3.Cross(_corners[i * 3 + 1] - _corners[i * 3], _corners[i * 3 + 2] - _corners[i * 3]);
            _normals[i] = cross.LengthSquared() > 1e-12f ? Vector3.Normalize(cross) : Vector3.Zero;
        }

        _tree = new TriangleTree(_corners, new float[_normals.Length]);
    }

    public bool IsEmpty => _normals.Length == 0;

    /// <summary>Adds the three corners of every triangle that might be inside a box, uncut.</summary>
    /// <param name="skip">The number of a thing whose own triangles are left out, or -1 to leave none out.</param>
    public void FindIn(Vector3 low, Vector3 high, int skip, List<Vector3> corners)
    {
        _found.Clear();
        _tree.FindInBox(low, high, _found);
        foreach (int triangle in _found)
        {
            if (skip >= 0 && _owners is not null && _owners[triangle] == skip)
            {
                continue;
            }

            corners.Add(_corners[triangle * 3]);
            corners.Add(_corners[triangle * 3 + 1]);
            corners.Add(_corners[triangle * 3 + 2]);
        }
    }

    /// <summary>
    /// Finds the surfaces a flat mark lies on, such as a bullet hole, and adds three corners
    /// for each triangle of it. The mark is a square, and whatever it lies on is cut to that
    /// square, so it bends over a step and stops at an edge. A surface that faces well away
    /// from the mark, such as the wall at the end of a floor, is left out.
    /// </summary>
    /// <param name="center">The middle of the mark, on a surface.</param>
    /// <param name="across">Along the mark, one meter long.</param>
    /// <param name="up">Along the mark and square to <paramref name="across"/>.</param>
    /// <param name="toward">The way the mark faces: out of the surface.</param>
    /// <param name="half">Half the width of the mark.</param>
    /// <param name="depth">How far in front of the middle, or behind it, a surface may be and still take the mark.</param>
    public void Lay(Vector3 center, Vector3 across, Vector3 up, Vector3 toward, float half, float depth, List<SurfaceCorner> corners)
    {
        // A box round the mark's box, square to the level.
        var low = new Vector3(float.MaxValue);
        var high = new Vector3(float.MinValue);
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = center + across * ((i & 1) == 0 ? -half : half) + up * ((i & 2) == 0 ? -half : half) - toward * ((i & 4) == 0 ? -depth : depth);
            (low, high) = (Vector3.Min(low, corner), Vector3.Max(high, corner));
        }

        _found.Clear();
        _tree.FindInBox(low, high, _found);
        Span<Piece> first = stackalloc Piece[16];
        Span<Piece> second = stackalloc Piece[16];
        foreach (int triangle in _found)
        {
            if (Vector3.Dot(_normals[triangle], toward) < MarkFacing)
            {
                continue;
            }

            for (int i = 0; i < 3; i++)
            {
                Vector3 offset = _corners[triangle * 3 + i] - center;
                first[i] = new Piece
                {
                    Position = _corners[triangle * 3 + i],
                    Mark = new Vector3(Vector3.Dot(offset, across), Vector3.Dot(offset, up), -Vector3.Dot(offset, toward)),
                };
            }

            // Cut to the sides of the box, then to its ends.
            int count = Cut(first, 3, second, 0, -half, keepsMore: true);
            count = Cut(second, count, first, 0, half, keepsMore: false);
            count = Cut(first, count, second, 1, -half, keepsMore: true);
            count = Cut(second, count, first, 1, half, keepsMore: false);
            count = Cut(first, count, second, 2, -depth, keepsMore: true);
            count = Cut(second, count, first, 2, depth, keepsMore: false);

            // What is left is a flat shape, added as triangles that share its first corner.
            for (int i = 1; i + 1 < count; i++)
            {
                corners.Add(new SurfaceCorner(first[0].Position, new Vector2(first[0].Mark.X, first[0].Mark.Y) / half));
                corners.Add(new SurfaceCorner(first[i].Position, new Vector2(first[i].Mark.X, first[i].Mark.Y) / half));
                corners.Add(new SurfaceCorner(first[i + 1].Position, new Vector2(first[i + 1].Mark.X, first[i + 1].Mark.Y) / half));
            }
        }
    }

    /// <summary>Keeps the part of a flat shape on one side of a line across the box. Returns how many corners are left.</summary>
    /// <param name="axis">0 for across, 1 for up, 2 for behind the mark.</param>
    /// <param name="keepsMore">True to keep what is past the limit, false to keep what is short of it.</param>
    private static int Cut(ReadOnlySpan<Piece> from, int count, Span<Piece> to, int axis, float limit, bool keepsMore)
    {
        int kept = 0;
        for (int i = 0; i < count && kept + 2 <= to.Length; i++)
        {
            Piece here = from[i];
            Piece next = from[(i + 1) % count];
            float one = keepsMore ? here.Mark[axis] - limit : limit - here.Mark[axis];
            float other = keepsMore ? next.Mark[axis] - limit : limit - next.Mark[axis];
            if (one >= 0)
            {
                to[kept++] = here;
            }

            if ((one >= 0) != (other >= 0))
            {
                // Where the edge crosses the limit.
                float share = one / (one - other);
                to[kept++] = new Piece
                {
                    Position = Vector3.Lerp(here.Position, next.Position, share),
                    Mark = Vector3.Lerp(here.Mark, next.Mark, share),
                };
            }
        }

        return kept;
    }
}

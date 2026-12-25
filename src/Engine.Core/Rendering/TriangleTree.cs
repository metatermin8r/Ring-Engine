using System.Numerics;

namespace Engine.Core.Rendering;

/// <summary>Where a line met a triangle.</summary>
/// <param name="Triangle">Which triangle, counted as they were given.</param>
/// <param name="Distance">How far along the line.</param>
/// <param name="Second">How much of the way from the triangle's first corner to its second.</param>
/// <param name="Third">How much of the way from its first corner to its third.</param>
/// <param name="IsBack">True if the line met the side that is not drawn.</param>
internal readonly record struct TreeHit(int Triangle, float Distance, float Second, float Third, bool IsBack);

/// <summary>
/// A level's triangles sorted into boxes within boxes, so that a line can be tested
/// against a few of them and not all. Made once and never changed, so any number of
/// threads can ask it things at once. It is for baking light, and for lighting what
/// moves by the baked light under it. The simulation never uses it: it tests lines
/// against a level's collision, which is another set of triangles.
/// </summary>
internal sealed class TriangleTree
{
    private const int LeafSize = 4;

    // The triangles, in the order the boxes hold them: a corner and the two edges out of it.
    private readonly Vector3[] _corner;
    private readonly Vector3[] _edge1;
    private readonly Vector3[] _edge2;
    private readonly float[] _through;
    private readonly int[] _original;
    private readonly List<Node> _nodes = [];
    private readonly Node[] _tree;

    private struct Node
    {
        public Vector3 Low;
        public Vector3 High;
        public int Left;
        public int Right;
        public int First;
        public int Count;
    }

    /// <param name="corners">Three for each triangle.</param>
    /// <param name="through">For each triangle, how much light passes through it: 0 for none, 1 for all.</param>
    public TriangleTree(ReadOnlySpan<Vector3> corners, ReadOnlySpan<float> through)
    {
        int count = through.Length;
        (_corner, _edge1, _edge2, _through, _original) = (new Vector3[count], new Vector3[count], new Vector3[count], new float[count], new int[count]);
        var order = new int[count];
        var middles = new Vector3[count];
        var lows = new Vector3[count];
        var highs = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            (Vector3 a, Vector3 b, Vector3 c) = (corners[i * 3], corners[i * 3 + 1], corners[i * 3 + 2]);
            order[i] = i;
            lows[i] = Vector3.Min(a, Vector3.Min(b, c));
            highs[i] = Vector3.Max(a, Vector3.Max(b, c));
            middles[i] = (lows[i] + highs[i]) * 0.5f;
        }

        if (count > 0)
        {
            Split(order, 0, count, middles, lows, highs);
        }

        _tree = [.. _nodes];

        for (int i = 0; i < count; i++)
        {
            int from = order[i];
            (_corner[i], _edge1[i], _edge2[i]) = (corners[from * 3], corners[from * 3 + 1] - corners[from * 3], corners[from * 3 + 2] - corners[from * 3]);
            (_through[i], _original[i]) = (through[from], from);
        }
    }

    private int Split(int[] order, int first, int count, Vector3[] middles, Vector3[] lows, Vector3[] highs)
    {
        var node = new Node { Low = new Vector3(float.MaxValue), High = new Vector3(float.MinValue), First = first, Count = count };
        var middleLow = new Vector3(float.MaxValue);
        var middleHigh = new Vector3(float.MinValue);
        for (int i = first; i < first + count; i++)
        {
            node.Low = Vector3.Min(node.Low, lows[order[i]]);
            node.High = Vector3.Max(node.High, highs[order[i]]);
            middleLow = Vector3.Min(middleLow, middles[order[i]]);
            middleHigh = Vector3.Max(middleHigh, middles[order[i]]);
        }

        int index = _nodes.Count;
        _nodes.Add(node);
        if (count <= LeafSize)
        {
            return index;
        }

        // Halved along the longest side, by count, so that the tree is never deeper than it need be.
        Vector3 size = middleHigh - middleLow;
        int axis = size.X >= size.Y && size.X >= size.Z ? 0 : size.Y >= size.Z ? 1 : 2;
        Array.Sort(order, first, count, Comparer<int>.Create((a, b) =>
        {
            int byPlace = middles[a][axis].CompareTo(middles[b][axis]);
            return byPlace != 0 ? byPlace : a.CompareTo(b);
        }));
        int half = count / 2;
        node.Count = 0;
        node.Left = Split(order, first, half, middles, lows, highs);
        node.Right = Split(order, first + half, count - half, middles, lows, highs);
        _nodes[index] = node;
        return index;
    }

    /// <summary>
    /// How much light gets along a line: 1 if nothing is in the way, 0 if something solid is,
    /// and in between if only things that let some light through are.
    /// </summary>
    /// <param name="direction">One meter long.</param>
    public float FindLightAlong(Vector3 from, Vector3 direction, float distance)
    {
        if (_tree.Length == 0)
        {
            return 1;
        }

        Vector3 inverse = Invert(direction);
        Span<int> stack = stackalloc int[64];
        int depth = 0;
        stack[depth++] = 0;
        float light = 1;
        while (depth > 0)
        {
            ref readonly Node node = ref _tree[stack[--depth]];
            if (!MeetsBox(node, from, inverse, distance))
            {
                continue;
            }

            if (node.Count == 0)
            {
                stack[depth++] = node.Left;
                stack[depth++] = node.Right;
                continue;
            }

            for (int i = node.First; i < node.First + node.Count; i++)
            {
                if (Meets(i, from, direction, distance, out _, out _, out _, out _))
                {
                    light *= _through[i];
                    if (light <= 0)
                    {
                        return 0;
                    }
                }
            }
        }

        return light;
    }

    /// <summary>Adds every triangle that might reach into a box: those whose own boxes do. Counted as they were given.</summary>
    public void FindInBox(Vector3 low, Vector3 high, List<int> found)
    {
        if (_tree.Length == 0)
        {
            return;
        }

        Span<int> stack = stackalloc int[64];
        int depth = 0;
        stack[depth++] = 0;
        while (depth > 0)
        {
            ref readonly Node node = ref _tree[stack[--depth]];
            if (node.Low.X > high.X || node.Low.Y > high.Y || node.Low.Z > high.Z
                || node.High.X < low.X || node.High.Y < low.Y || node.High.Z < low.Z)
            {
                continue;
            }

            if (node.Count == 0)
            {
                stack[depth++] = node.Left;
                stack[depth++] = node.Right;
                continue;
            }

            for (int i = node.First; i < node.First + node.Count; i++)
            {
                (Vector3 a, Vector3 b, Vector3 c) = (_corner[i], _corner[i] + _edge1[i], _corner[i] + _edge2[i]);
                Vector3 least = Vector3.Min(a, Vector3.Min(b, c));
                Vector3 most = Vector3.Max(a, Vector3.Max(b, c));
                if (least.X <= high.X && least.Y <= high.Y && least.Z <= high.Z && most.X >= low.X && most.Y >= low.Y && most.Z >= low.Z)
                {
                    found.Add(_original[i]);
                }
            }
        }
    }

    /// <summary>The first solid triangle along a line. Ones that let light through are not counted.</summary>
    /// <param name="direction">One meter long.</param>
    public bool TryFindFirst(Vector3 from, Vector3 direction, float distance, out TreeHit hit)
    {
        hit = default;
        if (_tree.Length == 0)
        {
            return false;
        }

        Vector3 inverse = Invert(direction);
        Span<int> stack = stackalloc int[64];
        int depth = 0;
        stack[depth++] = 0;
        bool found = false;
        while (depth > 0)
        {
            ref readonly Node node = ref _tree[stack[--depth]];
            if (!MeetsBox(node, from, inverse, distance))
            {
                continue;
            }

            if (node.Count == 0)
            {
                stack[depth++] = node.Left;
                stack[depth++] = node.Right;
                continue;
            }

            for (int i = node.First; i < node.First + node.Count; i++)
            {
                if (_through[i] <= 0 && Meets(i, from, direction, distance, out float along, out float second, out float third, out bool isBack))
                {
                    (hit, distance, found) = (new TreeHit(_original[i], along, second, third, isBack), along, true);
                }
            }
        }

        return found;
    }

    private static Vector3 Invert(Vector3 direction)
    {
        // A line that runs exactly along an axis would divide by nothing.
        const float Least = 1e-20f;
        return new Vector3(
            1 / (MathF.Abs(direction.X) < Least ? Least : direction.X),
            1 / (MathF.Abs(direction.Y) < Least ? Least : direction.Y),
            1 / (MathF.Abs(direction.Z) < Least ? Least : direction.Z));
    }

    private static bool MeetsBox(in Node node, Vector3 from, Vector3 inverse, float distance)
    {
        Vector3 one = (node.Low - from) * inverse;
        Vector3 other = (node.High - from) * inverse;
        Vector3 near = Vector3.Min(one, other);
        Vector3 far = Vector3.Max(one, other);
        float enters = MathF.Max(MathF.Max(near.X, near.Y), MathF.Max(near.Z, 0));
        float leaves = MathF.Min(MathF.Min(far.X, far.Y), MathF.Min(far.Z, distance));
        return enters <= leaves;
    }

    private bool Meets(int index, Vector3 from, Vector3 direction, float distance, out float along, out float second, out float third, out bool isBack)
    {
        (along, second, third, isBack) = (0, 0, 0, false);
        Vector3 edge1 = _edge1[index];
        Vector3 edge2 = _edge2[index];
        Vector3 across = Vector3.Cross(direction, edge2);
        float facing = Vector3.Dot(edge1, across);
        if (MathF.Abs(facing) < 1e-12f)
        {
            return false;
        }

        float scale = 1 / facing;
        Vector3 offset = from - _corner[index];
        second = Vector3.Dot(offset, across) * scale;
        if (second < 0 || second > 1)
        {
            return false;
        }

        Vector3 other = Vector3.Cross(offset, edge1);
        third = Vector3.Dot(direction, other) * scale;
        if (third < 0 || second + third > 1)
        {
            return false;
        }

        along = Vector3.Dot(edge2, other) * scale;
        isBack = facing < 0;
        return along > 0 && along < distance;
    }
}

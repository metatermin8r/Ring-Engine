using System.Numerics;
using Engine.Core.Tags;

namespace Engine.Core.Rendering;

/// <summary>One corner of a piece of shadow, laid on a surface.</summary>
/// <param name="Position">Where it is in the level.</param>
/// <param name="Place">Where it is across the outline that casts it: -1 to 1 each way, from the middle.</param>
/// <param name="Strength">How dark the shadow is here, from 0 to 1.</param>
internal readonly record struct ShadowCorner(Vector3 Position, Vector2 Place, float Strength);

/// <summary>
/// Surfaces a shadow can fall on. One holds a level's walls and floors and its scenery.
/// Others each hold the part of a moving thing's model that one bone carries, as the
/// model was made, and are told where that bone is each time. It finds the surfaces
/// behind something, seen from its light, and cuts them to the shape of the box its
/// shadow is cast in. It is only for drawing, and is never changed once made.
/// </summary>
internal sealed class ShadowCatcher
{
    /// <summary>A surface turned less than this toward the light takes no shadow: it is in its own.</summary>
    private const float LeastFacing = 0.02f;

    /// <summary>A surface turned further than this from the way a mark faces is not part of what the mark lies on: 60 degrees.</summary>
    private const float MarkFacing = 0.5f;

    private readonly Vector3[] _corners;
    private readonly Vector3[] _normals;
    private readonly int[] _owners;
    private readonly TriangleTree _tree;
    private readonly List<int> _found = [];

    /// <summary>A corner of a surface while it is being cut: where it is, and where that is measured from the light.</summary>
    private struct Piece
    {
        public Vector3 Position;

        /// <summary>Across, up, and how far along the light's path, from the middle of what casts the shadow.</summary>
        public Vector3 Light;
    }

    /// <param name="corners">Three for each triangle.</param>
    /// <param name="owners">For each triangle, a number for the thing it is part of, or -1 for the level itself.</param>
    public ShadowCatcher(List<Vector3> corners, List<int> owners)
    {
        _corners = [.. corners];
        _owners = [.. owners];
        _normals = new Vector3[_corners.Length / 3];
        for (int i = 0; i < _normals.Length; i++)
        {
            Vector3 cross = Vector3.Cross(_corners[i * 3 + 1] - _corners[i * 3], _corners[i * 3 + 2] - _corners[i * 3]);
            _normals[i] = cross.LengthSquared() > 1e-12f ? Vector3.Normalize(cross) : Vector3.Zero;
        }

        _tree = new TriangleTree(_corners, new float[_normals.Length]);
    }

    /// <summary>Surfaces that all belong to the one thing.</summary>
    /// <param name="corners">Three for each triangle.</param>
    public ShadowCatcher(List<Vector3> corners)
        : this(corners, [.. Enumerable.Repeat(-1, corners.Count / 3)])
    {
    }

    public bool IsEmpty => _normals.Length == 0;

    /// <summary>
    /// The surfaces of a model that shadows fall on, by the bone that carries each: one
    /// list for a model with no bones. A triangle shared between bones goes with the one
    /// that has most of it, which suits machines and vehicles: they are made of stiff
    /// parts. Anything see-through is left out. A bone that carries nothing has null.
    /// </summary>
    public static ShadowCatcher?[] ForModel(ModelTag model)
    {
        var lists = new List<Vector3>?[model.HasSkeleton ? model.Nodes.Count : 1];
        ReadOnlySpan<ModelVertex> vertices = model.Vertices;
        ReadOnlySpan<int> indices = model.Indices;
        ReadOnlySpan<ModelSkin> skin = model.HasSkeleton ? model.Skin : default;
        Span<int> shares = stackalloc int[lists.Length];
        foreach (ModelPart part in model.Parts)
        {
            if ((uint)part.Material < (uint)model.Materials.Count && model.Materials[part.Material] is { Breakable: true } or { SeeThrough: true })
            {
                continue;
            }

            for (int triangle = part.FirstTriangle; triangle < part.FirstTriangle + part.TriangleCount; triangle++)
            {
                int bone = 0;
                if (!skin.IsEmpty)
                {
                    shares.Clear();
                    for (int i = 0; i < 3; i++)
                    {
                        ModelSkin one = skin[indices[triangle * 3 + i]];
                        Share(shares, one.Bone0, one.Weight0);
                        Share(shares, one.Bone1, one.Weight1);
                        Share(shares, one.Bone2, one.Weight2);
                        Share(shares, one.Bone3, one.Weight3);
                    }

                    for (int i = 1; i < shares.Length; i++)
                    {
                        bone = shares[i] > shares[bone] ? i : bone;
                    }
                }

                List<Vector3> list = lists[bone] ??= [];
                for (int i = 0; i < 3; i++)
                {
                    list.Add(vertices[indices[triangle * 3 + i]].Position);
                }
            }
        }

        return [.. lists.Select(list => list is null ? null : new ShadowCatcher(list))];

        static void Share(Span<int> shares, int bone, int weight)
        {
            if (bone < shares.Length)
            {
                shares[bone] += weight;
            }
        }
    }

    /// <summary>The same, for something drawn as a plain shape.</summary>
    public static ShadowCatcher?[] ForShape(ObjectShape shape, Vector3 size)
    {
        (ModelVertex[] vertices, int[] indices) = ShapeGeometry.Create(shape, size);
        var corners = new List<Vector3>(indices.Length);
        foreach (int index in indices)
        {
            corners.Add(vertices[index].Position);
        }

        return [new ShadowCatcher(corners)];
    }

    /// <summary>
    /// Finds where one thing's shadow falls, and adds three corners for each triangle of it.
    /// The shadow is cast in a box that starts at the thing and runs away from its light.
    /// </summary>
    /// <param name="center">The middle of what casts the shadow.</param>
    /// <param name="across">Square to the light, one meter long.</param>
    /// <param name="up">Square to the light and to <paramref name="across"/>.</param>
    /// <param name="toward">A line toward the light.</param>
    /// <param name="half">Half the width of the box.</param>
    /// <param name="near">How far past the middle the box starts. Less than 0 for a little before it.</param>
    /// <param name="full">How far past the middle the shadow starts to fade.</param>
    /// <param name="far">How far past the middle it is gone.</param>
    /// <param name="strength">How dark it is before it fades.</param>
    /// <param name="owner">The number of the thing that casts it, if it is one of the surfaces here: nothing shades itself. Otherwise -1.</param>
    public void Catch(
        Vector3 center, Vector3 across, Vector3 up, Vector3 toward, float half, float near, float full, float far, float strength, int owner,
        List<ShadowCorner> corners) =>
        Catch(isMoved: false, Matrix4x4.Identity, center, across, up, toward, half, near, full, far, strength, owner, corners);

    /// <summary>
    /// The same, for surfaces that have been carried somewhere: those of a moving thing, kept as its model was made.
    /// </summary>
    /// <param name="place">What takes the surfaces from where they were made to where they are now.</param>
    public void CatchMoved(
        in Matrix4x4 place, Vector3 center, Vector3 across, Vector3 up, Vector3 toward, float half, float near, float full, float far, float strength,
        List<ShadowCorner> corners) =>
        Catch(isMoved: true, place, center, across, up, toward, half, near, full, far, strength, owner: -1, corners);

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
    public void Lay(Vector3 center, Vector3 across, Vector3 up, Vector3 toward, float half, float depth, List<ShadowCorner> corners) =>
        Catch(isMoved: false, Matrix4x4.Identity, center, across, up, toward, half, -depth, depth, depth, 1, owner: -1, corners, MarkFacing);

    private void Catch(
        bool isMoved, in Matrix4x4 place, Vector3 center, Vector3 across, Vector3 up, Vector3 toward, float half, float near, float full, float far,
        float strength, int owner, List<ShadowCorner> corners, float leastFacing = LeastFacing)
    {
        // Surfaces that were carried are looked for where they were made, so the box is taken back there.
        Matrix4x4 back = Matrix4x4.Identity;
        if (isMoved && !Matrix4x4.Invert(place, out back))
        {
            return;
        }

        // A bone that mirrors what it carries turns each triangle to face the other way.
        bool isMirrored = isMoved && place.GetDeterminant() < 0;

        // A box round the box, square to the level, or to the model.
        var low = new Vector3(float.MaxValue);
        var high = new Vector3(float.MinValue);
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = center + across * ((i & 1) == 0 ? -half : half) + up * ((i & 2) == 0 ? -half : half) - toward * ((i & 4) == 0 ? near : far);
            corner = isMoved ? Vector3.Transform(corner, back) : corner;
            (low, high) = (Vector3.Min(low, corner), Vector3.Max(high, corner));
        }

        _found.Clear();
        _tree.FindInBox(low, high, _found);
        Span<Piece> first = stackalloc Piece[16];
        Span<Piece> second = stackalloc Piece[16];
        Span<Piece> third = stackalloc Piece[16];
        Span<Vector3> now = stackalloc Vector3[3];
        foreach (int triangle in _found)
        {
            Vector3 normal = _normals[triangle];
            _corners.AsSpan(triangle * 3, 3).CopyTo(now);
            if (isMoved)
            {
                for (int i = 0; i < 3; i++)
                {
                    now[i] = Vector3.Transform(now[i], place);
                }

                Vector3 cross = Vector3.Cross(now[1] - now[0], now[2] - now[0]) * (isMirrored ? -1 : 1);
                normal = cross.LengthSquared() > 1e-12f ? Vector3.Normalize(cross) : Vector3.Zero;
            }

            if (Vector3.Dot(normal, toward) < leastFacing || (owner >= 0 && _owners[triangle] == owner))
            {
                continue;
            }

            for (int i = 0; i < 3; i++)
            {
                Vector3 offset = now[i] - center;
                first[i] = new Piece { Position = now[i], Light = new Vector3(Vector3.Dot(offset, across), Vector3.Dot(offset, up), -Vector3.Dot(offset, toward)) };
            }

            // Cut to the sides of the box, then to its ends.
            int count = Cut(first, 3, second, 0, -half, keepsMore: true);
            count = Cut(second, count, first, 0, half, keepsMore: false);
            count = Cut(first, count, second, 1, -half, keepsMore: true);
            count = Cut(second, count, first, 1, half, keepsMore: false);
            count = Cut(first, count, second, 2, near, keepsMore: true);
            count = Cut(second, count, first, 2, far, keepsMore: false);
            if (count < 3)
            {
                continue;
            }

            // The part at full strength, and the part that fades, so that the fade starts where it should.
            Add(second[..Cut(first, count, second, 2, full, keepsMore: false)], half, full, far, strength, corners);
            Add(third[..Cut(first, count, third, 2, full, keepsMore: true)], half, full, far, strength, corners);
        }
    }

    /// <summary>Adds a flat shape as triangles that share its first corner.</summary>
    private static void Add(ReadOnlySpan<Piece> pieces, float half, float full, float far, float strength, List<ShadowCorner> corners)
    {
        for (int i = 1; i + 1 < pieces.Length; i++)
        {
            corners.Add(Make(pieces[0]));
            corners.Add(Make(pieces[i]));
            corners.Add(Make(pieces[i + 1]));
        }

        ShadowCorner Make(Piece piece) => new(
            piece.Position, new Vector2(piece.Light.X, piece.Light.Y) / half,
            strength * Math.Clamp((far - piece.Light.Z) / MathF.Max(far - full, 1e-4f), 0, 1));
    }

    /// <summary>Keeps the part of a flat shape on one side of a line across the box. Returns how many corners are left.</summary>
    /// <param name="axis">0 for across, 1 for up, 2 for along the light's path.</param>
    /// <param name="keepsMore">True to keep what is past the limit, false to keep what is short of it.</param>
    private static int Cut(ReadOnlySpan<Piece> from, int count, Span<Piece> to, int axis, float limit, bool keepsMore)
    {
        int kept = 0;
        for (int i = 0; i < count && kept + 2 <= to.Length; i++)
        {
            Piece here = from[i];
            Piece next = from[(i + 1) % count];
            float one = keepsMore ? here.Light[axis] - limit : limit - here.Light[axis];
            float other = keepsMore ? next.Light[axis] - limit : limit - next.Light[axis];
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
                    Light = Vector3.Lerp(here.Light, next.Light, share),
                };
            }
        }

        return kept;
    }
}

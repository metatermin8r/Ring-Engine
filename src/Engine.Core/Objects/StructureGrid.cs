using System.Collections.Immutable;
using System.Numerics;
using Engine.Core.Tags;

namespace Engine.Core.Objects;

/// <summary>
/// A level's triangles, sorted into a grid of boxes so that a line through the level
/// only looks at the few it passes near. Made once from a <see cref="StructureTag"/>
/// and never changed, so it is part of the loaded level like a tag, not game state.
/// </summary>
/// <remarks>
/// As for objects, this does not ask the physics library: when two surfaces are equally
/// near, the answer has to be the same every time, and here it is always the triangle
/// that comes first in the tag. Only the front of a triangle counts, as in Halo, so
/// something that did get behind a wall can come back out.
/// </remarks>
/// <summary>A piece of a level that can break: the triangles of one mesh that are covered in a breakable material.</summary>
/// <param name="Material">Which of the level model's materials covers it.</param>
/// <param name="Low">The lowest corner of the box around it.</param>
/// <param name="High">And the highest.</param>
/// <param name="Triangles">Its triangles, by their place in the structure.</param>
public sealed record BreakableSurface(int Material, Vector3 Low, Vector3 High, ImmutableArray<int> Triangles)
{
    /// <summary>The middle of the box around it.</summary>
    public Vector3 Middle => (Low + High) / 2;

    /// <summary>How far its furthest corner is from its middle.</summary>
    public float Radius => (High - Low).Length() / 2;

    /// <summary>How far a point is from the box around it. 0 for a point inside.</summary>
    public float FindDistance(Vector3 point) => Vector3.Max(Vector3.Max(Low - point, point - High), Vector3.Zero).Length();
}

public sealed class StructureGrid
{
    /// <summary>How far outside its edges a triangle still counts as hit. It stops a line slipping between two that share an edge.</summary>
    private const float EdgeSlack = 1e-5f;

    private readonly Vector3[] _vertices;
    private readonly StructureTriangle[] _triangles;
    private readonly Vector3[] _normals;
    private readonly Vector3 _low;
    private readonly Vector3 _high;
    private readonly float _cell;
    private readonly int _countX;
    private readonly int _countY;
    private readonly int _countZ;

    // The triangles of box number n are _items[_starts[n].._starts[n + 1]], lowest first.
    private readonly int[] _starts;
    private readonly int[] _items;

    // For each triangle: which breakable piece it is part of, or -1, and whether characters see through it.
    private readonly short[] _surface;
    private readonly bool[] _isSeeThrough;

    // What each of the level model's materials is made of.
    private readonly MaterialType[] _materials;

    private StructureGrid(StructureTag structure)
    {
        _vertices = structure.Vertices.ToArray();
        _triangles = structure.Triangles.ToArray();
        _normals = new Vector3[_triangles.Length];
        var low = new Vector3(float.MaxValue);
        var high = new Vector3(float.MinValue);
        foreach (Vector3 vertex in _vertices)
        {
            (low, high) = (Vector3.Min(low, vertex), Vector3.Max(high, vertex));
        }

        for (int i = 0; i < _triangles.Length; i++)
        {
            Vector3 a = _vertices[_triangles[i].A];
            _normals[i] = Vector3.Normalize(Vector3.Cross(_vertices[_triangles[i].B] - a, _vertices[_triangles[i].C] - a));
        }

        (_surface, _isSeeThrough, Surfaces) = FindSurfaces(structure, _vertices, _triangles);
        _materials = structure.Model is { Slot.State: TagState.Loaded, Tag: ModelTag model }
            ? [.. model.Materials.Select(material => material.MaterialType)]
            : [];

        // A little room all round, so that a triangle lying on the edge is inside.
        (_low, _high) = (low - new Vector3(0.01f), high + new Vector3(0.01f));
        Vector3 size = _high - _low;
        _cell = Math.Max(1.5f, Math.Max(size.X, Math.Max(size.Y, size.Z)) / 48);
        _countX = Math.Max((int)MathF.Ceiling(size.X / _cell), 1);
        _countY = Math.Max((int)MathF.Ceiling(size.Y / _cell), 1);
        _countZ = Math.Max((int)MathF.Ceiling(size.Z / _cell), 1);

        // Counted first and filled second, so that every box's triangles sit together in one array.
        _starts = new int[_countX * _countY * _countZ + 1];
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < _triangles.Length; i++)
            {
                Vector3 a = _vertices[_triangles[i].A];
                Vector3 b = _vertices[_triangles[i].B];
                Vector3 c = _vertices[_triangles[i].C];
                (int x0, int y0, int z0) = FindBox(Vector3.Min(a, Vector3.Min(b, c)) - new Vector3(0.001f));
                (int x1, int y1, int z1) = FindBox(Vector3.Max(a, Vector3.Max(b, c)) + new Vector3(0.001f));
                for (int z = z0; z <= z1; z++)
                {
                    for (int y = y0; y <= y1; y++)
                    {
                        for (int x = x0; x <= x1; x++)
                        {
                            int box = (z * _countY + y) * _countX + x;
                            if (pass == 0)
                            {
                                _starts[box + 1]++;
                            }
                            else
                            {
                                _items![_starts[box]++] = i;
                            }
                        }
                    }
                }
            }

            if (pass == 0)
            {
                for (int box = 0; box < _starts.Length - 1; box++)
                {
                    _starts[box + 1] += _starts[box];
                }

                _items = new int[_starts[^1]];
            }
            else
            {
                // Filling moved each start to its box's end. Move them back.
                for (int box = _starts.Length - 1; box > 0; box--)
                {
                    _starts[box] = _starts[box - 1];
                }

                _starts[0] = 0;
            }
        }

        _items ??= [];
    }

    /// <summary>How many triangles there are.</summary>
    public int TriangleCount => _triangles.Length;

    /// <summary>The pieces that can break, in the order of the level's meshes. A piece's place here is its bit in the state block.</summary>
    public ImmutableArray<BreakableSurface> Surfaces { get; }

    /// <summary>The breakable piece a triangle is part of, or -1.</summary>
    public int FindSurface(int triangle) => _surface[triangle];

    /// <summary>What a triangle is made of: the material type of the level model's material it was given.</summary>
    public MaterialType FindMaterial(int triangle) =>
        (uint)triangle < (uint)_triangles.Length && (uint)_triangles[triangle].Material < (uint)_materials.Length
            ? _materials[_triangles[triangle].Material]
            : MaterialFinder.Default;

    /// <summary>The corners of a triangle, counter-clockwise seen from its front.</summary>
    public (Vector3 A, Vector3 B, Vector3 C) GetCorners(int triangle) =>
        (_vertices[_triangles[triangle].A], _vertices[_triangles[triangle].B], _vertices[_triangles[triangle].C]);

    /// <summary>True if a breakable piece's bit is set.</summary>
    public static bool IsBroken(ReadOnlySpan<int> broken, int surface) =>
        (uint)(surface >> 5) < (uint)broken.Length && (broken[surface >> 5] & (1 << (surface & 31))) != 0;

    /// <summary>
    /// Sorts the triangles into breakable pieces. The materials are the level model's:
    /// each mesh of the level with any triangles in a breakable material is one piece,
    /// made of just those triangles. Past the most a level can have, the rest are solid.
    /// </summary>
    private static (short[] Surface, bool[] IsSeeThrough, ImmutableArray<BreakableSurface> Surfaces) FindSurfaces(
        StructureTag structure, Vector3[] vertices, StructureTriangle[] triangles)
    {
        var surface = new short[triangles.Length];
        var isSeeThrough = new bool[triangles.Length];
        Array.Fill(surface, (short)-1);
        var surfaces = ImmutableArray.CreateBuilder<BreakableSurface>();
        if (structure.Model is not { Slot.State: TagState.Loaded, Tag: ModelTag model })
        {
            return (surface, isSeeThrough, surfaces.ToImmutable());
        }

        ReadOnlySpan<int> starts = structure.PieceStarts;
        for (int piece = 0; piece < starts.Length; piece++)
        {
            int end = piece + 1 < starts.Length ? starts[piece + 1] : triangles.Length;
            var found = new List<int>();
            for (int i = starts[piece]; i < end; i++)
            {
                if ((uint)triangles[i].Material < (uint)model.Materials.Count)
                {
                    ModelMaterial material = model.Materials[triangles[i].Material];
                    isSeeThrough[i] = material.SeeThrough;
                    if (material.Breakable)
                    {
                        found.Add(i);
                    }
                }
            }

            if (found.Count == 0 || surfaces.Count == Simulation.GameState.MaxBreakableSurfaces)
            {
                continue;
            }

            var low = new Vector3(float.MaxValue);
            var high = new Vector3(float.MinValue);
            foreach (int i in found)
            {
                surface[i] = (short)surfaces.Count;
                foreach (int corner in (ReadOnlySpan<int>)[triangles[i].A, triangles[i].B, triangles[i].C])
                {
                    (low, high) = (Vector3.Min(low, vertices[corner]), Vector3.Max(high, vertices[corner]));
                }
            }

            surfaces.Add(new BreakableSurface(triangles[found[0]].Material, low, high, [.. found]));
        }

        return (surface, isSeeThrough, surfaces.ToImmutable());
    }

    /// <summary>Makes the grid for a structure, or returns null if it has no triangles or is damaged.</summary>
    public static StructureGrid? Make(StructureTag structure) =>
        structure.TriangleCount > 0 && structure.FindDataProblem() is null ? new StructureGrid(structure) : null;

    /// <summary>Finds the first triangle a line meets, from its front.</summary>
    /// <param name="direction">Must have a length of 1.</param>
    /// <param name="radius">Above 0, casts a ball of this size and not a thin line.</param>
    /// <returns>How far along the line, which way the surface faces there, and which triangle. Null if it meets none.</returns>
    /// <param name="broken">The level's bits for which breakable pieces have broken. A broken piece is not there.</param>
    /// <param name="isSight">True to pass through what characters can see through.</param>
    public (float Distance, Vector3 Normal, int Triangle)? Cast(
        Vector3 origin, Vector3 direction, float distance, float radius = 0, ReadOnlySpan<int> broken = default, bool isSight = false)
    {
        // Only the part of the line that is inside the grid, or within a ball's reach of it, can hit anything.
        float enter = 0;
        float leave = distance;
        for (int axis = 0; axis < 3; axis++)
        {
            float low = _low[axis] - radius;
            float high = _high[axis] + radius;
            if (MathF.Abs(direction[axis]) < 1e-9f)
            {
                if (origin[axis] < low || origin[axis] > high)
                {
                    return null;
                }

                continue;
            }

            float first = (low - origin[axis]) / direction[axis];
            float second = (high - origin[axis]) / direction[axis];
            (enter, leave) = (Math.Max(enter, Math.Min(first, second)), Math.Min(leave, Math.Max(first, second)));
        }

        if (enter > leave)
        {
            return null;
        }

        // Walk from box to box along the line. A ball also looks in the boxes around each one.
        int reach = radius > 0 ? (int)MathF.Ceiling(radius / _cell) : 0;
        (int x, int y, int z) = FindBox(origin + direction * enter);
        Vector3 start = origin + direction * enter;
        int stepX = direction.X > 0 ? 1 : -1;
        int stepY = direction.Y > 0 ? 1 : -1;
        int stepZ = direction.Z > 0 ? 1 : -1;
        float nextX = FindNext(start.X, direction.X, _low.X, x, stepX) + enter;
        float nextY = FindNext(start.Y, direction.Y, _low.Y, y, stepY) + enter;
        float nextZ = FindNext(start.Z, direction.Z, _low.Z, z, stepZ) + enter;
        float perX = MathF.Abs(direction.X) < 1e-9f ? float.PositiveInfinity : _cell / MathF.Abs(direction.X);
        float perY = MathF.Abs(direction.Y) < 1e-9f ? float.PositiveInfinity : _cell / MathF.Abs(direction.Y);
        float perZ = MathF.Abs(direction.Z) < 1e-9f ? float.PositiveInfinity : _cell / MathF.Abs(direction.Z);
        float best = distance;
        int found = -1;
        Vector3 normal = default;
        float reached = enter;
        while (reached <= leave && reached <= best + radius + _cell * reach)
        {
            for (int dz = -reach; dz <= reach; dz++)
            {
                for (int dy = -reach; dy <= reach; dy++)
                {
                    for (int dx = -reach; dx <= reach; dx++)
                    {
                        (int bx, int by, int bz) = (x + dx, y + dy, z + dz);
                        if ((uint)bx >= (uint)_countX || (uint)by >= (uint)_countY || (uint)bz >= (uint)_countZ)
                        {
                            continue;
                        }

                        int box = (bz * _countY + by) * _countX + bx;
                        for (int i = _starts[box]; i < _starts[box + 1]; i++)
                        {
                            // Of two equally near, the earlier triangle wins, whichever box it was found in.
                            int triangle = _items[i];
                            if ((isSight && _isSeeThrough[triangle]) || (_surface[triangle] >= 0 && IsBroken(broken, _surface[triangle])))
                            {
                                continue;
                            }

                            if (CastAt(triangle, origin, direction, best, radius) is var (at, facing)
                                && (at < best || found < 0 || triangle < found))
                            {
                                (best, found, normal) = (at, triangle, facing);
                            }
                        }
                    }
                }
            }

            // Step into whichever neighbouring box the line reaches first.
            if (nextX <= nextY && nextX <= nextZ)
            {
                (reached, x, nextX) = (nextX, x + stepX, nextX + perX);
            }
            else if (nextY <= nextZ)
            {
                (reached, y, nextY) = (nextY, y + stepY, nextY + perY);
            }
            else
            {
                (reached, z, nextZ) = (nextZ, z + stepZ, nextZ + perZ);
            }
        }

        return found >= 0 ? (best, normal, found) : null;
    }

    /// <summary>How far along a line it is to the next wall of the grid's boxes, from a place in one of them.</summary>
    private float FindNext(float start, float direction, float low, int box, int step)
    {
        if (MathF.Abs(direction) < 1e-9f)
        {
            return float.PositiveInfinity;
        }

        float wall = low + (box + (step > 0 ? 1 : 0)) * _cell;
        return Math.Max((wall - start) / direction, 0);
    }

    private (int X, int Y, int Z) FindBox(Vector3 point) => (
        Math.Clamp((int)MathF.Floor((point.X - _low.X) / _cell), 0, _countX - 1),
        Math.Clamp((int)MathF.Floor((point.Y - _low.Y) / _cell), 0, _countY - 1),
        Math.Clamp((int)MathF.Floor((point.Z - _low.Z) / _cell), 0, _countZ - 1));

    /// <summary>Tests one triangle. Returns nothing for one that is met from behind, or farther than the limit.</summary>
    private (float Distance, Vector3 Normal)? CastAt(int index, Vector3 origin, Vector3 direction, float limit, float radius)
    {
        Vector3 normal = _normals[index];
        float approach = -Vector3.Dot(direction, normal);
        if (!(approach > 1e-7f))
        {
            // Going away from its front, or along it. A triangle with no area has no normal and lands here too.
            return null;
        }

        StructureTriangle triangle = _triangles[index];
        Vector3 a = _vertices[triangle.A];
        Vector3 b = _vertices[triangle.B];
        Vector3 c = _vertices[triangle.C];
        float height = Vector3.Dot(origin - a, normal);
        if (height < 0)
        {
            // Already behind it, so on the way out and not in.
            return null;
        }

        // Where the line, or the front of the ball, meets the triangle's plane.
        float flat = Math.Max((height - radius) / approach, 0);
        if (flat > limit)
        {
            return null;
        }

        Vector3 touch = origin + direction * flat - normal * Math.Min(radius, height);
        if (IsInside(touch, a, b, c, normal))
        {
            return (flat, normal);
        }

        if (radius <= 0)
        {
            return null;
        }

        // A ball can also catch an edge or a corner on its way past.
        (float Distance, Vector3 Normal)? nearest = null;
        Consider(CastEdge(origin, direction, a, b, radius), ref nearest, limit);
        Consider(CastEdge(origin, direction, b, c, radius), ref nearest, limit);
        Consider(CastEdge(origin, direction, c, a, radius), ref nearest, limit);
        Consider(CastCorner(origin, direction, a, radius), ref nearest, limit);
        Consider(CastCorner(origin, direction, b, radius), ref nearest, limit);
        Consider(CastCorner(origin, direction, c, radius), ref nearest, limit);
        return nearest;
    }

    private static void Consider((float Distance, Vector3 Normal)? hit, ref (float Distance, Vector3 Normal)? nearest, float limit)
    {
        if (hit is var (distance, _) && distance <= limit && (nearest is null || distance < nearest.Value.Distance))
        {
            nearest = hit;
        }
    }

    /// <summary>True if a point on a triangle's plane is within its three edges, or a hair outside them.</summary>
    private static bool IsInside(Vector3 point, Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
    {
        float slack = -EdgeSlack * (Vector3.Distance(a, b) + Vector3.Distance(b, c) + Vector3.Distance(c, a));
        return Vector3.Dot(Vector3.Cross(b - a, point - a), normal) >= slack * Vector3.Distance(a, b)
            && Vector3.Dot(Vector3.Cross(c - b, point - b), normal) >= slack * Vector3.Distance(b, c)
            && Vector3.Dot(Vector3.Cross(a - c, point - c), normal) >= slack * Vector3.Distance(c, a);
    }

    /// <summary>Where the middle of a ball is when it first touches an edge, side on.</summary>
    private static (float Distance, Vector3 Normal)? CastEdge(Vector3 origin, Vector3 direction, Vector3 from, Vector3 to, float radius)
    {
        Vector3 edge = to - from;
        float length = edge.Length();
        if (length < 1e-6f)
        {
            return null;
        }

        // Look along the edge, where it is a point and the ball's path is a line across a circle.
        Vector3 along = edge / length;
        Vector3 start = origin - from;
        Vector3 flatStart = start - along * Vector3.Dot(start, along);
        Vector3 flatStep = direction - along * Vector3.Dot(direction, along);
        if (Solve(flatStart, flatStep, radius) is not float distance)
        {
            return null;
        }

        Vector3 center = start + direction * distance;
        float part = Vector3.Dot(center, along);
        if (part < 0 || part > length)
        {
            // Past an end, which is a corner's business.
            return null;
        }

        return (distance, Vector3.Normalize(center - along * part));
    }

    private static (float Distance, Vector3 Normal)? CastCorner(Vector3 origin, Vector3 direction, Vector3 corner, float radius) =>
        Solve(origin - corner, direction, radius) is float distance
            ? (distance, Vector3.Normalize(origin + direction * distance - corner))
            : null;

    /// <summary>
    /// How far along a line it first comes within a radius of the origin. If it starts
    /// that close already, the answer is 0 while it is still closing in, and nothing
    /// once it is moving away.
    /// </summary>
    private static float? Solve(Vector3 start, Vector3 step, float radius)
    {
        float a = Vector3.Dot(step, step);
        float b = Vector3.Dot(start, step);
        float c = Vector3.Dot(start, start) - radius * radius;
        if (c <= 0)
        {
            return b < 0 ? 0 : null;
        }

        float inside = b * b - a * c;
        if (a < 1e-12f || inside < 0 || b >= 0)
        {
            return null;
        }

        return (-b - MathF.Sqrt(inside)) / a;
    }
}

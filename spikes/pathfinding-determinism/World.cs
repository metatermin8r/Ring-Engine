using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DotRecast.Core.Numerics;
using DotRecast.Detour;

struct Corner { public Vector3 Position; public int Flags; }

[InlineArray(Size)]
struct Corners { public const int Size = 8; Corner _first; }

/// <summary>Everything about one walker. Plain numbers with no gaps, so it can live in the state block.</summary>
struct Walker
{
    public ulong Random;
    public long Polygon;
    public Vector3 Position; public int CornerCount;
    public Vector3 Velocity; public int NextCorner;
    public Vector3 Goal; public int HopTicks;
    public Vector3 HopStart; public int Hops;
    public Vector3 HopEnd; public int Arrivals;
    public Corners Corners;
}

/// <summary>
/// Walkers going from place to place, steered by our own code. Only <see cref="Walkers"/>
/// and the tick are saved, so the library may not remember anything that matters.
/// </summary>
sealed class World
{
    const float Dt = 1f / 60;
    const int Jump = 4;
    public readonly Walker[] Walkers;
    public int Tick;
    readonly Level _level;
    readonly DtNavMeshQuery _query;
    readonly DtQueryDefaultFilter _filter = new();
    readonly long[] _path = new long[256];
    readonly DtStraightPath[] _straight = new DtStraightPath[Corners.Size];

    public World(Level level, DtNavMesh mesh, int count)
    {
        _level = level;
        _query = new DtNavMeshQuery(mesh);
        Walkers = new Walker[count];
        for (int i = 0; i < count; i++)
        {
            ref Walker w = ref Walkers[i];
            w.Random = (ulong)i * 977 + 5;
            PickPlace(ref w, out w.Position, out w.Polygon);
            PickPlace(ref w, out w.Goal, out _);
        }
    }

    public Span<byte> State => MemoryMarshal.AsBytes(Walkers.AsSpan());
    public static RcVec3f To(Vector3 v) => new(v.X, v.Y, v.Z);
    public static Vector3 From(RcVec3f v) => new(v.X, v.Y, v.Z);

    void PickPlace(ref Walker w, out Vector3 place, out long polygon)
    {
        do
        {
            var near = new Vector3(Level.Roll(ref w.Random, -_level.Half, _level.Half), Level.Roll(ref w.Random, 0, 3), Level.Roll(ref w.Random, -_level.Half, _level.Half));
            _query.FindNearestPoly(To(near), new RcVec3f(2, 4, 2), _filter, out polygon, out RcVec3f found, out _);
            place = From(found);
        }
        while (polygon == 0);
    }

    public void Update()
    {
        for (int i = 0; i < Walkers.Length; i++) Update(ref Walkers[i], i);
        Tick++;
    }

    void Update(ref Walker w, int index)
    {
        if (w.HopTicks > 0)
        {
            w.HopTicks--;
            float t = 1 - w.HopTicks / 30f;
            // Not Vector3.Lerp: its rounding depends on which instructions the CPU has.
            w.Position = w.HopStart + (w.HopEnd - w.HopStart) * t + new Vector3(0, 4 * t * (1 - t), 0);
            if (w.HopTicks == 0)
            {
                _query.FindNearestPoly(To(w.HopEnd), new RcVec3f(1, 1, 1), _filter, out w.Polygon, out RcVec3f landed, out _);
                w.Position = From(landed);
                w.CornerCount = w.NextCorner = 0;
            }

            return;
        }

        if ((Tick + index * 19) % 1200 == 0) PickPlace(ref w, out w.Goal, out _);
        if ((Tick + index) % 30 == 0 || w.NextCorner >= w.CornerCount) Repath(ref w);
        if (w.NextCorner >= w.CornerCount) { PickPlace(ref w, out w.Goal, out _); return; }

        Corner corner = w.Corners[w.NextCorner];
        Vector3 to = corner.Position - w.Position;
        to.Y = 0;
        if (to.Length() < 0.4f)
        {
            if ((corner.Flags & Jump) != 0 && w.NextCorner + 1 < w.CornerCount)
            {
                (w.HopStart, w.HopEnd, w.HopTicks) = (w.Position, w.Corners[w.NextCorner + 1].Position, 30);
                w.Hops++;
                return;
            }

            if (++w.NextCorner >= w.CornerCount)
            {
                if (Vector3.Distance(w.Position, w.Goal) < 1) w.Arrivals++;
                PickPlace(ref w, out w.Goal, out _);
                return;
            }
        }

        Vector3 wanted = to.LengthSquared() > 1e-6f ? Vector3.Normalize(to) * Level.Speed : Vector3.Zero;
        for (int i = 0; i < Walkers.Length; i++)
        {
            Vector3 away = w.Position - Walkers[i].Position;
            float distance = away.Length();
            if (i != index && distance is > 1e-4f and < 1.2f) wanted += away / distance * (1.2f - distance) * 6;
        }

        Vector3 change = wanted - w.Velocity;
        change.Y = 0;
        if (change.Length() > 45 * Dt) change = Vector3.Normalize(change) * 45 * Dt;
        w.Velocity += change;
        Span<long> visited = stackalloc long[16];
        DtStatus status = _query.MoveAlongSurface(w.Polygon, To(w.Position), To(w.Position + w.Velocity * Dt), _filter, out RcVec3f moved, visited, out int count, 16);
        if (status.Succeeded() && count > 0)
        {
            w.Polygon = visited[count - 1];
            if (_query.GetPolyHeight(w.Polygon, moved, out float height).Succeeded()) moved.Y = height;
            w.Position = From(moved);
        }
    }

    void Repath(ref Walker w)
    {
        w.CornerCount = w.NextCorner = 0;
        _query.FindNearestPoly(To(w.Goal), new RcVec3f(1, 1, 1), _filter, out long goal, out RcVec3f end, out _);
        if (_query.FindPath(w.Polygon, goal, To(w.Position), end, _filter, _path, out int length, _path.Length).Failed() || length == 0) return;
        if (_path[length - 1] != goal) _query.ClosestPointOnPoly(_path[length - 1], end, out end, out _);
        _query.FindStraightPath(To(w.Position), end, _path, length, _straight, out int corners, Corners.Size, 0);
        for (int i = 0; i < corners; i++) w.Corners[i] = new Corner { Position = From(_straight[i].pos), Flags = _straight[i].flags };
        w.CornerCount = corners;
        // The first corner is where we already are, unless a jump starts right here.
        if (corners > 1 && (w.Corners[0].Flags & Jump) == 0) w.NextCorner = 1;
    }
}

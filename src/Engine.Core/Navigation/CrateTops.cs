using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Navigation;

/// <summary>
/// Getting onto crates on purpose. The walkable area knows nothing of crates, since
/// they move. So the flat top of a box that is lying still is worked out when
/// someone needs it: a small place to stand, joined to the walkable area by a way on
/// or off at each of its four sides. With that, someone can be sent to a place on a
/// crate, gets down again by the side that is best for where they are going, and
/// goes over a crate that stands between two heights when walking is the long way
/// round. Nothing is kept: every search works it out again from where the crates are.
/// </summary>
/// <remarks>
/// Halo 3 gives a crate a pathfinding policy, and its usual one adds the crate's own
/// surfaces to the walkable area. This is our smaller version of that: the top of a
/// box, and only while it is still. How someone gets up is Halo 2's: a mount or a
/// hoist where the crate is marked and their actor does it, and failing that a plain
/// jump onto a crate their actor would jump onto when stuck.
/// </remarks>
public sealed partial class NavigationSystem
{
    /// <summary>How far from a crate's side someone stands to get up onto it, front to side.</summary>
    private const float FootGap = 0.2f;

    /// <summary>How far in from the edge of a crate's top someone lands, besides their own half-width.</summary>
    private const float EdgeRoom = 0.1f;

    /// <summary>A top has to be at least this many times as wide as half of whoever is to stand on it.</summary>
    private const float LeastTop = 0.75f;

    /// <summary>A crate moving or turning faster than this is not lying still, and nobody plans to stand on it.</summary>
    private const float RestSpeed = 0.2f;

    /// <summary>How nearly straight up one of a box's sides has to face to be a top.</summary>
    private const float LevelEnough = 0.995f;

    /// <summary>How far above a crate's top a place may be and still be on it, when it is where someone's middle would be.</summary>
    private const float AboveTop = 1.6f;

    /// <summary>The same, for where their feet are. Also how far below the top it may be.</summary>
    private const float OnTop = 0.3f;

    /// <summary>What going over a crate costs, in meters of walking: stopping, getting up and getting off again.</summary>
    private const float CrossCost = 4;

    /// <summary>How far from where someone stands a crate is looked at as a way over to somewhere else.</summary>
    private const float CrossSearch = 15;

    /// <summary>With no fall damage in the level, nobody is sent down a drop deeper than this. The same as for jumps that are generated.</summary>
    private const float DeepestDrop = 5;

    /// <summary>The height above the higher end of a way on or off that has to be clear, and the size of the ball swept to find out.</summary>
    private const float ChestHeight = 1;
    private const float SweepRadius = 0.25f;

    /// <summary>Which ways on and off a top to list: any, only those someone can get up by, or only those they can get down by. The last two are checked for a clear line.</summary>
    private const int AnyWay = 0;
    private const int WayUp = 1;
    private const int WayDown = 2;

    /// <summary>Corners found while trying ways that may not be taken, so that the list of the way in hand is left alone.</summary>
    private readonly PathCorner[] _tried = new PathCorner[WalkCorners.Count];

    /// <summary>How each corner of the way in hand is left, for the ones that are not left by walking or an ordinary jump.</summary>
    private readonly int[] _kinds = new int[WalkCorners.Count];

    /// <summary>How many pieces of the walkable area were looked at while trying ways over crates, in the search in hand.</summary>
    private int _triedPieces;

    /// <summary>The flat top of a box that is lying still.</summary>
    /// <param name="Position">The crate's middle.</param>
    /// <param name="Middle">The middle of its top.</param>
    /// <param name="Across">One of the two level directions its top runs in, and how far it reaches that way from its middle.</param>
    /// <param name="Along">The other.</param>
    private readonly record struct CrateTop(
        DatumHandle Crate, Vector3 Position, Quaternion Rotation, Vector3 Middle, Vector3 Across, float HalfAcross, Vector3 Along, float HalfAlong,
        AiSize Size, CrateHints? Hints);

    /// <summary>A way between a crate's top and the walkable area, at one of its sides.</summary>
    /// <param name="Ground">The place on the walkable area, beside the crate.</param>
    /// <param name="Piece">Which piece of the walkable area that is on.</param>
    /// <param name="Edge">The place on the top, just in from its edge.</param>
    /// <param name="Up">How someone gets from the ground onto the top: a <see cref="JumpKind"/>, 0 for walking, or -1 if they cannot.</param>
    /// <param name="Down">How they get from the top to the ground, the same way.</param>
    private readonly record struct TopWay(Vector3 Ground, long Piece, Vector3 Edge, int Up, int Down);

    /// <summary>The top of a crate, if it is a box lying still with one side up and room on it for someone this wide.</summary>
    /// <param name="radius">Half the width of whoever is to stand on it.</param>
    private bool TryFindTop(DatumHandle handle, float radius, out CrateTop top)
    {
        top = default;
        ObjectData data = _world.Objects.Get(handle);
        if (data.Type != ObjectType.Crate || _world.Objects.GetDefinition(handle) is not CrateTag { Shape: ObjectShape.Box } crate)
        {
            return false;
        }

        // Which of its sides is up, and the two directions its top runs in.
        Vector3 half = crate.Size / 2;
        Vector3 x = Vector3.Transform(Vector3.UnitX, data.Rotation);
        Vector3 y = Vector3.Transform(Vector3.UnitY, data.Rotation);
        Vector3 z = Vector3.Transform(Vector3.UnitZ, data.Rotation);
        (float height, Vector3 across, float halfAcross, Vector3 along, float halfAlong) =
            MathF.Abs(y.Y) > LevelEnough ? (half.Y, x, half.X, z, half.Z)
            : MathF.Abs(x.Y) > LevelEnough ? (half.X, y, half.Y, z, half.Z)
            : MathF.Abs(z.Y) > LevelEnough ? (half.Z, x, half.X, y, half.Y)
            : default;
        if (height <= 0 || halfAcross < radius * LeastTop || halfAlong < radius * LeastTop)
        {
            return false;
        }

        (Vector3 velocity, Vector3 spin) = _world.Physics.GetVelocity(handle);
        if (velocity.LengthSquared() > RestSpeed * RestSpeed || spin.LengthSquared() > RestSpeed * RestSpeed)
        {
            return false;
        }

        top = new CrateTop(
            handle, data.Position, data.Rotation, data.Position + new Vector3(0, height, 0), Vector3.Normalize(Flat(across)), halfAcross,
            Vector3.Normalize(Flat(along)), halfAlong, crate.AiSize, _crateHints.GetValueOrDefault(crate));
        return true;
    }

    /// <summary>
    /// Finds the crate whose top a place is on, if it is on one. With one crate on
    /// another, it is the higher.
    /// </summary>
    /// <param name="above">How far above the top the place may be: more for someone's middle than for their feet.</param>
    /// <param name="on">The place on the top itself, far enough in from its edges to stand there.</param>
    private bool TryFindTopAt(Vector3 place, float radius, float above, out CrateTop top, out Vector3 on)
    {
        (top, on) = (default, default);
        float highest = float.MinValue;
        foreach (DatumHandle handle in _world.Objects)
        {
            ObjectData data = _world.Objects.Get(handle);
            if (data.Type != ObjectType.Crate)
            {
                continue;
            }

            float reach = ((IAppearance)_world.Objects.GetDefinition(handle)).Size.Length() / 2 + above;
            if (Vector3.DistanceSquared(data.Position, place) > reach * reach || !TryFindTop(handle, radius, out CrateTop found))
            {
                continue;
            }

            Vector3 from = place - found.Middle;
            float across = Vector3.Dot(from, found.Across);
            float along = Vector3.Dot(from, found.Along);
            if (MathF.Abs(across) > found.HalfAcross || MathF.Abs(along) > found.HalfAlong || from.Y < -OnTop || from.Y > above
                || found.Middle.Y <= highest)
            {
                continue;
            }

            float roomAcross = Math.Max(found.HalfAcross - radius, 0);
            float roomAlong = Math.Max(found.HalfAlong - radius, 0);
            (top, highest) = (found, found.Middle.Y);
            on = found.Middle + found.Across * Math.Clamp(across, -roomAcross, roomAcross) + found.Along * Math.Clamp(along, -roomAlong, roomAlong);
        }

        return highest > float.MinValue;
    }

    /// <summary>
    /// Where someone would end up if they were sent to a place: on top of a crate that
    /// is lying still, if the place is on one and they have a way up onto it, and
    /// otherwise the nearest place to stand on the ground.
    /// </summary>
    internal bool TryFindGoal(DatumHandle biped, Vector3 place, out Vector3 goal)
    {
        if (_finder is not null && _world.Objects.Exists(biped) && _world.Objects.GetDefinition(biped) is BipedTag { Flies: false } tag)
        {
            BipedData body = _world.Bipeds.Get(biped);
            if (!body.IsSeated && TryFindTopAt(place, tag.Radius, AboveTop, out CrateTop top, out goal))
            {
                Vector3 feet = _world.Objects.Get(biped).Position - new Vector3(0, tag.Size.Y / 2, 0);
                Span<TopWay> ways = stackalloc TopWay[4];
                if ((TryFindTopAt(feet, tag.Radius, OnTop, out CrateTop under, out _) && under.Crate == top.Crate)
                    || ListWays(_finder, top, tag, FindHabits(body, tag), goal, ways, WayUp) > 0)
                {
                    return true;
                }
            }
        }

        return TryFindPlace(place, out goal);
    }

    /// <summary>
    /// Lists the ways between a crate's top and the walkable area: one at each side
    /// that has ground beside it, or a ledge it could be jumped to or dropped from.
    /// </summary>
    /// <param name="toward">Each way is as near this as its side lets it be.</param>
    /// <param name="ways">Room for four.</param>
    /// <param name="need">Which to list: <see cref="AnyWay"/>, <see cref="WayUp"/> or <see cref="WayDown"/>.</param>
    private int ListWays(PathFinder finder, in CrateTop top, BipedTag tag, in Habits habits, Vector3 toward, Span<TopWay> ways, int need)
    {
        TagBounds harmful = _world.Level.Globals.HarmfulFallingDistance;
        float deepest = harmful.Min > 0 ? harmful.Min : DeepestDrop;
        float highest = tag.JumpHeight - VaultClearance;
        var reach = new Vector3(0.25f, (highest + deepest) / 2, 0.25f);
        int count = 0;
        for (int side = 0; side < 4; side++)
        {
            (Vector3 outward, float half, Vector3 sideways, float room) = side switch
            {
                0 => (top.Across, top.HalfAcross, top.Along, top.HalfAlong),
                1 => (-top.Across, top.HalfAcross, top.Along, top.HalfAlong),
                2 => (top.Along, top.HalfAlong, top.Across, top.HalfAcross),
                _ => (-top.Along, top.HalfAlong, top.Across, top.HalfAcross),
            };
            room = Math.Max(room - tag.Radius, 0);
            Vector3 edge = top.Middle + outward * half + sideways * Math.Clamp(Vector3.Dot(toward - top.Middle, sideways), -room, room);
            Vector3 inside = edge - outward * Math.Min(tag.Radius + EdgeRoom, half);
            Vector3 beside = edge + outward * (tag.Radius + FootGap);

            // Anywhere from as far down as it is safe to drop, to as far up as can be jumped.
            if (!finder.TryFindNearest(beside + new Vector3(0, (highest - deepest) / 2, 0), reach, out long piece, out Vector3 ground)
                || Flat(ground - beside).Length() > 0.3f)
            {
                continue;
            }

            // Positive where the top is the higher of the two.
            float rise = top.Middle.Y - ground.Y;
            int up = rise > tag.StepHeight ? FindClimb(top, tag, habits, rise, ground, -outward) : rise >= -deepest ? 0 : -1;
            int down = rise >= -tag.StepHeight ? (rise <= deepest ? 0 : -1) : -rise <= highest ? (int)JumpKind.Jump : -1;
            var way = new TopWay(ground, piece, inside, up, down);
            if (need == AnyWay ? up >= 0 || down >= 0 : (need == WayUp ? up : down) >= 0 && IsClearWay(top, way))
            {
                ways[count++] = way;
            }
        }

        return count;
    }

    /// <summary>
    /// How someone gets up onto a crate from the ground beside it, by the rules they
    /// follow when they are stuck against one: a mount where it is marked and low
    /// enough to jump onto, a plain jump onto one their actor jumps, and a hoist where
    /// it is marked and of the right height. -1 if none of them serves.
    /// </summary>
    /// <param name="rise">How far above the ground the top is.</param>
    /// <param name="inward">The level direction from the ground to the crate.</param>
    private int FindClimb(in CrateTop top, BipedTag tag, in Habits habits, float rise, Vector3 ground, Vector3 inward)
    {
        ActorFlags flags = habits.Flags;
        CrateHints? hints = top.Hints;
        if ((flags & ActorFlags.MountCrouch) != 0 && rise <= tag.JumpHeight - VaultClearance && hints is not null
            && PassesMarker(top.Position, top.Rotation, hints.Mount, ground, inward))
        {
            return (int)JumpKind.Mount;
        }

        if (habits.Leaps(top.Size) && rise < tag.JumpHeight - 0.1f)
        {
            return (int)JumpKind.Leap;
        }

        GlobalsTag globals = _world.Level.Globals;
        if ((flags & ActorFlags.HoistCrouch) != 0 && rise >= globals.HoistCrouch.Min && rise < globals.HoistCrouch.Max && hints is not null
            && PassesMarker(top.Position, top.Rotation, hints.HoistCrouch, ground, inward))
        {
            return (int)JumpKind.HoistCrouch;
        }

        return (flags & ActorFlags.HoistStand) != 0 && rise >= globals.HoistStand.Min && rise < globals.HoistStand.Max && hints is not null
            && PassesMarker(top.Position, top.Rotation, hints.HoistStand, ground, inward)
            ? (int)JumpKind.HoistStand : -1;
    }

    /// <summary>
    /// True if nothing that never moves is in the way between a crate's top and the
    /// ground beside it: straight across at chest height above the higher of the two,
    /// and then straight down onto the lower. The same test as for a jump that is
    /// generated.
    /// </summary>
    private bool IsClearWay(in CrateTop top, in TopWay way)
    {
        float high = Math.Max(top.Middle.Y, way.Ground.Y) + ChestHeight;
        Vector3 from = way.Edge with { Y = high };
        Vector3 across = way.Ground with { Y = high } - from;
        float distance = across.Length();
        if (distance > 0.01f && RayCaster.Cast(_world, from, across / distance, distance, RayTarget.Scenery, SweepRadius) is not null)
        {
            return false;
        }

        Vector3 low = top.Middle.Y < way.Ground.Y ? way.Edge with { Y = top.Middle.Y } : way.Ground;
        float drop = high - low.Y - SweepRadius - 0.15f;
        return drop <= 0 || RayCaster.Cast(_world, low with { Y = high }, -Vector3.UnitY, drop, RayTarget.Scenery, SweepRadius) is null;
    }

    /// <summary>
    /// Picks the way off a crate's top for someone standing on it: the one that leaves
    /// the shortest way to where they are going. If none of them leads there, it is
    /// the one nearest to it.
    /// </summary>
    /// <returns>False if there is no way off at all that they can take.</returns>
    private bool TryFindWayOff(PathFinder finder, in CrateTop top, BipedTag tag, in Habits habits, long goalPiece, Vector3 goal, out TopWay off)
    {
        Span<TopWay> ways = stackalloc TopWay[4];
        int count = ListWays(finder, top, tag, habits, goal, ways, WayDown);
        (off, float best, float nearest, int fallback) = (default, float.MaxValue, float.MaxValue, -1);
        for (int i = 0; i < count; i++)
        {
            FoundPath on = finder.Find(ways[i].Piece, ways[i].Ground, goalPiece, goal, _tried);
            _triedPieces += finder.Visited;
            float length = on.Length + Vector3.Distance(ways[i].Edge, ways[i].Ground);
            if (on.Reaches && length < best)
            {
                (off, best) = (ways[i], length);
            }

            float straight = Vector3.Distance(ways[i].Ground, goal);
            if (straight < nearest)
            {
                (nearest, fallback) = (straight, i);
            }
        }

        off = best < float.MaxValue || fallback < 0 ? off : ways[fallback];
        return fallback >= 0;
    }

    /// <summary>
    /// Looks for a crate to go over when there is no way to somewhere on foot, or
    /// only a long way round: one that stands between two heights, such as beside a
    /// ledge, with a way up onto it from where they are and a way off it that leads
    /// on. A crate on open ground leads nowhere that walking round it does not, and
    /// costs nothing to rule out.
    /// </summary>
    /// <param name="direct">How long the way on foot is, or the largest number there is if there is none.</param>
    /// <param name="over">The way up onto the crate to make for.</param>
    private bool TryFindWayOver(
        PathFinder finder, BipedTag tag, in Habits habits, long piece, Vector3 start, long goalPiece, Vector3 goal, float direct, out TopWay over)
    {
        over = default;
        float best = direct;
        Span<TopWay> ways = stackalloc TopWay[4];
        Span<float> there = stackalloc float[4];
        for (int i = 0; i < _obstacleCount; i++)
        {
            ref readonly Obstacle other = ref _obstacles[i];
            if (!other.IsCrate || Flat(other.Position - start).LengthSquared() > CrossSearch * CrossSearch
                || !TryFindTop(other.Handle, tag.Radius, out CrateTop top))
            {
                continue;
            }

            int count = ListWays(finder, top, tag, habits, goal, ways, AnyWay);
            there.Fill(-1);
            for (int to = 0; to < count; to++)
            {
                bool leads = false;
                for (int from = 0; from < count && ways[to].Down >= 0; from++)
                {
                    leads |= ways[from].Up >= 0 && MathF.Abs(ways[from].Ground.Y - ways[to].Ground.Y) > tag.StepHeight;
                }

                if (!leads || !IsClearWay(top, ways[to]))
                {
                    continue;
                }

                FoundPath on = finder.Find(ways[to].Piece, ways[to].Ground, goalPiece, goal, _tried);
                _triedPieces += finder.Visited;
                if (!on.Reaches || on.Length + CrossCost >= best)
                {
                    continue;
                }

                for (int from = 0; from < count; from++)
                {
                    if (ways[from].Up < 0 || MathF.Abs(ways[from].Ground.Y - ways[to].Ground.Y) <= tag.StepHeight)
                    {
                        continue;
                    }

                    if (there[from] < 0)
                    {
                        // How far it is to this side of the crate, found once however many ways off it is tried with.
                        there[from] = float.MaxValue;
                        if (IsClearWay(top, ways[from]))
                        {
                            FoundPath way = finder.Find(piece, start, ways[from].Piece, ways[from].Ground, _tried);
                            _triedPieces += finder.Visited;
                            there[from] = way.Reaches ? way.Length : float.MaxValue;
                        }
                    }

                    if (there[from] < float.MaxValue && there[from] + CrossCost + on.Length < best)
                    {
                        (best, over) = (there[from] + CrossCost + on.Length, ways[from]);
                    }
                }
            }
        }

        return best < direct;
    }
}

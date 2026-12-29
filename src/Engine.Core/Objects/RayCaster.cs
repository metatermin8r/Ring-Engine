using System.Numerics;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Objects;

/// <param name="Handle">The object that was hit. None for the level's own walls and floors, which are not an object.</param>
/// <param name="Point">Where the line met the surface. With a radius, where the middle of the ball was.</param>
/// <param name="Normal">Which way the surface faces where it was hit.</param>
/// <param name="IsStructure">True if it was the level's structure that was hit.</param>
/// <param name="Surface">The breakable piece of the level that was hit, or -1.</param>
/// <param name="Triangle">The triangle of the level's structure that was hit, or -1. It says what the surface is made of.</param>
public readonly record struct RayHit(
    DatumHandle Handle, float Distance, Vector3 Point, Vector3 Normal, bool IsStructure = false, int Surface = -1, int Triangle = -1);

public enum RayTarget
{
    /// <summary>Anything that gets in the way of a projectile.</summary>
    Solid,
    /// <summary>Only solid scenery, which is what blocks an explosion.</summary>
    Scenery,
    /// <summary>What someone cannot see past: solid scenery and crates, but not people.</summary>
    Sight,
    /// <summary>What a vehicle cannot drive through: solid scenery and other vehicles.</summary>
    Ground,
    /// <summary>Anything that can be seen, for picking with the mouse.</summary>
    Visible,
}

/// <summary>
/// Finds what a line through the world hits first, using each object's simple
/// shape and the triangles of the level's structure. This does not use the physics
/// library: when two surfaces are equally near, its answer can depend on things that
/// are not saved. Here it is always the structure before any object, and then the
/// object in the lower slot.
/// </summary>
public static class RayCaster
{
    /// <param name="direction">Must have a length of 1.</param>
    /// <param name="radius">Above 0, casts a ball of this size and not a thin line.</param>
    /// <param name="ignore">An object to pass straight through.</param>
    /// <param name="ignoreToo">And another. If it is a vehicle, whoever is riding in it is passed through as well.</param>
    /// <param name="hidden">For an editor: everything it has hidden, which is passed through too. The simulation never gives any.</param>
    public static RayHit? Cast(
        World world,
        Vector3 origin,
        Vector3 direction,
        float distance = float.MaxValue,
        RayTarget target = RayTarget.Visible,
        float radius = 0,
        DatumHandle ignore = default,
        DatumHandle ignoreToo = default,
        HashSet<DatumHandle>? hidden = null)
    {
        // The level's walls and floors stop everything, and are in view of everyone.
        // A piece that has broken is not there, and sight passes through what can be seen through.
        StructureGrid? walls = world.Level.Structure;
        RayHit? nearest = walls?.Cast(origin, direction, distance, radius, world.Breakables.Broken, target == RayTarget.Sight)
            is var (wallDistance, wallNormal, triangle)
            ? new RayHit(
                DatumHandle.None, wallDistance, origin + direction * wallDistance, wallNormal, IsStructure: true, walls!.FindSurface(triangle), triangle)
            : null;
        foreach (DatumHandle handle in world.Objects)
        {
            ref readonly ObjectData data = ref world.State.Objects.Get(handle);
            bool isSpared = !ignoreToo.IsNone
                && (handle == ignoreToo || (data.Type == ObjectType.Biped && world.State.Bipeds.Get(data.Details).Vehicle == ignoreToo));
            if (handle == ignore || isSpared || hidden?.Contains(handle) == true || world.Level.Definitions[data.Definition].Tag is not IAppearance look
                || !IsTarget(world, data, look, target))
            {
                continue;
            }

            // A vehicle that is solid as several boxes is hit box by box, so that what is inside its hull can be reached
            // through any opening, and a shot fired from inside it goes out through one.
            if (look is VehicleTag { CollisionBoxes.Count: > 0 } hollow)
            {
                float hatch = world.State.Vehicles.Get(data.Details).Hatch;
                for (int i = 0; i < hollow.CollisionBoxes.Count; i++)
                {
                    (Vector3 place, Quaternion turn) = hollow.FindBox(i, hatch);
                    ObjectData box = data;
                    box.Position = data.Position + Vector3.Transform(place, data.Rotation);
                    box.Rotation = Quaternion.Concatenate(turn, data.Rotation);
                    if (CastAt(box, ObjectShape.Box, hollow.CollisionBoxes[i].Size, origin, direction, distance, radius) is var (boxDistance, boxNormal)
                        && (nearest is null || boxDistance < nearest.Value.Distance))
                    {
                        nearest = new RayHit(handle, boxDistance, origin + direction * boxDistance, Vector3.Transform(boxNormal, box.Rotation));
                    }
                }

                continue;
            }

            // A platform with more boxes than its own, such as a walking machine's legs, can be hit on any of them.
            if (look is DeviceMachineTag { CollisionBoxes.Count: > 0 } legged)
            {
                for (int i = 0; i < legged.CollisionBoxes.Count; i++)
                {
                    ObjectData box = data;
                    box.Position = data.Position + Vector3.Transform(legged.CollisionBoxes[i].Position, data.Rotation);
                    if (CastAt(box, ObjectShape.Box, legged.CollisionBoxes[i].Size, origin, direction, distance, radius) is var (boxDistance, boxNormal)
                        && (nearest is null || boxDistance < nearest.Value.Distance))
                    {
                        nearest = new RayHit(handle, boxDistance, origin + direction * boxDistance, Vector3.Transform(boxNormal, box.Rotation));
                    }
                }
            }

            // Someone crouching is a shorter thing to hit, with their feet where they were.
            ObjectData shape = data;
            Vector3 size = look.Size;
            if (data.Type == ObjectType.Biped && world.State.Bipeds.Get(data.Details) is { Crouch: > 0 } crouched)
            {
                float share = BipedSystem.FindHeightShare(crouched, (BipedTag)look);
                shape.Position.Y -= size.Y * (1 - share) / 2;
                size.Y *= share;
            }

            if (CastAt(shape, look.Shape, size, origin, direction, distance, radius) is var (hitDistance, normal)
                && (nearest is null || hitDistance < nearest.Value.Distance))
            {
                nearest = new RayHit(
                    handle, hitDistance, origin + direction * hitDistance, Vector3.Transform(normal, data.Rotation));
            }
        }

        return nearest;
    }

    /// <summary>Casts at a single object. The normal is in the object's own space.</summary>
    internal static (float Distance, Vector3 Normal)? CastAt(
        in ObjectData data, IAppearance look, Vector3 origin, Vector3 direction, float distance, float radius) =>
        CastAt(data, look.Shape, look.Size, origin, direction, distance, radius);

    /// <summary>The same, for a shape of some other size than its tag gives.</summary>
    internal static (float Distance, Vector3 Normal)? CastAt(
        in ObjectData data, ObjectShape shape, Vector3 size, Vector3 origin, Vector3 direction, float distance, float radius)
    {
        // Skip anything whose surrounding ball is missed, which is nearly everything.
        Vector3 toCenter = data.Position - origin;
        float reach = size.Length() / 2 + radius;
        float along = Vector3.Dot(toCenter, direction);
        if (along < -reach || along - reach > distance || toCenter.LengthSquared() - along * along > reach * reach)
        {
            return null;
        }

        // Work in the object's own space, where its shape is upright and centered.
        Quaternion undo = Quaternion.Conjugate(data.Rotation);
        Vector3 localOrigin = Vector3.Transform(-toCenter, undo);
        Vector3 localDirection = Vector3.Transform(direction, undo);
        (float Distance, Vector3 Normal)? hit = shape == ObjectShape.Box
            ? CastBox(localOrigin, localDirection, size / 2 + new Vector3(radius))
            : CastRound(localOrigin, localDirection, size, radius, shape);
        return hit is var (hitDistance, _) && hitDistance <= distance ? hit : null;
    }

    internal static bool IsTarget(World world, in ObjectData data, IAppearance look, RayTarget target)
    {
        // A body stops nothing: shots, blows and lines of sight all go through it.
        if (data.Type == ObjectType.Biped && world.State.Bipeds.Get(data.Details).IsDead)
        {
            return false;
        }

        // A machine that is shut is as solid as scenery, and one that is open is not there at all.
        bool isSolidScenery = (look is SceneryTag scenery && scenery.IsSolid)
            || (data.Type == ObjectType.DeviceMachine && world.State.Devices.Get(data.Details).IsSolid != 0);
        return target switch
        {
            RayTarget.Scenery => isSolidScenery,
            RayTarget.Ground => isSolidScenery || data.Type == ObjectType.Vehicle,
            RayTarget.Sight => isSolidScenery || data.Type == ObjectType.Crate,
            RayTarget.Solid => isSolidScenery || data.Type is ObjectType.Crate or ObjectType.Biped or ObjectType.Vehicle,
            _ => data.Type != ObjectType.Weapon || world.State.Weapons.Get(data.Details).Owner.IsNone,
        };
    }

    private static (float Distance, Vector3 Normal)? CastBox(Vector3 origin, Vector3 direction, Vector3 half)
    {
        float enter = float.NegativeInfinity;
        float leave = float.PositiveInfinity;
        Vector3 normal = Vector3.Zero;
        for (int axis = 0; axis < 3; axis++)
        {
            if (MathF.Abs(direction[axis]) < 1e-8f)
            {
                if (MathF.Abs(origin[axis]) > half[axis])
                {
                    return null;
                }

                continue;
            }

            float side = direction[axis] > 0 ? -1 : 1;
            float near = (side * half[axis] - origin[axis]) / direction[axis];
            float far = (-side * half[axis] - origin[axis]) / direction[axis];
            if (near > enter)
            {
                enter = near;
                normal = Vector3.Zero;
                normal[axis] = side;
            }

            leave = MathF.Min(leave, far);
        }

        // Starting inside does not count, or nothing could ever get out.
        return enter <= leave && enter >= 0 ? (enter, normal) : null;
    }

    /// <summary>A sphere or capsule, matching the shapes in <see cref="Rendering.ShapeGeometry"/>.</summary>
    private static (float Distance, Vector3 Normal)? CastRound(
        Vector3 origin, Vector3 direction, Vector3 size, float extra, ObjectShape shape)
    {
        float straight = shape == ObjectShape.Capsule ? Math.Max(size.Y - Math.Max(size.X, size.Z), 0) : 0;
        Vector3 radius = new Vector3(size.X, size.Y - straight, size.Z) / 2 + new Vector3(extra);

        // Squash space so that every radius is 1. Distances along the line are unaffected.
        Vector3 start = origin / radius;
        Vector3 step = direction / radius;
        float half = straight / 2 / radius.Y;
        (float Distance, Vector3 Normal)? nearest = null;

        // The straight section: an endless cylinder, cut off at its ends.
        var flatStart = new Vector3(start.X, 0, start.Z);
        var flatStep = new Vector3(step.X, 0, step.Z);
        if (half > 0 && Solve(flatStart, flatStep) is float side && MathF.Abs(start.Y + step.Y * side) <= half)
        {
            nearest = (side, Vector3.Normalize((flatStart + flatStep * side) / radius));
        }

        foreach (float end in (ReadOnlySpan<float>)[half, -half])
        {
            Vector3 fromEnd = start - new Vector3(0, end, 0);
            if (Solve(fromEnd, step) is float distance && (nearest is null || distance < nearest.Value.Distance))
            {
                // The half of each end that faces the middle is inside the capsule.
                Vector3 point = fromEnd + step * distance;
                if (half == 0 || point.Y * end >= 0)
                {
                    nearest = (distance, Vector3.Normalize(point / radius));
                }
            }
        }

        return nearest;

        // Where a line first enters a circle or sphere of radius 1.
        static float? Solve(Vector3 start, Vector3 step)
        {
            float a = Vector3.Dot(step, step);
            float b = Vector3.Dot(start, step);
            float c = Vector3.Dot(start, start) - 1;
            float inside = b * b - a * c;
            if (a < 1e-12f || inside < 0)
            {
                return null;
            }

            float distance = (-b - MathF.Sqrt(inside)) / a;
            return distance >= 0 ? distance : null;
        }
    }
}

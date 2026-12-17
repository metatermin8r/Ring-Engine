using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Editor;

/// <param name="Normal">Which way the surface faces where it was hit.</param>
public readonly record struct PickHit(DatumHandle Handle, float Distance, Vector3 Point, Vector3 Normal);

/// <summary>Finds what is under the mouse, using each object's simple shape.</summary>
public static class ObjectPicker
{
    /// <summary>Returns the nearest object along a line, or null.</summary>
    /// <param name="direction">Must have a length of 1.</param>
    public static PickHit? Cast(World world, Vector3 origin, Vector3 direction)
    {
        PickHit? nearest = null;
        foreach (DatumHandle handle in world.Objects)
        {
            ObjectData data = world.Objects.Get(handle);
            var look = (IAppearance)world.Objects.GetDefinition(handle);

            // Work in the object's own space, where its shape is upright and centered.
            Quaternion undo = Quaternion.Conjugate(data.Rotation);
            Vector3 localOrigin = Vector3.Transform(origin - data.Position, undo);
            Vector3 localDirection = Vector3.Transform(direction, undo);
            (float Distance, Vector3 Normal)? hit = look.Shape == ObjectShape.Box
                ? CastBox(localOrigin, localDirection, look.Size / 2)
                : CastRound(localOrigin, localDirection, look.Size, look.Shape);
            if (hit is var (distance, normal) && (nearest is null || distance < nearest.Value.Distance))
            {
                nearest = new PickHit(
                    handle, distance, origin + direction * distance, Vector3.Transform(normal, data.Rotation));
            }
        }

        return nearest;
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

        // Starting inside does not count, or the camera could never see out.
        return enter <= leave && enter > 0 ? (enter, normal) : null;
    }

    /// <summary>A sphere or capsule, matching the shapes in <see cref="Rendering.ShapeGeometry"/>.</summary>
    private static (float Distance, Vector3 Normal)? CastRound(Vector3 origin, Vector3 direction, Vector3 size, ObjectShape shape)
    {
        float straight = shape == ObjectShape.Capsule ? Math.Max(size.Y - Math.Max(size.X, size.Z), 0) : 0;
        Vector3 radius = new Vector3(size.X, size.Y - straight, size.Z) / 2;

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
            Consider(side, flatStart + flatStep * side);
        }

        foreach (float end in (ReadOnlySpan<float>)[half, -half])
        {
            Vector3 fromEnd = start - new Vector3(0, end, 0);
            if (Solve(fromEnd, step) is float distance)
            {
                // The half of each end that faces the middle is inside the capsule.
                Vector3 point = fromEnd + step * distance;
                if (half == 0 || point.Y * end >= 0)
                {
                    Consider(distance, point);
                }
            }
        }

        return nearest;

        void Consider(float distance, Vector3 point)
        {
            if (nearest is null || distance < nearest.Value.Distance)
            {
                nearest = (distance, Vector3.Normalize(point / radius));
            }
        }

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
            return distance > 0 ? distance : null;
        }
    }
}

using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Tags;

namespace Engine.Core.Simulation;

/// <summary>
/// A place kept in the state block. As in Halo 2, it is a point in some object's
/// own space, named by a handle, or a point in the world when the handle is none.
/// So a place on a lift goes up with the lift: an actor whose post is on one
/// still has its post there when it arrives. Use <see cref="Frames"/> to make one
/// and to read one.
/// </summary>
public struct FramedPosition
{
    /// <summary>The object the point is measured from, or none for the world.</summary>
    public DatumHandle Frame;

    /// <summary>The point, in that object's own directions from its middle, or in the world.</summary>
    public Vector3 Point;
}

/// <summary>Makes and reads <see cref="FramedPosition"/>s.</summary>
public static class Frames
{
    /// <summary>How far above a platform's top a place can be and still be on it: someone's middle, or where they are looking.</summary>
    private const float Above = 2.2f;

    /// <summary>And how far below its top, for a place that is a little into it.</summary>
    private const float Below = 0.25f;

    /// <summary>Where a kept place is in the world now. If what it was measured from has gone, it is read as it stands.</summary>
    public static Vector3 At(this World world, in FramedPosition kept)
    {
        if (kept.Frame.IsNone || !world.Objects.Exists(kept.Frame))
        {
            return kept.Point;
        }

        ObjectData frame = world.Objects.Get(kept.Frame);
        return frame.Position + Vector3.Transform(kept.Point, frame.Rotation);
    }

    /// <summary>
    /// Keeps a place in the world. If it is on something that carries riders, it is
    /// kept as a point on that, and goes where that goes. Only platforms that are
    /// early movers count for now. Vehicles do not, or an actor would know where
    /// someone it had lost sight of had been driven to.
    /// </summary>
    public static FramedPosition Keep(this World world, Vector3 place)
    {
        DatumHandle under = FindUnder(world, place);
        if (under.IsNone)
        {
            return new FramedPosition { Point = place };
        }

        ObjectData frame = world.Objects.Get(under);
        return new FramedPosition { Frame = under, Point = Vector3.Transform(place - frame.Position, Quaternion.Conjugate(frame.Rotation)) };
    }

    /// <summary>The early-mover platform a place is on, or none.</summary>
    public static DatumHandle FindUnder(World world, Vector3 place)
    {
        foreach (DatumHandle details in world.State.Devices)
        {
            DatumHandle handle = world.State.Devices.Get(details).Object;
            if (world.Objects.GetDefinition(handle) is not DeviceMachineTag { MachineType: MachineType.Platform } tag
                || (tag.MachineFlags & MachineFlags.EarlyMover) == 0)
            {
                continue;
            }

            ObjectData body = world.Objects.Get(handle);
            Vector3 local = Vector3.Transform(place - body.Position, Quaternion.Conjugate(body.Rotation));
            Vector3 half = tag.Size / 2;
            if (MathF.Abs(local.X) <= half.X && MathF.Abs(local.Z) <= half.Z && local.Y >= half.Y - Below && local.Y <= half.Y + Above)
            {
                return handle;
            }
        }

        return DatumHandle.None;
    }
}

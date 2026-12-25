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
    /// kept as a point on that, and goes where that goes: a platform that is an early
    /// mover, or a vehicle that is one, as in Halo 2. An ordinary vehicle is not, or
    /// an actor would know where someone it had lost sight of had been driven to.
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

    /// <summary>
    /// Where one of the level's firing positions or move positions is now. As in Halo 2,
    /// one that was placed on a lift is on the lift wherever the lift has got to, and
    /// one placed inside a vehicle that carries people is in it wherever it has flown
    /// to. Any other is where it was placed.
    /// </summary>
    public static Vector3 At(this World world, IPlacement position)
    {
        if (!world.Level.TryFindFrame(position, out int placement, out Vector3 point))
        {
            return position.Position;
        }

        DatumHandle frame = world.Level.Placements[placement].Source is VehiclePlacement
            ? world.Vehicles.FindPlaced(placement) : world.Devices.FindPlaced(placement);
        return frame.IsNone ? position.Position : world.At(new FramedPosition { Frame = frame, Point = point });
    }

    /// <summary>
    /// True if a point, in a vehicle's own space, is on the vehicle: over the top of one
    /// of the boxes it is solid as, and not far above or below it. So the floor of a
    /// dropship's bay counts, and so does its roof, but the ground under it does not,
    /// and neither does its ramp, which moves by itself. A vehicle that is solid as one
    /// box of its size is stood on like a platform.
    /// </summary>
    public static bool IsOn(Vector3 local, VehicleTag tag)
    {
        if (tag.CollisionBoxes.Count == 0)
        {
            return IsOn(local, tag.Size);
        }

        for (int i = 0; i < tag.CollisionBoxes.Count; i++)
        {
            VehicleCollisionBox box = tag.CollisionBoxes[i];
            if ((box.Flags & VehicleBoxFlags.OnHatch) == 0 && IsOn(local - box.Position, box.Size))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// What a place is aboard, or none: a vehicle that carries people, or a platform that
    /// is a deck, such as a walking machine. Whoever stands there fights from the
    /// positions that ride on it. See <see cref="FindUnder"/>.
    /// </summary>
    public static DatumHandle FindShip(World world, Vector3 place)
    {
        foreach (DatumHandle details in world.State.Devices)
        {
            DatumHandle handle = world.State.Devices.Get(details).Object;
            if (world.Objects.GetDefinition(handle) is DeviceMachineTag tag && IsDeck(tag))
            {
                ObjectData body = world.Objects.Get(handle);
                if (IsOn(Vector3.Transform(place - body.Position, Quaternion.Conjugate(body.Rotation)), tag.Size))
                {
                    return handle;
                }
            }
        }

        foreach (DatumHandle details in world.State.Vehicles)
        {
            DatumHandle handle = world.State.Vehicles.Get(details).Object;
            if (world.Objects.GetDefinition(handle) is not VehicleTag tag || (tag.Flags & VehicleFlags.EarlyMover) == 0)
            {
                continue;
            }

            ObjectData body = world.Objects.Get(handle);
            if (IsOn(Vector3.Transform(place - body.Position, Quaternion.Conjugate(body.Rotation)), tag))
            {
                return handle;
            }
        }

        return DatumHandle.None;
    }

    /// <summary>True for a platform that carries what stands on it and is somewhere to fight from.</summary>
    public static bool IsDeck(DeviceMachineTag tag) =>
        tag.MachineType == MachineType.Platform && (tag.MachineFlags & (MachineFlags.EarlyMover | MachineFlags.Deck)) == (MachineFlags.EarlyMover | MachineFlags.Deck);

    /// <summary>True if a point, in a platform's own space, is on the platform: over its top, and not far above or below it.</summary>
    public static bool IsOn(Vector3 local, Vector3 size) =>
        MathF.Abs(local.X) <= size.X / 2 && MathF.Abs(local.Z) <= size.Z / 2 && local.Y >= size.Y / 2 - Below && local.Y <= size.Y / 2 + Above;

    /// <summary>The early mover a place is on or in, or none: a platform, or a vehicle.</summary>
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
            if (IsOn(local, tag.Size))
            {
                return handle;
            }
        }

        // And a vehicle that carries what is in it.
        return FindShip(world, place);
    }
}

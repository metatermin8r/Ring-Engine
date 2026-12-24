using System.Collections.Immutable;
using System.Numerics;
using System.Runtime.CompilerServices;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Actors;

/// <summary>What a script has told an actor to do. Only flying orders exist so far.</summary>
internal enum OrderKind
{
    None,

    /// <summary>Fly to a place and stop there, facing the way its flag does.</summary>
    FlyTo,

    /// <summary>Fly past a place without slowing down.</summary>
    FlyBy,
}

/// <summary>How an actor's last order ended, as the decisions give it: it was done, it could not be done, or another took its place.</summary>
internal enum OrderEnd
{
    None,
    Finished,
    Aborted,
    Replaced,
}

/// <summary>One order. The place is kept the way every place in the state block is, so one on a lift goes where the lift goes.</summary>
internal struct ActorOrder
{
    public OrderKind Kind;
    public FramedPosition Place;

    /// <summary>For flying to a place: which way to face there, in radians.</summary>
    public float Yaw;

    /// <summary>How near counts as there, in meters. 0 for the vehicle's own.</summary>
    public float Tolerance;
}

[InlineArray(Count)]
internal struct ActorOrders
{
    public const int Count = 8;

    private ActorOrder _first;
}

/// <summary>
/// Orders that scripts give to actors, as Halo 2 and 3 give them in command scripts.
/// Here they are ordinary script functions, and a script waits for one with
/// sleep_until. An actor works through its orders one after another. While it has
/// any, it does nothing else: it does not fight, flee or look about. The first use
/// is a dropship's pilot, which flies through the places it is given.
/// </summary>
internal sealed class Orders(World world, Squads squads)
{
    /// <summary>How much of the stopping distance its brakes give a pilot allows itself, so that it does not overshoot.</summary>
    private const float BrakingShare = 0.6f;

    /// <summary>How slowly a pilot has to be going to count as stopped at a place, in meters a second.</summary>
    private const float Stopped = 1;

    /// <summary>And how nearly facing the right way, in radians.</summary>
    private const float Facing = 5 * MathF.PI / 180;

    private Span<ActorData> Actors => world.State.Actors.Items;

    /// <summary>
    /// Adds an order to the end of what each living actor of an encounter or squad has
    /// to do, in the order they were placed. One whose list is full does not take it.
    /// Returns how many took it.
    /// </summary>
    public int Give(int ai, OrderKind kind, Vector3 place, float yaw, float tolerance)
    {
        int count = 0;
        foreach (DatumHandle details in world.State.Bipeds)
        {
            ref ActorData actor = ref Actors[details.Index];
            if (squads.IsIn(actor, ai) && !world.State.Bipeds.Get(details).IsDead && actor.OrderCount < ActorOrders.Count)
            {
                actor.Orders[actor.OrderCount++] = new ActorOrder { Kind = kind, Place = world.Keep(place), Yaw = yaw, Tolerance = tolerance };
                actor.LastOrderEnd = OrderEnd.None;
                count++;
            }
        }

        return count;
    }

    /// <summary>Takes away everything the actors of an encounter or squad were told to do. Their orders end as replaced.</summary>
    public void Clear(int ai)
    {
        foreach (DatumHandle details in world.State.Bipeds)
        {
            ref ActorData actor = ref Actors[details.Index];
            if (squads.IsIn(actor, ai) && actor.OrderCount > 0)
            {
                End(ref actor, OrderEnd.Replaced, all: true);
            }
        }
    }

    /// <summary>True while any actor of an encounter or squad still has an order to carry out.</summary>
    public bool IsRunning(int ai)
    {
        foreach (DatumHandle details in world.State.Bipeds)
        {
            if (squads.IsIn(Actors[details.Index], ai) && Actors[details.Index].OrderCount > 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True if the last order of any actor of an encounter or squad ended because it could not be carried out.</summary>
    public bool WasAborted(int ai)
    {
        foreach (DatumHandle details in world.State.Bipeds)
        {
            if (squads.IsIn(Actors[details.Index], ai) && Actors[details.Index].LastOrderEnd == OrderEnd.Aborted)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>How fast the actors of an encounter or squad fly under orders, as a share of their vehicle's speeds, as in Halo 3.</summary>
    public void SetSpeed(int ai, float scale)
    {
        foreach (DatumHandle details in world.State.Bipeds)
        {
            if (squads.IsIn(Actors[details.Index], ai))
            {
                Actors[details.Index].OrderSpeed = Math.Clamp(scale, 0.05f, 1);
            }
        }
    }

    /// <summary>
    /// Has an actor carry out its first order, by working its controls. Returns false
    /// if it has none, and then it thinks for itself as usual.
    /// </summary>
    public bool Follow(ref ActorData actor, ref BipedData biped)
    {
        // The only orders are for flying, and only whoever is flying something can carry them out.
        DatumHandle vehicle = biped.Vehicle;
        if (!biped.IsSeated || !world.Objects.Exists(vehicle) || world.Vehicles.FindDriver(vehicle) != biped.Object
            || world.Objects.GetDefinition(vehicle) is not VehicleTag { VehicleType: VehicleType.HumanPlane } tag || world.Vehicles.IsWreck(vehicle))
        {
            if (actor.OrderCount > 0)
            {
                End(ref actor, OrderEnd.Aborted, all: true);
            }

            return false;
        }

        // A pilot flies where scripts tell it and nowhere else. With nothing to do it holds its ship where it is,
        // and does not think for itself, or it would fly back to wherever it was posted.
        world.Navigation.Halt(biped.Object);
        if (actor.OrderCount == 0)
        {
            return true;
        }

        ActorOrder order = actor.Orders[0];
        ObjectData body = world.Objects.Get(vehicle);
        VehicleData ship = world.Vehicles.Get(vehicle);
        Vector3 to = world.At(order.Place) - body.Position;
        Vector3 flat = to with { Y = 0 };
        float distance = flat.Length();
        float scale = actor.OrderSpeed > 0 ? actor.OrderSpeed : 1;
        bool stops = order.Kind == OrderKind.FlyTo;

        // As fast as it may go, or for a place to stop at, as fast as it can go and still stop there.
        float slide = Math.Max(tag.MaximumLeftSlide, tag.MaximumRightSlide);
        float along = tag.MaximumForwardSpeed * scale;
        float rise = slide * scale;
        if (stops)
        {
            along = Math.Min(along, MathF.Sqrt(2 * tag.SpeedDeceleration * BrakingShare * distance));
            rise = Math.Min(rise, MathF.Sqrt(2 * tag.SlideDeceleration * BrakingShare * MathF.Abs(to.Y)));
        }

        Vector3 wanted = distance > 0.01f ? flat / distance * along : Vector3.Zero;

        // Far off, it turns to where it is going. Inside its sideslip distance it slides there, as Halo's
        // dropships do, and turns to face the way it was told to.
        Vector3 nose = Vector3.Transform(-Vector3.UnitZ, body.Rotation);
        float heading = MathF.Atan2(-nose.X, -nose.Z);
        bool isNear = distance <= tag.AiSideslipDistance;
        biped.Yaw = !isNear ? MathF.Atan2(-flat.X, -flat.Z) : stops ? order.Yaw : heading;
        var ahead = new Vector3(-MathF.Sin(heading), 0, -MathF.Cos(heading));
        var right = new Vector3(MathF.Cos(heading), 0, -MathF.Sin(heading));
        float forward = Vector3.Dot(wanted, ahead);
        float most = forward >= 0 ? tag.MaximumForwardSpeed : tag.MaximumReverseSpeed;
        biped.Move = new Vector2(
            slide > 0 ? Math.Clamp(Vector3.Dot(wanted, right) / slide, -1, 1) : 0,
            most > 0 ? Math.Clamp(forward / most, -1, 1) : 0);
        biped.MoveUp = slide > 0 ? Math.Clamp(MathF.Sign(to.Y) * rise / slide, -1, 1) : 0;
        world.Vehicles.SetHovering(vehicle, true);

        float tolerance = order.Tolerance > 0 ? order.Tolerance : tag.AiDestinationRadius;
        bool isSettled = !stops
            || (ship.Velocity.Length() < Stopped && MathF.Abs(MathF.IEEERemainder(order.Yaw - heading, MathF.Tau)) < Facing);
        if (to.Length() <= tolerance && isSettled)
        {
            End(ref actor, OrderEnd.Finished, all: false);
        }

        return true;
    }

    /// <summary>Ends an actor's first order, or all of them.</summary>
    private static void End(ref ActorData actor, OrderEnd end, bool all)
    {
        int left = all ? 0 : actor.OrderCount - 1;
        for (int i = 0; i < ActorOrders.Count; i++)
        {
            actor.Orders[i] = i < left ? actor.Orders[i + 1] : default;
        }

        (actor.OrderCount, actor.LastOrderEnd) = (left, end);
    }
}

/// <summary>The script functions for orders. Halo's take no actor, because they run in a script of the actor's own. Ours name it first.</summary>
internal static class OrderVerbs
{
    public static ImmutableArray<ScriptVerb> All { get; } =
    [
        new("cs_fly_to", ScriptType.Void, [ScriptType.Ai, ScriptType.CutsceneFlag, ScriptType.Real],
            "Has the pilots of an encounter or squad fly to a cutscene flag and stop there, facing the way it does. They count as there when this many meters from it, or 0 for what their vehicle's tag says.",
            (context, arguments) => Give(context, arguments, OrderKind.FlyTo, arguments[2].AsReal)),
        new("cs_fly_by", ScriptType.Void, [ScriptType.Ai, ScriptType.CutsceneFlag, ScriptType.Real],
            "Has them fly past a cutscene flag without slowing down, and go on to whatever they were told next. They count as past it when this many meters from it, or 0 for what their vehicle's tag says.",
            (context, arguments) => Give(context, arguments, OrderKind.FlyBy, arguments[2].AsReal)),
        new("cs_vehicle_speed", ScriptType.Void, [ScriptType.Ai, ScriptType.Real],
            "How fast they fly under orders, from 0 to 1 of what their vehicle can do, as in Halo 3.",
            (context, arguments) =>
            {
                context.World.Actors.Orders.SetSpeed(arguments[0].Bits, arguments[1].AsReal);
                return ScriptValue.Void;
            }),
        new("cs_running", ScriptType.Boolean, [ScriptType.Ai], "True while any of them still has an order to carry out.",
            (context, arguments) => ScriptValue.FromBoolean(context.World.Actors.Orders.IsRunning(arguments[0].Bits))),
        new("cs_aborted", ScriptType.Boolean, [ScriptType.Ai],
            "True if the last order of any of them ended because it could not be carried out: its pilot was no longer flying anything.",
            (context, arguments) => ScriptValue.FromBoolean(context.World.Actors.Orders.WasAborted(arguments[0].Bits))),
        new("cs_stop", ScriptType.Void, [ScriptType.Ai], "Takes away everything they were told to do. They think for themselves again.",
            (context, arguments) =>
            {
                context.World.Actors.Orders.Clear(arguments[0].Bits);
                return ScriptValue.Void;
            }),
    ];

    private static ScriptValue Give(ScriptContext context, ReadOnlySpan<ScriptValue> arguments, OrderKind kind, float tolerance)
    {
        (Vector3 place, Quaternion rotation) = context.World.Level.Flags[arguments[1].Bits];
        Vector3 facing = Vector3.Transform(-Vector3.UnitZ, rotation);
        if (context.World.Actors.Orders.Give(arguments[0].Bits, kind, place, MathF.Atan2(-facing.X, -facing.Z), tolerance) == 0)
        {
            context.Output.Print($"{(kind == OrderKind.FlyTo ? "cs_fly_to" : "cs_fly_by")} was ignored, because nobody of that name is there to take the order.");
        }

        return ScriptValue.Void;
    }
}

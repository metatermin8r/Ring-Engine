using System.Collections.Immutable;
using System.Numerics;
using Engine.Core.Scripting;
using Engine.Core.Simulation;

namespace Engine.Core.Objects;

/// <summary>What scripts can do with objects. Scripts refer to objects by the names given to them in the level.</summary>
internal static class ObjectVerbs
{
    public static ImmutableArray<ScriptVerb> All { get; } =
    [
        new("object_create", ScriptType.Void, [ScriptType.ObjectName],
            "Creates a named object where the level places it. Does nothing if it already exists.",
            (context, arguments) =>
            {
                context.Objects.CreatePlaced(arguments[0].Bits);
                return ScriptValue.Void;
            }),
        new("object_create_anew", ScriptType.Void, [ScriptType.ObjectName],
            "Creates a named object, first removing it if it already exists.",
            (context, arguments) =>
            {
                context.Objects.Destroy(context.Objects.FindPlaced(arguments[0].Bits));
                context.Objects.CreatePlaced(arguments[0].Bits);
                return ScriptValue.Void;
            }),
        new("object_destroy", ScriptType.Void, [ScriptType.Object], "Removes an object, if it exists.",
            (context, arguments) =>
            {
                context.Objects.Destroy(context.GetObject(arguments[0]));
                return ScriptValue.Void;
            }),
        new("object_exists", ScriptType.Boolean, [ScriptType.Object], "True if an object exists.",
            (context, arguments) => ScriptValue.FromBoolean(!context.GetObject(arguments[0]).IsNone)),
        new("object_count", ScriptType.Long, [], "How many objects exist, scenery included.",
            (context, arguments) => ScriptValue.FromLong(context.Objects.Count)),
        new("object_set_position", ScriptType.Void, [ScriptType.Object, ScriptType.Real, ScriptType.Real, ScriptType.Real],
            "Moves an object to x, y, z. Scenery cannot be moved.",
            (context, arguments) =>
            {
                DatumHandle handle = context.GetObject(arguments[0]);
                if (handle.IsNone)
                {
                    return ScriptValue.Void;
                }

                ObjectData data = context.Objects.Get(handle);
                if (data.Type == ObjectType.Scenery)
                {
                    context.Output.Print("object_set_position was ignored, because scenery cannot be moved.");
                    return ScriptValue.Void;
                }

                var position = new Vector3(arguments[1].AsReal, arguments[2].AsReal, arguments[3].AsReal);
                context.Objects.SetTransform(handle, position, data.Rotation);
                return ScriptValue.Void;
            }),
        new("object_push", ScriptType.Void, [ScriptType.Object, ScriptType.Real, ScriptType.Real, ScriptType.Real],
            "Shoves an object along x, y, z. Heavier objects need a harder push.",
            (context, arguments) =>
            {
                DatumHandle handle = context.GetObject(arguments[0]);
                if (!handle.IsNone)
                {
                    var push = new Vector3(arguments[1].AsReal, arguments[2].AsReal, arguments[3].AsReal);
                    Damage.Apply(context.World, handle, new DamageHit { Push = push, Point = context.Objects.Get(handle).Position });
                }

                return ScriptValue.Void;
            }),
        new("object_damage", ScriptType.Void, [ScriptType.Object, ScriptType.Real],
            "Hurts a biped. Does nothing to other objects.",
            (context, arguments) =>
            {
                DatumHandle handle = context.GetObject(arguments[0]);
                if (!handle.IsNone)
                {
                    Damage.Apply(context.World, handle, new DamageHit { Amount = arguments[1].AsReal });
                }

                return ScriptValue.Void;
            }),
        new("garbage_collect_now", ScriptType.Void, [],
            "Clears away every dead body and wrecked vehicle that no player is near, without waiting for it to have lain long enough.",
            (context, arguments) =>
            {
                context.World.Bipeds.CollectGarbage();
                context.World.Vehicles.CollectGarbage();
                return ScriptValue.Void;
            }),
        new("object_health", ScriptType.Real, [ScriptType.Object],
            "The health and shield a biped has left. 0 if it is gone, or is not a biped.",
            (context, arguments) =>
            {
                DatumHandle handle = context.GetObject(arguments[0]);
                if (handle.IsNone || context.Objects.Get(handle).Type != ObjectType.Biped)
                {
                    return ScriptValue.FromReal(0);
                }

                BipedData biped = context.World.Bipeds.Get(handle);
                return ScriptValue.FromReal(biped.Health + biped.Shield);
            }),
    ];
}

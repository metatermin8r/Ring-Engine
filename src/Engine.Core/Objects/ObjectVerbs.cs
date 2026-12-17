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
        new("object_destroy", ScriptType.Void, [ScriptType.ObjectName], "Removes a named object, if it exists.",
            (context, arguments) =>
            {
                context.Objects.Destroy(context.Objects.FindPlaced(arguments[0].Bits));
                return ScriptValue.Void;
            }),
        new("object_exists", ScriptType.Boolean, [ScriptType.ObjectName], "True if a named object exists.",
            (context, arguments) => ScriptValue.FromBoolean(!context.Objects.FindPlaced(arguments[0].Bits).IsNone)),
        new("object_count", ScriptType.Long, [], "How many objects exist, scenery included.",
            (context, arguments) => ScriptValue.FromLong(context.Objects.Count)),
        new("object_set_position", ScriptType.Void, [ScriptType.ObjectName, ScriptType.Real, ScriptType.Real, ScriptType.Real],
            "Moves a named object to x, y, z. Scenery cannot be moved.",
            (context, arguments) =>
            {
                DatumHandle handle = context.Objects.FindPlaced(arguments[0].Bits);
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
    ];
}

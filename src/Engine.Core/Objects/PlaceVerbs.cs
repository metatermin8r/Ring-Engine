using System.Collections.Immutable;
using System.Numerics;
using Engine.Core.Scripting;
using Engine.Core.Simulation;

namespace Engine.Core.Objects;

/// <summary>
/// What scripts can do with lists of objects, trigger volumes and cutscene flags.
/// The names and meanings are Halo's. Volumes and flags are written by the names
/// the level gives them.
/// </summary>
internal static class PlaceVerbs
{
    public static ImmutableArray<ScriptVerb> All { get; } =
    [
        new("players", ScriptType.ObjectList, [], "A list of the players who are in the level, in player order.",
            (context, arguments) =>
            {
                DatumHandle biped = context.World.Player.Biped;
                if (biped.IsNone)
                {
                    return ScriptValue.FromList(DatumHandle.None);
                }

                ScriptValue list = context.NewList();
                context.AddToList(list, biped);
                return list;
            }),
        new("cheat_bump_possession", ScriptType.Void, [ScriptType.Boolean],
            "Turns taking over whoever the player walks into on or off. For trying a level out.",
            (context, arguments) =>
            {
                context.World.Player.SetBumpPossession(arguments[0].AsBoolean);
                return ScriptValue.Void;
            }),
        new("cheat_active_camouflage", ScriptType.Void, [ScriptType.Boolean],
            "Camouflages the player, or uncovers them. For trying a level out.",
            (context, arguments) =>
            {
                if (context.World.Player.Biped is { IsNone: false } player)
                {
                    context.World.Bipeds.SetCamouflage(player, arguments[0].AsBoolean);
                }

                return ScriptValue.Void;
            }),
        new("unit_set_active_camo", ScriptType.Void, [ScriptType.Object, ScriptType.Boolean, ScriptType.Real],
            "Camouflages a biped, or uncovers it, taking this many seconds to fade. 0 for the usual time.",
            (context, arguments) =>
            {
                DatumHandle unit = context.GetObject(arguments[0]);
                if (!unit.IsNone && context.World.Objects.Get(unit).Type == ObjectType.Biped)
                {
                    context.World.Bipeds.SetCamouflage(unit, arguments[1].AsBoolean, 0, arguments[2].AsReal);
                }

                return ScriptValue.Void;
            }),
        new("unit_set_desired_flashlight_state", ScriptType.Void, [ScriptType.Object, ScriptType.Boolean],
            "Turns a biped's flashlight on or off. One with no flashlight stays dark.",
            (context, arguments) =>
            {
                DatumHandle unit = context.GetObject(arguments[0]);
                if (!unit.IsNone && context.World.Objects.Get(unit).Type == ObjectType.Biped)
                {
                    context.World.Bipeds.SetLight(unit, arguments[1].AsBoolean);
                }

                return ScriptValue.Void;
            }),
        new("unit_get_current_flashlight_state", ScriptType.Boolean, [ScriptType.Object], "True if a biped's flashlight is on.",
            (context, arguments) =>
            {
                DatumHandle unit = context.GetObject(arguments[0]);
                return ScriptValue.FromBoolean(
                    !unit.IsNone && context.World.Objects.Get(unit).Type == ObjectType.Biped && context.World.Bipeds.Get(unit).IsLightOn != 0);
            }),
        new("list_count", ScriptType.Short, [ScriptType.ObjectList], "How many objects are in a list.",
            (context, arguments) =>
            {
                Span<DatumHandle> items = stackalloc DatumHandle[ScriptLimits.ObjectListItems];
                return new ScriptValue(context.ReadList(arguments[0], items), ScriptType.Short);
            }),
        new("list_count_not_dead", ScriptType.Short, [ScriptType.ObjectList],
            "How many objects in a list are not dead. Only a biped can be dead.",
            (context, arguments) =>
            {
                Span<DatumHandle> items = stackalloc DatumHandle[ScriptLimits.ObjectListItems];
                int living = 0;
                foreach (DatumHandle item in items[..context.ReadList(arguments[0], items)])
                {
                    living += context.Objects.Get(item).Type == ObjectType.Biped && context.World.Bipeds.Get(item).Health <= 0 ? 0 : 1;
                }

                return new ScriptValue(living, ScriptType.Short);
            }),
        new("list_get", ScriptType.Object, [ScriptType.ObjectList, ScriptType.Short],
            "One object of a list, counting from 0. Gives none if the list is not that long.",
            (context, arguments) =>
            {
                Span<DatumHandle> items = stackalloc DatumHandle[ScriptLimits.ObjectListItems];
                int count = context.ReadList(arguments[0], items);
                int index = arguments[1].AsInteger;
                return ScriptValue.FromObject(index >= 0 && index < count ? items[index] : DatumHandle.None);
            }),
        new("volume_test_object", ScriptType.Boolean, [ScriptType.TriggerVolume, ScriptType.Object],
            "True if an object's center is inside a trigger volume.",
            (context, arguments) =>
            {
                DatumHandle handle = context.GetObject(arguments[1]);
                return ScriptValue.FromBoolean(!handle.IsNone && IsInside(context, arguments[0], handle));
            }),
        new("volume_test_objects", ScriptType.Boolean, [ScriptType.TriggerVolume, ScriptType.ObjectList],
            "True if any object of a list is inside a trigger volume.",
            (context, arguments) => ScriptValue.FromBoolean(CountOutside(context, arguments[0], arguments[1], out int count) < count)),
        new("volume_test_objects_all", ScriptType.Boolean, [ScriptType.TriggerVolume, ScriptType.ObjectList],
            "True if every object of a list is inside a trigger volume. True for an empty list.",
            (context, arguments) => ScriptValue.FromBoolean(CountOutside(context, arguments[0], arguments[1], out _) == 0)),
        new("object_teleport", ScriptType.Void, [ScriptType.Object, ScriptType.CutsceneFlag],
            "Moves an object to a cutscene flag, facing as it did. Scenery cannot be moved.",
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
                    context.Output.Print("object_teleport was ignored, because scenery cannot be moved.");
                    return ScriptValue.Void;
                }

                // A biped keeps where it was looking, which its rotation alone does not say.
                Quaternion rotation = data.Type == ObjectType.Biped
                    ? BipedSystem.AimRotation(context.World.Bipeds.Get(handle))
                    : data.Rotation;
                context.Objects.SetTransform(handle, context.World.Level.Flags[arguments[1].Bits].Position, rotation);
                return ScriptValue.Void;
            }),
        new("object_set_facing", ScriptType.Void, [ScriptType.Object, ScriptType.CutsceneFlag],
            "Turns an object to face the way a cutscene flag does. Scenery cannot be turned.",
            (context, arguments) =>
            {
                DatumHandle handle = context.GetObject(arguments[0]);
                if (handle.IsNone)
                {
                    return ScriptValue.Void;
                }

                if (context.Objects.Get(handle).Type == ObjectType.Scenery)
                {
                    context.Output.Print("object_set_facing was ignored, because scenery cannot be turned.");
                    return ScriptValue.Void;
                }

                context.Objects.SetFacing(handle, context.World.Level.Flags[arguments[1].Bits].Rotation);
                return ScriptValue.Void;
            }),
    ];

    private static bool IsInside(ScriptContext context, ScriptValue volume, DatumHandle handle) =>
        context.World.Level.Volumes[volume.Bits].Contains(context.Objects.Get(handle).Position);

    /// <param name="count">How many objects the list has.</param>
    private static int CountOutside(ScriptContext context, ScriptValue volume, ScriptValue list, out int count)
    {
        Span<DatumHandle> items = stackalloc DatumHandle[ScriptLimits.ObjectListItems];
        count = context.ReadList(list, items);
        int outside = 0;
        foreach (DatumHandle item in items[..count])
        {
            outside += IsInside(context, volume, item) ? 0 : 1;
        }

        return outside;
    }
}

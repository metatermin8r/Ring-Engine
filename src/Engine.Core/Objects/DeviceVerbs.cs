using System.Collections.Immutable;
using Engine.Core.Scripting;
using Engine.Core.Simulation;

namespace Engine.Core.Objects;

/// <summary>
/// What scripts can do with doors and other machines. The names and meanings are
/// Halo's. Scripts refer to a machine by the name given to it in the level.
/// </summary>
internal static class DeviceVerbs
{
    public static ImmutableArray<ScriptVerb> All { get; } =
    [
        new("device_set_position", ScriptType.Boolean, [ScriptType.ObjectName, ScriptType.Real],
            "Tells a named machine how open to be, from 0 for shut to 1 for open. It goes there at its own speed. False if that is not a machine.",
            (context, arguments) => ScriptValue.FromBoolean(
                Check(context, "device_set_position", arguments[0], context.World.Devices.SetPosition(Find(context, arguments[0]), arguments[1].AsReal, isImmediate: false)))),
        new("device_set_position_immediate", ScriptType.Void, [ScriptType.ObjectName, ScriptType.Real],
            "Puts a named machine at a position at once, from 0 for shut to 1 for open.",
            (context, arguments) =>
            {
                Check(context, "device_set_position_immediate", arguments[0], context.World.Devices.SetPosition(Find(context, arguments[0]), arguments[1].AsReal, isImmediate: true));
                return ScriptValue.Void;
            }),
        new("device_animate_position", ScriptType.Void,
            [ScriptType.ObjectName, ScriptType.Real, ScriptType.Real, ScriptType.Real, ScriptType.Real, ScriptType.Boolean],
            "Sends a named machine to a position over this many seconds, with this many of them spent speeding up and this many slowing down, in place of its own speed: for walking a machine along its path. The last value is Halo's and is not used here.",
            (context, arguments) =>
            {
                Check(context, "device_animate_position", arguments[0], context.World.Devices.Animate(
                    Find(context, arguments[0]), arguments[1].AsReal, arguments[2].AsReal, arguments[3].AsReal, arguments[4].AsReal));
                return ScriptValue.Void;
            }),
        new("device_set_position_track", ScriptType.Boolean, [ScriptType.ObjectName, ScriptType.String, ScriptType.Real],
            "Has a named machine go by another of its clips from now on, by the clip's name, starting from where it stands: for one walk after another. False if it has no such clip. The last value is Halo's time to ease onto it, and is not used here.",
            (context, arguments) => ScriptValue.FromBoolean(
                context.World.Devices.SetTrack(Find(context, arguments[0]), context.GetString(arguments[1])))),
        new("device_group_get", ScriptType.Real, [ScriptType.DeviceGroup], "What a device group is at, from 0 to 1.",
            (context, arguments) => ScriptValue.FromReal(context.World.Devices.GetGroup(arguments[0].Bits))),
        new("device_group_set", ScriptType.Boolean, [ScriptType.DeviceGroup, ScriptType.Real],
            "Changes a device group. Every machine that takes its position from it heads there. False if it may no longer change.",
            (context, arguments) => ScriptValue.FromBoolean(context.World.Devices.SetGroup(arguments[0].Bits, arguments[1].AsReal, isImmediate: false))),
        new("device_group_set_immediate", ScriptType.Void, [ScriptType.DeviceGroup, ScriptType.Real],
            "Changes a device group, and puts every machine that takes its position from it there at once.",
            (context, arguments) =>
            {
                context.World.Devices.SetGroup(arguments[0].Bits, arguments[1].AsReal, isImmediate: true);
                return ScriptValue.Void;
            }),
        new("device_group_change_only_once_more_set", ScriptType.Void, [ScriptType.DeviceGroup, ScriptType.Boolean],
            "Says whether a device group may change only once more and then never again.",
            (context, arguments) =>
            {
                context.World.Devices.SetGroupChangesOnce(arguments[0].Bits, arguments[1].AsBoolean);
                return ScriptValue.Void;
            }),
        new("device_get_position", ScriptType.Real, [ScriptType.ObjectName],
            "How open a named machine is, from 0 to 1. 0 if that is not a machine.",
            (context, arguments) => ScriptValue.FromReal(
                context.World.Devices.IsDevice(Find(context, arguments[0])) ? context.World.Devices.Get(Find(context, arguments[0])).Position : 0)),
        new("device_get_buckle", ScriptType.Real, [ScriptType.ObjectName],
            "How far a named machine has buckled, from 0 for standing to 1 for all the way down. 0 if it is not one that can.",
            (context, arguments) => ScriptValue.FromReal(context.World.Devices.GetBuckle(Find(context, arguments[0])))),
        new("device_buckle", ScriptType.Boolean, [ScriptType.ObjectName],
            "Makes a named machine buckle, as if one of its legs had given way. False if it is not one that can, or is down already.",
            (context, arguments) => ScriptValue.FromBoolean(context.World.Devices.Buckle(Find(context, arguments[0])))),
        new("device_set_power", ScriptType.Void, [ScriptType.ObjectName, ScriptType.Real],
            "Sets the power of a named machine at once, from 0 to 1. With none, it stays where it is and does not open by itself.",
            (context, arguments) =>
            {
                Check(context, "device_set_power", arguments[0], context.World.Devices.SetPower(Find(context, arguments[0]), arguments[1].AsReal));
                return ScriptValue.Void;
            }),
        new("device_get_power", ScriptType.Real, [ScriptType.ObjectName],
            "The power of a named machine, from 0 to 1. 0 if that is not a machine.",
            (context, arguments) => ScriptValue.FromReal(
                context.World.Devices.IsDevice(Find(context, arguments[0])) ? context.World.Devices.Get(Find(context, arguments[0])).Power : 0)),
        new("device_operates_automatically_set", ScriptType.Void, [ScriptType.ObjectName, ScriptType.Boolean],
            "True makes a named door open by itself when any biped is near, and close again. False leaves it to scripts.",
            (context, arguments) =>
            {
                Check(context, "device_operates_automatically_set", arguments[0], context.World.Devices.SetAutomatic(Find(context, arguments[0]), arguments[1].AsBoolean));
                return ScriptValue.Void;
            }),
    ];

    private static DatumHandle Find(ScriptContext context, ScriptValue name) => context.Objects.FindPlaced(name.Bits);

    /// <summary>Says so if a name stands for something that is there and is not a machine. Something that is gone is passed over quietly.</summary>
    private static bool Check(ScriptContext context, string verb, ScriptValue name, bool worked)
    {
        if (!worked && !Find(context, name).IsNone)
        {
            context.Output.Print($"{verb} was ignored, because that is not a machine.");
        }

        return worked;
    }
}

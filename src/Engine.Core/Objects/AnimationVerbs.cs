using System.Collections.Immutable;
using Engine.Core.Scripting;
using Engine.Core.Simulation;

namespace Engine.Core.Objects;

/// <summary>
/// How scripts have a character play a clip, for a cutscene. The names and meanings
/// are Halo's. The first five are from Halo: Combat Evolved; going round until
/// stopped is from Halo 2, and asking whether one is playing from Halo 3.
/// </summary>
internal static class AnimationVerbs
{
    public static ImmutableArray<ScriptVerb> All { get; } =
    [
        new("custom_animation", ScriptType.Boolean, [ScriptType.Object, ScriptType.AnimationGraph, ScriptType.String, ScriptType.Boolean],
            "Has a unit play a clip of an animation graph by name, once. True as the last word eases into it. False if it could not.",
            (context, arguments) => ScriptValue.FromBoolean(Play(context, context.GetObject(arguments[0]), arguments, FindFlags(arguments[3])))),
        new("custom_animation_loop", ScriptType.Boolean, [ScriptType.Object, ScriptType.AnimationGraph, ScriptType.String, ScriptType.Boolean],
            "The same, going round until unit_stop_custom_animation.",
            (context, arguments) => ScriptValue.FromBoolean(
                Play(context, context.GetObject(arguments[0]), arguments, FindFlags(arguments[3]) | CustomAnimationFlags.Loops))),
        new("custom_animation_list", ScriptType.Boolean, [ScriptType.ObjectList, ScriptType.AnimationGraph, ScriptType.String, ScriptType.Boolean],
            "Has every unit in a list play a clip, once. False if any of them could not.",
            (context, arguments) =>
            {
                Span<DatumHandle> items = stackalloc DatumHandle[ScriptLimits.ObjectListItems];
                bool all = true;
                foreach (DatumHandle item in items[..context.ReadList(arguments[0], items)])
                {
                    all &= Play(context, item, arguments, FindFlags(arguments[3]));
                }

                return ScriptValue.FromBoolean(all);
            }),
        new("unit_custom_animation_at_frame", ScriptType.Boolean,
            [ScriptType.Object, ScriptType.AnimationGraph, ScriptType.String, ScriptType.Boolean, ScriptType.Short],
            "Has a unit play a clip from one of its frames on.",
            (context, arguments) => ScriptValue.FromBoolean(
                Play(context, context.GetObject(arguments[0]), arguments, FindFlags(arguments[3]), arguments[4].AsInteger))),
        new("unit_stop_custom_animation", ScriptType.Void, [ScriptType.Object], "Stops the clip a script started on a unit.",
            (context, arguments) =>
            {
                context.World.Bipeds.StopCustom(context.GetObject(arguments[0]));
                return ScriptValue.Void;
            }),
        new("unit_get_custom_animation_time", ScriptType.Short, [ScriptType.Object],
            "The ticks left of the clip a script started on a unit. 0 if there is none, or it goes round.",
            (context, arguments) => new ScriptValue(
                Math.Min(context.World.Bipeds.FindCustomTimeLeft(context.GetObject(arguments[0])), short.MaxValue), ScriptType.Short)),
        new("unit_is_playing_custom_animation", ScriptType.Boolean, [ScriptType.Object],
            "True while a unit is playing a clip a script started.",
            (context, arguments) => ScriptValue.FromBoolean(context.World.Bipeds.IsPlayingCustom(context.GetObject(arguments[0])))),
    ];

    private static CustomAnimationFlags FindFlags(ScriptValue easesIn) =>
        easesIn.AsBoolean ? CustomAnimationFlags.EasesIn : CustomAnimationFlags.None;

    private static bool Play(ScriptContext context, DatumHandle unit, ReadOnlySpan<ScriptValue> arguments, CustomAnimationFlags flags, int frame = 0) =>
        !unit.IsNone && context.World.Bipeds.PlayCustom(unit, arguments[1].Bits, context.GetString(arguments[2]), flags, frame);
}

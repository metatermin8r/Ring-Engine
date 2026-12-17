using System.Collections.Immutable;
using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Simulation;

namespace Engine.Core.Navigation;

/// <summary>What scripts can do with walking.</summary>
internal static class NavigationVerbs
{
    public static ImmutableArray<ScriptVerb> All { get; } =
    [
        new("biped_walk_to", ScriptType.Void, [ScriptType.ObjectName, ScriptType.Real, ScriptType.Real, ScriptType.Real],
            "Sends a named biped to x, y, z on the ground. Needs generated pathfinding.",
            (context, arguments) =>
            {
                DatumHandle biped = FindBiped(context, arguments[0]);
                var place = new Vector3(arguments[1].AsReal, arguments[2].AsReal, arguments[3].AsReal);
                if (!biped.IsNone && !context.World.Navigation.WalkTo(biped, place))
                {
                    context.Output.Print(context.World.Navigation.Mesh is null
                        ? "biped_walk_to was ignored, because the level has no pathfinding. Generate it in Builder."
                        : "biped_walk_to was ignored, because nobody can stand there.");
                }

                return ScriptValue.Void;
            }),
        new("biped_stop", ScriptType.Void, [ScriptType.ObjectName], "Stops a named biped that was sent somewhere.",
            (context, arguments) =>
            {
                DatumHandle biped = FindBiped(context, arguments[0]);
                if (!biped.IsNone)
                {
                    context.World.Navigation.Stop(biped);
                }

                return ScriptValue.Void;
            }),
        new("biped_is_walking", ScriptType.Boolean, [ScriptType.ObjectName],
            "True while a named biped is on its way somewhere. False once it arrives, gives up or dies.",
            (context, arguments) =>
            {
                DatumHandle biped = FindBiped(context, arguments[0]);
                return ScriptValue.FromBoolean(
                    !biped.IsNone && context.World.Navigation.Get(biped).State == WalkState.Walking);
            }),
    ];

    /// <summary>The named object if it exists and is a biped, or none.</summary>
    private static DatumHandle FindBiped(ScriptContext context, ScriptValue name)
    {
        DatumHandle handle = context.Objects.FindPlaced(name.Bits);
        return !handle.IsNone && context.Objects.Get(handle).Type == ObjectType.Biped ? handle : DatumHandle.None;
    }
}

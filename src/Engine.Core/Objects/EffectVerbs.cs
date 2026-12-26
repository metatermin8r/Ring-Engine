using System.Collections.Immutable;
using System.Numerics;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Objects;

/// <summary>What scripts can make appear. The verb is Halo: Combat Evolved's.</summary>
internal static class EffectVerbs
{
    public static ImmutableArray<ScriptVerb> All { get; } =
    [
        new("effect_new", ScriptType.Void, [ScriptType.Effect, ScriptType.CutsceneFlag],
            "Makes an effect at a cutscene flag: its bursts, its sound, and its decal if there is a surface under the flag for one.",
            (context, arguments) =>
            {
                Level level = context.World.Level;
                if ((uint)arguments[0].Bits < (uint)level.ScriptEffects.Length && level.ScriptEffects[arguments[0].Bits] is TagSlot effect)
                {
                    // Its particles fly the way the flag's top points, which is up for a flag that only faces some way round.
                    (Vector3 position, Quaternion rotation) = level.Flags[arguments[1].Bits];
                    context.World.Effects.Create(effect, position, Vector3.Normalize(Vector3.Transform(Vector3.UnitY, rotation)));
                }

                return ScriptValue.Void;
            }),
    ];
}

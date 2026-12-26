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
        new("effect_new_on_object_marker", ScriptType.Void, [ScriptType.Effect, ScriptType.Object, ScriptType.String],
            "Makes an effect at one of an object's markers, where that marker is with the object at rest. An empty name means the object's middle. The effect stays where it was made.",
            (context, arguments) =>
            {
                World world = context.World;
                DatumHandle target = context.GetObject(arguments[1]);
                if ((uint)arguments[0].Bits < (uint)world.Level.ScriptEffects.Length && world.Level.ScriptEffects[arguments[0].Bits] is TagSlot effect
                    && world.Objects.Exists(target) && FindMarker(world, target, context.GetString(arguments[2])) is var (position, direction))
                {
                    world.Effects.Create(effect, position, direction);
                }

                return ScriptValue.Void;
            }),
    ];

    /// <summary>
    /// Where one of an object's markers is in the level, and which way its top points. The marker is taken as
    /// it is with the model at rest: the game knows which clip a thing plays and never how that has posed it
    /// (Law 3), so a marker on an arm is where the arm hangs, not where a clip has swung it. Halo's follows the pose.
    /// </summary>
    /// <returns>Nothing if the object has no marker of that name.</returns>
    internal static (Vector3 Position, Vector3 Direction)? FindMarker(World world, DatumHandle handle, string name)
    {
        ObjectData data = world.Objects.Get(handle);
        if (name.Length == 0)
        {
            return (data.Position, Vector3.Normalize(Vector3.Transform(Vector3.UnitY, data.Rotation)));
        }

        if (world.Objects.GetDefinition(handle) is not IAppearance { Model: { Slot.State: TagState.Loaded, Tag: ModelTag model } } look
            || model.FindDataProblem() is not null || model.FindMarker(name) is not (>= 0 and int marker))
        {
            return null;
        }

        // A character's model stands on its origin, and a biped's place is its middle.
        Vector3 origin = look is BipedTag biped ? data.Position - new Vector3(0, biped.Height / 2, 0) : data.Position;
        Matrix4x4 place = Rendering.Poser.FindRestMarker(model, marker) * Matrix4x4.CreateFromQuaternion(data.Rotation) * Matrix4x4.CreateTranslation(origin);
        Vector3 up = Vector3.TransformNormal(Vector3.UnitY, place);
        return (place.Translation, up.LengthSquared() > 1e-8f ? Vector3.Normalize(up) : Vector3.UnitY);
    }
}

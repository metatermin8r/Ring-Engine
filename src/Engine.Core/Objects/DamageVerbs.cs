using System.Collections.Immutable;
using System.Numerics;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Objects;

/// <summary>
/// What scripts can do to hurt things. This is how Halo makes ground that hurts, such
/// as lava: a script does a damage effect at a place or to whatever is in a volume,
/// over and over. The first two are Halo: Combat Evolved's, the rest Halo 2's.
/// </summary>
internal static class DamageVerbs
{
    public static ImmutableArray<ScriptVerb> All { get; } =
    [
        new("damage_new", ScriptType.Void, [ScriptType.DamageEffect, ScriptType.CutsceneFlag],
            "Does a damage effect at a cutscene flag, to everything within its radius, as an explosion there would.",
            (context, arguments) =>
            {
                if (FindDamage(context, arguments[0]) is DamageEffectTag damage)
                {
                    Damage.Explode(context.World, damage, context.World.Level.Flags[arguments[1].Bits].Position, 1, DatumHandle.None, Team.None);
                }

                return ScriptValue.Void;
            }),
        new("damage_object", ScriptType.Void, [ScriptType.DamageEffect, ScriptType.Object],
            "Does a damage effect to an object, however far its radius reaches.",
            (context, arguments) =>
            {
                if (FindDamage(context, arguments[0]) is DamageEffectTag damage)
                {
                    Hurt(context.World, damage, context.GetObject(arguments[1]));
                }

                return ScriptValue.Void;
            }),
        new("damage_objects", ScriptType.Void, [ScriptType.DamageEffect, ScriptType.ObjectList],
            "Does a damage effect to every object in a list.",
            (context, arguments) =>
            {
                if (FindDamage(context, arguments[0]) is DamageEffectTag damage)
                {
                    Span<DatumHandle> items = stackalloc DatumHandle[ScriptLimits.ObjectListItems];
                    int count = context.ReadList(arguments[1], items);
                    foreach (DatumHandle item in items[..count])
                    {
                        Hurt(context.World, damage, item);
                    }
                }

                return ScriptValue.Void;
            }),
        new("damage_players", ScriptType.Void, [ScriptType.DamageEffect], "Does a damage effect to every player.",
            (context, arguments) =>
            {
                if (FindDamage(context, arguments[0]) is DamageEffectTag damage)
                {
                    Hurt(context.World, damage, context.World.Player.Biped);
                }

                return ScriptValue.Void;
            }),
        new("volume_return_objects", ScriptType.ObjectList, [ScriptType.TriggerVolume],
            "A list of the characters, vehicles and crates whose middles are inside a trigger volume, in the order they were made.",
            (context, arguments) =>
            {
                VolumeInfo volume = context.World.Level.Volumes[arguments[0].Bits];
                ScriptValue list = default;
                int count = 0;
                foreach (DatumHandle handle in context.Objects)
                {
                    ObjectData data = context.Objects.Get(handle);
                    if (data.Type is not (ObjectType.Biped or ObjectType.Vehicle or ObjectType.Crate) || !volume.Contains(data.Position)
                        || count == ScriptLimits.ObjectListItems)
                    {
                        continue;
                    }

                    // A list is only made once there is something to put in it.
                    list = count++ == 0 ? context.NewList() : list;
                    context.AddToList(list, handle);
                }

                return count == 0 ? ScriptValue.FromList(DatumHandle.None) : list;
            }),
    ];

    private static DamageEffectTag? FindDamage(ScriptContext context, ScriptValue value) =>
        (uint)value.Bits < (uint)context.World.Level.ScriptDamage.Length ? context.World.Level.ScriptDamage[value.Bits] : null;

    /// <summary>Does a damage effect to one object: all of it, from nowhere in particular, and nobody's doing.</summary>
    private static void Hurt(World world, DamageEffectTag damage, DatumHandle target)
    {
        if (target.IsNone || !world.Objects.Exists(target))
        {
            return;
        }

        Damage.Apply(world, target, new DamageHit
        {
            Effect = damage,
            Amount = Damage.Pick(world, damage, 1),
            Push = new Vector3(0, damage.Push, 0),
            Point = world.Objects.Get(target).Position,
        });
    }
}

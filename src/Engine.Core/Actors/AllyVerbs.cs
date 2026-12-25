using System.Collections.Immutable;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Actors;

/// <summary>
/// What scripts can do about sides, following, held squads and whom actors go
/// for. The names and meanings are Halo: Combat Evolved's, except where a line
/// says a later game's.
/// </summary>
internal static class AllyVerbs
{
    public static ImmutableArray<ScriptVerb> All { get; } =
    [
        new("ai_allegiance", ScriptType.Void, [ScriptType.Team, ScriptType.Team],
            "Joins two sides, so that they do not fight. Players and allies start out joined.",
            (context, arguments) =>
            {
                if (!context.World.Actors.Allegiances.Add((Team)arguments[0].Bits, (Team)arguments[1].Bits))
                {
                    context.Output.Print(arguments[0].Bits == arguments[1].Bits
                        ? "ai_allegiance was ignored, because that is one side."
                        : $"ai_allegiance was ignored, because {GameState.MaxAllegiances} pairs of sides are joined already.");
                }

                return ScriptValue.Void;
            }),
        new("ai_allegiance_remove", ScriptType.Void, [ScriptType.Team, ScriptType.Team], "Parts two sides, so that they fight.",
            (context, arguments) =>
            {
                context.World.Actors.Allegiances.Remove((Team)arguments[0].Bits, (Team)arguments[1].Bits);
                return ScriptValue.Void;
            }),
        new("ai_allegiance_broken", ScriptType.Boolean, [ScriptType.Team, ScriptType.Team],
            "True while two sides that are joined are fighting, because a player killed too many friends.",
            (context, arguments) => ScriptValue.FromBoolean(
                context.World.Actors.Allegiances.IsBroken((Team)arguments[0].Bits, (Team)arguments[1].Bits))),
        new("ai_allegiance_break", ScriptType.Void, [ScriptType.Team, ScriptType.Team],
            "Sets two joined sides fighting, as if a player had killed too many friends. They forgive in time. From Halo 3.",
            (context, arguments) =>
            {
                context.World.Actors.Allegiances.Break((Team)arguments[0].Bits, (Team)arguments[1].Bits);
                return ScriptValue.Void;
            }),
        new("ai_set_team", ScriptType.Void, [ScriptType.Ai, ScriptType.Team],
            "Puts an encounter on a side: everyone in it, and everyone placed in it later.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.SetTeam(arguments[0].Bits, (Team)arguments[1].Bits);
                return ScriptValue.Void;
            }),
        new("ai_follow_target_players", ScriptType.Void, [ScriptType.Ai],
            "Has an encounter's actors keep up with the player, from one firing position to another.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.SetFollow(arguments[0].Bits, FollowKind.Players);
                return ScriptValue.Void;
            }),
        new("ai_follow_target_unit", ScriptType.Void, [ScriptType.Ai, ScriptType.Object], "Has an encounter's actors keep up with one unit.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.SetFollow(arguments[0].Bits, FollowKind.Unit, context.GetObject(arguments[1]));
                return ScriptValue.Void;
            }),
        new("ai_follow_target_ai", ScriptType.Void, [ScriptType.Ai, ScriptType.Ai],
            "Has an encounter's actors keep up with those of another encounter, squad or platoon.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.SetFollow(arguments[0].Bits, FollowKind.Actors, target: arguments[1].Bits);
                return ScriptValue.Void;
            }),
        new("ai_follow_target_disable", ScriptType.Void, [ScriptType.Ai], "Stops an encounter following anyone.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.SetFollow(arguments[0].Bits, FollowKind.Nobody);
                return ScriptValue.Void;
            }),
        new("ai_follow_distance", ScriptType.Void, [ScriptType.Ai, ScriptType.Real],
            "How far from whoever they follow an encounter's actors may be before they move up, in meters. 0 for the usual.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.SetFollowDistance(arguments[0].Bits, arguments[1].AsReal);
                return ScriptValue.Void;
            }),
        new("ai_automatic_migration_target", ScriptType.Void, [ScriptType.Ai, ScriptType.Boolean],
            "Lets actors that are following someone move into a squad, or stops them.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.SetMigrationTarget(arguments[0].Bits, arguments[1].AsBoolean);
                return ScriptValue.Void;
            }),
        new("ai_timer_start", ScriptType.Void, [ScriptType.Ai], "Starts the delay of squads that are held back. They are let go when it runs out.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.StartTimer(arguments[0].Bits);
                return ScriptValue.Void;
            }),
        new("ai_timer_expire", ScriptType.Void, [ScriptType.Ai], "Lets squads that are held back go at once.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.ExpireTimer(arguments[0].Bits);
                return ScriptValue.Void;
            }),
        new("ai_try_to_fight", ScriptType.Void, [ScriptType.Ai, ScriptType.Ai],
            "Has actors go first for those of another encounter, squad or platoon, of the enemies they can see.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.SetPreference(arguments[0].Bits, arguments[1].Bits + 1);
                return ScriptValue.Void;
            }),
        new("ai_try_to_fight_player", ScriptType.Void, [ScriptType.Ai], "Has actors go first for the player.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.SetPreference(arguments[0].Bits, -1);
                return ScriptValue.Void;
            }),
        new("ai_try_to_fight_nothing", ScriptType.Void, [ScriptType.Ai], "Has actors go for whoever is nearest again.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.SetPreference(arguments[0].Bits, 0);
                return ScriptValue.Void;
            }),
        Order("ai_prefer_target", "Has every enemy of the units in a list go for them first, or stops that.", BipedOrders.PreferredTarget),
        Order("ai_disregard", "Has every actor take no notice of the units in a list, or notice them again.", BipedOrders.Disregarded),
        new("ai_magically_see_unit", ScriptType.Void, [ScriptType.Ai, ScriptType.Object],
            "Tells the actors of an encounter or squad where one unit is, if it is their enemy.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.RevealUnit(arguments[0].Bits, context.GetObject(arguments[1]));
                return ScriptValue.Void;
            }),
        new("ai_is_attacking", ScriptType.Boolean, [ScriptType.Ai], "True if any of the squads named is attacking, and not defending.",
            (context, arguments) => ScriptValue.FromBoolean(context.World.Actors.Squads.IsAttacking(arguments[0].Bits))),
        new("object_cannot_take_damage", ScriptType.Void, [ScriptType.ObjectList], "Stops anything hurting the bipeds in a list.",
            (context, arguments) =>
            {
                Give(context, arguments[0], BipedOrders.CannotTakeDamage, true);
                return ScriptValue.Void;
            }),
        new("object_can_take_damage", ScriptType.Void, [ScriptType.ObjectList], "Lets the bipeds in a list be hurt again.",
            (context, arguments) =>
            {
                Give(context, arguments[0], BipedOrders.CannotTakeDamage, false);
                return ScriptValue.Void;
            }),
        new("object_cannot_die", ScriptType.Void, [ScriptType.Object, ScriptType.Boolean],
            "Makes a biped one that can be hurt but not killed, except by a script. From Halo 3.",
            (context, arguments) =>
            {
                context.World.Bipeds.SetOrder(context.GetObject(arguments[0]), BipedOrders.CannotDie, arguments[1].AsBoolean);
                return ScriptValue.Void;
            }),
        new("unit_falling_damage_disable", ScriptType.Void, [ScriptType.Object, ScriptType.Boolean],
            "Stops falls hurting a biped, or lets them again. From Halo 3.",
            (context, arguments) =>
            {
                context.World.Bipeds.SetOrder(context.GetObject(arguments[0]), BipedOrders.NoFallingDamage, arguments[1].AsBoolean);
                return ScriptValue.Void;
            }),
        new("ai_cannot_die", ScriptType.Void, [ScriptType.Ai, ScriptType.Boolean],
            "The same for the actors of an encounter or squad who are there now. From Halo 2.",
            (context, arguments) =>
            {
                ScriptValue list = context.NewList();
                context.World.Actors.Squads.AddActors(arguments[0].Bits, list);
                Give(context, list, BipedOrders.CannotDie, arguments[1].AsBoolean);
                return ScriptValue.Void;
            }),
    ];

    private static ScriptVerb Order(string name, string help, BipedOrders order) =>
        new(name, ScriptType.Void, [ScriptType.ObjectList, ScriptType.Boolean], help, (context, arguments) =>
        {
            Give(context, arguments[0], order, arguments[1].AsBoolean);
            return ScriptValue.Void;
        });

    private static void Give(ScriptContext context, ScriptValue list, BipedOrders order, bool isOn)
    {
        Span<DatumHandle> items = stackalloc DatumHandle[ScriptLimits.ObjectListItems];
        foreach (DatumHandle item in items[..context.ReadList(list, items)])
        {
            context.World.Bipeds.SetOrder(item, order, isOn);
        }
    }
}

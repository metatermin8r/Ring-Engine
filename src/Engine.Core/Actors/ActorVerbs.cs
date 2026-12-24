using System.Collections.Immutable;
using Engine.Core.Scripting;

namespace Engine.Core.Actors;

/// <summary>
/// What scripts can do with encounters and squads. They are written by name: <c>yard</c>
/// for a whole encounter, or <c>yard/gate</c> for one squad of it.
/// </summary>
internal static class ActorVerbs
{
    public static ImmutableArray<ScriptVerb> All { get; } =
    [
        Render("ai_render", DebugOverlays.Everything, "Draws the overlays that are turned on, or hides them all without turning them off."),
        Render("ai_render_paths", DebugOverlays.Paths, "Draws where characters can walk, and where each one is going."),
        Render("ai_render_vision_cones", DebugOverlays.VisionCones, "Draws the edge of what each actor can see."),
        Render("ai_render_props", DebugOverlays.Props, "Draws a line from each actor to where it thinks its enemies are."),
        Render("ai_render_states", DebugOverlays.States, "Writes what each actor is doing above its head."),
        Render("ai_render_firing_positions", DebugOverlays.FiringPositions, "Marks every firing position with the letter of its group."),
        Render("ai_render_evaluations", DebugOverlays.Evaluations,
            "Colors each firing position by how much the selected actor likes it: green is best, and gray is not allowed."),
        Render("ai_render_speech", DebugOverlays.Speech, "Writes what each character says above its head as it says it."),
        new("ai_dialogue_triggers", ScriptType.Void, [ScriptType.Boolean],
            "Lets characters say their lines as things happen to them, or keeps them all quiet.",
            (context, arguments) =>
            {
                context.World.State.IsSpeechOff = arguments[0].AsBoolean ? 0 : 1;
                return ScriptValue.Void;
            }),
        new("ai_actors", ScriptType.ObjectList, [ScriptType.Ai],
            "A list of the actors of an encounter or squad that are alive, in the order the level places them.",
            (context, arguments) =>
            {
                ScriptValue list = context.NewList();
                context.World.Actors.Squads.AddActors(arguments[0].Bits, list);
                return list;
            }),
        new("ai_place", ScriptType.Void, [ScriptType.Ai],
            "Places the actors of an encounter or squad at their starting locations. Doing it again places another lot.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.Place(arguments[0].Bits);
                return ScriptValue.Void;
            }),
        new("ai_erase", ScriptType.Void, [ScriptType.Ai], "Removes the actors of an encounter or squad without a trace.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.Erase(arguments[0].Bits);
                return ScriptValue.Void;
            }),
        new("ai_erase_all", ScriptType.Void, [], "Removes every actor in the level without a trace.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.Erase(-1);
                return ScriptValue.Void;
            }),
        new("ai_kill", ScriptType.Void, [ScriptType.Ai], "Kills the actors of an encounter or squad.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.Kill(arguments[0].Bits);
                return ScriptValue.Void;
            }),
        new("ai_kill_silent", ScriptType.Void, [ScriptType.Ai],
            "Kills the actors of an encounter or squad without a sound, a clip or anyone taking notice. They are simply gone.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.Kill(arguments[0].Bits, isSilent: true);
                return ScriptValue.Void;
            }),
        new("ai_playfight", ScriptType.Void, [ScriptType.Ai, ScriptType.Boolean],
            "Has an encounter playfight, or fight in earnest again. While it playfights, nothing its actors do hurts anyone.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.SetPlayfighting(arguments[0].Bits, arguments[1].AsBoolean);
                return ScriptValue.Void;
            }),
        new("ai_look_at_object", ScriptType.Void, [ScriptType.Object, ScriptType.Object],
            "Has an actor look at an object until told otherwise. Fighting comes first.",
            (context, arguments) =>
            {
                context.World.Actors.SetLookAt(context.GetObject(arguments[0]), context.GetObject(arguments[1]));
                return ScriptValue.Void;
            }),
        new("ai_stop_looking", ScriptType.Void, [ScriptType.Object], "Has an actor stop looking at whatever a script told it to look at.",
            (context, arguments) =>
            {
                context.World.Actors.SetLookAt(context.GetObject(arguments[0]), Simulation.DatumHandle.None);
                return ScriptValue.Void;
            }),
        new("ai_living_count", ScriptType.Short, [ScriptType.Ai], "How many actors of an encounter or squad are alive.",
            (context, arguments) => new ScriptValue(context.World.Actors.Squads.CountLiving(arguments[0].Bits), ScriptType.Short)),
        new("ai_living_fraction", ScriptType.Real, [ScriptType.Ai],
            "The share of an encounter's or squad's actors that are still alive, from 0 to 1.",
            (context, arguments) => ScriptValue.FromReal(context.World.Actors.Squads.FindLivingFraction(arguments[0].Bits))),
        new("ai_strength", ScriptType.Real, [ScriptType.Ai],
            "The health an encounter or squad has left, from 0 to 1. The dead count as having none.",
            (context, arguments) => ScriptValue.FromReal(context.World.Actors.Squads.FindStrength(arguments[0].Bits))),
        new("ai_status", ScriptType.Short, [ScriptType.Ai],
            "How far into a fight an encounter or squad is. 0: none alive and awake. 1: suspect nothing. 2: on guard. "
            + "3: looking for someone. 4: sure someone is there. 5: can see an enemy. 6: fighting.",
            (context, arguments) => new ScriptValue(context.World.Actors.Squads.FindStatus(arguments[0].Bits), ScriptType.Short)),
        new("ai_migrate", ScriptType.Void, [ScriptType.Ai, ScriptType.Ai],
            "Moves the actors of the first encounter or squad into the second. Given an encounter, they join its first squad.",
            (context, arguments) =>
            {
                if (!context.World.Actors.Squads.Migrate(arguments[0].Bits, arguments[1].Bits))
                {
                    context.Output.Print("ai_migrate was ignored, because that encounter has no squads to join.");
                }

                return ScriptValue.Void;
            }),
        new("ai_attack", ScriptType.Void, [ScriptType.Ai],
            "Makes the squads of an encounter, or one squad, use the firing positions they attack from. They start out this way.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.SetDefending(arguments[0].Bits, false);
                return ScriptValue.Void;
            }),
        new("ai_defend", ScriptType.Void, [ScriptType.Ai],
            "Makes the squads of an encounter, or one squad, use the firing positions they defend from.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.SetDefending(arguments[0].Bits, true);
                return ScriptValue.Void;
            }),
        new("ai_maneuver", ScriptType.Void, [ScriptType.Ai],
            "Moves the actors of each squad into the squad it names to maneuver to.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.Maneuver(arguments[0].Bits, flees: false);
                return ScriptValue.Void;
            }),
        new("ai_retreat", ScriptType.Void, [ScriptType.Ai],
            "The same as ai_maneuver, but they run there without stopping to fight.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.Maneuver(arguments[0].Bits, flees: true);
                return ScriptValue.Void;
            }),
        new("ai_maneuver_enable", ScriptType.Void, [ScriptType.Ai, ScriptType.Boolean],
            "Lets platoons maneuver by themselves when their condition comes true, or stops them.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.SetManeuverEnabled(arguments[0].Bits, arguments[1].AsBoolean);
                return ScriptValue.Void;
            }),
        new("ai_berserk", ScriptType.Void, [ScriptType.Ai, ScriptType.Boolean],
            "Makes actors berserk until told otherwise, or calms them down.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.SetBerserk(arguments[0].Bits, arguments[1].AsBoolean);
                return ScriptValue.Void;
            }),
        new("ai_allow_charge", ScriptType.Void, [ScriptType.Ai, ScriptType.Boolean],
            "Lets actors whose tag says so run straight at their enemies, or stops them. It does not stop a berserk one.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.SetChargeAllowed(arguments[0].Bits, arguments[1].AsBoolean);
                return ScriptValue.Void;
            }),
        new("ai_set_respawn", ScriptType.Void, [ScriptType.Ai, ScriptType.Boolean],
            "Turns topping up the squads of an encounter on or off.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.SetRespawning(arguments[0].Bits, arguments[1].AsBoolean);
                return ScriptValue.Void;
            }),
        new("ai_set_blind", ScriptType.Void, [ScriptType.Ai, ScriptType.Boolean],
            "Stops the actors of an encounter or squad seeing anything, or lets them see again.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.SetBlind(arguments[0].Bits, arguments[1].AsBoolean);
                return ScriptValue.Void;
            }),
        new("ai_set_deaf", ScriptType.Void, [ScriptType.Ai, ScriptType.Boolean],
            "Stops the actors of an encounter or squad hearing anything, or lets them hear again.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.SetDeaf(arguments[0].Bits, arguments[1].AsBoolean);
                return ScriptValue.Void;
            }),
        new("ai_braindead", ScriptType.Void, [ScriptType.Ai, ScriptType.Boolean],
            "Makes the actors of an encounter or squad stand and do nothing, or wakes them as they were first placed.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.SetBraindead(arguments[0].Bits, arguments[1].AsBoolean);
                return ScriptValue.Void;
            }),
        new("ai_grenades", ScriptType.Void, [ScriptType.Boolean], "Lets every actor throw grenades, or stops them all.",
            (context, arguments) =>
            {
                context.World.State.AreGrenadesOff = arguments[0].AsBoolean ? 0 : 1;
                return ScriptValue.Void;
            }),
        new("ai_magically_see_players", ScriptType.Void, [ScriptType.Ai],
            "Tells the actors of an encounter or squad where the player is, if the player is their enemy.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.Reveal(arguments[0].Bits, -1);
                return ScriptValue.Void;
            }),
        new("ai_magically_see_encounter", ScriptType.Void, [ScriptType.Ai, ScriptType.Ai],
            "Tells the actors of the first encounter or squad where those of the second are, if they are enemies.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.Reveal(arguments[0].Bits, arguments[1].Bits);
                return ScriptValue.Void;
            }),
        new("ai_renew", ScriptType.Void, [ScriptType.Ai],
            "Gives the actors of an encounter or squad their health, shields and grenades back.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.Renew(arguments[0].Bits);
                return ScriptValue.Void;
            }),
        new("ai_teleport_to_starting_location", ScriptType.Void, [ScriptType.Ai],
            "Puts the actors of an encounter or squad back on their squad's starting locations.",
            (context, arguments) =>
            {
                context.World.Actors.Squads.Teleport(arguments[0].Bits);
                return ScriptValue.Void;
            }),
    ];

    /// <summary>A function that turns an overlay on or off. It only tells the front-end, so it changes nothing in the level.</summary>
    private static ScriptVerb Render(string name, DebugOverlays overlay, string help) => new(
        name, ScriptType.Void, [ScriptType.Boolean], help + " Only Builder draws these.",
        (context, arguments) =>
        {
            context.Output.Show(overlay, arguments[0].AsBoolean);
            return ScriptValue.Void;
        });
}

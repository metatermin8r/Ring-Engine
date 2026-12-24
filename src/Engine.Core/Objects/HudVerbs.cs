using System.Collections.Immutable;
using Engine.Core.Scripting;
using Engine.Core.Simulation;

namespace Engine.Core.Objects;

/// <summary>What scripts can do to the display, and ask about the controls. The names and meanings are Halo's.</summary>
internal static class HudVerbs
{
    public static ImmutableArray<ScriptVerb> All { get; } =
    [
        new("show_hud", ScriptType.Boolean, [ScriptType.Boolean],
            "Shows or hides the whole display, except for text. Gives back what it was told.",
            (context, arguments) =>
            {
                context.World.Hud.Show(arguments[0].AsBoolean);
                return arguments[0];
            }),
        Switch("hud_show_health", "Shows or hides the health bar.", (hud, isOn) => hud.ShowHealth(isOn)),
        Switch("hud_show_shield", "Shows or hides the shield bar.", (hud, isOn) => hud.ShowShield(isOn)),
        Switch("hud_show_crosshair", "Shows or hides the crosshair.", (hud, isOn) => hud.ShowCrosshair(isOn)),
        Switch("hud_show_motion_sensor", "Shows or hides the motion tracker.", (hud, isOn) => hud.ShowMotionSensor(isOn)),
        Switch("hud_blink_health", "Sets the health bar flashing, to point it out, or stops it.", (hud, isOn) => hud.BlinkHealth(isOn)),
        Switch("hud_blink_shield", "Sets the shield bar flashing, to point it out, or stops it.", (hud, isOn) => hud.BlinkShield(isOn)),
        Switch("hud_blink_motion_sensor", "Sets the motion tracker flashing, to point it out, or stops it.", (hud, isOn) => hud.BlinkMotionSensor(isOn)),
        new("hud_set_help_text", ScriptType.Void, [ScriptType.HudMessage],
            "Makes one of the level's messages the help text. It shows once show_hud_help_text turns it on.",
            (context, arguments) =>
            {
                context.World.Hud.SetHelpText(arguments[0].Bits);
                return ScriptValue.Void;
            }),
        Switch("show_hud_help_text", "Shows or hides the help text.", (hud, isOn) => hud.ShowHelpText(isOn)),
        new("hud_set_objective_text", ScriptType.Void, [ScriptType.HudMessage],
            "Makes one of the level's messages the objective, and shows it for a few seconds.",
            (context, arguments) =>
            {
                context.World.Hud.SetObjective(arguments[0].Bits);
                return ScriptValue.Void;
            }),
        new("hud_set_timer_time", ScriptType.Void, [ScriptType.Short, ScriptType.Short],
            "Sets the timer to minutes and seconds, starts it counting down and shows it.",
            (context, arguments) =>
            {
                context.World.Hud.StartTimer(ToTicks(arguments));
                return ScriptValue.Void;
            }),
        new("hud_set_timer_warning_time", ScriptType.Void, [ScriptType.Short, ScriptType.Short],
            "Below this many minutes and seconds, the timer is drawn as nearly out.",
            (context, arguments) =>
            {
                context.World.Hud.SetTimerWarning(ToTicks(arguments));
                return ScriptValue.Void;
            }),
        Switch("show_hud_timer", "Shows or hides the timer. Hidden, it still counts.", (hud, isOn) => hud.ShowTimer(isOn)),
        Switch("pause_hud_timer", "Stops the timer where it is, or sets it going again.", (hud, isOn) => hud.PauseTimer(isOn)),
        new("hud_get_timer_ticks", ScriptType.Long, [], "The ticks left on the timer. 60 make a second.",
            (context, arguments) => ScriptValue.FromLong(context.World.Hud.TimerTicks)),
        new("activate_nav_point_flag", ScriptType.Void,
            [ScriptType.Navpoint, ScriptType.Object, ScriptType.CutsceneFlag, ScriptType.Real],
            "Shows a player a marker of some kind on a cutscene flag, this far above it.",
            (context, arguments) =>
            {
                Add(context, "activate_nav_point_flag", arguments, arguments[2].Bits, DatumHandle.None);
                return ScriptValue.Void;
            }),
        new("activate_nav_point_object", ScriptType.Void,
            [ScriptType.Navpoint, ScriptType.Object, ScriptType.Object, ScriptType.Real],
            "Shows a player a marker of some kind on an object, this far above its middle. It goes when the object does.",
            (context, arguments) =>
            {
                DatumHandle target = context.GetObject(arguments[2]);
                if (!target.IsNone)
                {
                    Add(context, "activate_nav_point_object", arguments, -1, target);
                }

                return ScriptValue.Void;
            }),
        new("deactivate_nav_point_flag", ScriptType.Void, [ScriptType.Object, ScriptType.CutsceneFlag],
            "Takes the marker off a cutscene flag.",
            (context, arguments) =>
            {
                context.World.Hud.RemoveNavpoint(arguments[1].Bits, DatumHandle.None);
                return ScriptValue.Void;
            }),
        new("deactivate_nav_point_object", ScriptType.Void, [ScriptType.Object, ScriptType.Object],
            "Takes the marker off an object.",
            (context, arguments) =>
            {
                context.World.Hud.RemoveNavpoint(-1, context.GetObject(arguments[1]));
                return ScriptValue.Void;
            }),
        new("player_action_test_reset", ScriptType.Void, [],
            "Forgets what the player has done with the controls, so that every player_action_test is false again.",
            (context, arguments) =>
            {
                context.World.Hud.ClearActions();
                return ScriptValue.Void;
            }),
        Test("player_action_test_jump", "pressed jump", PlayerActions.Jump),
        Test("player_action_test_primary_trigger", "pressed fire", PlayerActions.PrimaryTrigger),
        Test("player_action_test_grenade_trigger", "pressed the grenade button", PlayerActions.GrenadeTrigger),
        Test("player_action_test_action", "pressed the pick-up button", PlayerActions.Action),
        Test("player_action_test_look_relative_up", "looked up", PlayerActions.LookUp),
        Test("player_action_test_look_relative_down", "looked down", PlayerActions.LookDown),
        Test("player_action_test_look_relative_left", "looked left", PlayerActions.LookLeft),
        Test("player_action_test_look_relative_right", "looked right", PlayerActions.LookRight),
        Test("player_action_test_look_relative_all_directions", "looked up, down, left and right", PlayerActions.LookEveryWay),
        Test("player_action_test_move_relative_all_directions", "moved forward, back, left and right", PlayerActions.MoveEveryWay),
    ];

    private static ScriptVerb Switch(string name, string help, Action<HudSystem, bool> set) =>
        new(name, ScriptType.Void, [ScriptType.Boolean], help, (context, arguments) =>
        {
            set(context.World.Hud, arguments[0].AsBoolean);
            return ScriptValue.Void;
        });

    private static ScriptVerb Test(string name, string what, PlayerActions actions) =>
        new(name, ScriptType.Boolean, [], $"True if the player has {what} since player_action_test_reset.",
            (context, arguments) => ScriptValue.FromBoolean(context.World.Hud.HasDone(actions)));

    private static int ToTicks(ReadOnlySpan<ScriptValue> arguments) =>
        (arguments[0].AsInteger * 60 + arguments[1].AsInteger) * EngineInfo.TicksPerSecond;

    /// <summary>Adds a marker for the player whose biped is the second argument.</summary>
    private static void Add(ScriptContext context, string verb, ReadOnlySpan<ScriptValue> arguments, int flag, DatumHandle target)
    {
        DatumHandle unit = context.GetObject(arguments[1]);
        if (unit.IsNone || unit != context.World.Player.Biped)
        {
            context.Output.Print($"{verb} was ignored, because that is not a player.");
        }
        else if (!context.World.Hud.AddNavpoint(arguments[0].Bits, flag, target, arguments[3].AsReal))
        {
            context.Output.Print($"{verb} was ignored, because {GameState.MaxNavpoints} markers are showing already.");
        }
    }
}

using System.Collections.Immutable;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Objects;

/// <summary>What scripts can do to the camera and the screen for a cutscene. The names and meanings are Halo's.</summary>
internal static class CinematicVerbs
{
    public static ImmutableArray<ScriptVerb> All { get; } =
    [
        new("cinematic_start", ScriptType.Void, [],
            "Begins a cutscene. Until cinematic_stop the display is hidden, and the player can skip to the end.",
            (context, arguments) =>
            {
                context.World.Cinematics.StartCinematic();
                return ScriptValue.Void;
            }),
        new("cinematic_stop", ScriptType.Void, [], "Ends a cutscene.",
            (context, arguments) =>
            {
                context.World.Cinematics.StopCinematic();
                return ScriptValue.Void;
            }),
        Switch("cinematic_show_letterbox", "Shows or hides the bars at the top and bottom of the screen.",
            (cinematics, isOn) => cinematics.ShowLetterbox(isOn)),
        new("cinematic_set_title", ScriptType.Void, [ScriptType.CutsceneTitle], "Shows one of the level's titles.",
            (context, arguments) =>
            {
                context.World.Cinematics.ShowTitle(arguments[0].Bits, 0);
                return ScriptValue.Void;
            }),
        new("cinematic_set_title_delayed", ScriptType.Void, [ScriptType.CutsceneTitle, ScriptType.Real],
            "Shows one of the level's titles, after this many seconds.",
            (context, arguments) =>
            {
                context.World.Cinematics.ShowTitle(arguments[0].Bits, EngineInfo.ToTicks(Math.Max(arguments[1].AsReal, 0)));
                return ScriptValue.Void;
            }),
        Switch("camera_control", "Gives the camera to scripts, or back to the player.",
            (cinematics, isOn) => cinematics.TakeCamera(isOn)),
        new("camera_set", ScriptType.Void, [ScriptType.CameraPoint, ScriptType.Short],
            "Moves the camera to a camera point over this many ticks. With 0 it cuts. The script carries on at once: see camera_time.",
            (context, arguments) =>
            {
                context.World.Cinematics.SetCamera(arguments[0].Bits, arguments[1].AsInteger, DatumHandle.None);
                return ScriptValue.Void;
            }),
        new("camera_set_relative", ScriptType.Void, [ScriptType.CameraPoint, ScriptType.Short, ScriptType.Object],
            "The same, with the camera point measured from an object, so the camera moves and turns with it.",
            (context, arguments) =>
            {
                context.World.Cinematics.SetCamera(arguments[0].Bits, arguments[1].AsInteger, context.GetObject(arguments[2]));
                return ScriptValue.Void;
            }),
        new("camera_set_first_person", ScriptType.Void, [ScriptType.Object], "Puts the camera at a unit's eyes, where it stays.",
            (context, arguments) =>
            {
                DatumHandle unit = context.GetObject(arguments[0]);
                if (unit.IsNone || context.World.Objects.Get(unit).Type != ObjectType.Biped)
                {
                    context.Output.Print("camera_set_first_person was ignored, because that is not a biped.");
                }
                else
                {
                    context.World.Cinematics.SetCameraFirstPerson(unit);
                }

                return ScriptValue.Void;
            }),
        new("camera_time", ScriptType.Short, [], "The ticks left until the camera gets where it was last sent.",
            (context, arguments) => new ScriptValue(Math.Min(context.World.Cinematics.TimeLeft, short.MaxValue), ScriptType.Short)),
        Fade("fade_in", "Starts the screen at a color, given as red, green and blue from 0 to 1, and clears it over this many ticks.",
            FadeKind.In),
        Fade("fade_out", "Fades the screen to a color, given as red, green and blue from 0 to 1, over this many ticks. It stays until fade_in.",
            FadeKind.Out),
        Switch("player_enable_input", "Turns the player's controls on or off. Off, they can still look around.",
            (cinematics, isOn) => cinematics.EnableInput(isOn)),
        new("player_camera_control", ScriptType.Boolean, [ScriptType.Boolean],
            "Lets the player look around, or stops them. Gives back what it was told.",
            (context, arguments) =>
            {
                context.World.Cinematics.EnableLook(arguments[0].AsBoolean);
                return arguments[0];
            }),
    ];

    private static ScriptVerb Switch(string name, string help, Action<CinematicSystem, bool> set) =>
        new(name, ScriptType.Void, [ScriptType.Boolean], help, (context, arguments) =>
        {
            set(context.World.Cinematics, arguments[0].AsBoolean);
            return ScriptValue.Void;
        });

    private static ScriptVerb Fade(string name, string help, FadeKind kind) =>
        new(name, ScriptType.Void, [ScriptType.Real, ScriptType.Real, ScriptType.Real, ScriptType.Short], help, (context, arguments) =>
        {
            var color = new TagColor(
                Math.Clamp(arguments[0].AsReal, 0, 1), Math.Clamp(arguments[1].AsReal, 0, 1), Math.Clamp(arguments[2].AsReal, 0, 1));
            context.World.Cinematics.StartFade(kind, color, arguments[3].AsInteger);
            return ScriptValue.Void;
        });
}

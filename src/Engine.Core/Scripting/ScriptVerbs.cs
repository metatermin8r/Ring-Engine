using System.Collections.Immutable;
using Engine.Core.Actors;
using Engine.Core.Audio;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Rendering;
using Engine.Core.Simulation;

namespace Engine.Core.Scripting;

public delegate ScriptValue ScriptVerbBody(ScriptContext context, ReadOnlySpan<ScriptValue> arguments);

/// <summary>A function that scripts can call, provided by an engine system.</summary>
public sealed record ScriptVerb(
    string Name, ScriptType ReturnType, ImmutableArray<ScriptType> Parameters, string Help, ScriptVerbBody Body)
{
    public string Usage => Parameters.IsEmpty
        ? $"({Name})"
        : $"({Name} {string.Join(' ', Parameters.Select(Describe))})";

    private static string Describe(ScriptType type) => type switch
    {
        ScriptType.ObjectName => "<object name>",
        ScriptType.Ai => "<encounter or squad>",
        ScriptType.Object => "<object>",
        ScriptType.ObjectList => "<object list>",
        ScriptType.TriggerVolume => "<trigger volume>",
        ScriptType.CutsceneFlag => "<cutscene flag>",
        ScriptType.HudMessage => "<message>",
        _ => $"<{type.ToString().ToLowerInvariant()}>",
    };
}

/// <summary>What a verb may touch. It only exists while the verb is running.</summary>
public readonly ref struct ScriptContext
{
    private readonly ScriptProgram _program;

    internal ScriptContext(World world, ScriptProgram program)
    {
        World = world;
        _program = program;
    }

    public World World { get; }

    public int Tick => World.Tick;

    public ref SimulationRandom Random => ref World.State.Random;

    public ObjectSystem Objects => World.Objects;

    public IScriptOutput Output => World.Output;

    public string GetString(ScriptValue value) => _program.Strings[value.Bits];

    /// <summary>The text of a string, or a few words about an object or a list. Null for other values.</summary>
    public string? Describe(ScriptValue value) => World.Scripts.Describe(value, _program);

    /// <summary>The object a script handed over, or none if it has gone.</summary>
    public DatumHandle GetObject(ScriptValue value) =>
        value.Type == ScriptType.Object && Objects.Exists(value.AsHandle) ? value.AsHandle : DatumHandle.None;

    /// <summary>
    /// Starts an empty list for a verb to fill and return. If every list is in
    /// use the script is stopped, and what comes back is the empty list.
    /// </summary>
    public ScriptValue NewList() => World.Scripts.NewList();

    /// <summary>Adds to a list from <see cref="NewList"/>. Does nothing to the empty list.</summary>
    public void AddToList(ScriptValue list, DatumHandle item) => World.Scripts.AddToList(list, item);

    /// <summary>The objects of a list that still exist, in order, written to the front of <paramref name="into"/>.</summary>
    /// <returns>How many there are.</returns>
    public int ReadList(ScriptValue list, Span<DatumHandle> into) => World.Scripts.ReadList(list, into);

    /// <summary>Stops the script that called the verb, with a message for whoever wrote it.</summary>
    public void Fail(string message) => World.Scripts.Fail(message);
}

/// <summary>Where scripts report to. Nothing here can affect the simulation.</summary>
public interface IScriptOutput
{
    void Print(string text);

    /// <param name="text">The text, when the value is a string.</param>
    void Inspect(ScriptValue value, string? text);

    /// <summary>A script did something illegal and has been stopped.</summary>
    void Error(string script, int line, string message);

    /// <summary>A script asked for something to be drawn over the level, or not to be.</summary>
    void Show(DebugOverlays overlays, bool isOn);

    /// <summary>What a script has asked of the sound. Null where nothing plays sound.</summary>
    SoundSettings? Sound { get; }

    /// <summary>The player's controls, for the console to change. Null where nobody is at them.</summary>
    ControlSettings? Controls { get; }

    /// <summary>
    /// A script asked for another level to be started. This leaves the level and never comes back into
    /// it (Law 3): a program that can change level does, and any other only says that it cannot.
    /// </summary>
    void LoadLevel(string path) => Print($"map_name \"{path}\" was ignored: only the game changes level.");
}

/// <summary>
/// The fixed set of verbs, built once at startup. The compiler, the console and
/// the generated reference all read this table.
/// </summary>
public sealed class ScriptVerbs
{
    private readonly ImmutableDictionary<string, int> _byName;

    public ScriptVerbs(IEnumerable<ScriptVerb> verbs)
    {
        All = [.. verbs];
        var byName = new Dictionary<string, int>();
        for (int i = 0; i < All.Length; i++)
        {
            if (ScriptLanguage.IsReserved(All[i].Name) || !byName.TryAdd(All[i].Name, i))
            {
                throw new ArgumentException($"The verb name '{All[i].Name}' is already taken.", nameof(verbs));
            }

            if (All[i].Parameters.Length > ScriptLimits.Arguments)
            {
                throw new ArgumentException($"The verb '{All[i].Name}' has too many parameters.", nameof(verbs));
            }
        }

        _byName = byName.ToImmutableDictionary();
    }

    public ImmutableArray<ScriptVerb> All { get; }

    private const string NoControls = "Nobody is at the controls here.";

    /// <summary>Tells the console what went wrong with a change to the controls, if anything did.</summary>
    private static ScriptValue Say(ScriptContext context, string? problem)
    {
        if (problem is not null)
        {
            context.Output.Print(problem);
        }

        return ScriptValue.Void;
    }

    /// <summary>Verbs that need no engine system beyond the scripts themselves.</summary>
    public static ImmutableArray<ScriptVerb> Core { get; } =
    [
        new("sound_enable", ScriptType.Void, [ScriptType.Boolean],
            "Turns all sound on or off. It only tells the front-end, so it changes nothing in the level.",
            (context, arguments) =>
            {
                context.Output.Sound?.IsOn = arguments[0].AsBoolean;
                return ScriptValue.Void;
            }),
        new("sound_set_master_gain", ScriptType.Void, [ScriptType.Real],
            "Sets how loud everything is, from 0 to 1. It only tells the front-end, so it changes nothing in the level.",
            (context, arguments) =>
            {
                context.Output.Sound?.Gain = Math.Clamp(arguments[0].AsReal, 0, 1);
                return ScriptValue.Void;
            }),
        new("bind", ScriptType.Void, [ScriptType.String, ScriptType.String, ScriptType.String],
            "Makes a button or key do something: a device (controller, keyboard or mouse), a button and a control, as in (bind \"controller\" \"b\" \"jump\"). It only changes the player's settings, so it changes nothing in the level.",
            (context, arguments) => Say(context, context.Output.Controls is ControlSettings controls
                ? controls.Bind(context.GetString(arguments[0]), context.GetString(arguments[1]), context.GetString(arguments[2]))
                : NoControls)),
        new("unbind", ScriptType.Void, [ScriptType.String, ScriptType.String],
            "Makes a button or key do nothing: a device and a button. It only changes the player's settings.",
            (context, arguments) => Say(context, context.Output.Controls is ControlSettings controls
                ? controls.Unbind(context.GetString(arguments[0]), context.GetString(arguments[1]))
                : NoControls)),
        new("print_binds", ScriptType.Void, [], "Writes what every button and key does, and how sensitive looking is, to the console.",
            (context, arguments) =>
            {
                foreach (string line in context.Output.Controls?.Describe() ?? [NoControls])
                {
                    context.Output.Print(line);
                }

                return ScriptValue.Void;
            }),
        new("player0_look_invert_pitch", ScriptType.Void, [ScriptType.Boolean],
            "Makes pushing up look down, or not, for the mouse and the controller. It only changes the player's settings.",
            (context, arguments) =>
            {
                context.Output.Controls?.SetInverted(arguments[0].AsBoolean);
                return Say(context, context.Output.Controls is null ? NoControls : null);
            }),
        new("look_sensitivity", ScriptType.Void, [ScriptType.String, ScriptType.Real, ScriptType.Real],
            "Sets how fast a device turns the view, across and then up and down, each from 1 to 10 with 3 as usual: (look_sensitivity \"controller\" 5 4). The device is controller or mouse. It only changes the player's settings.",
            (context, arguments) => Say(context, context.Output.Controls is ControlSettings controls
                ? controls.SetSensitivity(context.GetString(arguments[0]), arguments[1].AsReal, arguments[2].AsReal)
                : NoControls)),
        new("controller_dead_zone", ScriptType.Void, [ScriptType.Real],
            "Sets how far a controller's stick has to be pushed before it does anything, from 0 to 0.9. It only changes the player's settings.",
            (context, arguments) => Say(context, context.Output.Controls is ControlSettings controls
                ? controls.SetDeadZone(arguments[0].AsReal)
                : NoControls)),
        new("controller_stick_layout", ScriptType.Void, [ScriptType.String],
            "Sets which stick moves and which looks: default, southpaw, legacy or legacy_southpaw, as in Halo. It only changes the player's settings.",
            (context, arguments) => Say(context, context.Output.Controls is ControlSettings controls
                ? controls.SetSticks(context.GetString(arguments[0]))
                : NoControls)),
        new("controller_button_layout", ScriptType.Void, [ScriptType.String],
            "Sets what every button of a controller does, by one of Halo 2's layouts: default, southpaw, boxer or green_thumb. It only changes the player's settings.",
            (context, arguments) => Say(context, context.Output.Controls is ControlSettings controls
                ? controls.SetButtons(context.GetString(arguments[0]))
                : NoControls)),
        new("print", ScriptType.Void, [ScriptType.String], "Writes a message to the console.",
            (context, arguments) =>
            {
                context.Output.Print(context.GetString(arguments[0]));
                return ScriptValue.Void;
            }),
        new("inspect", ScriptType.Void, [ScriptType.Any], "Writes a value to the console.",
            (context, arguments) =>
            {
                context.Output.Inspect(arguments[0], context.Describe(arguments[0]));
                return ScriptValue.Void;
            }),
        new("seconds", ScriptType.Long, [ScriptType.Real], "Converts seconds to ticks, rounded to the nearest tick.",
            (context, arguments) => ScriptValue.FromLong(ScriptValue.Truncate(
                MathF.Round(arguments[0].AsReal * EngineInfo.TicksPerSecond, MidpointRounding.AwayFromZero)))),
        new("game_time", ScriptType.Long, [], "Ticks since the level started.",
            (context, arguments) => ScriptValue.FromLong(context.Tick)),
        new("random_range", ScriptType.Long, [ScriptType.Long, ScriptType.Long],
            "A random whole number from the first value up to, but not including, the second.",
            (context, arguments) =>
            {
                int low = arguments[0].AsInteger;
                int high = arguments[1].AsInteger;
                return high <= low
                    ? ScriptValue.FromLong(low)
                    : ScriptValue.FromLong((int)(low + (long)context.Random.Below((uint)((long)high - low))));
            }),
        new("real_random_range", ScriptType.Real, [ScriptType.Real, ScriptType.Real],
            "A random real number between the two values.",
            (context, arguments) =>
            {
                float low = arguments[0].AsReal;
                float high = arguments[1].AsReal;
                return ScriptValue.FromReal(low + (high - low) * context.Random.NextUnit());
            }),
    ];

    /// <summary>Every verb in the engine. Systems add theirs here.</summary>
    public static ScriptVerbs Engine { get; } = new([.. Core, .. ObjectVerbs.All, .. PlaceVerbs.All, .. DeviceVerbs.All, .. NavigationVerbs.All, .. ActorVerbs.All, .. Actors.OrderVerbs.All, .. SaveVerbs.All, .. HudVerbs.All, .. SoundVerbs.All, .. CinematicVerbs.All, .. AnimationVerbs.All, .. AllyVerbs.All, .. ConversationVerbs.All, .. VehicleVerbs.All, .. LoopingSoundVerbs.All, .. RecordingVerbs.All, .. DamageVerbs.All, .. EffectVerbs.All]);

    public bool TryFind(string name, out int index) => _byName.TryGetValue(name, out index);
}

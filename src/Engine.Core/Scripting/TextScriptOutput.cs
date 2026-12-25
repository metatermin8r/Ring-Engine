using System.Globalization;
using Engine.Core.Audio;
using Engine.Core.Rendering;
using Engine.Core.Simulation;

namespace Engine.Core.Scripting;

/// <summary>Writes script messages as lines of text, each with the game time it happened at.</summary>
public sealed class TextScriptOutput(TextWriter writer) : IScriptOutput
{
    /// <summary>The world to take the time from. Messages before this is set show as time zero.</summary>
    public World? World { get; set; }

    public static string Format(ScriptValue value, string? text) => value.Type switch
    {
        ScriptType.Boolean => value.AsBoolean ? "true" : "false",
        ScriptType.Real => value.AsReal.ToString(CultureInfo.InvariantCulture),
        ScriptType.String => $"\"{text}\"",
        ScriptType.Object or ScriptType.ObjectList => text ?? "none",
        ScriptType.Difficulty when text is not null => text,
        _ => value.AsInteger.ToString(CultureInfo.InvariantCulture),
    };

    public void Print(string text) => Write(text);

    public void Inspect(ScriptValue value, string? text) => Write(Format(value, text));

    public void Error(string script, int line, string message) => Write($"ERROR in {script}, line {line}: {message}");

    public void Show(DebugOverlays overlays, bool isOn) => Write("Nothing is drawn here. Overlays are for Builder.");

    public SoundSettings Sound { get; } = new();

    /// <summary>The player's controls, where a player is at them.</summary>
    public ControlSettings? Controls { get; set; }

    private void Write(string text)
    {
        float seconds = (float)(World?.Tick ?? 0) / EngineInfo.TicksPerSecond;
        writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"[{seconds,6:F2}s] {text}"));
    }
}

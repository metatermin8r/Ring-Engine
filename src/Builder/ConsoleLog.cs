using System.Globalization;
using Engine.Core;
using Engine.Core.Audio;
using Engine.Core.Rendering;
using Engine.Core.Scripting;
using Engine.Core.Simulation;

namespace Builder;

/// <summary>Keeps the last few hundred messages to show in Builder's console.</summary>
internal sealed class ConsoleLog : IScriptOutput
{
    private const int MostLines = 500;

    private readonly Queue<(string Text, bool IsError)> _lines = [];

    public IReadOnlyCollection<(string Text, bool IsError)> Lines => _lines;

    /// <summary>The newest message, or null if there has been none.</summary>
    public (string Text, bool IsError)? Last { get; private set; }

    /// <summary>Goes up with every message, so the console knows when to scroll.</summary>
    public int Total { get; private set; }

    /// <summary>The world to take the time from.</summary>
    public World? World { get; set; }

    /// <summary>What is drawn over the level. Nothing extra is, to begin with.</summary>
    public DebugOverlays Overlays { get; set; } = DebugOverlays.Everything;

    /// <summary>True if something should be drawn over the level right now.</summary>
    public bool Shows(DebugOverlays overlay) => (Overlays & DebugOverlays.Everything) != 0 && (Overlays & overlay) != 0;

    public void Show(DebugOverlays overlays, bool isOn) => Overlays = isOn ? Overlays | overlays : Overlays & ~overlays;

    public SoundSettings Sound { get; } = new();

    /// <summary>The player's controls, which the console can change.</summary>
    public ControlSettings? Controls { get; set; }

    public void Print(string text) => AddTimed(text, false);

    public void Inspect(ScriptValue value, string? text) => AddTimed(TextScriptOutput.Format(value, text), false);

    public void Error(string script, int line, string message) => AddTimed($"Error in {script}, line {line}: {message}", true);

    private string? _askedLevel;

    /// <summary>A script asked for another level. Builder opens it, after asking about anything unsaved.</summary>
    public void LoadLevel(string path) => _askedLevel = path;

    /// <summary>The level a script last asked for, once. Null if none has been asked for since.</summary>
    public string? TakeAskedLevel()
    {
        string? asked = _askedLevel;
        _askedLevel = null;
        return asked;
    }

    /// <summary>Adds a message from Builder itself.</summary>
    public void Add(string text, bool isError = false)
    {
        _lines.Enqueue((text, isError));
        Last = (text, isError);
        Total++;
        if (_lines.Count > MostLines)
        {
            _lines.Dequeue();
        }
    }

    private void AddTimed(string text, bool isError)
    {
        float seconds = (float)(World?.Tick ?? 0) / EngineInfo.TicksPerSecond;
        Add(string.Create(CultureInfo.InvariantCulture, $"[{seconds,6:F2}s] {text}"), isError);
    }
}

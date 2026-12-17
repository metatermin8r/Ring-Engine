using System.Globalization;
using Engine.Core;
using Engine.Core.Scripting;
using Engine.Core.Simulation;

namespace Builder;

/// <summary>Keeps the last few hundred messages to show in Builder's console.</summary>
internal sealed class ConsoleLog : IScriptOutput
{
    private const int MostLines = 500;

    private readonly Queue<(string Text, bool IsError)> _lines = [];

    public IReadOnlyCollection<(string Text, bool IsError)> Lines => _lines;

    /// <summary>Goes up with every message, so the console knows when to scroll.</summary>
    public int Total { get; private set; }

    /// <summary>The world to take the time from.</summary>
    public World? World { get; set; }

    public void Print(string text) => AddTimed(text, false);

    public void Inspect(ScriptValue value, string? text) => AddTimed(TextScriptOutput.Format(value, text), false);

    public void Error(string script, int line, string message) => AddTimed($"Error in {script}, line {line}: {message}", true);

    /// <summary>Adds a message from Builder itself.</summary>
    public void Add(string text, bool isError = false)
    {
        _lines.Enqueue((text, isError));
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

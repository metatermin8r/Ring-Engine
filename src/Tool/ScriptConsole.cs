using System.Globalization;
using Engine.Core;
using Engine.Core.Scripting;

namespace Tool;

/// <summary>An interactive RingScript console: type expressions, step time, save and restore.</summary>
internal sealed class ScriptConsole : IScriptOutput
{
    private const string Help = """
        Type any RingScript expression, such as (+ 1 2) or (set enemies 0).
        Commands:
          :tick [count]     run some ticks (default 1)
          :play [seconds]   run in real time (default 5)
          :scripts          what every script is doing
          :globals          the value of every global
          :save <file>      save the running scripts
          :restore <file>   go back to a save
          :reset            start again from the beginning
          :reference        every function a script can use
          :quit
        """;

    private readonly ScriptVerbs _verbs;
    private readonly ScriptSystem _system;

    private ScriptConsole(ScriptProgram program, ScriptVerbs verbs)
    {
        _verbs = verbs;
        _system = new ScriptSystem(program, verbs, this);
    }

    /// <param name="path">A script file, or null to start with no scripts.</param>
    public static int Run(string? path)
    {
        string source = "";
        if (path is not null)
        {
            try
            {
                source = File.ReadAllText(path);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Cannot read '{path}': {exception.Message}");
                return 1;
            }
        }

        var verbs = new ScriptVerbs(ScriptVerbs.Core);
        ScriptCompileResult result = ScriptCompiler.Compile(source, verbs);
        if (result.Program is not ScriptProgram program)
        {
            foreach (ScriptError error in result.Errors)
            {
                Console.Error.WriteLine($"{path}: {error}");
            }

            return 1;
        }

        Console.WriteLine($"{EngineInfo.Name} script console. {program.Scripts.Length} scripts loaded. Type :help for help.");
        new ScriptConsole(program, verbs).Loop();
        return 0;
    }

    void IScriptOutput.Print(string text) => Say(text);

    void IScriptOutput.Inspect(ScriptValue value, string? text) => Say(Format(value, text));

    void IScriptOutput.Error(string script, int line, string message) => Say($"ERROR in {script}, line {line}: {message}");

    /// <summary>Shows script output with the game time it happened at.</summary>
    private void Say(string text)
    {
        // The first messages can arrive while the system is still being constructed.
        int tick = _system?.Tick ?? 0;
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"[{(float)tick / EngineInfo.TicksPerSecond,6:F2}s] {text}"));
    }

    private void Loop()
    {
        while (true)
        {
            Console.Write($"{_system.Tick}> ");
            if (Console.ReadLine()?.Trim() is not string line || line == ":quit")
            {
                return;
            }

            if (line.StartsWith(':'))
            {
                string[] parts = line.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                RunCommand(parts[0], parts.Length > 1 ? parts[1] : "");
            }
            else if (line.Length > 0)
            {
                ScriptEvaluation result = _system.Evaluate(line);
                if (result.Error is not null)
                {
                    Console.WriteLine($"ERROR: {result.Error}");
                }
                else if (result.Value.Type != ScriptType.Void)
                {
                    Console.WriteLine(Format(result.Value, result.Text));
                }
            }
        }
    }

    private void RunCommand(string command, string argument)
    {
        switch (command)
        {
            case ":tick" when ReadCount(argument, 1) is int count:
                for (int i = 0; i < count; i++)
                {
                    _system.Update();
                }

                break;
            case ":play" when ReadCount(argument, 5) is int seconds:
                Play(seconds);
                break;
            case ":scripts":
                ShowScripts();
                break;
            case ":globals":
                for (int i = 0; i < _system.Program.Globals.Length; i++)
                {
                    ScriptValue value = _system.GetGlobal(i);
                    string? text = value.Type == ScriptType.String ? _system.Program.Strings[value.Bits] : null;
                    Console.WriteLine($"  {_system.Program.Globals[i].Name} = {Format(value, text)}");
                }

                break;
            case ":save" when argument.Length > 0:
                TryFile(() =>
                {
                    var data = new byte[_system.SnapshotSize];
                    _system.Serialize(data);
                    File.WriteAllBytes(argument, data);
                    Console.WriteLine($"Saved tick {_system.Tick}.");
                });
                break;
            case ":restore" when argument.Length > 0:
                TryFile(() => Console.WriteLine(_system.TryDeserialize(File.ReadAllBytes(argument))
                    ? $"Restored tick {_system.Tick}."
                    : "That save is damaged, or was made with a different script file."));
                break;
            case ":reset":
                _system.Reset(0);
                break;
            case ":reference":
                foreach (ScriptReferenceEntry entry in ScriptLanguage.Reference(_verbs))
                {
                    Console.WriteLine($"  {entry.Usage}\n      {entry.Help}");
                }

                break;
            default:
                Console.WriteLine(Help);
                break;
        }
    }

    /// <summary>Runs ticks at their real speed. Only the console watches the clock; the scripts never see it.</summary>
    private void Play(int seconds)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (long i = 1; i <= (long)seconds * EngineInfo.TicksPerSecond; i++)
        {
            _system.Update();
            TimeSpan wait = TimeSpan.FromSeconds((double)i / EngineInfo.TicksPerSecond) - clock.Elapsed;
            if (wait > TimeSpan.Zero)
            {
                Thread.Sleep(wait);
            }
        }
    }

    private void ShowScripts()
    {
        for (int i = 0; i < _system.Program.Threads.Length; i++)
        {
            ScriptInfo script = _system.Program.Threads[i];
            ScriptStatus status = _system.GetStatus(i, out int? wakeTick);
            string detail = status != ScriptStatus.Running ? status.ToString().ToLowerInvariant()
                : wakeTick is null ? "asleep until woken"
                : $"next runs on tick {wakeTick}";
            Console.WriteLine($"  {script.Name} ({script.Kind.ToString().ToLowerInvariant()}): {detail}");
        }
    }

    private static void TryFile(Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Console.WriteLine($"ERROR: {exception.Message}");
        }
    }

    private static int? ReadCount(string argument, int fallback) =>
        argument.Length == 0 ? fallback
        : int.TryParse(argument, NumberStyles.None, CultureInfo.InvariantCulture, out int count) ? count
        : null;

    private static string Format(ScriptValue value, string? text) => value.Type switch
    {
        ScriptType.Boolean => value.AsBoolean ? "true" : "false",
        ScriptType.Real => value.AsReal.ToString(CultureInfo.InvariantCulture),
        ScriptType.String => $"\"{text}\"",
        _ => value.AsInteger.ToString(CultureInfo.InvariantCulture),
    };
}

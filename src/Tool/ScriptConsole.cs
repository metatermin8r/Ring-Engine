using System.Globalization;
using Engine.Core;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tool;

/// <summary>An interactive RingScript console: type expressions, step time, save and restore.</summary>
internal sealed class ScriptConsole
{
    private const string Help = """
        Type any RingScript expression, such as (+ 1 2) or (set enemies 0).
        Commands:
          :tick [count]     run some ticks (default 1)
          :play [seconds]   run in real time (default 5)
          :scripts          what every script is doing
          :globals          the value of every global
          :save <file>      save the running level
          :restore <file>   go back to a save
          :reset            start again from the beginning
          :reference        every function a script can use
          :quit
        """;

    private readonly World _world;

    private ScriptConsole(Level level)
    {
        var output = new TextScriptOutput(Console.Out);
        _world = new World(level, output);
        output.World = _world;
    }

    /// <param name="path">A script file or a level such as <c>levels/demo.scenario</c>, or null to start empty.</param>
    public static int Run(string? path)
    {
        Level level;
        IEnumerable<ScriptError> errors;
        if (path?.EndsWith(".scenario", StringComparison.Ordinal) == true)
        {
            if (TagLibrary.FindDefaultFolder() is not string folder
                || new TagLibrary(folder, TagTypes.Engine).Load(path) is not { State: TagState.Loaded } slot)
            {
                Console.Error.WriteLine($"Cannot open the level '{path}'.");
                return 1;
            }

            level = Level.Load(slot);
            errors = level.ScriptErrors;
        }
        else
        {
            string source = "";
            try
            {
                source = path is null ? "" : File.ReadAllText(path);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Cannot read '{path}': {exception.Message}");
                return 1;
            }

            ScriptCompileResult result = ScriptCompiler.Compile(source, ScriptVerbs.Engine);
            errors = result.Errors;
            level = Level.FromScript(result.Program ?? ScriptCompiler.Compile("", ScriptVerbs.Engine).Program!);
        }

        if (errors.Any())
        {
            foreach (ScriptError error in errors)
            {
                Console.Error.WriteLine($"{path}: {error}");
            }

            return 1;
        }

        Console.WriteLine(
            $"{EngineInfo.Name} script console. {level.Program.Scripts.Length} scripts loaded. Type :help for help.");
        new ScriptConsole(level).Loop();
        return 0;
    }

    private void Loop()
    {
        while (true)
        {
            Console.Write($"{_world.Tick}> ");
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
                ScriptEvaluation result = _world.Evaluate(line);
                if (result.Error is not null)
                {
                    Console.WriteLine($"ERROR: {result.Error}");
                }
                else if (result.Value.Type != ScriptType.Void)
                {
                    Console.WriteLine(TextScriptOutput.Format(result.Value, result.Text));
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
                    _world.Update();
                }

                break;
            case ":play" when ReadCount(argument, 5) is int seconds:
                Play(seconds);
                break;
            case ":scripts":
                ShowScripts();
                break;
            case ":globals":
                for (int i = 0; i < _world.Level.Program.Globals.Length; i++)
                {
                    ScriptValue value = _world.Scripts.GetGlobal(i);
                    string? text = value.Type == ScriptType.String ? _world.Level.Program.Strings[value.Bits] : null;
                    Console.WriteLine($"  {_world.Level.Program.Globals[i].Name} = {TextScriptOutput.Format(value, text)}");
                }

                break;
            case ":save" when argument.Length > 0:
                TryFile(() =>
                {
                    var data = new byte[_world.State.SizeInBytes];
                    _world.Save(data);
                    File.WriteAllBytes(argument, data);
                    Console.WriteLine($"Saved tick {_world.Tick}.");
                });
                break;
            case ":restore" when argument.Length > 0:
                TryFile(() => Console.WriteLine(_world.TryRestore(File.ReadAllBytes(argument))
                    ? $"Restored tick {_world.Tick}."
                    : "That save is damaged, or was made with a different script or level."));
                break;
            case ":reset":
                _world.Reset(0);
                break;
            case ":reference":
                foreach (ScriptReferenceEntry entry in ScriptLanguage.Reference(ScriptVerbs.Engine))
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
            _world.Update();
            TimeSpan wait = TimeSpan.FromSeconds((double)i / EngineInfo.TicksPerSecond) - clock.Elapsed;
            if (wait > TimeSpan.Zero)
            {
                Thread.Sleep(wait);
            }
        }
    }

    private void ShowScripts()
    {
        for (int i = 0; i < _world.Level.Program.Threads.Length; i++)
        {
            ScriptInfo script = _world.Level.Program.Threads[i];
            ScriptStatus status = _world.Scripts.GetStatus(i, out int? wakeTick);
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
}

using System.Diagnostics;
using System.Globalization;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tool;

/// <summary>
/// Runs a level many times, each in a new process, and checks that every run ends
/// in exactly the same state, with a pretend player running around shooting at
/// things throughout. Half of the runs start from a snapshot taken halfway.
/// New processes matter: some mistakes give the same answer until a restart.
/// </summary>
internal static class DeterminismCommand
{
    private const int DefaultRuns = 100;
    private const int DefaultTicks = 1000;

    /// <param name="arguments">The level, then optionally how many runs and how many ticks.</param>
    public static int Check(string[] arguments)
    {
        int runs = DefaultRuns;
        int ticks = DefaultTicks;
        if (arguments.Length is 0 or > 3
            || (arguments.Length > 1 && !TryReadCount(arguments[1], out runs))
            || (arguments.Length > 2 && !TryReadCount(arguments[2], out ticks)))
        {
            Console.Error.WriteLine("Expected a level, and optionally how many runs and how many ticks.");
            return 1;
        }

        string path = arguments[0];
        if (Load(path) is not Level level)
        {
            return 1;
        }

        string snapshot = Path.Combine(Path.GetTempPath(), $"ring-determinism-{Environment.ProcessId}.sav");
        try
        {
            var world = new World(level, new TextScriptOutput(TextWriter.Null));
            RunTo(world, ticks / 2);
            var data = new byte[world.SnapshotSize];
            world.Save(data);
            File.WriteAllBytes(snapshot, data);
            RunTo(world, ticks);
            string expected = world.Checksum().ToString("x16");
            Console.WriteLine($"{path}: {ticks} ticks, {world.State.SizeInBytes / 1024} KB of state, checksum {expected}");

            int wrong = 0;
            var options = new ParallelOptions { MaxDegreeOfParallelism = Math.Min(Environment.ProcessorCount, 8) };
            Parallel.For(0, runs, options, i =>
            {
                bool resumes = i % 2 == 1;
                string result = RunInNewProcess(path, ticks, resumes ? snapshot : "-");
                if (result != expected)
                {
                    Interlocked.Increment(ref wrong);
                    Console.WriteLine($"Run {i + 1} {(resumes ? "from the snapshot" : "from the start")} gave: {result}");
                }
            });

            Console.WriteLine(wrong == 0
                ? $"All {runs} runs matched, {runs / 2} of them from a snapshot at tick {ticks / 2}."
                : $"{wrong} of {runs} runs did not match. Something depends on more than the level, the seed and the tick.");
            return wrong == 0 ? 0 : 1;
        }
        finally
        {
            File.Delete(snapshot);
        }
    }

    /// <summary>One run, for <see cref="Check"/> to start. Prints only the checksum.</summary>
    /// <param name="arguments">The level, how many ticks, and a snapshot file or "-".</param>
    public static int RunOnce(string[] arguments)
    {
        if (arguments is not [string path, string count, string snapshot]
            || !TryReadCount(count, out int ticks) || Load(path) is not Level level)
        {
            return 1;
        }

        // A different seed, to prove that a restored run takes everything from the snapshot.
        bool resumes = snapshot != "-";
        var world = new World(level, new TextScriptOutput(TextWriter.Null), seed: resumes ? 12345u : 0u);
        if (resumes && !world.TryRestore(File.ReadAllBytes(snapshot)))
        {
            Console.WriteLine("the snapshot was refused");
            return 1;
        }

        RunTo(world, ticks);
        Console.WriteLine(world.Checksum().ToString("x16"));
        return 0;
    }

    /// <summary>Counts ticks played, so that a level which goes back to a checkpoint still comes to an end.</summary>
    private static void RunTo(World world, int ticks)
    {
        while (world.Saves.Played < ticks)
        {
            world.Update(MakeInput(world.Saves.Played));
        }
    }

    /// <summary>What the pretend player does. It depends only on the tick, so every run sees the same.</summary>
    private static PlayerInput MakeInput(int tick)
    {
        // Change direction three times a second, and tap something every time.
        var random = new SimulationRandom((ulong)(tick / 20));
        var move = new System.Numerics.Vector2((int)random.Below(3) - 1, (int)random.Below(3) - 1);
        PlayerButtons held = random.Below(3) > 0 ? PlayerButtons.Fire : PlayerButtons.None;
        PlayerButtons tapped = tick % 20 == 0 ? (PlayerButtons)(1 << (int)(1 + random.Below(5))) : PlayerButtons.None;
        return PlayerInput.From(move, MathF.Sin(tick * 0.011f) * 3, MathF.Sin(tick * 0.037f) * 0.35f - 0.1f, held | tapped);
    }

    private static string RunInNewProcess(string path, int ticks, string snapshot)
    {
        var start = new ProcessStartInfo(
            Environment.ProcessPath!,
            ["run-level", path, ticks.ToString(CultureInfo.InvariantCulture), snapshot])
        {
            RedirectStandardOutput = true,
        };
        using Process process = Process.Start(start)!;
        string result = process.StandardOutput.ReadToEnd().Trim();
        process.WaitForExit();
        return result.Length > 0 ? result : $"nothing (exit code {process.ExitCode})";
    }

    /// <summary>
    /// Plays each of a level's recordings again from its start, and says which no longer
    /// end where they did when they were made. A recording holds controls and not places,
    /// so changing a unit's tag, or what is in its way, changes where it ends up.
    /// </summary>
    /// <returns>0 if every recording still ends where it did.</returns>
    public static int CheckRecordings(string[] arguments)
    {
        if (arguments.Length != 1)
        {
            Console.Error.WriteLine("Expected a level.");
            return 1;
        }

        if (Load(arguments[0]) is not Level level)
        {
            return 1;
        }

        IReadOnlyList<Engine.Core.Editor.RecordingResult> results = Engine.Core.Editor.RecordingCheck.CheckAll(level);
        foreach (Engine.Core.Editor.RecordingResult result in results)
        {
            Console.WriteLine(result.Problem is not null ? $"{result.Name}: could not be checked. {result.Problem}"
                : result.IsGood ? $"{result.Name}: ends where it did."
                : $"{result.Name}: ends {result.Distance:0.00} m from where it did, facing {result.Angle:0.0} degrees off. Record it again, or undo what changed.");
        }

        int bad = results.Count(result => !result.IsGood);
        Console.WriteLine(results.Count == 0 ? $"{arguments[0]} has no recordings."
            : bad == 0 ? $"All {results.Count} recordings end where they did."
            : $"{bad} of {results.Count} recordings need looking at.");
        return bad == 0 ? 0 : 1;
    }

    private static Level? Load(string path)
    {
        if (TagLibrary.FindDefaultFolder() is not string folder
            || new TagLibrary(folder, TagTypes.Engine).Load(path) is not { State: TagState.Loaded, Tag: ScenarioTag } slot)
        {
            Console.Error.WriteLine($"Cannot open the level '{path}'.");
            return null;
        }

        Level level = Level.Load(slot);
        foreach (ScriptError error in level.ScriptErrors)
        {
            Console.Error.WriteLine($"{path}: {error}");
        }

        return level.ScriptErrors.IsEmpty ? level : null;
    }

    private static bool TryReadCount(string text, out int count) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count) && count > 0;
}

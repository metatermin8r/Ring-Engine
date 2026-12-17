using Engine.Core;
using Engine.Core.Scripting;

namespace Tests;

/// <summary>Collects script output as text, such as "12: hello" for tick 12.</summary>
internal sealed class ScriptLog : IScriptOutput
{
    public ScriptSystem? System { get; set; }

    public List<string> Lines { get; } = [];

    public void Print(string text) => Add(text);

    public void Inspect(ScriptValue value, string? text) => Add(text ?? Format(value));

    public void Error(string script, int line, string message) => Add($"ERROR {script} {line} {message}");

    public static string Format(ScriptValue value) => FormattableString.Invariant(value.Type switch
    {
        ScriptType.Boolean => $"{value.AsBoolean}",
        ScriptType.Real => $"{value.AsReal}",
        _ => (FormattableString)$"{value.AsInteger}",
    });

    private void Add(string text) => Lines.Add($"{System?.Tick ?? 0}: {text}");
}

public class ScriptTests
{
    private static readonly ScriptVerbs Verbs = new(ScriptVerbs.Core);

    private static ScriptProgram Compile(string source)
    {
        ScriptCompileResult result = ScriptCompiler.Compile(source, Verbs);
        Assert.True(result.Program is not null, string.Join("\n", result.Errors));
        return result.Program;
    }

    private static (ScriptSystem System, ScriptLog Log) Load(string source, ulong seed = 0)
    {
        var log = new ScriptLog();
        var system = new ScriptSystem(Compile(source), Verbs, log, seed);
        log.System = system;
        return (system, log);
    }

    private static List<string> Run(string source, int ticks)
    {
        (ScriptSystem system, ScriptLog log) = Load(source);
        RunTicks(system, ticks);
        return log.Lines;
    }

    private static void RunTicks(ScriptSystem system, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            system.Update();
        }
    }

    // ---- Expressions ----

    [Theory]
    [InlineData("(+ 1 2 3)", "6")]
    [InlineData("(- 5)", "-5")]
    [InlineData("(- 5 7)", "-2")]
    [InlineData("(* 2 1.5)", "3")]
    [InlineData("(/ 1 2)", "0.5")]
    [InlineData("(+ 16777216 1)", "16777217")]
    [InlineData("(+ 2147483647 1)", "-2147483648")]
    [InlineData("(min 3 1 2)", "1")]
    [InlineData("(max 3 1.5)", "3")]
    [InlineData("(= 1 1.0)", "True")]
    [InlineData("(!= true false)", "True")]
    [InlineData("(= \"a\" \"a\")", "True")]
    [InlineData("(< 1 2)", "True")]
    [InlineData("(>= 1 2)", "False")]
    [InlineData("(not false)", "True")]
    [InlineData("(and true (> 2 1) false)", "False")]
    [InlineData("(or false (> 2 1))", "True")]
    [InlineData("(if (> 1 2) 10 20)", "20")]
    [InlineData("(if true 1 2.5)", "1")]
    [InlineData("(cond ((= 1 2) 10) ((= 1 1) 20) (true 30))", "20")]
    [InlineData("(cond ((= 1 2) 10) (true 30))", "30")]
    [InlineData("(begin 1 2 (+ 3 (* 4 5)))", "23")]
    [InlineData("(seconds 1.5)", "90")]
    [InlineData("(random_range 5 5)", "5")]
    [InlineData("-.5", "-0.5")]
    [InlineData(";* a block\n comment *; 7 ; and a line comment", "7")]
    public void Expression_HasExpectedValue(string source, string expected)
    {
        ScriptEvaluation result = Load("").System.Evaluate(source);
        Assert.Null(result.Error);
        Assert.Equal(expected, ScriptLog.Format(result.Value));
    }

    [Fact]
    public void AndOr_StopEarly()
    {
        (ScriptSystem system, _) = Load("(global short calls 0) (script static boolean yes (set calls (+ calls 1)) true)");
        system.Evaluate("(or (yes) (yes))");
        system.Evaluate("(and (yes) false (yes))");
        Assert.Equal(2, system.GetGlobal(0).AsInteger);
    }

    [Fact]
    public void Globals_ConvertToTheirType()
    {
        (ScriptSystem system, _) = Load("(global short s 0) (global real r 0) (global long from_seconds (seconds 2))");
        Assert.Equal("120", ScriptLog.Format(system.GetGlobal(2)));
        Assert.Equal("-2", ScriptLog.Format(system.Evaluate("(set s -2.9)").Value));
        Assert.Equal("32767", ScriptLog.Format(system.Evaluate("(set s (* 1000 1000))").Value));
        Assert.Equal(ScriptType.Real, system.Evaluate("(set r 3)").Value.Type);
    }

    [Fact]
    public void StaticScripts_CallEachOtherInAnyOrder()
    {
        (ScriptSystem system, _) = Load("""
            (script static long twice_next (* 2 (next)))
            (script static short next (+ n 1))
            (global short n 4)
            """);
        Assert.Equal("10", ScriptLog.Format(system.Evaluate("(twice_next)").Value));
    }

    // ---- Script kinds and time ----

    [Fact]
    public void Startup_RunsOnce() =>
        Assert.Equal(["0: hello"], Run("(script startup a (print \"hello\"))", 100));

    [Fact]
    public void Dormant_StartsTheTickAfterItIsWoken_WhateverTheOrder() =>
        Assert.Equal(["6: early", "6: late"], Run("""
            (script dormant early (print "early"))
            (script startup main (sleep 5) (wake early) (wake late) (wake late))
            (script dormant late (print "late"))
            """, 100));

    [Fact]
    public void Dormant_RunsOnlyOnce() =>
        Assert.Equal(["1: ran"], Run("""
            (script dormant once (print "ran"))
            (script continuous main (wake once) (sleep 3))
            """, 100));

    [Fact]
    public void Continuous_RunsAgainOnTheNextTick() =>
        Assert.Equal(["0: x", "1: x", "2: x"], Run("(script continuous a (print \"x\"))", 3));

    [Fact]
    public void Continuous_WithSleepAsLastStep_KeepsItsRhythm() =>
        Assert.Equal(["0: x", "11: x", "22: x"], Run("(script continuous a (print \"x\") (sleep 10))", 30));

    [Fact]
    public void Sleep_InsideAStaticScript_PausesTheCaller() =>
        Assert.Equal(["0: a", "30: b"], Run("""
            (script static void pause (sleep 30))
            (script startup main (print "a") (pause) (sleep 0) (print "b"))
            """, 100));

    [Fact]
    public void Sleep_CanStopAndWakeAnotherScript() =>
        Assert.Equal(["0: x", "1: x", "2: x", "11: x"], Run("""
            (script continuous beat (print "x"))
            (script startup main (sleep 2) (sleep_forever beat) (sleep 8) (wake beat) (sleep 1) (sleep -1 beat))
            """, 100));

    [Fact]
    public void SleepUntil_TestsEverySecondByDefault() =>
        Assert.Equal([$"{EngineInfo.TicksPerSecond}: done"], Run("""
            (global boolean ready false)
            (script startup main (sleep_until ready) (print "done"))
            (script startup other (sleep 5) (set ready true))
            """, 200));

    [Fact]
    public void SleepUntil_UsesIntervalAndTimeout() =>
        Assert.Equal(["6: True", "31: False"], Run("""
            (global boolean ready false)
            (script startup main
              (inspect (sleep_until ready 3))
              (inspect (sleep_until (not ready) 10 25)))
            (script startup other (sleep 5) (set ready true))
            """, 200));

    [Fact]
    public void BeginRandom_RunsEveryBranchOnce_InAnOrderSetByTheSeed()
    {
        const string Source = """
            (script startup a (begin_random (print "1") (print "2") (print "3") (print "4") (print "5")))
            """;
        var orders = new HashSet<string>();
        for (ulong seed = 0; seed < 20; seed++)
        {
            (ScriptSystem system, ScriptLog log) = Load(Source, seed);
            system.Update();
            Assert.Equal(["0: 1", "0: 2", "0: 3", "0: 4", "0: 5"], log.Lines.Order());
            orders.Add(string.Concat(log.Lines));
        }

        Assert.True(orders.Count > 10);
    }

    [Fact]
    public void RandomRange_StaysInRange()
    {
        (ScriptSystem system, _) = Load("");
        var seen = new HashSet<int>();
        for (int i = 0; i < 500; i++)
        {
            seen.Add(system.Evaluate("(random_range -2 3)").Value.AsInteger);
            Assert.InRange(system.Evaluate("(real_random_range 1 2)").Value.AsReal, 1f, 2f);
        }

        Assert.Equal([-2, -1, 0, 1, 2], seen.Order());
    }

    // ---- Mistakes ----

    [Theory]
    [InlineData("(script startup a (print \"x\")", 1, "never closed")]
    [InlineData("\n)", 2, "no matching")]
    [InlineData("(script startup a (print \"x))", 1, "string is never closed")]
    [InlineData("(script startup a\n (jump))", 2, "no function or static script called 'jump'")]
    [InlineData("(script startup a (print 5))", 1, "Expected a string, but this is a long")]
    [InlineData("(script startup a (if 1 2 3))", 1, "Expected a boolean")]
    [InlineData("(script startup a (inspect (sleep 1)))", 1, "has no value")]
    [InlineData("(script startup a (set missing 1))", 1, "no global called 'missing'")]
    [InlineData("(script startup a (random_range 1))", 1, "Usage: (random_range <long> <long>)")]
    [InlineData("(script startup a (if))", 1, "Usage: (if")]
    [InlineData("(script startup a (b)) (script dormant b (sleep 1))", 1, "Use (wake b)")]
    [InlineData("(script startup a (wake b)) (script static void b (sleep 1))", 1, "static script")]
    [InlineData("(script sideways a (sleep 1))", 1, "script kind must be")]
    [InlineData("(script static short a (print \"x\"))", 1, "Expected a short")]
    [InlineData("(global short a 70000)", 1, "does not fit in a short")]
    [InlineData("(global void a 1)", 1, "cannot be void")]
    [InlineData("(global short a b) (global short b 1)", 1, "no global called 'b'")]
    [InlineData("(global short if 1)", 1, "already in use")]
    [InlineData("(global short a 1) (script startup a (sleep 1))", 1, "already in use")]
    [InlineData("(global long a 99999999999)", 1, "not a valid number")]
    [InlineData("(print \"x\")", 1, "can appear here")]
    [InlineData("(script startup a (()))", 1, "Expected a name")]
    public void Mistake_IsReportedWithItsLine(string source, int line, string message)
    {
        ScriptCompileResult result = ScriptCompiler.Compile(source, Verbs);
        Assert.Null(result.Program);
        Assert.Equal(line, result.Errors[0].Line);
        Assert.Contains(message, result.Errors[0].Message);
    }

    [Fact]
    public void Mistakes_AreAllReportedAtOnce()
    {
        ScriptCompileResult result = ScriptCompiler.Compile("""
            (script startup a (jump))
            (global short b "text")
            (script startup c (duck))
            """, Verbs);
        Assert.Equal([1, 2, 3], result.Errors.Select(error => error.Line));
    }

    [Fact]
    public void Compiler_SurvivesGarbage()
    {
        string[] pieces = ["(", ")", "script", "global", "startup", "static", "short", "x", "1", "-2.5", "\"s\"", "if",
            "cond", "sleep_until", "begin_random", "set", "+", "not", "wake", "true", "\n", ";", ";*", "*;", "\"", "\\", "."];
        var random = new Random(1);
        for (int i = 0; i < 20_000; i++)
        {
            string source = string.Join(' ', Enumerable.Range(0, random.Next(1, 25)).Select(_ => pieces[random.Next(pieces.Length)]));
            ScriptCompileResult result = ScriptCompiler.Compile(source, Verbs);
            Assert.True(result.Program is not null || result.Errors.Length > 0, source);
        }
    }

    [Theory]
    [InlineData("(script static void loop (loop))", "(loop)", "too much in one tick")]
    [InlineData("(script static long deep (+ 1 (deep)))", "(deep)", "nested too deeply")]
    [InlineData("", "(inspect (/ 1 0))", "divide by zero")]
    public void BadScript_IsStopped_AndOthersKeepRunning(string declarations, string call, string message)
    {
        List<string> lines = Run($"{declarations}\n(script continuous bad\n {call})\n(script startup good (sleep 5) (print \"fine\"))", 10);
        Assert.Equal(2, lines.Count);
        Assert.StartsWith("0: ERROR bad ", lines[0]);
        Assert.Contains(message, lines[0]);
        Assert.Equal("5: fine", lines[1]);
    }

    [Fact]
    public void ParenthesesNestedToTheLimit_AreRejectedCleanly()
    {
        ScriptCompileResult result = ScriptCompiler.Compile(new string('(', 100_000), Verbs);
        Assert.Contains("nested more than", result.Errors[0].Message);
    }

    [Fact]
    public void Limits_AreEnforced()
    {
        static string Scripts(int count) => string.Concat(Enumerable.Range(0, count).Select(i => $"(script startup s{i} (sleep 1))\n"));
        static string Globals(int count) => string.Concat(Enumerable.Range(0, count).Select(i => $"(global long g{i} {i})\n"));

        (ScriptSystem system, _) = Load(Scripts(ScriptLimits.RunningScripts) + Globals(ScriptLimits.Globals));
        RunTicks(system, 5);
        Assert.Equal(ScriptLimits.Globals - 1, system.GetGlobal(ScriptLimits.Globals - 1).AsInteger);
        Assert.Equal(ScriptStatus.Finished, system.GetStatus(ScriptLimits.RunningScripts - 1, out _));

        Assert.Null(ScriptCompiler.Compile(Scripts(ScriptLimits.RunningScripts + 1), Verbs).Program);
        Assert.Null(ScriptCompiler.Compile(Globals(ScriptLimits.Globals + 1), Verbs).Program);
    }

    // ---- The console ----

    [Fact]
    public void Console_WakesScriptsOnTheNextTickToRun()
    {
        (ScriptSystem system, ScriptLog log) = Load("(script dormant a (print \"awake\"))");
        RunTicks(system, 10);
        Assert.Null(system.Evaluate("(wake a)").Error);
        RunTicks(system, 10);
        Assert.Equal(["10: awake"], log.Lines);
    }

    [Theory]
    [InlineData("(sleep 5)", "Only scripts can sleep")]
    [InlineData("(sleep_until false)", "Only scripts can sleep")]
    [InlineData("(pause)", "Only scripts can sleep")]
    [InlineData("(set text \"not in the file\")", "only hold text that appears")]
    [InlineData("(script startup b (sleep 1))", "top level")]
    [InlineData("1 2", "one expression")]
    [InlineData("", "one expression")]
    public void Console_RefusesWhatItCannotDo_AndLeavesNoTrace(string source, string message)
    {
        (ScriptSystem system, _) = Load("(global string text \"in the file\") (script static void pause (sleep 5))");
        ulong before = system.Checksum();
        Assert.Contains(message, system.Evaluate(source).Error);
        Assert.Equal(before, system.Checksum());
    }

    [Fact]
    public void Reference_CoversEveryFormAndVerb()
    {
        HashSet<string> names = [.. ScriptLanguage.Reference(Verbs).Select(entry => entry.Name)];
        Assert.Equal(ScriptLanguage.Forms.Length + Verbs.All.Length, names.Count);

        // Every listed word must be known to the compiler: at worst a usage error, never "not implemented".
        foreach (string name in names)
        {
            Assert.DoesNotContain("no function", Load("").System.Evaluate($"({name})").Error ?? "");
        }
    }

    // ---- Saving, restoring and determinism ----

    /// <summary>Exercises every construct that can be interrupted by a sleep.</summary>
    private const string Busy = """
        (global long total 0)
        (global boolean flag false)
        (script static long slow_add (sleep 3) (set total (+ total 1)) total)
        (script static boolean slow_flip (sleep 2) (set flag (not flag)) flag)
        (script continuous adder
          (inspect (+ 100 (slow_add) (* 2 (slow_add))))
          (sleep (random_range 1 6)))
        (script continuous chooser
          (begin_random (begin (sleep 2) (print "a")) (begin (sleep 3) (print "b")) (print "c"))
          (cond ((slow_flip) (print "flip")) (true (sleep 1) (print "flop"))))
        (script continuous waiter
          (inspect (sleep_until (and (slow_flip) (> (slow_add) 20)) (random_range 1 9) 40)))
        (script dormant late (print "late") (sleep_forever) (print "revived"))
        (script startup main
          (sleep 50) (wake late) (sleep 50) (wake late)
          (if (or (= total 0) (slow_flip)) (print "yes") (print "no")))
        """;

    [Fact]
    public void Restore_AtAnyTick_ContinuesExactly()
    {
        const int Ticks = 200;
        (ScriptSystem whole, ScriptLog wholeLog) = Load(Busy, 42);
        var saves = new byte[Ticks][];
        var checksums = new ulong[Ticks + 1];
        for (int i = 0; i < Ticks; i++)
        {
            checksums[i] = whole.Checksum();
            saves[i] = new byte[whole.SnapshotSize];
            whole.Serialize(saves[i]);
            whole.Update();
        }

        checksums[Ticks] = whole.Checksum();
        Assert.Contains(wholeLog.Lines, line => line.EndsWith("revived"));
        Assert.DoesNotContain(wholeLog.Lines, line => line.Contains("ERROR"));

        for (int start = 0; start < Ticks; start++)
        {
            // A new system with a different seed: everything must come from the save.
            (ScriptSystem restored, ScriptLog log) = Load(Busy, 7);
            RunTicks(restored, 13);
            log.Lines.Clear();
            Assert.True(restored.TryDeserialize(saves[start]));
            for (int tick = start; tick < Ticks; tick++)
            {
                Assert.Equal(checksums[tick], restored.Checksum());
                restored.Update();
            }

            Assert.Equal(checksums[Ticks], restored.Checksum());
            Assert.Equal(wholeLog.Lines.Where(line => int.Parse(line.Split(':')[0]) >= start), log.Lines);
        }
    }

    [Fact]
    public void Reset_IsTheSameAsStartingFresh()
    {
        (ScriptSystem system, _) = Load(Busy, 5);
        ulong fresh = system.Checksum();
        RunTicks(system, 77);
        Assert.NotEqual(fresh, system.Checksum());
        system.Reset(5);
        Assert.Equal(fresh, system.Checksum());
    }

    [Fact]
    public void Restore_RejectsBadData_AndChangesNothing()
    {
        (ScriptSystem system, _) = Load(Busy);
        RunTicks(system, 20);
        ulong before = system.Checksum();
        var save = new byte[system.SnapshotSize];
        system.Serialize(save);

        Assert.False(system.TryDeserialize(save.AsSpan(1)));
        Assert.False(system.TryDeserialize([]));
        save[5000] ^= 1;
        Assert.False(system.TryDeserialize(save));

        (ScriptSystem other, _) = Load(Busy + "\n(global short extra 0)");
        other.Serialize(save);
        Assert.False(system.TryDeserialize(save));
        Assert.Equal(before, system.Checksum());
    }

    [Fact]
    public void Update_DoesNotAllocate()
    {
        var program = Compile(Busy);
        var system = new ScriptSystem(program, Verbs, new SilentOutput(), 3);
        var save = new byte[system.SnapshotSize];
        Work(50);

        long before = GC.GetAllocatedBytesForCurrentThread();
        Work(2000);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);

        void Work(int ticks)
        {
            RunTicks(system, ticks);
            system.Serialize(save);
            system.TryDeserialize(save);
            system.Checksum();
        }
    }

    private sealed class SilentOutput : IScriptOutput
    {
        public void Print(string text)
        {
        }

        public void Inspect(ScriptValue value, string? text)
        {
        }

        public void Error(string script, int line, string message) => Assert.Fail(message);
    }

    // ---- Shipped scripts ----

    [Fact]
    public void DemoMission_Completes()
    {
        string folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "global.json")))
        {
            folder = Path.GetDirectoryName(folder) ?? throw new InvalidOperationException("Repository root not found.");
        }

        List<string> lines = Run(File.ReadAllText(Path.Combine(folder, "data", "scripts", "demo.rsc")), 60 * EngineInfo.TicksPerSecond);
        Assert.EndsWith("Mission complete.", lines[^1]);
    }
}

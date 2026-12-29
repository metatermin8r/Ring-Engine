using Engine.Core.Scripting;
using Engine.Core.Simulation;

namespace Tests;

public class ScriptWordsTests
{
    private static List<(string, ScriptWordKind)> Read(string source)
    {
        string[] lines = source.Split('\n');
        return [.. ScriptWords.Split(source).SelectMany(
            (words, line) => words.Select(word => (lines[line].Substring(word.Start, word.Length), word.Kind)))];
    }

    [Fact]
    public void AScript_IsSplitIntoWords()
    {
        Assert.Equal(
            [
                ("(", ScriptWordKind.Bracket), ("script", ScriptWordKind.Form), ("static", ScriptWordKind.Type), ("yard/gate", ScriptWordKind.Word),
                ("-2.5", ScriptWordKind.Number), ("\"a ; (b\"", ScriptWordKind.Text), (")", ScriptWordKind.Bracket), ("; (if", ScriptWordKind.Comment),
                ("none", ScriptWordKind.Number),
            ],
            Read("(script static yard/gate\t-2.5 \"a ; (b\"); (if\n none"));
    }

    [Fact]
    public void BlockComments_CanGoOnForLines()
    {
        Assert.Equal(
            [("a", ScriptWordKind.Word), (";* one", ScriptWordKind.Comment), ("two *;", ScriptWordKind.Comment), ("b", ScriptWordKind.Word)],
            Read("a ;* one\ntwo *; b"));
    }

    [Theory]
    [InlineData("\"never closed")]
    [InlineData("\"ends in \\")]
    [InlineData(";*")]
    [InlineData("(((")]
    [InlineData("")]
    public void BrokenText_IsStillShown(string source) =>
        Assert.Equal(source, string.Concat(Read(source).Select(word => word.Item1)));

    [Fact]
    public void WhatASleepWaitsFor_IsFound()
    {
        const string Source = "(sleep_until first)\n(begin\n (sleep_until (and ; why\n   (not a)\n   (b \"c d\")) 15))\n(sleep_until (never";
        Assert.Equal("first", ScriptWords.FindCondition(Source, 1));
        Assert.Equal("(and (not a) (b \"c d\"))", ScriptWords.FindCondition(Source, 2));
        Assert.Null(ScriptWords.FindCondition(Source, 6));
        Assert.Null(ScriptWords.FindCondition(Source, 99));
    }

    [Fact]
    public void TheLineAScriptIsAt_IsKnown()
    {
        ScriptCompileResult result = ScriptCompiler.Compile("""
            (global boolean go false)
            (script static void rest
              (print "resting")
              (sleep 50))
            (script startup main
              (sleep 10)
              (if true
                (sleep_until go 7))
              (rest)
              (print "done"))
            (script continuous tail
              (print "x")
              (sleep 100))
            (script dormant never (sleep 1))
            """, ScriptVerbs.Engine);
        Assert.Empty(result.Errors);
        var world = new World(Level.FromScript(result.Program!), new ScriptLog());
        ScriptSystem scripts = world.Scripts;
        Assert.Equal(0, scripts.FindLine(0, out _));
        Assert.Equal(0, scripts.FindLine(2, out _));

        world.Update();
        Assert.Equal(6, scripts.FindLine(0, out int interval));
        Assert.Equal(0, interval);

        // Asleep on its very last line.
        Assert.Equal(13, scripts.FindLine(1, out _));

        RunTo(world, 15);
        Assert.Equal(8, scripts.FindLine(0, out interval));
        Assert.Equal(7, interval);

        // Inside a static script that it called, it is the call that is waiting to go on.
        Assert.Null(world.Evaluate("(set go true)").Error);
        RunTo(world, 30);
        Assert.Equal(9, scripts.FindLine(0, out interval));
        Assert.Equal(0, interval);

        RunTo(world, 90);
        Assert.Equal(0, scripts.FindLine(0, out _));
    }

    private static void RunTo(World world, int tick)
    {
        while (world.Tick < tick)
        {
            world.Update();
        }
    }
}

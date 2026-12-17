using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Engine.Core;
using Engine.Core.Importing;
using Engine.Core.Objects;
using Engine.Core.Rendering;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;
using Xunit.Abstractions;

namespace Tests;

public sealed class WorldTests(ITestOutputHelper report) : IDisposable
{
    /// <summary>Keeps changing: objects come, go and move at random, and scripts sleep partway through things.</summary>
    private const string BusyScript = """
        (global real height 0)
        (global long made 0)
        (script continuous mover
          (set height (+ height (real_random_range -0.5 0.5)))
          (object_set_position a height (* height 2) (/ height 3))
          (if (object_exists b) (object_set_position b 1 height 1)))
        (script continuous churn
          (begin_random
            (begin (object_destroy b) (sleep (random_range 1 9)))
            (begin (object_create_anew c) (sleep (random_range 1 9)))
            (begin (object_create b) (set made (+ made 1)) (sleep 3))
            (begin (object_destroy a) (sleep 2) (object_create a))))
        (script dormant extra (object_destroy c) (sleep 20) (object_create c) (print "extra"))
        (script startup main (sleep_until (> made 5) 7) (wake extra))
        """;

    private static readonly ReplayCommand[] Commands =
    [
        new(10, "(object_destroy c)"),
        new(250, "(set height 100)"),
        new(250, "(wake extra)"),
        new(777, "(begin (object_create c) (object_set_position c 1 2 3))"),
    ];

    private readonly string _folder = Directory.CreateTempSubdirectory("ring-world-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private TagSlot WriteLevel(string script = "", string crates = """["a", "b", "c", ""]""", int scenery = 3)
    {
        string[] names = System.Text.Json.JsonSerializer.Deserialize<string[]>(crates)!;
        string Json(string text) => System.Text.Json.JsonSerializer.Serialize(text);
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "rock.scenery"), """{ "tag": "scenery", "version": 1 }""");
        File.WriteAllText(Path.Combine(_folder, "box.crate"), """{ "tag": "crate", "version": 1, "mass": 20 }""");
        File.WriteAllText(Path.Combine(_folder, "level.scenario"), $$"""
            {
              "tag": "scenario", "version": 1,
              "scenery_palette": [{ "scenery": "rock.scenery" }],
              "scenery": [{{string.Join(",", Enumerable.Range(0, scenery).Select(i => $$"""{ "palette": 0, "position": [{{i}}, 0, 0] }"""))}}],
              "crate_palette": [{ "crate": "box.crate" }, { "crate": null }],
              "crates": [
                { "palette": -1 }, { "palette": 1 },
                {{string.Join(",", names.Select((name, i) => $$"""{ "name": {{Json(name)}}, "palette": 0, "position": [0, {{i}}, 5], "rotation": [90, 0, 0] }"""))}}
              ],
              "script": {{Json(script)}}
            }
            """);
        return new TagLibrary(_folder, TagTypes.Engine).Load("level.scenario")!;
    }

    private Level MakeLevel(string script = "")
    {
        Level level = Level.Load(WriteLevel(script));
        Assert.Empty(level.ScriptErrors);
        return level;
    }

    private static World Start(Level level, ulong seed = 0) => new(level, new TextScriptOutput(TextWriter.Null), seed);

    private static void RunTo(World world, int tick)
    {
        while (world.Tick < tick)
        {
            world.Update();
        }
    }

    private static List<DatumHandle> AllObjects(World world)
    {
        var handles = new List<DatumHandle>();
        foreach (DatumHandle handle in world.Objects)
        {
            handles.Add(handle);
        }

        return handles;
    }

    // ---- The Phase 4 exit goals ----

    [Fact]
    public void Replay_IsIdentical_AcrossAHundredRuns()
    {
        Level level = MakeLevel(BusyScript);
        ulong[] expected = Replay.Run(level, 1, 1000, Commands, new TextScriptOutput(TextWriter.Null));
        Assert.Equal(expected.Length, expected.Distinct().Count());
        for (int i = 0; i < 100; i++)
        {
            Assert.Equal(expected, Replay.Run(level, 1, 1000, Commands, new TextScriptOutput(TextWriter.Null)));
        }

        Assert.NotEqual(expected[^1], Replay.Run(level, 2, 1000, Commands, new TextScriptOutput(TextWriter.Null))[^1]);

        // Without the command that changes a global, it must end differently.
        ReplayCommand[] fewer = [.. Commands.Where(command => command.Text != "(set height 100)")];
        Assert.NotEqual(expected[^1], Replay.Run(level, 1, 1000, fewer, new TextScriptOutput(TextWriter.Null))[^1]);
    }

    [Fact]
    public void Snapshot_ContinuesExactly()
    {
        Level level = MakeLevel(BusyScript);
        World whole = Start(level, 3);
        RunTo(whole, 500);
        var snapshot = new byte[whole.State.SizeInBytes];
        whole.Save(snapshot);
        RunTo(whole, 1000);

        // Into a new world, with a different seed and past.
        World other = Start(level, 99);
        RunTo(other, 123);
        Assert.True(other.TryRestore(snapshot));
        Assert.Equal(500, other.Tick);
        RunTo(other, 1000);
        Assert.Equal(whole.Checksum(), other.Checksum());

        // And back in the same world, as a rewind would.
        Assert.True(whole.TryRestore(snapshot));
        RunTo(whole, 1000);
        Assert.Equal(other.Checksum(), whole.Checksum());
    }

    [Fact]
    public void Reset_IsExact_AndTakesLessThanAFrame()
    {
        WriteLevel(BusyScript, scenery: GameState.MaxObjects - 4);
        World world = Start(Level.Load(new TagLibrary(_folder, TagTypes.Engine).Load("level.scenario")!), 5);
        Assert.Equal(GameState.MaxObjects, world.Objects.Count);
        ulong fresh = world.Checksum();

        // The best of several, because a busy computer can make any one of them slow.
        double best = double.MaxValue;
        for (int i = 0; i < 20; i++)
        {
            RunTo(world, 30);
            Assert.NotEqual(fresh, world.Checksum());
            long start = Stopwatch.GetTimestamp();
            world.Reset(5);
            best = Math.Min(best, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            Assert.Equal(fresh, world.Checksum());
        }

        report.WriteLine($"Resetting {world.Objects.Count} objects took {best:F2} ms.");
        Assert.True(best < 1000.0 / EngineInfo.TicksPerSecond, $"{best} ms");
    }

    /// <summary>
    /// Compares against checksums recorded earlier, to notice changes in behavior
    /// that nobody meant to make. If you did mean to, set RING_REBASELINE=1, run the
    /// tests in Release, and commit the new file with your change (Law 3).
    /// </summary>
    [Fact]
    public void Replay_MatchesTheRecordedBaseline()
    {
        string file = Path.Combine(Repository.Root, "src", "Tests", "Replays", "busy.txt");
        string[] actual = [.. Replay.Run(MakeLevel(BusyScript), 1, 1000, Commands, new TextScriptOutput(TextWriter.Null))
            .Select((checksum, i) => $"{i * 100} {checksum:x16}")];
        if (Environment.GetEnvironmentVariable("RING_REBASELINE") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, string.Join('\n', actual) + "\n");
        }

        string[] expected = File.ReadAllLines(file);
#if DEBUG
        // Law 3 only promises a match within the same build, so a debug build just mentions it.
        report.WriteLine(expected.SequenceEqual(actual) ? "Debug matches the Release baseline." : "Debug differs from the Release baseline.");
#else
        Assert.Equal(expected, actual);
#endif
    }

    [Fact]
    public void Update_DoesNotAllocate()
    {
        World world = Start(MakeLevel(BusyScript), 3);
        var snapshot = new byte[world.State.SizeInBytes];
        Work(200);
        long before = GC.GetAllocatedBytesForCurrentThread();
        Work(2000);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);

        void Work(int ticks)
        {
            RunTo(world, world.Tick + ticks);
            world.Save(snapshot);
            world.TryRestore(snapshot);
            world.Checksum();
        }
    }

    // ---- Objects and handles ----

    [Fact]
    public void Level_CreatesWhatItPlaces()
    {
        World world = Start(MakeLevel());
        Assert.Equal(7, world.Objects.Count);
        List<ObjectData> objects = [.. AllObjects(world).Select(world.Objects.Get)];
        Assert.Equal(3, objects.Count(data => data.Type == ObjectType.Scenery));
        ObjectData b = objects.Single(data => world.Level.Placements[data.Placement].Name == "b");
        Assert.Equal(new Vector3(0, 1, 5), b.Position);

        // A yaw of 90 degrees turns forward (-Z) to the left (-X).
        Assert.True(Vector3.Distance(-Vector3.UnitX, Vector3.Transform(-Vector3.UnitZ, b.Rotation)) < 0.0001f);
        Assert.Equal(20, ((CrateTag)world.Objects.GetDefinition(AllObjects(world)[^1])).Mass);
    }

    [Fact]
    public void StaleHandle_IsNeverMistakenForTheObjectThatReplacedIt()
    {
        World world = Start(MakeLevel());
        DatumHandle old = AllObjects(world)[3];
        Assert.True(world.Objects.Destroy(old));
        Assert.False(world.Objects.Destroy(old));
        DatumHandle replacement = world.Objects.Create(0, Vector3.One, Quaternion.Identity);
        Assert.Equal(old.Index, replacement.Index);
        Assert.False(world.Objects.Exists(old));
        Assert.True(world.Objects.Exists(replacement));
        Assert.False(world.Objects.Exists(DatumHandle.None));
        Assert.False(world.Objects.Exists(new DatumHandle(ushort.MaxValue, 1)));

#if DEBUG
        Assert.Throws<InvalidOperationException>(() => world.Objects.Get(old));
#else
        ulong before = world.Checksum();
        Assert.Equal(ObjectType.None, world.Objects.Get(old).Type);
        world.Objects.SetTransform(old, Vector3.One, Quaternion.Identity);
        Assert.Equal(before, world.Checksum());
#endif
    }

    [Fact]
    public void FullPool_RefusesMore_AndNothingElseBreaks()
    {
        var log = new StringWriter();
        var world = new World(MakeLevel("(global long beats 0) (script continuous beat (set beats (+ beats 1)))"), new TextScriptOutput(log));
        while (!world.Objects.Create(0, Vector3.Zero, Quaternion.Identity).IsNone)
        {
        }

        Assert.Equal(GameState.MaxObjects, world.Objects.Count);
        Assert.Contains("no room", log.ToString());
        world.Evaluate("(object_create_anew a)");
        RunTo(world, 10);
        Assert.Equal(10, world.Scripts.GetGlobal(0).AsInteger);
        Assert.Equal(GameState.MaxObjects, world.Objects.Count);
    }

    [Fact]
    public void Pool_ReusesSlots_WithoutEverUsingSaltZero()
    {
        var pool = new DatumPool<int>(1);
        DatumHandle last = DatumHandle.None;
        for (int i = 0; i < 70_000; i++)
        {
            DatumHandle handle = pool.Allocate(i);
            Assert.False(handle.IsNone);
            Assert.False(pool.Contains(last));
            Assert.True(pool.Allocate(0).IsNone);
            pool.Free(handle);
            last = handle;
        }
    }

    private readonly record struct Gappy(byte Small, int Large);

    [Fact]
    public void State_RefusesTypesWithGaps() =>
        Assert.Contains("gaps", Assert.Throws<ArgumentException>(() => new StateArray<Gappy>(1)).Message);

    // ---- Scripts and objects ----

    [Fact]
    public void Scripts_ControlNamedObjects()
    {
        World world = Start(MakeLevel());
        Assert.Equal(7, Value("(object_count)"));
        Run("(object_destroy a)");
        Assert.Equal(0, Value("(object_exists a)"));
        Run("(object_destroy a)");
        Run("(object_set_position a 1 1 1)");
        Run("(object_create a)");
        Run("(object_create a)");
        Assert.Equal(7, Value("(object_count)"));
        Run("(object_set_position a 1 2 3.5)");
        Assert.Contains(AllObjects(world), handle => world.Objects.Get(handle).Position == new Vector3(1, 2, 3.5f));
        Run("(object_create_anew a)");
        Assert.DoesNotContain(AllObjects(world), handle => world.Objects.Get(handle).Position == new Vector3(1, 2, 3.5f));

        Assert.Contains("no object called 'nobody'", world.Evaluate("(object_destroy nobody)").Error);
        Assert.Contains("without quotes", world.Evaluate("(object_destroy \"a\")").Error);

        void Run(string source) => Assert.Null(world.Evaluate(source).Error);

        int Value(string source)
        {
            ScriptEvaluation result = world.Evaluate(source);
            Assert.Null(result.Error);
            return result.Value.AsInteger;
        }
    }

    [Fact]
    public void BrokenScript_IsReported_AndTheLevelStillRuns()
    {
        TagSlot slot = WriteLevel("(script startup a (object_destroy gone))");
        Level level = Level.Load(slot);
        Assert.Contains("no object called 'gone'", Assert.Single(level.ScriptErrors).Message);
        TagIssue issue = Assert.Single(TagValidator.Validate(slot));
        Assert.Equal("script", issue.Field);
        World world = Start(level);
        RunTo(world, 10);
        Assert.Equal(7, world.Objects.Count);
    }

    [Fact]
    public void BadObjectNames_AreReported()
    {
        TagSlot slot = WriteLevel(crates: """["a", "a", "Big Crate", "true", "fine_2"]""");
        Assert.Equal(["crates[3].name", "crates[4].name", "crates[5].name"],
            TagValidator.Validate(slot).Select(issue => issue.Field));
    }

    [Fact]
    public void ImportScript_ChecksBeforeItWrites()
    {
        WriteLevel();
        var library = new TagLibrary(_folder, TagTypes.Engine);
        string file = Path.Combine(_folder, "..", Path.GetFileName(_folder) + ".rsc");
        try
        {
            File.WriteAllText(file, "(script startup a\r\n (object_destroy a)\r\n (jump))");
            string before = File.ReadAllText(Path.Combine(_folder, "level.scenario"));
            Assert.Contains("line 3", Assert.Throws<ImportException>(
                () => Importer.ImportScript(library, file, "level", "level.rsc")).Message);
            Assert.Equal(before, File.ReadAllText(Path.Combine(_folder, "level.scenario")));

            File.WriteAllText(file, "(script startup a\r\n (object_destroy a))");
            Importer.ImportScript(library, file, "level", "level.rsc");
            var level = (ScenarioTag)new TagLibrary(_folder, TagTypes.Engine).Load("level.scenario")!.Tag;
            Assert.Equal("(script startup a\n (object_destroy a))", level.Script);
            Assert.Throws<ImportException>(() => Importer.ImportScript(library, file, "missing", "level.rsc"));
        }
        finally
        {
            File.Delete(file);
        }
    }

    // ---- Levels and saves ----

    [Fact]
    public void Saves_OnlyLoadIntoTheSameLevel()
    {
        WriteLevel(BusyScript);
        var workspace = new TagWorkspace(new TagLibrary(_folder, TagTypes.Engine));
        TagSlot scenario = workspace.Library.Load("level.scenario")!;
        World world = Start(Level.Load(scenario));
        RunTo(world, 50);
        var snapshot = new byte[world.State.SizeInBytes];
        world.Save(snapshot);

        // Heavier crates could play out differently, so the old save must be refused.
        TagDocument box = workspace.Open("box.crate", out _)!;
        box.Edit((Tag)TagEdits.Set(box.Slot.Definition.Struct, box.Slot.Tag, "mass", 21f));
        world.Reset(Level.Load(scenario), 0);
        ulong before = world.Checksum();
        Assert.False(world.TryRestore(snapshot));
        Assert.Equal(before, world.Checksum());

        box.Undo();
        world.Reset(Level.Load(scenario), 0);
        snapshot[9999] ^= 1;
        Assert.False(world.TryRestore(snapshot));
        snapshot[9999] ^= 1;
        Assert.True(world.TryRestore(snapshot));
        Assert.Equal(50, world.Tick);
    }

    [Fact]
    public void Fingerprint_IgnoresArt()
    {
        string tags = Path.Combine(Repository.Root, "tags");
        var workspace = new TagWorkspace(new TagLibrary(tags, TagTypes.Engine));
        TagSlot scenario = workspace.Library.Load("levels/demo.scenario")!;
        ulong before = Level.Load(scenario).Fingerprint;
        TagDocument bitmap = workspace.Open("objects/crate/crate_planks.bitmap", out _)!;
        bitmap.Edit((Tag)TagEdits.Set(bitmap.Slot.Definition.Struct, bitmap.Slot.Tag, "filter", BitmapFilter.Pixelated));
        Assert.Equal(before, Level.Load(scenario).Fingerprint);
    }

    // ---- Real time ----

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    [InlineData(1000)]
    public void FrameRate_DoesNotAffectTheResult(int framesPerSecond)
    {
        Level level = MakeLevel(BusyScript);
        var clock = new WorldClock(Start(level, 8));
        while (clock.World.Tick < 120)
        {
            clock.Advance(1f / framesPerSecond);
            Assert.InRange(clock.Blend, 0, 1);
        }

        World plain = Start(level, 8);
        RunTo(plain, clock.World.Tick);
        Assert.Equal(plain.Checksum(), clock.World.Checksum());
    }

    [Fact]
    public void Motion_IsBlendedBetweenTicks_ButNewObjectsDoNotSlide()
    {
        const float Tick = 1f / EngineInfo.TicksPerSecond;
        var clock = new WorldClock(Start(MakeLevel("""
            (global real x 0)
            (script continuous move (set x (+ x 10)) (object_set_position a x 0 0))
            (script startup replace (sleep 2) (object_create_anew b) (object_set_position b 500 0 0))
            """)));
        clock.Advance(Tick * 1.01f);
        clock.Advance(Tick * 1.25f);
        Assert.Equal(2, clock.World.Tick);
        Assert.Equal(12.6f, Find("a").X, 0.05f);
        clock.Advance(Tick);
        Assert.Equal(500, Find("b").X);
        clock.Jump();
        Assert.Equal(30, Find("a").X, 0.001f);

        clock.Advance(100);
        Assert.InRange(clock.World.Tick, 4, 20);

        Vector3 Find(string name) => clock.GetTransform(AllObjects(clock.World).Single(handle =>
            clock.World.Objects.Get(handle).Placement is int placement && placement >= 0
            && clock.World.Level.Placements[placement].Name == name)).Position;
    }
}

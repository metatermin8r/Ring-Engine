using System.Numerics;
using System.Text.Json;
using Engine.Core;
using Engine.Core.Audio;
using Engine.Core.Editor;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Tests;

/// <summary>
/// Checkpoints: saving when a script asks and it is safe, going back when the
/// player dies or a script says so, and the save and game verbs. The level is a
/// floor with a player on it and one crate.
/// </summary>
public sealed class SaveTests : IDisposable
{
    private const int Second = EngineInfo.TicksPerSecond;

    /// <summary>Hurts the player a little on every tick while the global says so.</summary>
    private const string Hurting = """
        (global boolean hurting true)
        (script continuous hurt
          (if hurting (object_damage (list_get (players) 0) 0.001)))
        """;

    private readonly string _folder = Directory.CreateTempSubdirectory("ring-saves-").FullName;
    private readonly ScriptLog _log = new();

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private TagSlot WriteLevel(string script = "", string encounters = "")
    {
        File.WriteAllText(Path.Combine(_folder, "floor.scenery"), """{ "tag": "scenery", "version": 1, "size": [60, 1, 60] }""");
        File.WriteAllText(Path.Combine(_folder, "box.crate"), """{ "tag": "crate", "version": 1 }""");
        File.WriteAllText(Path.Combine(_folder, "body.biped"), """{ "tag": "biped", "version": 1 }""");
        File.WriteAllText(Path.Combine(_folder, "mind.actor"), """{ "tag": "actor", "version": 1 }""");
        File.WriteAllText(Path.Combine(_folder, "guard.actor_variant"),
            """{ "tag": "actor_variant", "version": 1, "actor_definition": "mind.actor", "unit": "body.biped" }""");
        File.WriteAllText(Path.Combine(_folder, "level.scenario"), $$"""
            {
              "tag": "scenario", "version": 2,
              "player": "body.biped",
              "player_starts": [ { "position": [0, 0.96, 6], "rotation": [0, 0, 0] } ],
              "scenery_palette": [ { "scenery": "floor.scenery" } ],
              "scenery": [ { "palette": 0, "position": [0, -0.5, 0] } ],
              "crate_palette": [ { "crate": "box.crate" } ],
              "crates": [ { "name": "box", "palette": 0, "position": [3, 0.5, 5] } ],
              "actor_palette": [ { "actor": "guard.actor_variant" } ],
              "encounters": [ {{encounters}} ],
              "script": {{JsonSerializer.Serialize(script)}}
            }
            """);
        return new TagLibrary(_folder, TagTypes.Engine).Load("level.scenario")!;
    }

    private World Start(string script = "", string encounters = "", IScriptOutput? output = null)
    {
        Level level = Level.Load(WriteLevel(script, encounters));
        Assert.Empty(level.ScriptErrors);
        var world = new World(level, output ?? _log);

        // The player lands on the floor during the first few ticks.
        Run(world, 10);
        return world;
    }

    private static void Run(World world, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(PlayerInput.From(Vector2.Zero, 0, 0, PlayerButtons.None));
        }
    }

    private static ScriptValue Value(World world, string source)
    {
        ScriptEvaluation result = world.Evaluate(source);
        Assert.Null(result.Error);
        return result.Value;
    }

    private static bool IsTrue(World world, string source) => Value(world, source).AsBoolean;

    private int Count(string text) => _log.Lines.Count(line => line.Contains(text, StringComparison.Ordinal));

    private static Vector3 Where(World world, string name) => world.Objects.Get(Value(world, $"(list_get {name} 0)").AsHandle).Position;

    // ---- Saving and going back ----

    [Fact]
    public void GoingBack_RestoresTheLevel_AndTheScriptsPartwayThrough()
    {
        using World world = Start("""
            (global long beats 0)
            (script continuous beat (set beats (+ beats 1)))
            (script startup talk
              (sleep 60) (print "one")
              (sleep 60) (print "two"))
            """);
        Assert.False(world.Saves.HasCheckpoint);
        Value(world, "(game_save_totally_unsafe)");
        Assert.True(IsTrue(world, "(game_saving)"));
        Run(world, 1);
        Assert.True(world.Saves.HasCheckpoint);
        Assert.False(IsTrue(world, "(game_saving)"));
        Assert.Equal(1, Count("Checkpoint saved."));
        int savedAt = world.Tick;
        Assert.Equal(savedAt, world.Saves.CheckpointTick);
        int beats = Value(world, "beats").AsInteger;
        Vector3 box = Where(world, "box");
        Vector3 player = world.Objects.Get(world.Player.Biped).Position;

        // Things change: the crate is thrown, the player walks off, and the first line is spoken.
        Value(world, "(object_set_position box -9 6 -9)");
        for (int i = 0; i < 80; i++)
        {
            world.Update(PlayerInput.From(new Vector2(0, 1), 0, 0, PlayerButtons.None));
        }

        Assert.Equal(1, Count("one"));
        Assert.NotEqual(box, Where(world, "box"));
        Assert.True(Vector3.Distance(player, world.Objects.Get(world.Player.Biped).Position) > 1);

        // Going back happens at the end of the tick it is asked in.
        Value(world, "(game_revert)");
        Assert.Equal(savedAt + 80, world.Tick);
        Run(world, 1);
        Assert.Equal(savedAt, world.Tick);
        Assert.Equal(1, world.Saves.Reverts);
        Assert.Equal(10 + 1 + 80 + 1, world.Saves.Played);
        Assert.Equal(beats, Value(world, "beats").AsInteger);
        Assert.Equal(box, Where(world, "box"));
        Assert.Equal(player, world.Objects.Get(world.Player.Biped).Position);
        Assert.Equal(1, Count("Back to the last checkpoint."));

        // The script that was asleep wakes when it would have, and says its first line again.
        Assert.True(IsTrue(world, "(game_reverted)"));
        Run(world, 1);
        Assert.False(IsTrue(world, "(game_reverted)"));
        Run(world, 120);
        Assert.Equal(2, Count("one"));
        Assert.Equal(1, Count("two"));
        Assert.True(world.Saves.HasCheckpoint);
    }

    [Fact]
    public void GoingBackTwice_PlaysOutTheSame()
    {
        using World world = Start("(script continuous push (sleep 7) (object_push box (real_random_range -3 3) 4 (real_random_range -3 3)))");
        Value(world, "(game_save_totally_unsafe)");
        Run(world, 1);

        // Where the crate is on each tick, as random shoves throw it about.
        Vector3[] Play()
        {
            var places = new Vector3[200];
            for (int i = 0; i < places.Length; i++)
            {
                Run(world, 1);
                places[i] = Where(world, "box");
            }

            return places;
        }

        Vector3[] first = Play();
        Value(world, "(game_revert)");
        Run(world, 1);
        Assert.Equal(first, Play());
        Assert.True(first.Distinct().Count() > 20);
    }

    // ---- When it is safe ----

    [Fact]
    public void ASave_WaitsUntilThePlayerIsSafe_AndOneKindGivesUp()
    {
        using World world = Start(Hurting);
        Assert.False(IsTrue(world, "(game_safe_to_save)"));

        // The ordinary kind gives up after eight seconds of it never being safe.
        Value(world, "(game_save)");
        Run(world, 8 * Second - 2);
        Assert.True(IsTrue(world, "(game_saving)"));
        Run(world, 3);
        Assert.False(IsTrue(world, "(game_saving)"));
        Assert.False(world.Saves.HasCheckpoint);

        // The patient kind waits for as long as it takes, and saves three seconds after the last hurt.
        Value(world, "(game_save_no_timeout)");
        Run(world, 12 * Second);
        Assert.True(IsTrue(world, "(game_saving)"));
        Value(world, "(set hurting false)");
        Run(world, 3 * Second - 5);
        Assert.False(IsTrue(world, "(game_safe_to_save)"));
        Assert.False(world.Saves.HasCheckpoint);
        Run(world, 10);
        Assert.True(IsTrue(world, "(game_safe_to_save)"));
        Assert.True(world.Saves.HasCheckpoint);
        Assert.False(IsTrue(world, "(game_saving)"));

        // A save that is waiting can be called off, and asking again replaces the one that was waiting.
        Value(world, "(set hurting true)");
        Run(world, 2);
        int saved = world.Saves.CheckpointTick;
        Value(world, "(game_save_no_timeout)");
        Value(world, "(game_save_cancel)");
        Assert.False(IsTrue(world, "(game_saving)"));
        Value(world, "(game_save_no_timeout)");
        Run(world, 5);
        Value(world, "(game_save)");
        Run(world, 8 * Second + 1);
        Assert.False(IsTrue(world, "(game_saving)"));
        Assert.Equal(saved, world.Saves.CheckpointTick);

        // The third kind does not ask whether it is safe.
        Value(world, "(game_save_totally_unsafe)");
        Run(world, 1);
        Assert.Equal(world.Tick, world.Saves.CheckpointTick);
    }

    [Fact]
    public void ItIsNotSafe_InTheAir_OrWhileAnEnemyKnowsWhereThePlayerIs()
    {
        // An enemy stands ten meters in front of the player, facing them.
        const string Enemy = """
            {
              "name": "foes", "team_index": "enemy",
              "squads": [ { "name": "one", "actor_type": 0, "count": 1,
                "starting_locations": [ { "position": [0, 0.96, -4], "facing": 180 } ] } ]
            }
            """;
        using (World watched = Start(encounters: Enemy))
        {
            Run(watched, 2 * Second);
            Assert.Equal(1, Value(watched, "(ai_living_count foes)").AsInteger);
            Assert.True(Value(watched, "(ai_status foes)").AsInteger >= 5, "The enemy never noticed the player.");
            Assert.False(IsTrue(watched, "(game_safe_to_save)"));
            Value(watched, "(game_save)");
            Run(watched, 3 * Second);
            Assert.False(watched.Saves.HasCheckpoint);

            // With the enemy gone there is nobody to know, and the save that was waiting is made.
            Value(watched, "(ai_erase foes)");
            Run(watched, 1);
            Assert.True(watched.Saves.HasCheckpoint);
        }

        // One that stands and does nothing knows nothing.
        using (World ignored = Start(encounters: Enemy.Replace("\"team_index\"", "\"flags\": [\"initially_braindead\"], \"team_index\"", StringComparison.Ordinal)))
        {
            Run(ignored, 2 * Second);
            Assert.True(IsTrue(ignored, "(game_safe_to_save)"));

            // A jump is not a safe moment either.
            ignored.Update(PlayerInput.From(Vector2.Zero, 0, 0, PlayerButtons.Jump));
            Run(ignored, 5);
            Assert.False(IsTrue(ignored, "(game_safe_to_save)"));
            Run(ignored, 2 * Second);
            Assert.True(IsTrue(ignored, "(game_safe_to_save)"));
        }
    }

    // ---- Dying ----

    [Fact]
    public void ADeadPlayer_GoesBackToTheCheckpoint_OrComesBackAtAStartIfThereIsNone()
    {
        using World world = Start();

        // With nothing saved, it is as it always was: a new body at a start after three seconds.
        Value(world, "(object_damage (list_get (players) 0) 100000)");
        Run(world, 1);
        Assert.True(world.Player.Biped.IsNone);
        Assert.Equal(0, Value(world, "(list_count (players))").AsInteger);
        Run(world, 3 * Second + 5);
        Assert.False(world.Player.Biped.IsNone);
        Assert.Equal(0, world.Saves.Reverts);

        // With a checkpoint, the level goes back to it, crate and all.
        Run(world, 20);
        Value(world, "(game_save_totally_unsafe)");
        Run(world, 1);
        int savedAt = world.Tick;
        Vector3 box = Where(world, "box");
        Value(world, "(object_set_position box -9 6 -9)");
        Value(world, "(object_damage (list_get (players) 0) 100000)");
        Run(world, 1);
        Assert.True(world.Player.Biped.IsNone);

        // No save is made of a dead player, even the kind that does not ask.
        Value(world, "(game_save_totally_unsafe)");
        Run(world, 1);
        Assert.Equal(savedAt, world.Saves.CheckpointTick);
        Assert.False(IsTrue(world, "(game_safe_to_save)"));

        Run(world, 3 * Second + 5);
        Assert.Equal(1, world.Saves.Reverts);
        Assert.False(world.Player.Biped.IsNone);
        Assert.Equal(box, Where(world, "box"));
        Assert.InRange(world.Tick, savedAt, savedAt + 10);
    }

    [Fact]
    public void GoingBackQuicklyFiveTimes_GoesToTheCheckpointBefore()
    {
        using World world = Start();
        Value(world, "(game_save_totally_unsafe)");
        Run(world, 1);
        int first = world.Tick;
        Run(world, 100);
        Value(world, "(game_save_totally_unsafe)");
        Run(world, 1);
        int second = world.Tick;
        Assert.Equal(second, world.Saves.CheckpointTick);

        void GoBack(int after)
        {
            Run(world, after);
            Value(world, "(game_revert)");
            Run(world, 1);
        }

        // Four quick ones go to the latest. A slow one starts the count again.
        for (int i = 0; i < 4; i++)
        {
            GoBack(after: 30);
            Assert.Equal(second, world.Tick);
        }

        GoBack(after: 16 * Second);
        Assert.Equal(second, world.Tick);
        for (int i = 0; i < 4; i++)
        {
            GoBack(after: 30);
            Assert.Equal(second, world.Tick);
        }

        // The fifth in a row gives up on it. The one before is now the only one there is.
        GoBack(after: 30);
        Assert.Equal(first, world.Tick);
        Assert.Equal(first, world.Saves.CheckpointTick);
        Assert.Equal(1, Count("Back to the checkpoint before the last one."));
        for (int i = 0; i < 7; i++)
        {
            GoBack(after: 30);
            Assert.Equal(first, world.Tick);
        }

        Assert.Equal(17, world.Saves.Reverts);

        // A new save takes its place beside it, and the count starts again.
        Run(world, 50);
        Value(world, "(game_save_totally_unsafe)");
        Run(world, 1);
        int third = world.Tick;
        for (int i = 0; i < 4; i++)
        {
            GoBack(after: 30);
            Assert.Equal(third, world.Tick);
        }

        GoBack(after: 30);
        Assert.Equal(first, world.Tick);
    }

    // ---- Winning and losing ----

    [Fact]
    public void LosingGoesBack_AndWinningIsRemembered()
    {
        using World world = Start();
        Value(world, "(game_lost)");
        Value(world, "(game_revert)");
        Assert.Equal(1, Count("game_lost was ignored"));
        Assert.Equal(1, Count("game_revert was ignored"));
        Run(world, 2);
        Assert.Equal(0, world.Saves.Reverts);

        Value(world, "(game_save_totally_unsafe)");
        Run(world, 1);
        int savedAt = world.Tick;
        Run(world, 40);
        Value(world, "(game_won)");
        Value(world, "(game_won)");
        Assert.True(world.Saves.IsWon);
        Assert.Equal(1, Count("The level is won."));

        // Winning is not undone by going back.
        Value(world, "(game_lost)");
        Run(world, 1);
        Assert.Equal(savedAt, world.Tick);
        Assert.True(world.Saves.IsWon);
    }

    [Fact]
    public void AWonLevel_IsOver_AndTheLevelItNamesIsStartedAfterAMoment()
    {
        // The first level names a second, which has two crates where the first has one.
        TagSlot first = WriteLevel();
        string folder = _folder;
        string file = Path.Combine(folder, first.Path);
        string text = File.ReadAllText(file);
        File.WriteAllText(Path.Combine(folder, "second.scenario"), text.Replace(
            "\"crates\": [", "\"crates\": [ { \"name\": \"more\", \"palette\": 0, \"position\": [-3, 0.5, 5] },", StringComparison.Ordinal));
        File.WriteAllText(file, text.Replace("\"player\":", "\"next_level\": \"second.scenario\", \"player\":", StringComparison.Ordinal));
        var library = new TagLibrary(folder, TagTypes.Engine);
        using var world = new World(Level.Load(library.Load("level.scenario")!), _log);
        Run(world, 10);
        var ending = new LevelEnding();
        var said = new List<string>();

        // Nothing happens until it is won. Then it is over, and the next level comes after a few seconds.
        Assert.Null(ending.Step(world, library, 10, said.Add));
        Assert.False(LevelEnding.IsOver(world));
        Value(world, "(game_won)");
        Assert.True(LevelEnding.IsOver(world));
        Assert.Equal("Level complete", LevelEnding.Describe(world));
        Assert.Null(ending.Step(world, library, LevelEnding.SecondsShown - 0.5f, said.Add));
        TagSlot next = ending.Step(world, library, 1, said.Add)!;
        Assert.Equal("second.scenario", next.Path);

        // It is given once for a win. A program that does not start it at once, as an editor may not, is not given it again.
        Assert.Null(ending.Step(world, library, 100, said.Add));

        // The same world goes on with the new level, from its start.
        world.Reset(Level.Load(next), 0);
        Run(world, 10);
        Assert.False(LevelEnding.IsOver(world));
        Assert.True(IsTrue(world, "(object_exists more)"));
        Assert.Equal(10, world.Tick);

        // The second names none, so it stays ended, and says how to start again.
        Value(world, "(game_won)");
        Assert.Null(ending.Step(world, library, 100, said.Add));
        Assert.Contains("Backspace", LevelEnding.Describe(world), StringComparison.Ordinal);
        Assert.Empty(said);
    }

    [Fact]
    public void MapReset_StartsTheLevelAgain_WithTheSeedItHad()
    {
        // Two worlds with the same seed. One plays 50 ticks, resets itself, and plays 50 more.
        Level level = Level.Load(WriteLevel(Hurting));
        using var world = new World(level, _log, seed: 77);
        using var fresh = new World(level, new ScriptLog(), seed: 77);
        Run(world, 50);
        Value(world, "(map_reset)");
        Assert.Equal(50, world.Tick);
        Run(world, 1);

        // The tick it was asked on finishes, and then everything is as it was at the start.
        Assert.Equal((0, 77ul), (world.Tick, world.State.Seed));
        Assert.Equal(fresh.State.Checksum(), world.State.Checksum());
        Run(world, 50);
        Run(fresh, 50);
        Assert.Equal(fresh.State.Checksum(), world.State.Checksum());
        Assert.Equal(1, Count("The level starts again."));
    }

    [Fact]
    public void MapName_AsksTheGameForALevel_AndAnythingElseOnlySaysSo()
    {
        TagSlot first = WriteLevel();
        File.Copy(Path.Combine(_folder, first.Path), Path.Combine(_folder, "second.scenario"));
        var library = new TagLibrary(_folder, TagTypes.Engine);

        // Where nothing can change level, it is said and nothing else happens.
        using var world = new World(Level.Load(library.Load("level.scenario")!), _log);
        Run(world, 10);
        Value(world, "(map_name \"second\")");
        Assert.Equal(1, Count("only the game changes level"));

        // The game's own output keeps what was asked for, once, and the ending starts it at once.
        var output = new TextScriptOutput(TextWriter.Null) { ChangesLevel = true };
        using var game = new World(Level.Load(library.Load("level.scenario")!), output);
        Run(game, 10);
        Assert.Null(output.TakeAskedLevel());
        Assert.Null(game.Evaluate("(map_name \"second\")").Error);
        string asked = output.TakeAskedLevel()!;
        Assert.Equal("second", asked);
        Assert.Null(output.TakeAskedLevel());
        var ending = new LevelEnding();
        var said = new List<string>();
        Assert.Equal("second.scenario", ending.Step(game, library, 0, said.Add, asked)!.Path);
        Assert.Null(ending.Step(game, library, 0, said.Add, "nowhere"));
        Assert.Contains("nowhere.scenario", Assert.Single(said), StringComparison.Ordinal);
    }

    [Fact]
    public void ANextLevelThatCannotBeOpened_IsSaidOnce_AndTheWonLevelStays()
    {
        TagSlot first = WriteLevel();
        string file = Path.Combine(_folder, first.Path);
        File.WriteAllText(file, File.ReadAllText(file).Replace(
            "\"player\":", "\"next_level\": \"nowhere.scenario\", \"player\":", StringComparison.Ordinal));
        var library = new TagLibrary(_folder, TagTypes.Engine);
        using var world = new World(Level.Load(library.Load("level.scenario")!), _log);
        Run(world, 10);
        Value(world, "(game_won)");
        var ending = new LevelEnding();
        var said = new List<string>();
        Assert.Null(ending.Step(world, library, 10, said.Add));
        Assert.Null(ending.Step(world, library, 10, said.Add));
        Assert.Contains("nowhere.scenario", Assert.Single(said), StringComparison.Ordinal);
        Assert.True(LevelEnding.IsOver(world));
    }

    // ---- Snapshots, replays and edits ----

    [Fact]
    public void ASnapshot_TakesTheCheckpointsWithIt()
    {
        using World whole = Start();
        Assert.Equal(whole.State.SizeInBytes * 3, whole.SnapshotSize);
        Value(whole, "(game_save_totally_unsafe)");
        Run(whole, 1);
        int savedAt = whole.Tick;
        Run(whole, 40);
        var snapshot = new byte[whole.SnapshotSize];
        whole.Save(snapshot);

        // A world that has never saved anything can go back to it all the same.
        using World other = new(whole.Level, new ScriptLog(), seed: 77);
        Run(other, 3);
        Assert.False(other.TryRestore(snapshot.AsSpan(0, whole.State.SizeInBytes)));
        Assert.True(other.TryRestore(snapshot));
        Assert.Equal(whole.Checksum(), other.Checksum());
        foreach (World world in (ReadOnlySpan<World>)[whole, other])
        {
            Run(world, 25);
            Value(world, "(game_revert)");
            Run(world, 1);
            Assert.Equal(savedAt, world.Tick);
            Run(world, 30);
        }

        Assert.Equal(whole.Checksum(), other.Checksum());
    }

    [Fact]
    public void AReplayWithSavesAndDeaths_IsTheSameEveryTime_AndComesToAnEnd()
    {
        Level level = Level.Load(WriteLevel(
            "(script continuous push (sleep 11) (object_push box (real_random_range -3 3) 4 (real_random_range -3 3)))"));
        ReplayCommand[] commands =
        [
            new(20, "(game_save_totally_unsafe)"),
            new(90, "(object_damage (list_get (players) 0) 100000)"),
            new(400, "(game_save)"),
            new(520, "(game_revert)"),
            new(700, "(object_damage (list_get (players) 0) 100000)"),
        ];
        PlayerInput[] input = [.. Enumerable.Range(0, 1000).Select(i =>
            PlayerInput.From(new Vector2(i / 50 % 2, 1), i * 0.01f, 0, i % 90 == 0 ? PlayerButtons.Jump : PlayerButtons.None))];
        var log = new ScriptLog();
        ulong[] expected = Replay.Run(level, 1, 1000, commands, input, log);

        // Eleven checksums for a thousand ticks played, although the level's own tick went back three times.
        Assert.Equal(11, expected.Length);
        Assert.Equal(3, log.Lines.Count(line => line.Contains("Back to the last checkpoint.", StringComparison.Ordinal)));
        Assert.Equal(2, log.Lines.Count(line => line.Contains("Checkpoint saved.", StringComparison.Ordinal)));
        for (int i = 0; i < 5; i++)
        {
            Assert.Equal(expected, Replay.Run(level, 1, 1000, commands, input, new ScriptLog()));
        }
    }

    [Fact]
    public void EditingTheLevel_DropsItsCheckpoints()
    {
        WriteLevel();
        var workspace = new TagWorkspace(new TagLibrary(_folder, TagTypes.Engine));
        var editor = new LevelEditor(workspace.Open("level.scenario", out _)!, _log);
        editor.Update(0);
        for (int i = 0; i < 10; i++)
        {
            editor.Step();
        }

        Assert.Null(editor.World.Evaluate("(game_save_totally_unsafe)").Error);
        editor.Step();
        Assert.True(editor.World.Saves.HasCheckpoint);

        // The crate is moved in the editor. Going back would bring the old level with it, so there is nothing to go back to.
        editor.Selection = new PlacedObject("crates", 0);
        editor.MoveSelected(new Vector3(-3, 0.5f, 5), Quaternion.Identity, continues: false);
        editor.Step();
        Assert.False(editor.World.Saves.HasCheckpoint);
        Assert.Null(editor.World.Evaluate("(game_revert)").Error);
        Assert.Equal(1, Count("game_revert was ignored"));

        // Starting the level again drops them too.
        Assert.Null(editor.World.Evaluate("(game_save_totally_unsafe)").Error);
        editor.Step();
        Assert.True(editor.World.Saves.HasCheckpoint);
        editor.Reset();
        Assert.False(editor.World.Saves.HasCheckpoint);
        Assert.Equal(0, editor.World.Saves.Played);
    }

    [Fact]
    public void SavingAndGoingBack_DoNotAllocate()
    {
        using World world = Start("""
            (script continuous save
              (sleep 20) (game_save_totally_unsafe)
              (sleep 20) (game_save)
              (sleep 25) (game_revert))
            """, output: new Silence());
        Run(world, 200);
        int reverts = world.Saves.Reverts;
        // Measured a second at a time, thirteen times over, which allows for the one charge .NET makes on a thread now and then.
        SteadyState.AssertNoAllocation(() =>
        {
            for (int i = 0; i < 60; i++)
            {
                world.Update();
            }
        });
        Assert.True(world.Saves.Reverts > reverts + 5);
    }

    /// <summary>Takes messages without making anything of them, so that only the simulation's own allocations are counted.</summary>
    private sealed class Silence : IScriptOutput
    {
        public SoundSettings? Sound => null;

        public Engine.Core.Rendering.ControlSettings? Controls => null;

        public void Print(string text)
        {
        }

        public void Inspect(ScriptValue value, string? text)
        {
        }

        public void Error(string script, int line, string message)
        {
        }

        public void Show(DebugOverlays overlays, bool isOn)
        {
        }
    }
}

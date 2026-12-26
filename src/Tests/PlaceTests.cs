using System.Numerics;
using System.Text.Json;
using Engine.Core.Editor;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Tests;

/// <summary>
/// Trigger volumes, cutscene flags, lists of objects and objects that only a
/// script places. The level is a floor with a player in the south, a crate
/// beside them, a crate that waits for a script, and a squad of three who stand
/// still in a row.
/// </summary>
public sealed class PlaceTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("ring-places-").FullName;
    private readonly ScriptLog _log = new();

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private TagSlot WriteLevel(string script = "", string volumes = "", string name = "level.scenario")
    {
        File.WriteAllText(Path.Combine(_folder, "floor.scenery"), """{ "tag": "scenery", "version": 1, "size": [40, 1, 40] }""");
        File.WriteAllText(Path.Combine(_folder, "box.crate"), """{ "tag": "crate", "version": 1 }""");
        File.WriteAllText(Path.Combine(_folder, "body.biped"), """{ "tag": "biped", "version": 1 }""");
        File.WriteAllText(Path.Combine(_folder, "mind.actor"), """{ "tag": "actor", "version": 1 }""");
        File.WriteAllText(Path.Combine(_folder, "guard.actor_variant"),
            """{ "tag": "actor_variant", "version": 1, "actor_definition": "mind.actor", "unit": "body.biped" }""");
        File.WriteAllText(Path.Combine(_folder, name), $$"""
            {
              "tag": "scenario", "version": 2,
              "player": "body.biped",
              "player_starts": [ { "position": [0, 0.96, 6], "rotation": [0, 0, 0] } ],
              "scenery_palette": [ { "scenery": "floor.scenery" } ],
              "scenery": [ { "name": "ground", "palette": 0, "position": [0, -0.5, 0] } ],
              "crate_palette": [ { "crate": "box.crate" } ],
              "crates": [
                { "name": "box", "palette": 0, "position": [2, 0.5, 5] },
                { "name": "hidden", "palette": 0, "position": [-2, 0.5, 5], "not_placed": ["automatically"] }
              ],
              "actor_palette": [ { "actor": "guard.actor_variant" } ],
              "encounters": [ {
                "name": "row", "flags": ["initially_braindead"],
                "squads": [ {
                  "name": "team", "actor_type": 0, "count": 3,
                  "starting_locations": [
                    { "position": [-4, 0.96, -5], "facing": 0 }, { "position": [0, 0.96, -5], "facing": 0 },
                    { "position": [4, 0.96, -5], "facing": 0 }
                  ]
                } ]
              } ],
              "trigger_volumes": [
                { "name": "south", "position": [-8, 0, 4], "size": [16, 3, 4] },
                { "name": "north", "position": [-8, 0, -8], "size": [16, 3, 4] }{{volumes}}
              ],
              "cutscene_flags": [ { "name": "far", "position": [6, 0.96, -2], "rotation": [90, 0, 0] } ],
              "script": {{JsonSerializer.Serialize(script)}}
            }
            """);
        return new TagLibrary(_folder, TagTypes.Engine).Load(name)!;
    }

    private World Start(string script = "")
    {
        Level level = Level.Load(WriteLevel(script));
        Assert.Empty(level.ScriptErrors);
        return new World(level, _log);
    }

    private static bool IsTrue(World world, string source) => Value(world, source).AsBoolean;

    private static int Count(World world, string source) => Value(world, source).AsInteger;

    private static ScriptValue Value(World world, string source)
    {
        ScriptEvaluation result = world.Evaluate(source);
        Assert.Null(result.Error);
        return result.Value;
    }

    private static void Run(World world, string source) => Assert.Null(world.Evaluate(source).Error);

    private static string? Error(string script, TagSlot level) =>
        Level.Compile(script, (ScenarioTag)level.Tag).Errors.FirstOrDefault()?.Message;

    // ---- Trigger volumes ----

    [Fact]
    public void AVolume_IsABoxFromACorner_TurnedItsOwnWay()
    {
        // Two wide, one high and four deep, from a corner at (1, 0, 1).
        var straight = new VolumeInfo(new Vector3(1, 0, 1), Quaternion.Identity, new Vector3(2, 1, 4));
        Assert.True(straight.Contains(new Vector3(2, 0.5f, 3)));
        Assert.True(straight.Contains(new Vector3(1, 0, 1)));
        Assert.True(straight.Contains(new Vector3(3, 1, 5)));
        Assert.False(straight.Contains(new Vector3(0.99f, 0.5f, 3)));
        Assert.False(straight.Contains(new Vector3(2, 1.01f, 3)));
        Assert.False(straight.Contains(new Vector3(2, 0.5f, 5.01f)));

        // Turned a quarter of the way round to the left about its corner, what was its depth now runs along x.
        Quaternion turned = Angles.ToQuaternion(new Vector3(90, 0, 0));
        var level = new VolumeInfo(new Vector3(1, 0, 1), Quaternion.Conjugate(turned), new Vector3(2, 1, 4));
        Vector3 inside = new Vector3(1, 0, 1) + Vector3.Transform(new Vector3(1, 0.5f, 3), turned);
        Assert.True(level.Contains(inside));
        Assert.False(straight.Contains(inside));
        Assert.False(level.Contains(new Vector3(2, 0.5f, 3)));
    }

    [Fact]
    public void Scripts_TestWhoIsInsideAVolume()
    {
        using World world = Start();
        Assert.True(IsTrue(world, "(volume_test_objects south (players))"));
        Assert.False(IsTrue(world, "(volume_test_objects north (players))"));
        Assert.True(IsTrue(world, "(volume_test_object south box)"));
        Assert.True(IsTrue(world, "(volume_test_object south (list_get (players) 0))"));
        Assert.False(IsTrue(world, "(volume_test_object north box)"));

        // Something that does not exist is inside nothing.
        Assert.False(IsTrue(world, "(volume_test_object south hidden)"));
        Assert.False(IsTrue(world, "(volume_test_object south none)"));

        // The squad is in the north. All of them are, and so any of them is.
        Assert.True(IsTrue(world, "(volume_test_objects_all north (ai_actors row))"));
        Assert.True(IsTrue(world, "(volume_test_objects north (ai_actors row/team))"));
        Assert.False(IsTrue(world, "(volume_test_objects south (ai_actors row))"));

        // Move one out, and it is no longer all of them.
        Run(world, "(object_teleport (list_get (ai_actors row) 1) far)");
        Assert.False(IsTrue(world, "(volume_test_objects_all north (ai_actors row))"));
        Assert.True(IsTrue(world, "(volume_test_objects north (ai_actors row))"));

        // With nobody left, "all of them" is true and "any of them" is false.
        Run(world, "(ai_erase row)");
        Assert.True(IsTrue(world, "(volume_test_objects_all north (ai_actors row))"));
        Assert.False(IsTrue(world, "(volume_test_objects north (ai_actors row))"));
    }

    [Fact]
    public void AScript_WaitsForThePlayerToWalkIntoAVolume()
    {
        using World world = Start("""
            (script startup wait
              (sleep_until (volume_test_objects north (players)) 1)
              (print "arrived"))
            """);
        for (int i = 0; i < 60; i++)
        {
            world.Update();
        }

        Assert.DoesNotContain("0: arrived", _log.Lines);

        // North is straight ahead of where the player starts.
        for (int i = 0; i < 600 && !_log.Lines.Contains("0: arrived"); i++)
        {
            world.Update(PlayerInput.From(new Vector2(0, 1), 0, 0, PlayerButtons.None));
        }

        Assert.Contains("0: arrived", _log.Lines);
        float z = world.Objects.Get(world.Player.Biped).Position.Z;
        Assert.InRange(z, -4.5f, -4);
    }

    // ---- Lists ----

    [Fact]
    public void Lists_HoldPlayersAndActors_InAStatedOrder()
    {
        using World world = Start();
        Assert.Equal(1, Count(world, "(list_count (players))"));
        Assert.Equal(world.Player.Biped, Value(world, "(list_get (players) 0)").AsHandle);
        Assert.Equal(3, Count(world, "(list_count (ai_actors row))"));
        Assert.Equal(3, Count(world, "(list_count_not_dead (ai_actors row/team))"));

        // In the order of their starting locations, which run from west to east.
        float[] across = [.. Enumerable.Range(0, 3).Select(i =>
            world.Objects.Get(Value(world, $"(list_get (ai_actors row) {i})").AsHandle).Position.X)];
        Assert.Equal([-4, 0, 4], across);

        // Past the end there is nothing, and nothing is an object that does not exist.
        Assert.True(Value(world, "(list_get (ai_actors row) 3)").AsHandle.IsNone);
        Assert.True(Value(world, "(list_get (ai_actors row) -1)").AsHandle.IsNone);
        Assert.False(IsTrue(world, "(object_exists (list_get (ai_actors row) 3))"));
        Assert.True(IsTrue(world, "(= (list_get (ai_actors row) 3) none)"));
        Assert.False(IsTrue(world, "(= (list_get (players) 0) none)"));

        // An object, or the name of one, is a list of one wherever a list is expected.
        Assert.Equal(1, Count(world, "(list_count box)"));
        Assert.Equal(1, Count(world, "(list_count (list_get (players) 0))"));
        Assert.Equal(0, Count(world, "(list_count hidden)"));
        Assert.Equal(0, Count(world, "(list_count none)"));

        // A second lot placed from the same locations comes after the first at each one.
        Run(world, "(ai_place row)");
        Assert.Equal(6, Count(world, "(list_count (ai_actors row))"));
        float[] doubled = [.. Enumerable.Range(0, 6).Select(i =>
            world.Objects.Get(Value(world, $"(list_get (ai_actors row) {i})").AsHandle).Position.X)];
        Assert.Equal([-4, -4, 0, 0, 4, 4], doubled);

        Assert.Equal("a list of 6 objects", world.Evaluate("(ai_actors row)").Text);
        Assert.Equal("box (crate)", world.Evaluate("(list_get box 0)").Text);
        Assert.Equal("none", world.Evaluate("(list_get box 1)").Text);
    }

    [Fact]
    public void AListInAGlobal_IsOfThatMoment_AndLosesWhatIsRemoved()
    {
        using World world = Start("""
            (global object_list squad none)
            (global object leader none)
            (script startup remember
              (set squad (ai_actors row))
              (set leader (list_get squad 0)))
            """);
        world.Update();
        Assert.Equal(3, Count(world, "(list_count squad)"));
        Assert.True(IsTrue(world, "(object_exists leader)"));
        ScriptValue second = Value(world, "(list_get squad 1)");

        // Removing the first moves the others up, and the object global now means nothing.
        Run(world, "(object_destroy leader)");
        Assert.Equal(2, Count(world, "(list_count squad)"));
        Assert.Equal(second, Value(world, "(list_get squad 0)"));
        Assert.False(IsTrue(world, "(object_exists leader)"));

        // Newcomers are not in a list made before they came.
        Run(world, "(ai_place row)");
        Assert.Equal(2, Count(world, "(list_count squad)"));
        Assert.Equal(5, Count(world, "(list_count (ai_actors row))"));

        // The list is still there after any number of ticks, and after the console has made and dropped others.
        for (int i = 0; i < 200; i++)
        {
            world.Update();
            Assert.Equal(5, Count(world, "(list_count (ai_actors row))"));
        }

        Assert.Equal(2, Count(world, "(list_count squad)"));
        Assert.DoesNotContain(_log.Lines, line => line.Contains("ERROR", StringComparison.Ordinal));
    }

    [Fact]
    public void ListsNobodyHolds_AreClearedOut_AndTooManyHeldStopsTheScript()
    {
        // Far more lists in one tick than there is room for at once, but each is dropped as soon as it is counted.
        string many = string.Concat(Enumerable.Repeat("(set total (+ total (list_count (ai_actors row))))", 200));
        using (World world = Start($"(global long total 0) (script continuous count {many})"))
        {
            for (int i = 0; i < 10; i++)
            {
                world.Update();
            }

            Assert.Equal(200 * 3 * 10, Count(world, "total"));
            Assert.Empty(_log.Lines);
        }

        // Keeping one more than there is room for stops the script that asked, at that line, and leaves the rest held.
        int room = ScriptLimits.ObjectLists;
        string globals = string.Concat(Enumerable.Range(0, room + 1).Select(i => $"(global object_list keep_{i} none)\n"));
        string sets = string.Concat(Enumerable.Range(0, room + 1).Select(i => $"(set keep_{i} (ai_actors row))\n"));
        using World full = Start($"{globals}(script startup hoard\n{sets})\n(script startup other (sleep 2) (print \"still running\"))");
        for (int i = 0; i < 5; i++)
        {
            full.Update();
        }

        Assert.Contains(_log.Lines, line => line.Contains($"ERROR hoard {2 * room + 3} ", StringComparison.Ordinal)
            && line.Contains("Too many lists", StringComparison.Ordinal));
        Assert.Contains("0: still running", _log.Lines);
        Assert.Equal(3, Count(full, $"(list_count keep_{room - 1})"));
        Assert.Equal(0, Count(full, $"(list_count keep_{room})"));
        Assert.Contains("Too many lists", full.Evaluate("(list_count (players))").Error);
    }

    [Fact]
    public void ASnapshot_KeepsListsAndObjects_AndContinuesExactly()
    {
        const string Script = """
            (global object_list squad none)
            (global long seen 0)
            (script startup remember
              (set squad (ai_actors row))
              (sleep 30)
              (object_destroy (list_get squad 2))
              (sleep 30)
              (set seen (list_count squad)))
            (script continuous watch
              (if (volume_test_objects_all north squad) (set seen (+ seen 100))))
            """;
        using World whole = Start(Script);
        for (int i = 0; i < 20; i++)
        {
            whole.Update();
        }

        var snapshot = new byte[whole.SnapshotSize];
        whole.Save(snapshot);
        for (int i = 0; i < 80; i++)
        {
            whole.Update();
        }

        using World other = Start(Script);
        Assert.True(other.TryRestore(snapshot));
        Assert.Equal(3, Count(other, "(list_count squad)"));
        for (int i = 0; i < 80; i++)
        {
            other.Update();
        }

        Assert.Equal(whole.Checksum(), other.Checksum());
        Assert.Equal(2, Count(other, "(list_count squad)"));
        Assert.True(Count(other, "seen") > 100);
    }

    [Fact]
    public void TheConsole_LeavesNoTrace_WhenItMakesLists()
    {
        using World world = Start();
        world.Update();
        ulong before = world.Checksum();
        Assert.Equal(3, Count(world, "(list_count (ai_actors row))"));
        Assert.True(IsTrue(world, "(volume_test_objects south (players))"));
        Assert.Equal("a list of 1 object", world.Evaluate("(players)").Text);
        Assert.Equal(before, world.Checksum());
    }

    [Fact]
    public void TestingVolumesAndMakingLists_DoesNotAllocate()
    {
        using World world = Start("""
            (global object_list squad none)
            (global long seen 0)
            (script continuous watch
              (set squad (ai_actors row))
              (if (volume_test_objects north (players)) (set seen (+ seen 1)))
              (if (volume_test_objects_all north squad) (set seen (+ seen (list_count_not_dead squad))))
              (if (volume_test_object south (list_get (players) 0)) (set seen (+ seen (list_count box)))))
            """);
        for (int i = 0; i < 120; i++)
        {
            world.Update();
        }

        // Measured a second at a time, thirteen times over, which allows for the one charge .NET makes on a thread now and then.
        SteadyState.AssertNoAllocation(() =>
        {
            for (int i = 0; i < 60; i++)
            {
                world.Update();
            }
        });
        Assert.Equal(900 * 4, Count(world, "seen"));
    }

    // ---- Objects that wait for a script ----

    [Fact]
    public void AnObjectNotPlacedAutomatically_AppearsOnlyWhenAScriptCreatesIt()
    {
        using World world = Start();
        int count = world.Objects.Count;
        Assert.False(IsTrue(world, "(object_exists hidden)"));
        Assert.True(IsTrue(world, "(object_exists box)"));
        Run(world, "(object_create hidden)");
        Assert.True(IsTrue(world, "(object_exists hidden)"));
        Assert.Equal(count + 1, world.Objects.Count);
        Assert.Equal(new Vector3(-2, 0.5f, 5), world.Objects.Get(Value(world, "(list_get hidden 0)").AsHandle).Position);

        // Starting the level again leaves it out again.
        world.Reset(0);
        Assert.False(IsTrue(world, "(object_exists hidden)"));
        Assert.Equal(count, world.Objects.Count);
    }

    // ---- Cutscene flags ----

    [Fact]
    public void Scripts_MoveAndTurnObjects_ToAFlag()
    {
        using World world = Start();
        var flag = new Vector3(6, 0.96f, -2);

        // The crate goes there and keeps its own rotation, then turns the way the flag faces: a quarter turn to the left.
        Run(world, "(object_teleport box far)");
        ScriptValue box = Value(world, "(list_get box 0)");
        Assert.Equal(flag, world.Objects.Get(box.AsHandle).Position);
        Assert.Equal(Quaternion.Identity, world.Objects.Get(box.AsHandle).Rotation);
        Run(world, "(object_set_facing box far)");
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, world.Objects.Get(box.AsHandle).Rotation);
        Assert.Equal(-1, forward.X, 4);
        Assert.Equal(0, forward.Z, 4);

        // A biped is turned by where it looks.
        ScriptValue guard = Value(world, "(list_get (ai_actors row) 0)");
        Run(world, "(object_set_facing (list_get (ai_actors row) 0) far)");
        Assert.Equal(MathF.PI / 2, world.Bipeds.Get(guard.AsHandle).Yaw, 4);
        Assert.Equal(new Vector3(-4, 0.96f, -5).X, world.Objects.Get(guard.AsHandle).Position.X, 3);
        Run(world, "(object_teleport (list_get (ai_actors row) 0) far)");
        Assert.Equal(flag, world.Objects.Get(guard.AsHandle).Position);
        Assert.Equal(MathF.PI / 2, world.Bipeds.Get(guard.AsHandle).Yaw, 4);

        // Scenery stays put, and says so. Nothing at all is not an error.
        Run(world, "(object_teleport ground far)");
        Assert.Contains(_log.Lines, line => line.Contains("scenery cannot be moved", StringComparison.Ordinal));
        Run(world, "(object_teleport hidden far)");
        Run(world, "(object_set_facing none far)");
    }

    [Fact]
    public void APlayerTurnedByAScript_GoesOnLookingThatWay_AndLooksAboutFromThere()
    {
        // The flag faces a quarter turn to the left of the way the player starts. Their controls never move.
        using World world = Start();
        var still = PlayerInput.From(Vector2.Zero, 0, 0, PlayerButtons.None);
        world.Update(still);
        Assert.Equal(0, world.Bipeds.Get(world.Player.Biped).Yaw, 4);
        Run(world, "(object_set_facing (list_get (players) 0) far)");
        for (int i = 0; i < 30; i++)
        {
            world.Update(still);
        }

        Assert.Equal(MathF.PI / 2, world.Bipeds.Get(world.Player.Biped).Yaw, 4);

        // The controls go on from there: a little to the right with the mouse is a little to the right of where the script left them.
        world.Update(PlayerInput.From(Vector2.Zero, -0.3f, 0.1f, PlayerButtons.None));
        Assert.Equal(MathF.PI / 2 - 0.3f, MathF.IEEERemainder(world.Bipeds.Get(world.Player.Biped).Yaw, MathF.Tau), 3);
        Assert.Equal(0.1f, world.Bipeds.Get(world.Player.Biped).Pitch, 3);
    }

    // ---- Mistakes ----

    [Fact]
    public void Mistakes_AreExplained()
    {
        TagSlot level = WriteLevel();
        Assert.Null(Error("(script startup a (volume_test_object south box))", level));
        Assert.Contains("no trigger volume called 'nowhere'", Error("(script startup a (volume_test_object nowhere box))", level));
        Assert.Contains("no trigger volume called 'far'", Error("(script startup a (volume_test_object far box))", level));
        Assert.Contains("no cutscene flag called 'south'", Error("(script startup a (object_teleport box south))", level));
        Assert.Contains("name of a cutscene flag, without quotes", Error("(script startup a (object_teleport box \"far\"))", level));
        Assert.Contains("no object called 'nobody'", Error("(script startup a (list_count nobody))", level));
        Assert.Contains("Expected a list of objects, but this is a long", Error("(script startup a (list_count 3))", level));
        Assert.Contains("Expected an object, but this is a boolean", Error("(script startup a (object_destroy (= 1 1)))", level));
        Assert.Contains("Expected a real, but this is an object", Error("(script startup a (seconds (list_get box 0)))", level));
        Assert.Contains("object or object_list", Error("(global unit a none)", level));

        // A global can have the name of an object, and then the global is what is meant.
        Assert.Null(Error("(global object box none) (script startup a (object_destroy box))", level));

        // "none" is a word of the language now, so nothing else can have it as a name.
        Assert.Contains("already in use", Error("(global long none 0)", level));
    }

    [Fact]
    public void VolumesAndFlags_NeedNamesOfTheirOwn()
    {
        TagSlot level = WriteLevel(volumes: """
            , { "name": "south", "position": [0, 0, 0] }, { "name": "", "position": [0, 0, 0] }, { "name": "far" }
            """, name: "twice.scenario");
        string[] problems = [.. ((ScenarioTag)level.Tag).FindProblems().Select(problem => $"{problem.Field}: {problem.Message}")];
        Assert.Contains("trigger_volumes[2].name: Another trigger volume is already called 'south'.", problems);
        Assert.Contains(problems, problem => problem.StartsWith("trigger_volumes[3].name: Use lower case", StringComparison.Ordinal));

        // A volume and a flag can share a name, because each is only ever written where its kind is expected.
        Assert.DoesNotContain(problems, problem => problem.Contains("[4]", StringComparison.Ordinal));
    }

    // ---- The editor ----

    [Fact]
    public void TheEditor_PlacesNamesMovesAndCopiesVolumesAndFlags_WhileTheScriptCarriesOn()
    {
        WriteLevel("""
            (global long entered 0)
            (script continuous watch
              (if (volume_test_objects north (players)) (set entered (+ entered 1))))
            """);
        var workspace = new TagWorkspace(new TagLibrary(_folder, TagTypes.Engine));
        var editor = new LevelEditor(workspace.Open("level.scenario", out _)!, _log);
        editor.Update(0);

        // A new volume stands on the clicked ground with the click under its middle, and gets a name nothing else has.
        Assert.Null(editor.PlaceVolume(new Vector3(0, 0, 6)));
        var placed = new PlacedObject(LevelEditor.VolumeBlock, 2);
        Assert.Equal(placed, editor.Selection);
        TriggerVolume volume = Scenario(editor).TriggerVolumes[2];
        Assert.Equal(("volume_1", new Vector3(-2, 0, 4), new Vector3(4, 3, 4)), (volume.Name, volume.Position, volume.Size));
        Assert.Equal(new Vector3(0, 1.5f, 6), editor.GetSelected()!.Value.Position);

        // It is moved and turned by its middle, and what is stored is still the corner.
        editor.MoveSelected(new Vector3(0, 1.5f, -6), Angles.ToQuaternion(new Vector3(90, 0, 0)), continues: false);
        volume = Scenario(editor).TriggerVolumes[2];
        Assert.Equal(new Vector3(90, 0, 0), volume.Rotation);
        Vector3 middle = volume.Position + Vector3.Transform(volume.Size / 2, Angles.ToQuaternion(volume.Rotation));
        Assert.Equal(0, Vector3.Distance(new Vector3(0, 1.5f, -6), middle), 3);

        // A copy needs a name too.
        Assert.Null(editor.DuplicateSelected());
        Assert.Equal("volume_2", Scenario(editor).TriggerVolumes[3].Name);

        Assert.Null(editor.PlaceFlag(new Vector3(1, 0.95f, 2), 45));
        CutsceneFlag flag = Scenario(editor).CutsceneFlags[1];
        Assert.Equal(("flag_1", new Vector3(1, 0.95f, 2), new Vector3(45, 0, 0)), (flag.Name, flag.Position, flag.Rotation));
        Assert.Empty(TagValidator.Validate(editor.Document.Slot));
        Assert.Contains(editor.ListObjects(), item => item.Name == "volume_2 - trigger volume");
        Assert.Contains(editor.ListObjects(), item => item.Name == "flag_1 - cutscene flag");

        // A camera point is made from a view, and is moved and copied like any other marker.
        Assert.Null(editor.PlaceCamera(new Vector3(3, 2, 4), 30, -10));
        CameraPoint camera = Scenario(editor).CameraPoints[0];
        Assert.Equal(("camera_1", new Vector3(3, 2, 4), new Vector3(30, -10, 0)), (camera.Name, camera.Position, camera.Rotation));
        editor.MoveSelected(new Vector3(5, 2, 4), Quaternion.CreateFromYawPitchRoll(MathF.PI / 2, 0, 0), continues: false);
        Assert.Equal((new Vector3(5, 2, 4), new Vector3(90, 0, 0)), (Scenario(editor).CameraPoints[0].Position, Scenario(editor).CameraPoints[0].Rotation));
        Assert.Null(editor.DuplicateSelected());
        Assert.Equal("camera_2", Scenario(editor).CameraPoints[1].Name);
        Assert.Empty(TagValidator.Validate(editor.Document.Slot));
        Assert.Contains(editor.ListObjects(), item => item.Name == "camera_1 - camera point");

        // The level has been running all along. Moving the volume the script tests over the player takes effect at once,
        // and the script is not started again.
        for (int i = 0; i < 5; i++)
        {
            editor.Step();
        }

        Assert.Equal(0, editor.World.Evaluate("entered").Value.AsInteger);
        editor.Selection = new PlacedObject(LevelEditor.VolumeBlock, 1);
        editor.MoveSelected(new Vector3(0, 1.5f, 6), Quaternion.Identity, continues: false);
        for (int i = 0; i < 5; i++)
        {
            editor.Step();
        }

        Assert.Equal(5, editor.World.Evaluate("entered").Value.AsInteger);
        Assert.DoesNotContain(_log.Lines, line => line.Contains("ERROR", StringComparison.Ordinal));

        static ScenarioTag Scenario(LevelEditor editor) => (ScenarioTag)editor.Document.Slot.Tag;
    }
}

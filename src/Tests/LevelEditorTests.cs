using System.Diagnostics;
using System.Numerics;
using Engine.Core.Actors;
using Engine.Core.Editor;
using Engine.Core.Importing;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;
using Xunit.Abstractions;

namespace Tests;

/// <summary>Builder without its window: everything it can do to a level.</summary>
public sealed class LevelEditorTests : IDisposable
{
    private const float Tick = 1f / Engine.Core.EngineInfo.TicksPerSecond;

    /// <summary>Counts forever, and keeps moving "mover" to wherever the count says.</summary>
    private const string Script = """
        (global long count 0)
        (script static real slow (sleep 1) 0.0)
        (script continuous counting (set count (+ count 1)) (object_set_position mover count 5 (slow)))
        (script startup late (sleep 100) (object_destroy "target"))
        """;

    private readonly string _folder = Directory.CreateTempSubdirectory("ring-editor-").FullName;
    private readonly StringWriter _log = new();
    private readonly ITestOutputHelper _report;
    private readonly TagWorkspace _workspace;

    public LevelEditorTests(ITestOutputHelper report)
    {
        _report = report;
        File.WriteAllText(Path.Combine(_folder, "rock.scenery"), """{ "tag": "scenery", "version": 1, "size": [2, 2, 2] }""");
        File.WriteAllText(Path.Combine(_folder, "ball.scenery"), """{ "tag": "scenery", "version": 1, "shape": "sphere" }""");
        File.WriteAllText(Path.Combine(_folder, "box.crate"), """{ "tag": "crate", "version": 1 }""");
        File.WriteAllText(Path.Combine(_folder, "weightless.physics_settings"),
            """{ "tag": "physics_settings", "version": 1, "gravity": 0 }""");
        _workspace = new TagWorkspace(new TagLibrary(_folder, TagTypes.Engine));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>With no gravity, so that things stay exactly where they are put.</summary>
    private LevelEditor NewLevel()
    {
        TagDocument document = _workspace.Create("level.scenario", out _)!;
        TagStructDefinition definition = document.Slot.Definition.Struct;
        TagField physics = definition.Fields.First(field => field.Name == "physics");
        TagSlot weightless = _workspace.Library.Load("weightless.physics_settings")!;
        document.Edit((Tag)definition.With(document.Slot.Tag, physics, physics.MakeReference(weightless)));
        return new LevelEditor(document, new TextScriptOutput(_log));
    }

    /// <summary>A rock, then crates called mover, target and spare, with a script using the first two.</summary>
    private LevelEditor NewScriptedLevel()
    {
        LevelEditor editor = NewLevel();
        Place(editor, "rock.scenery", Vector3.Zero, "");
        Place(editor, "box.crate", new Vector3(1, 0, 0), "mover");
        Place(editor, "box.crate", new Vector3(2, 0, 0), "target");
        Place(editor, "box.crate", new Vector3(3, 0, 0), "spare");
        SetField(editor, "script", Script.Replace("\"target\"", "target"));
        editor.Update(0);
        Assert.Equal("", _log.ToString());
        return editor;
    }

    private void Place(LevelEditor editor, string path, Vector3 position, string name)
    {
        Assert.Null(editor.Place(_workspace.Library.Load(path)!, position));
        TagStructDefinition definition = editor.Document.Slot.Definition.Struct;
        PlacedObject placed = editor.Selection!.Value;
        TagField field = definition.Fields.First(field => field.Name == placed.Block);
        TagStruct element = TagEdits.Set(field.Element!, editor.GetElement(placed)!, "name", name);
        var block = (ITagBlock)field.Get(editor.Document.Slot.Tag);
        SetField(editor, placed.Block, TagEdits.Replace(block, placed.Index, element));
    }

    private static void SetField(LevelEditor editor, string name, object value) =>
        editor.Document.Edit((Tag)TagEdits.Set(editor.Document.Slot.Definition.Struct, editor.Document.Slot.Tag, name, value));

    private static Vector3 Where(LevelEditor editor, string block, int index) =>
        editor.World.Objects.Get(editor.FindLive(new PlacedObject(block, index))).Position;

    private static void RunTo(LevelEditor editor, int tick)
    {
        while (editor.World.Tick < tick)
        {
            editor.Step();
        }
    }

    // ---- The Phase 5 exit goal ----

    [Theory]
    [InlineData("crates[3].position", "crates", 3, -1, -1)]
    [InlineData("trigger_volumes[2]", "trigger_volumes", 2, -1, -1)]
    [InlineData("encounters[1]", "", 0, 1, -1)]
    [InlineData("encounters[0].squads[2].count", "", 0, 0, 2)]
    [InlineData("encounters[0].squads[2].starting_locations[4].position", "starting_locations", 4, 0, 2)]
    [InlineData("encounters[1].platoons[0].happens_to", "", 0, 1, -1)]
    public void AFieldWithAProblem_LeadsToWhatItBelongsTo(string field, string block, int index, int encounter, int squad)
    {
        Assert.Equal(new PlacedObject(block, index, 0, encounter, squad), LevelEditor.FindPlace(field));
    }

    [Theory]
    [InlineData("")]
    [InlineData("script")]
    [InlineData("recordings[0].control_version")]
    public void AFieldOfNothingThatCanBeSelected_LeadsNowhere(string field)
    {
        Assert.Null(LevelEditor.FindPlace(field));
    }

    [Fact]
    public void PlaceSaveReloadReset_WithoutRestarting()
    {
        LevelEditor editor = NewLevel();
        Place(editor, "box.crate", new Vector3(1, 2, 3), "first");
        Place(editor, "box.crate", new Vector3(4, 5, 6), "second");
        editor.Update(0);
        Assert.Equal(2, editor.World.Objects.Count);
        editor.Document.Save();
        _workspace.Close(editor.Document);

        editor = new LevelEditor(_workspace.Open("level.scenario", out _)!, new TextScriptOutput(_log));
        Assert.Equal(new Vector3(4, 5, 6), Where(editor, "crates", 1));
        Assert.Null(editor.World.Evaluate("(object_destroy first)").Error);
        Assert.Null(editor.World.Evaluate("(object_set_position second 9 9 9)").Error);
        editor.Reset();
        Assert.Equal(new Vector3(1, 2, 3), Where(editor, "crates", 0));
        Assert.Equal(new Vector3(4, 5, 6), Where(editor, "crates", 1));
        Assert.False(editor.Document.IsDirty);
    }

    // ---- Editing a paused level ----

    [Fact]
    public void ListedObjects_HaveShortNames_AndSayWhichFolderTheyBelongIn()
    {
        LevelEditor editor = NewLevel();
        Place(editor, "rock.scenery", Vector3.Zero, "");
        Place(editor, "box.crate", Vector3.Zero, "first");
        Assert.Null(editor.PlaceStart(Vector3.Zero, 0));
        Assert.Equal(
            [("scenery", "rock", "rock.scenery"), ("crates", "first - box", "box.crate"), (LevelEditor.StartBlock, "player start 1", "")],
            editor.ListObjects().Select(item => (item.Placed.Block, item.Name, item.Tag)));

        // Builder sorts tags into folders by asking where each type is placed.
        Assert.Equal("crates", LevelEditor.FindBlock("crate"));
        Assert.Null(LevelEditor.FindBlock("scenario"));
        Assert.All(LevelEditor.PlaceableTypes, type => Assert.NotNull(LevelEditor.FindBlock(type)));
    }

    [Fact]
    public void Place_AddsEachTagToThePaletteOnce()
    {
        LevelEditor editor = NewLevel();
        foreach (string path in new[] { "box.crate", "rock.scenery", "box.crate", "ball.scenery", "rock.scenery" })
        {
            Place(editor, path, Vector3.Zero, "");
        }

        var scenario = (ScenarioTag)editor.Document.Slot.Tag;
        Assert.Equal(["rock.scenery", "ball.scenery"], scenario.SceneryPalette.Select(entry => entry.Scenery.Slot!.Path));
        Assert.Equal([0, 1, 0], scenario.Scenery.Select(item => item.Palette));
        Assert.Single(scenario.CratePalette);
        Assert.Empty(TagValidator.Validate(editor.Document.Slot));
    }

    [Fact]
    public void Dragging_IsOneUndo()
    {
        LevelEditor editor = NewLevel();
        Place(editor, "box.crate", Vector3.Zero, "a");
        for (int i = 1; i <= 10; i++)
        {
            editor.MoveSelected(new Vector3(i * 0.12345f, 0, 0), Quaternion.Identity, continues: i > 1);
            editor.Update(Tick);
        }

        Assert.Equal(new Vector3(1.234f, 0, 0), Where(editor, "crates", 0), (a, b) => Vector3.Distance(a, b) < 0.001f);
        editor.Document.Undo();
        editor.Update(0);
        Assert.Equal(Vector3.Zero, Where(editor, "crates", 0));
        editor.Document.Redo();
        editor.Update(0);
        Assert.Equal(1.234f, Where(editor, "crates", 0).X, 0.001f);
    }

    [Fact]
    public void Moving_DoesNotRewriteTheRotation()
    {
        LevelEditor editor = NewLevel();
        Place(editor, "box.crate", Vector3.Zero, "a");
        editor.MoveSelected(Vector3.Zero, Angles.ToQuaternion(new Vector3(40, 0, 0)), false);
        editor.Update(0);
        Vector3 before = ((ScenarioTag)editor.Document.Slot.Tag).Crates[0].Rotation;
        Assert.Equal(new Vector3(40, 0, 0), before);
        Assert.False(float.IsNegative(before.Y) || float.IsNegative(before.Z));
        for (int i = 0; i < 50; i++)
        {
            (Vector3 position, Quaternion rotation, _) = editor.GetSelected()!.Value;
            editor.MoveSelected(position + Vector3.UnitX, rotation, true);
            editor.Update(0);
        }

        Assert.Equal(before, ((ScenarioTag)editor.Document.Slot.Tag).Crates[0].Rotation);
    }

    [Fact]
    public void Duplicate_And_Delete_KeepTheRightObjects()
    {
        LevelEditor editor = NewScriptedLevel();
        editor.Selection = new PlacedObject("crates", 1);
        Assert.Null(editor.DuplicateSelected());
        editor.Update(0);
        Assert.Equal(new PlacedObject("crates", 2), editor.Selection);
        Assert.Equal(new Vector3(2.5f, 0, 0.5f), Where(editor, "crates", 2));
        Assert.Equal(5, editor.World.Objects.Count);
        Assert.Empty(TagValidator.Validate(editor.Document.Slot));

        editor.Selection = new PlacedObject("scenery", 0);
        editor.DeleteSelected();
        editor.Update(0);
        Assert.Null(editor.Selection);
        Assert.Equal(new Vector3(3, 0, 0), Where(editor, "crates", 3));
        Assert.Equal(4, editor.World.Objects.Count);
    }

    // ---- Editing a running level ----

    [Fact]
    public void RunningLevel_KeepsGoingThroughEdits()
    {
        LevelEditor editor = NewScriptedLevel();
        editor.IsRunning = true;
        RunTo(editor, 30);
        int before = editor.World.Scripts.GetGlobal(0).AsInteger;
        Assert.Equal(before, Where(editor, "crates", 0).X, 1.1f);

        // Adding and removing scenery changes every crate's number, while a script is holding one.
        Place(editor, "ball.scenery", new Vector3(7, 7, 7), "");
        editor.Step();
        editor.Selection = new PlacedObject("scenery", 0);
        editor.DeleteSelected();
        editor.Step();
        Assert.Equal(new Vector3(7, 7, 7), Where(editor, "scenery", 0));

        // Moving one object leaves the others where the scripts have taken them.
        editor.Selection = new PlacedObject("crates", 2);
        editor.MoveSelected(new Vector3(0, 0, 50), Quaternion.Identity, false);
        editor.Step();
        Assert.Equal(new Vector3(0, 0, 50), Where(editor, "crates", 2));
        Assert.True(Vector3.Distance(new Vector3(2, 0, 0), Where(editor, "crates", 1)) < 0.01f);
        RunTo(editor, 99);
        Assert.Equal(50, editor.World.Scripts.GetGlobal(0).AsInteger, 1.0);
        Assert.Equal(50, Where(editor, "crates", 0).X, 2f);

        // The sleeping script still wakes on time, and still means the same object.
        RunTo(editor, 102);
        Assert.True(editor.FindLive(new PlacedObject("crates", 1)).IsNone);
        Assert.Equal(3, editor.World.Objects.Count);
        Assert.Equal("", _log.ToString());
    }

    [Fact]
    public void Dragging_DoesNotStopTime()
    {
        LevelEditor editor = NewScriptedLevel();
        editor.IsRunning = true;
        editor.Selection = new PlacedObject("crates", 2);
        for (int i = 0; i < 300; i++)
        {
            editor.MoveSelected(new Vector3(0, 0, i), Quaternion.Identity, i > 0);
            editor.Update(1 / 300f);
        }

        Assert.InRange(editor.World.Tick, 58, 61);
    }

    [Fact]
    public void ObjectsRemovedByScripts_StayGoneThroughOtherEdits()
    {
        LevelEditor editor = NewScriptedLevel();
        RunTo(editor, 10);
        editor.World.Evaluate("(object_destroy spare)");
        Place(editor, "box.crate", new Vector3(9, 9, 9), "extra");
        editor.Step();
        Assert.True(editor.FindLive(new PlacedObject("crates", 2)).IsNone);
        Assert.False(editor.FindLive(new PlacedObject("crates", 3)).IsNone);

        // It can still be selected and moved, ready for the next reset.
        editor.Selection = new PlacedObject("crates", 2);
        Assert.Equal(new Vector3(3, 0, 0), editor.GetSelected()!.Value.Position);
        editor.MoveSelected(new Vector3(3, 3, 3), Quaternion.Identity, false);
        editor.Reset();
        Assert.Equal(new Vector3(3, 3, 3), Where(editor, "crates", 2));
    }

    [Fact]
    public void RemovingSomethingTheScriptNeeds_IsReportedOnce_AndUndoMendsIt()
    {
        LevelEditor editor = NewScriptedLevel();
        RunTo(editor, 10);
        editor.Selection = new PlacedObject("crates", 1);
        editor.DeleteSelected();
        editor.Step();
        Assert.Contains("no object called 'target'", _log.ToString());
        Assert.Contains("stopped until that is fixed", _log.ToString());

        // Further edits say nothing new, even though the script is still broken.
        int length = _log.ToString().Length;
        editor.Selection = new PlacedObject("crates", 0);
        for (int i = 0; i < 5; i++)
        {
            editor.MoveSelected(new Vector3(0, i, 0), Quaternion.Identity, i > 0);
            editor.Step();
        }

        Assert.Equal(length, _log.ToString().Length);
        editor.Document.Undo();
        editor.Document.Undo();
        editor.Step();
        editor.Step();
        Assert.Contains("started again", _log.ToString());
        Assert.True(editor.World.Scripts.GetGlobal(0).AsInteger > 0);
    }

    [Fact]
    public void SavesFromBeforeAnEdit_AreRefused()
    {
        LevelEditor editor = NewScriptedLevel();
        RunTo(editor, 10);
        var save = new byte[editor.World.SnapshotSize];
        editor.World.Save(save);
        editor.Selection = new PlacedObject("crates", 2);
        editor.MoveSelected(Vector3.One, Quaternion.Identity, false);
        editor.Step();
        Assert.False(editor.World.TryRestore(save));
    }

    [Fact]
    public void FullLevel_RefusesMore_AndEditsStayQuick()
    {
        LevelEditor editor = NewLevel();
        Place(editor, "rock.scenery", Vector3.Zero, "");
        TagField field = editor.Document.Slot.Definition.Struct.Fields.First(field => field.Name == "scenery");
        TagStruct rock = editor.GetElement(new PlacedObject("scenery", 0))!;
        SetField(editor, "scenery", field.EmptyBlock!.With(Enumerable.Range(0, GameState.MaxObjects)
            .Select(i => TagEdits.Set(field.Element!, rock, "position", new Vector3(i, 0, 0)))));
        editor.Step();
        Assert.Equal(GameState.MaxObjects, editor.World.Objects.Count);
        Assert.Contains("full", editor.Place(_workspace.Library.Load("box.crate")!, Vector3.Zero));

        editor.Selection = new PlacedObject("scenery", 1000);
        double best = double.MaxValue;
        for (int i = 0; i < 20; i++)
        {
            long start = Stopwatch.GetTimestamp();
            editor.MoveSelected(new Vector3(0, i, 0), Quaternion.Identity, i > 0);
            editor.Update(0);
            best = Math.Min(best, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }

        _report.WriteLine($"Moving one of {GameState.MaxObjects} objects took {best:F1} ms.");
        Assert.Equal(new Vector3(0, 19, 0), Where(editor, "scenery", 1000));
    }

    // ---- Playing inside the editor ----

    private LevelEditor NewPlayableLevel()
    {
        File.WriteAllText(Path.Combine(_folder, "man.biped"), """{ "tag": "biped", "version": 1 }""");
        LevelEditor editor = NewLevel();
        TagField player = editor.Document.Slot.Definition.Struct.Fields.First(field => field.Name == "player");
        SetField(editor, "player", player.MakeReference(_workspace.Library.Load("man.biped")));
        return editor;
    }

    [Fact]
    public void Possess_PrefersTheSelectedBiped_ThenThePlayers_ThenMakesOne()
    {
        LevelEditor editor = NewPlayableLevel();
        Assert.Null(editor.Possess(new Vector3(9, 9, 9), Quaternion.Identity));
        DatumHandle made = editor.World.Player.Biped;
        Assert.Equal(new Vector3(9, 9, 9), editor.World.Objects.Get(made).Position);
        Assert.Null(editor.Possess(Vector3.Zero, Quaternion.Identity));
        Assert.Equal(made, editor.World.Player.Biped);

        editor.Step();
        Place(editor, "man.biped", new Vector3(3, 0, 0), "chosen");
        Assert.Null(editor.Possess(Vector3.Zero, Quaternion.Identity));
        Assert.Equal(editor.FindLive(new PlacedObject("bipeds", 0)), editor.World.Player.Biped);

        // Selecting something that is not a biped changes nothing.
        Place(editor, "box.crate", new Vector3(5, 0, 0), "");
        Assert.Null(editor.Possess(Vector3.Zero, Quaternion.Identity));
        Assert.Equal(editor.FindLive(new PlacedObject("bipeds", 0)), editor.World.Player.Biped);
    }

    [Fact]
    public void Possess_ExplainsWhenThereIsNobody()
    {
        LevelEditor editor = NewLevel();
        Assert.Contains("Select a biped", editor.Possess(Vector3.Zero, Quaternion.Identity));
        Assert.True(editor.World.Player.Biped.IsNone);
    }

    [Fact]
    public void PlayerStarts_AreEditedLikeObjects_ButNeverExist()
    {
        LevelEditor editor = NewPlayableLevel();
        Assert.Null(editor.PlaceStart(new Vector3(4, 1, 0), 90));
        editor.Update(0);
        Assert.Equal(new PlacedObject("player_starts", 0), editor.Selection);
        Assert.Equal(1, editor.World.Objects.Count);
        Assert.Equal(new Vector3(4, 1, 0), editor.World.Objects.Get(editor.World.Player.Biped).Position);

        editor.MoveSelected(new Vector3(6, 1, 0), Angles.ToQuaternion(new Vector3(90, 0, 0)), false);
        Assert.Null(editor.DuplicateSelected());
        editor.Update(0);
        var scenario = (ScenarioTag)editor.Document.Slot.Tag;
        Assert.Equal([new Vector3(6, 1, 0), new Vector3(6.5f, 1, 0.5f)], scenario.PlayerStarts.Select(start => start.Position));
        Assert.Equal(new Vector3(90, 0, 0), scenario.PlayerStarts[1].Rotation);
        Assert.Contains(editor.ListObjects(), item => item.Name == "player start 2");
        editor.DeleteSelected();
        editor.Update(0);
        Assert.Single(((ScenarioTag)editor.Document.Slot.Tag).PlayerStarts);
    }

    [Fact]
    public void Decals_ArePutOnASurface_FacingTheWayItDoes_AndAreEditedLikeObjects()
    {
        File.WriteAllText(Path.Combine(_folder, "sign.decal"), """{ "tag": "decal", "version": 1 }""");
        File.WriteAllText(Path.Combine(_folder, "stain.decal"), """{ "tag": "decal", "version": 1 }""");
        LevelEditor editor = NewLevel();
        TagSlot sign = _workspace.Library.Load("sign.decal")!;
        Assert.Null(editor.PlaceDecal(sign, new Vector3(1, 0, 2), Vector3.UnitY));
        Assert.Null(editor.PlaceDecal(sign, new Vector3(4, 1.5f, 0), -Vector3.UnitX));
        Assert.Null(editor.PlaceDecal(_workspace.Library.Load("stain.decal")!, new Vector3(0, 3, 0), -Vector3.UnitY));
        editor.Update(0);

        // One palette entry for each kind, however many are placed.
        var scenario = (ScenarioTag)editor.Document.Slot.Tag;
        Assert.Equal(["sign.decal", "stain.decal"], scenario.DecalPalette.Select(entry => entry.Decal.Slot!.Path));
        Assert.Equal([0, 0, 1], scenario.Decals.Select(decal => decal.Palette));

        // Each faces out of what it was put on: a floor, a wall, a ceiling.
        Vector3[] faces = [.. scenario.Decals.Select(decal => Vector3.Transform(-Vector3.UnitZ, Angles.ToQuaternion(decal.Rotation)))];
        Assert.Equal(Vector3.UnitY, faces[0], (a, b) => Vector3.Distance(a, b) < 0.001f);
        Assert.Equal(-Vector3.UnitX, faces[1], (a, b) => Vector3.Distance(a, b) < 0.001f);
        Assert.Equal(-Vector3.UnitY, faces[2], (a, b) => Vector3.Distance(a, b) < 0.001f);

        // Nothing is made from one, and it is listed with what it is.
        Assert.Equal(0, editor.World.Objects.Count);
        Assert.Equal(new PlacedObject("decals", 2), editor.Selection);
        Assert.True(LevelEditor.IsMarker(editor.Selection!.Value));
        Assert.Contains(editor.ListObjects(), item => item is { Name: "decal 2 - sign", Tag: "sign.decal" });
        Assert.Equal(new Vector3(0, 3, 0), editor.GetSelected()!.Value.Position);
        Assert.Same(scenario, editor.World.Level.Scenario);

        // Moved, turned, copied and removed like anything else.
        editor.Selection = new PlacedObject("decals", 1);
        editor.MoveSelected(new Vector3(4, 2, 1), Angles.ToQuaternion(new Vector3(90, 0, 45)), false);
        Assert.Null(editor.DuplicateSelected());
        scenario = (ScenarioTag)editor.Document.Slot.Tag;
        Assert.Equal(4, scenario.Decals.Count);
        Assert.Equal((new Vector3(4, 2, 1), new Vector3(90, 0, 45)), (scenario.Decals[1].Position, scenario.Decals[1].Rotation));
        Assert.Equal(new Vector3(4.5f, 2, 1.5f), scenario.Decals[2].Position);
        editor.DeleteSelected();
        Assert.Equal(3, ((ScenarioTag)editor.Document.Slot.Tag).Decals.Count);

        // Only a decal can be placed as one.
        Assert.Contains("is not a decal", editor.PlaceDecal(_workspace.Library.Load("rock.scenery")!, Vector3.Zero, Vector3.UnitY));

        // Saved with the level.
        editor.Save();
        var saved = (ScenarioTag)new TagLibrary(_folder, TagTypes.Engine).Load("level.scenario")!.Tag;
        Assert.Equal(3, saved.Decals.Count);
        Assert.Equal("sign.decal", saved.DecalPalette[saved.Decals[1].Palette].Decal.Slot!.Path);
    }

    [Fact]
    public void FogPlanes_ArePlacedOverAPlace_AndAreEditedLikeObjects()
    {
        File.WriteAllText(Path.Combine(_folder, "mist.fog"), """{ "tag": "fog", "version": 1 }""");
        LevelEditor editor = NewLevel();
        Assert.Null(editor.PlaceFogPlane(_workspace.Library.Load("mist.fog")!, new Vector3(3, 1.5f, 4)));
        editor.Update(0);
        var scenario = (ScenarioTag)editor.Document.Slot.Tag;
        FogPlane plane = Assert.Single(scenario.FogPlanes);
        Assert.Equal(("mist.fog", new Vector3(3, 1.5f, 4), 20f, 20f), (plane.Fog.Slot!.Path, plane.Position, plane.Width, plane.Length));
        Assert.Equal(new PlacedObject("fog_planes", 0), editor.Selection);
        Assert.True(LevelEditor.IsMarker(editor.Selection!.Value));
        Assert.Contains(editor.ListObjects(), item => item is { Name: "fog plane 1 - mist", Tag: "mist.fog" });
        Assert.Equal(0, editor.World.Objects.Count);

        // Its handles are as wide and as long as it is, and level.
        Assert.Equal((new Vector3(3, 1.5f, 4), new Vector3(20, 0.05f, 20)), (editor.GetSelected()!.Value.Position, editor.GetSelected()!.Value.Size));
        editor.MoveSelected(new Vector3(5, 2, 4), Angles.ToQuaternion(new Vector3(45, 0, 0)), false);
        plane = ((ScenarioTag)editor.Document.Slot.Tag).FogPlanes[0];
        Assert.Equal((new Vector3(5, 2, 4), new Vector3(45, 0, 0)), (plane.Position, plane.Rotation));
        Assert.Null(editor.DuplicateSelected());
        Assert.Equal(2, ((ScenarioTag)editor.Document.Slot.Tag).FogPlanes.Count);
        editor.DeleteSelected();
        Assert.Single(((ScenarioTag)editor.Document.Slot.Tag).FogPlanes);
        Assert.Contains("is not a fog", editor.PlaceFogPlane(_workspace.Library.Load("rock.scenery")!, Vector3.Zero));
    }

    [Fact]
    public void Conversations_AreAddedCopiedAndRemoved_AndAreNotAnywhere()
    {
        LevelEditor editor = NewLevel();
        Assert.Null(editor.AddConversation());
        Assert.Null(editor.AddConversation());
        var scenario = (ScenarioTag)editor.Document.Slot.Tag;
        Assert.Equal(["conversation_1", "conversation_2"], scenario.AiConversations.Select(talk => talk.Name));
        Assert.Equal(new PlacedObject("ai_conversations", 1), editor.Selection);
        Assert.True(LevelEditor.IsMarker(editor.Selection!.Value));
        Assert.Contains(editor.ListObjects(), item => item.Name == "conversation_1 - 0 lines");

        // It has no place, so there is nothing to move it by, and moving it does nothing.
        Assert.Null(editor.GetSelected());
        editor.MoveSelected(new Vector3(1, 2, 3), Quaternion.Identity, false);
        Assert.Same(scenario, editor.Document.Slot.Tag);

        // A copy gets a name of its own, and goes after the one it was made from.
        editor.Selection = new PlacedObject("ai_conversations", 0);
        Assert.Null(editor.DuplicateSelected());
        scenario = (ScenarioTag)editor.Document.Slot.Tag;
        Assert.Equal(["conversation_1", "conversation_3", "conversation_2"], scenario.AiConversations.Select(talk => talk.Name));
        Assert.Equal(new PlacedObject("ai_conversations", 1), editor.Selection);

        // The running level knows them as soon as they are made, so the console can name one.
        editor.Update(0);
        Assert.Null(editor.World.Evaluate("(ai_conversation_status conversation_3)").Error);

        editor.DeleteSelected();
        editor.Update(0);
        Assert.Equal(["conversation_1", "conversation_2"], ((ScenarioTag)editor.Document.Slot.Tag).AiConversations.Select(talk => talk.Name));
        Assert.NotNull(editor.World.Evaluate("(ai_conversation_status conversation_3)").Error);
    }

    [Fact]
    public void EditingWhilePlaying_LeavesThePlayerAlone()
    {
        LevelEditor editor = NewPlayableLevel();
        Place(editor, "box.crate", new Vector3(20, 0, 0), "");
        editor.PlaceStart(Vector3.Zero, 0);
        editor.IsRunning = true;
        var forward = PlayerInput.From(Vector2.UnitY, 0, 0, PlayerButtons.None);
        editor.Update(Tick * 1.5f, () => forward);
        DatumHandle player = editor.World.Player.Biped;
        for (int i = 0; i < 60; i++)
        {
            editor.Selection = new PlacedObject("crates", 0);
            editor.MoveSelected(new Vector3(20, i, 0), Quaternion.Identity, i > 0);
            editor.Update(Tick, () => forward);
        }

        Assert.Equal(player, editor.World.Player.Biped);
        Assert.True(editor.World.Objects.Get(player).Position.Z < -0.5f);
        Assert.Equal(59, editor.World.Objects.Get(editor.FindLive(new PlacedObject("crates", 0))).Position.Y, 0.01f);
    }

    [Fact]
    public void GeneratingPathfinding_IsSavedWithTheLevel_AndTroopersGoWhereTheyAreSent()
    {
        File.WriteAllText(Path.Combine(_folder, "floor.scenery"), """{ "tag": "scenery", "version": 1, "size": [40, 1, 40] }""");
        File.WriteAllText(Path.Combine(_folder, "trooper.biped"), """{ "tag": "biped", "version": 1 }""");
        TagDocument document = _workspace.Create("walk.scenario", out _)!;
        var editor = new LevelEditor(document, new TextScriptOutput(_log));
        Assert.Throws<ImportException>(() => editor.GeneratePathfinding(_workspace));
        Place(editor, "floor.scenery", new Vector3(0, -0.5f, 0), "");
        Place(editor, "trooper.biped", new Vector3(0, 0.96f, 0), "walker");
        Assert.True(editor.NeedsPathfinding);
        Assert.Contains("Generate Pathfinding", editor.WalkSelected(new Vector3(8, 0, 0)));

        Assert.Empty(editor.GeneratePathfinding(_workspace));
        Assert.False(editor.NeedsPathfinding);
        Assert.Contains("Nobody can stand there", editor.WalkSelected(new Vector3(100, 0, 0)));
        Assert.Null(editor.WalkSelected(new Vector3(8, 0, 0)));
        Assert.True(editor.IsRunning);
        RunTo(editor, 40);

        // A rock lands in its way while it walks. It goes around, once pathfinding knows about the rock.
        PlacedObject walker = editor.Selection!.Value;
        Place(editor, "rock.scenery", new Vector3(5.5f, 1, 0), "");
        Assert.True(editor.NeedsPathfinding);
        Assert.Empty(editor.GeneratePathfinding(_workspace));
        RunTo(editor, 260);
        Assert.Equal(WalkState.Arrived, editor.World.Navigation.Get(editor.FindLive(walker)).State);
        Assert.True(Vector3.Distance(new Vector3(8, 0.95f, 0), editor.World.Objects.Get(editor.FindLive(walker)).Position) < 0.5f);

        Assert.True(editor.IsDirty);
        editor.Save();
        Assert.False(editor.IsDirty);
        var library = new TagLibrary(_folder, TagTypes.Engine);
        Assert.Empty(library.ValidateAll());
        Assert.NotNull(Level.Load(library.Load("walk.scenario")!).Scenario.Navmesh.Tag!.Mesh);

        // Once for the rock's name, and once for the rock.
        editor.Document.Undo();
        Assert.False(editor.NeedsPathfinding);
        editor.Document.Undo();
        Assert.True(editor.NeedsPathfinding);
    }

    [Fact]
    public void FlightHints_AreDrawnPointByPoint_AndAHintWithNoPointsLeftIsGone()
    {
        LevelEditor editor = NewLevel();

        // With nothing of the kind selected, a click starts a hint. Each click after that goes on from the point selected.
        Assert.Null(editor.PlaceFlightPoint(new Vector3(0, 2, 0)));
        Assert.Equal(new PlacedObject("points", 0, Hint: 0), editor.Selection);
        Assert.Null(editor.PlaceFlightPoint(new Vector3(4, 2, 0)));
        Assert.Null(editor.PlaceFlightPoint(new Vector3(8, 2, 0)));
        Assert.Equal(new PlacedObject("points", 2, Hint: 0), editor.Selection);
        Assert.Equal(
            ["flight hint 1 point 1", "flight hint 1 point 2", "flight hint 1 point 3"], editor.ListObjects().Select(item => item.Name));
        Assert.True(LevelEditor.IsMarker(editor.Selection!.Value));

        // One goes in after whichever is selected, so a line can be given a bend in the middle.
        editor.Selection = new PlacedObject("points", 0, Hint: 0);
        Assert.Null(editor.PlaceFlightPoint(new Vector3(2, 5, 0)));
        FlightHint hint = Assert.Single(((ScenarioTag)editor.Document.Slot.Tag).FlightHints);
        Assert.Equal(
            [new Vector3(0, 2, 0), new Vector3(2, 5, 0), new Vector3(4, 2, 0), new Vector3(8, 2, 0)], hint.Points.Select(point => point.Position));

        // It moves like anything else, and keeps no facing.
        editor.MoveSelected(new Vector3(2, 6, 1), Quaternion.CreateFromYawPitchRoll(1, 0, 0), continues: false);
        Assert.Equal(new Vector3(2, 6, 1), editor.GetSelected()!.Value.Position);
        Assert.Equal(new Vector3(2, 6, 1), ((ScenarioTag)editor.Document.Slot.Tag).FlightHints[0].Points[1].Position);

        // With something else selected, a click starts another hint.
        editor.Selection = null;
        Assert.Null(editor.PlaceFlightPoint(new Vector3(0, 2, 9)));
        Assert.Equal(new PlacedObject("points", 0, Hint: 1), editor.Selection);
        Assert.Equal(2, ((ScenarioTag)editor.Document.Slot.Tag).FlightHints.Count);

        // Deleting its only point takes the hint with it. Undo brings both back.
        editor.DeleteSelected();
        Assert.Single(((ScenarioTag)editor.Document.Slot.Tag).FlightHints);
        editor.Document.Undo();
        Assert.Equal(2, ((ScenarioTag)editor.Document.Slot.Tag).FlightHints.Count);

        // A hint is full at sixteen points, and says so.
        editor.Selection = new PlacedObject("points", 0, Hint: 1);
        for (int i = 1; i < ScenarioTag.MaxFlightHintPoints; i++)
        {
            Assert.Null(editor.PlaceFlightPoint(new Vector3(i, 2, 9)));
        }

        Assert.Contains("16 points", editor.PlaceFlightPoint(new Vector3(20, 2, 9)));
    }

    [Fact]
    public void Jumps_HaveTwoEndsToMove()
    {
        LevelEditor editor = NewLevel();
        Assert.Null(editor.PlaceJump(new Vector3(1, 0, 1), new Vector3(4, 1, 1)));
        Assert.Equal(new PlacedObject("jump_hints", 0, 1), editor.Selection);
        Assert.Equal(["jump 1 start", "jump 1 end"], editor.ListObjects().Select(item => item.Name));
        editor.MoveSelected(new Vector3(5, 1, 1), Quaternion.Identity, continues: false);
        editor.Selection = new PlacedObject("jump_hints", 0);
        editor.MoveSelected(new Vector3(0, 0, 1), Quaternion.Identity, continues: false);
        JumpHint jump = Assert.Single(((ScenarioTag)editor.Document.Slot.Tag).JumpHints);
        Assert.Equal((new Vector3(0, 0, 1), new Vector3(5, 1, 1)), (jump.Start, jump.End));
        Assert.Equal(jump.Start, editor.GetSelected()!.Value.Position);

        Assert.Null(editor.DuplicateSelected());
        Assert.Equal(2, ((ScenarioTag)editor.Document.Slot.Tag).JumpHints.Count);
        editor.DeleteSelected();
        Assert.Single(((ScenarioTag)editor.Document.Slot.Tag).JumpHints);
        editor.Update(0);
        Assert.Equal(0, editor.World.Objects.Count);
    }

    [Fact]
    public void Actors_ArePlacedInSquads_AndKeepTheirMindsThroughEdits()
    {
        File.WriteAllText(Path.Combine(_folder, "floor.scenery"), """{ "tag": "scenery", "version": 1, "size": [40, 1, 40] }""");
        File.WriteAllText(Path.Combine(_folder, "body.biped"), """{ "tag": "biped", "version": 1, "height": 1.5 }""");
        File.WriteAllText(Path.Combine(_folder, "mind.actor"), """{ "tag": "actor", "version": 1 }""");
        foreach (string rank in (ReadOnlySpan<string>)["minor", "major"])
        {
            File.WriteAllText(Path.Combine(_folder, rank + ".actor_variant"),
                """{ "tag": "actor_variant", "version": 1, "actor_definition": "mind.actor", "unit": "body.biped" }""");
        }

        TagDocument document = _workspace.Create("guards.scenario", out _)!;
        var editor = new LevelEditor(document, new TextScriptOutput(_log));
        Place(editor, "floor.scenery", new Vector3(0, -0.5f, 0), "");
        int yard = editor.AddEncounter();
        int gate = editor.AddSquad(yard);
        Assert.Equal((0, 0), (yard, gate));
        Assert.Null(editor.PlaceActor(_workspace.Library.Load("minor.actor_variant"), yard, gate, new Vector3(0, 0.76f, 0), 0));
        Assert.Null(editor.PlaceActor(_workspace.Library.Load("major.actor_variant"), yard, gate, new Vector3(4, 0.76f, 0), 90));
        Assert.Equal(1.5f, editor.GetSelected()!.Value.Size.Y);

        // The first actor decides what the squad is made of. The second is marked as the exception.
        Squad squad = ((ScenarioTag)document.Slot.Tag).Encounters[0].Squads[0];
        Assert.Equal(("encounter_1", "squad_1"), (((ScenarioTag)document.Slot.Tag).Encounters[0].Name, squad.Name));
        Assert.Equal((0, 2), (squad.ActorType, squad.Count));
        Assert.Equal([-1, 1], squad.StartingLocations.Select(start => start.ActorType));
        Assert.Equal(90, squad.StartingLocations[1].Facing);
        Assert.Empty(TagValidator.Validate(document.Slot));

        PlacedObject first = new(LevelEditor.StartingLocationBlock, 0, 0, yard, gate);
        PlacedObject second = first with { Index = 1 };
        Assert.Equal(second, editor.Selection);
        Assert.Equal(
            ["encounter_1/squad_1 1 - minor", "encounter_1/squad_1 2 - major"],
            editor.ListObjects().Where(item => item.Placed.Encounter == yard).Select(item => item.Name));
        RunTo(editor, 30);
        Assert.Equal("minor.actor_variant", Variant(first));
        Assert.Equal("major.actor_variant", Variant(second));
        Assert.Equal(second, editor.FindPlaced(editor.FindLive(second)));

        // Wake the second one up, then remove the first. The second carries on, under a new number.
        World world = editor.World;
        DatumHandle survivor = editor.FindLive(second);
        world.Bipeds.Hurt(survivor, 1, Vector3.Zero, DatumHandle.None);
        editor.Selection = first;
        editor.DeleteSelected();
        editor.Update(0);
        Assert.Equal(1, ((ScenarioTag)document.Slot.Tag).Encounters[0].Squads[0].Count);
        Assert.Equal(survivor, editor.FindLive(first));
        Assert.Equal("major.actor_variant", Variant(first));
        Assert.Equal(Alertness.Guard, world.Actors.Get(survivor).Alertness);

        // Moving it moves where it belongs, and turning it only changes which way it faces.
        editor.Selection = first;
        editor.MoveSelected(new Vector3(8, 0.76f, 3), Angles.ToQuaternion(new Vector3(45, 0, 0)), continues: false);
        editor.Update(0);
        Assert.Equal(8, world.At(world.Actors.Get(survivor).Post).X);
        Assert.Equal(45, ((StartingLocation)editor.GetElement(first)!).Facing, 0.01f);

        // Giving it another rank makes it someone new.
        TagStructDefinition definition = document.Slot.Definition.Struct;
        TagField encounters = definition.Fields.First(field => field.Name == "encounters");
        TagField squads = encounters.Element!.Fields.First(field => field.Name == "squads");
        TagField starts = squads.Element!.Fields.First(field => field.Name == "starting_locations");
        var encounterBlock = (ITagBlock)encounters.Get(document.Slot.Tag);
        var squadBlock = (ITagBlock)squads.Get(encounterBlock[0]);
        var startBlock = (ITagBlock)starts.Get(squadBlock[0]);
        TagStruct changed = TagEdits.Set(starts.Element!, startBlock[0], "actor_type", 0);
        changed = TagEdits.Set(squads.Element, squadBlock[0], "starting_locations", TagEdits.Replace(startBlock, 0, changed));
        changed = TagEdits.Set(encounters.Element, encounterBlock[0], "squads", TagEdits.Replace(squadBlock, 0, changed));
        SetField(editor, "encounters", TagEdits.Replace(encounterBlock, 0, changed));
        editor.Update(0);
        Assert.False(world.Objects.Exists(survivor));
        Assert.Equal("minor.actor_variant", Variant(first));
        Assert.Equal(Alertness.NonCombat, world.Actors.Get(editor.FindLive(first)).Alertness);

        string Variant(PlacedObject placed) =>
            editor.World.Level.Actors[editor.World.Actors.Get(editor.FindLive(placed)).Variant - 1].Path;
    }

    [Fact]
    public void RemovingASquadOrPlatoon_KeepsTheOthersPointingAtTheRightOnes()
    {
        LevelEditor editor = NewLevel();
        int yard = editor.AddEncounter();
        for (int i = 0; i < 3; i++)
        {
            Assert.Equal(i, editor.AddSquad(yard));
            Assert.Equal(i, editor.AddPlatoon(yard));
            editor.SetSquad(yard, i, "platoon", i);
            editor.SetPlatoon(yard, i, "maneuver_when", PlatoonCondition.Dead50);
        }

        editor.SetSquad(yard, 0, "maneuver_to_squad", 2);
        editor.SetSquad(yard, 2, "maneuver_to_squad", 1);
        editor.SetPlatoon(yard, 0, "maneuver_happens_to", 2);
        editor.SetPlatoon(yard, 2, "maneuver_happens_to", 1);
        Encounter Now() => ((ScenarioTag)editor.Document.Slot.Tag).Encounters[yard];

        editor.DeleteGroup(yard, 1);
        Assert.Equal([1, -1], Now().Squads.Select(squad => squad.ManeuverToSquad));
        editor.DeletePlatoon(yard, 1);
        Assert.Equal(["platoon_1", "platoon_3"], Now().Platoons.Select(platoon => platoon.Name));
        Assert.Equal([0, 1], Now().Squads.Select(squad => squad.Platoon));
        Assert.Equal([1, -1], Now().Platoons.Select(platoon => platoon.ManeuverHappensTo));

        // The last one was for the platoon that is gone. It must not start happening to itself instead.
        Assert.Equal([PlatoonCondition.Dead50, PlatoonCondition.Never], Now().Platoons.Select(platoon => platoon.ManeuverWhen));
        editor.Document.Undo();
        Assert.Equal(3, Now().Platoons.Count);
        Assert.Empty(TagValidator.Validate(editor.Document.Slot));
    }

    [Fact]
    public void SquadSettings_CanBeChanged_AndDoubtfulOnesAreNoted()
    {
        File.WriteAllText(Path.Combine(_folder, "body.biped"), """{ "tag": "biped", "version": 1 }""");
        File.WriteAllText(Path.Combine(_folder, "guard.actor_variant"), """{ "tag": "actor_variant", "version": 1, "unit": "body.biped" }""");
        LevelEditor editor = NewLevel();
        int yard = editor.AddEncounter();
        int gate = editor.AddSquad(yard);
        Encounter Now() => ((ScenarioTag)editor.Document.Slot.Tag).Encounters[yard];
        Assert.Empty(LevelEditor.FindSquadNotes(Now()));
        Assert.Null(editor.FindSquadActor(Now().Squads[gate]));

        TagSlot guard = _workspace.Library.Load("guard.actor_variant")!;
        Assert.Null(editor.SetSquadActor(yard, gate, guard));
        Assert.Same(guard, editor.FindSquadActor(Now().Squads[gate]));
        editor.SetEncounter(yard, "team_index", Team.Enemy);
        editor.SetSquad(yard, gate, "attacking", PositionGroups.A | PositionGroups.C);
        editor.SetSquad(yard, gate, "initial_state", SquadState.MovingLoop);
        editor.SetSquad(yard, gate, "return_state", SquadState.Guarding);
        Assert.Equal(Team.Enemy, Now().TeamIndex);
        Assert.Null(editor.PlaceFiringPosition(yard, Vector3.Zero, PositionGroup.A));
        Assert.Equal(
            [
                (gate, "uses positions C, but none are placed"),
                (gate, "is told to walk a route, but has no move positions"),
                (gate, "is told to guard, but has no positions to guard at"),
            ],
            LevelEditor.FindSquadNotes(Now()));

        // A drag is one step to undo.
        editor.SetSquad(yard, gate, "count", 2);
        editor.SetSquad(yard, gate, "count", 3, continues: true);
        editor.Document.Undo();
        Assert.Equal(0, Now().Squads[gate].Count);
    }

    [Fact]
    public void Squads_GetMovePositions_Copies_AndCanBeRemoved()
    {
        File.WriteAllText(Path.Combine(_folder, "body.biped"), """{ "tag": "biped", "version": 1 }""");
        File.WriteAllText(Path.Combine(_folder, "guard.actor_variant"), """{ "tag": "actor_variant", "version": 1, "unit": "body.biped" }""");
        LevelEditor editor = NewLevel();
        TagSlot guard = _workspace.Library.Load("guard.actor_variant")!;
        int yard = editor.AddEncounter();
        int other = editor.AddEncounter();
        int gate = editor.AddSquad(yard);
        int back = editor.AddSquad(yard);
        Assert.Equal((0, 1, 0, 1), (yard, other, gate, back));
        Assert.Null(editor.PlaceActor(guard, yard, back, new Vector3(1, 1, 1), 0));
        Assert.Null(editor.PlaceMovePosition(yard, back, new Vector3(5, 0, 5), 180));
        PlacedObject move = new(LevelEditor.MovePositionBlock, 0, 0, yard, back);
        Assert.Equal(move, editor.Selection);
        Assert.True(LevelEditor.IsMarker(move));
        Assert.Equal(new Vector3(5, 0, 5), editor.GetSelected()!.Value.Position);
        Assert.Equal([("encounters", 0), ("squads", 1), ("move_positions", 0)], LevelEditor.FindPath(move));

        // A copy lands beside the original, in the same squad.
        Assert.Null(editor.DuplicateSelected());
        Assert.Equal(move with { Index = 1 }, editor.Selection);
        editor.Selection = new PlacedObject(LevelEditor.StartingLocationBlock, 0, 0, yard, back);
        Assert.Null(editor.DuplicateSelected());
        Squad squad = ((ScenarioTag)editor.Document.Slot.Tag).Encounters[yard].Squads[back];
        Assert.Equal((2, 2, 2), (squad.Count, squad.StartingLocations.Count, squad.MovePositions.Count));
        editor.Update(0);
        Assert.Equal(2, editor.World.Objects.Count);

        // One undo takes back the whole of the last edit, however deep in the level it was.
        editor.Document.Undo();
        squad = ((ScenarioTag)editor.Document.Slot.Tag).Encounters[yard].Squads[back];
        Assert.Equal((1, 1), (squad.Count, squad.StartingLocations.Count));
        Assert.Null(editor.GetElement(new PlacedObject(LevelEditor.StartingLocationBlock, 1, 0, yard, back)));

        // Removing a squad or an encounter takes everything in it along.
        editor.Selection = move;
        editor.DeleteGroup(yard, gate);
        Assert.Null(editor.Selection);
        Assert.Single(((ScenarioTag)editor.Document.Slot.Tag).Encounters[yard].Squads);
        editor.DeleteGroup(yard, -1);
        editor.Update(0);
        Assert.Equal(["encounter_2"], ((ScenarioTag)editor.Document.Slot.Tag).Encounters.Select(encounter => encounter.Name));
        Assert.Equal(0, editor.World.Objects.Count);
        Assert.Null(editor.GetElement(move));
        Assert.Empty(TagValidator.Validate(editor.Document.Slot));
    }

    /// <summary>What a palette entry refers to can change too, and then its objects have to be made again.</summary>
    [Fact]
    public void ChangingAPaletteEntry_ReplacesItsObjects()
    {
        LevelEditor editor = NewScriptedLevel();
        RunTo(editor, 5);
        TagField palette = editor.Document.Slot.Definition.Struct.Fields.First(field => field.Name == "scenery_palette");
        TagField reference = palette.Element!.Fields.Single();
        var block = (ITagBlock)palette.Get(editor.Document.Slot.Tag);
        SetField(editor, "scenery_palette", TagEdits.Replace(
            block, 0, palette.Element.With(block[0], reference, reference.MakeReference(_workspace.Library.Load("ball.scenery")))));
        editor.Step();
        DatumHandle live = editor.FindLive(new PlacedObject("scenery", 0));
        Assert.Equal(ObjectShape.Sphere, ((SceneryTag)editor.World.Objects.GetDefinition(live)).Shape);
        Assert.Equal(4, editor.World.Objects.Count);
    }

    // ---- Picking and angles ----

    [Fact]
    public void Picking_FindsTheNearestSurface()
    {
        LevelEditor editor = NewLevel();
        Place(editor, "rock.scenery", Vector3.Zero, "");
        Place(editor, "ball.scenery", new Vector3(0, 0, 5), "");
        editor.Update(0);

        Expect(new Vector3(0, 0, 10), -Vector3.UnitZ, 1, 4.5f, Vector3.UnitZ);
        Expect(new Vector3(0.9f, 10, 0.9f), -Vector3.UnitY, 0, 9, Vector3.UnitY);
        Expect(new Vector3(-10, 0.5f, 0), Vector3.UnitX, 0, 9, -Vector3.UnitX);
        Assert.Null(RayCaster.Cast(editor.World, new Vector3(0, 10, 0), Vector3.UnitY));
        Assert.Null(RayCaster.Cast(editor.World, new Vector3(1.1f, 10, 0), -Vector3.UnitY));

        // From inside the rock, see out to the ball.
        Expect(Vector3.Zero, Vector3.UnitZ, 1, 4.5f, -Vector3.UnitZ);

        // Turned by 45 degrees, a 2 m box reaches its corner at 1.414 m.
        editor.Selection = new PlacedObject("scenery", 0);
        editor.MoveSelected(Vector3.Zero, Angles.ToQuaternion(new Vector3(45, 0, 0)), false);
        editor.Update(0);
        Expect(new Vector3(-10, 0, 0.001f), Vector3.UnitX, 0, 10 - MathF.Sqrt(2), null);

        void Expect(Vector3 origin, Vector3 direction, int index, float distance, Vector3? normal)
        {
            RayHit hit = RayCaster.Cast(editor.World, origin, direction)!.Value;
            Assert.Equal(new PlacedObject("scenery", index), editor.FindPlaced(hit.Handle));
            Assert.Equal(distance, hit.Distance, 0.01f);
            Assert.True(normal is null || Vector3.Distance(normal.Value, hit.Normal) < 0.01f, $"{hit.Normal}");
        }
    }

    [Theory]
    [InlineData(ObjectShape.Box)]
    [InlineData(ObjectShape.Sphere)]
    [InlineData(ObjectShape.Capsule)]
    public void Picking_AgreesWithWhatIsDrawn(ObjectShape shape)
    {
        // Aim at points on the drawn surface from outside, and expect to hit them.
        var size = new Vector3(1, 3, 1.4f);
        File.WriteAllText(Path.Combine(_folder, "shape.scenery"),
            $$"""{ "tag": "scenery", "version": 1, "shape": "{{shape.ToString().ToLowerInvariant()}}", "size": [1, 3, 1.4] }""");
        LevelEditor editor = NewLevel();
        Place(editor, "shape.scenery", new Vector3(5, 0, 0), "");
        editor.MoveSelected(new Vector3(5, 0, 0), Angles.ToQuaternion(new Vector3(30, 20, 10)), false);
        editor.Update(0);
        (Vector3 position, Quaternion rotation, _) = editor.GetSelected()!.Value;
        foreach (ModelVertex vertex in Engine.Core.Rendering.ShapeGeometry.Create(shape, size).Vertices)
        {
            Vector3 point = position + Vector3.Transform(vertex.Position * 0.9999f, rotation);
            Vector3 normal = Vector3.Transform(vertex.Normal, rotation);
            RayHit? hit = RayCaster.Cast(editor.World, point + normal * 10, -normal);
            Assert.True(hit is not null && Vector3.Distance(hit.Value.Point, point) < 0.01f, $"{vertex.Position}: {hit}");
        }
    }

    // ---- Tags changed by another program ----

    /// <summary>Writes a tag file as another program would, dated a little while ago so that it counts as finished.</summary>
    private void WriteOutside(string path, string json, int secondsAgo)
    {
        string file = Path.Combine(_folder, path);
        File.WriteAllText(file, json);
        File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddSeconds(-secondsAgo));
    }

    [Fact]
    public void ATagSavedElsewhere_IsPickedUp_AndTheLevelCarriesOn()
    {
        LevelEditor editor = NewScriptedLevel();
        RunTo(editor, 50);
        Assert.Empty(editor.ReloadChangedTags(_workspace));
        Vector3 spare = Where(editor, "crates", 2);
        float moved = Where(editor, "crates", 0).X;
        int objects = editor.World.Objects.Count;

        // Half the size and a different weight, as if saved in Lifeworker.
        WriteOutside("box.crate", """{ "tag": "crate", "version": 1, "size": [0.5, 0.5, 0.5], "mass": 7 }""", 2);
        TagSlot reloaded = Assert.Single(editor.ReloadChangedTags(_workspace));
        Assert.Equal(("box.crate", TagState.Loaded), (reloaded.Path, reloaded.State));
        Assert.Empty(editor.ReloadChangedTags(_workspace));

        // Nothing started again: the same tick, the same objects where they were, and the script still counting.
        Assert.Equal((50, objects), (editor.World.Tick, editor.World.Objects.Count));
        Assert.Equal(spare, Where(editor, "crates", 2));
        DatumHandle live = editor.FindLive(new PlacedObject("crates", 2));
        Assert.Equal(7, ((CrateTag)editor.World.Objects.GetDefinition(live)).Mass);

        // It is its new size to anything that asks, and still there to be hit.
        RayHit hit = RayCaster.Cast(editor.World, spare + new Vector3(0, 5, 0), -Vector3.UnitY)!.Value;
        Assert.Equal(live, hit.Handle);
        Assert.InRange(hit.Distance, 4.74f, 4.76f);
        RunTo(editor, 70);
        Assert.True(Where(editor, "crates", 0).X > moved);
        Assert.Equal("", _log.ToString());
    }

    [Fact]
    public void UnsavedWorkHere_IsKept_AndAFileThatCannotBeRead_IsReported()
    {
        LevelEditor editor = NewLevel();
        Place(editor, "box.crate", new Vector3(1, 0, 0), "first");
        editor.Document.Save();
        Place(editor, "box.crate", new Vector3(2, 0, 0), "second");
        editor.Update(0);
        Assert.True(editor.Document.IsDirty);

        // The level's own file changes on disk while it has unsaved changes here. What was typed here wins.
        WriteOutside("level.scenario", """{ "tag": "scenario", "version": 2 }""", 2);
        Assert.Empty(editor.ReloadChangedTags(_workspace));
        Assert.Equal(2, editor.World.Objects.Count);
        editor.Document.Save();
        Assert.Empty(editor.ReloadChangedTags(_workspace));

        // With nothing unsaved, the file wins, and there is nothing left to undo.
        WriteOutside("level.scenario", """{ "tag": "scenario", "version": 2 }""", 3);
        Assert.Equal("level.scenario", Assert.Single(editor.ReloadChangedTags(_workspace)).Path);
        Assert.False(editor.Document.IsDirty || editor.Document.CanUndo);
        Assert.Equal(0, editor.World.Objects.Count);

        // A tag that can no longer be read becomes a stand-in with default values, and nothing fails.
        Place(editor, "box.crate", new Vector3(1, 0, 0), "first");
        editor.Update(0);
        WriteOutside("box.crate", "{", 4);
        TagSlot broken = Assert.Single(editor.ReloadChangedTags(_workspace));
        Assert.Equal(("box.crate", TagState.Invalid), (broken.Path, broken.State));
        Assert.NotEmpty(broken.LoadIssues);
        editor.Step();
        Assert.Equal(1, editor.World.Objects.Count);
    }

    [Fact]
    public void ABiped_SaysWhichClipItIsPlaying_AndWhichFrame()
    {
        File.WriteAllText(Path.Combine(_folder, "moves.animation_graph"), """
            {
              "tag": "animation_graph", "version": 1,
              "animations": [{ "name": "idle", "frame_count": 31 }, { "name": "reload", "frame_count": 16 }],
              "units": [{ "label": "stand", "weapons": [{ "label": "rifle", "animations": [
                { "action": "idle", "animation": 0 }, { "action": "airborne", "animation": 0 }, { "action": "reload1", "animation": 1 }] }] }]
            }
            """);
        File.WriteAllText(Path.Combine(_folder, "plain.biped"), """{ "tag": "biped", "version": 1 }""");
        File.WriteAllText(Path.Combine(_folder, "mover.biped"), """{ "tag": "biped", "version": 1, "animation_graph": "moves.animation_graph" }""");
        LevelEditor editor = NewLevel();
        Place(editor, "plain.biped", new Vector3(5, 0, 0), "plain");
        Place(editor, "mover.biped", Vector3.Zero, "mover");
        editor.Update(0);
        DatumHandle mover = editor.FindLive(new PlacedObject("bipeds", 1));
        Assert.Equal("", LevelEditor.DescribeClips(editor.World, editor.FindLive(new PlacedObject("bipeds", 0))));

        // Thirty frames a second is half a frame a tick, and the clip comes round after thirty frames.
        RunTo(editor, 1);
        int started = editor.World.Bipeds.Get(mover).AnimationStart;
        RunTo(editor, started + 21);
        Assert.Equal("idle 10/30", LevelEditor.DescribeClips(editor.World, mover));
        RunTo(editor, started + 61);
        Assert.Equal("idle 0/30", LevelEditor.DescribeClips(editor.World, mover));

        // A clip laid over it is shown beside it until it has played through, which takes fifteen frames.
        editor.World.Bipeds.PlayOver(mover, AnimationAction.Reload1);
        RunTo(editor, started + 71);
        Assert.Equal("idle 5/30 + reload 5/15", LevelEditor.DescribeClips(editor.World, mover));
        RunTo(editor, started + 100);
        Assert.Equal("idle 20/30", LevelEditor.DescribeClips(editor.World, mover));
    }

    [Fact]
    public void Angles_SurviveGoingThereAndBack()
    {
        var random = new Random(1);
        for (int i = 0; i < 5000; i++)
        {
            Vector3 angles = i switch
            {
                0 => new Vector3(30, 90, 0),
                1 => new Vector3(30, -90, 45),
                2 => new Vector3(180, 0, 180),
                _ => new Vector3(random.Next(-180, 181), random.Next(-90, 91), random.Next(-180, 181)),
            };
            Quaternion rotation = Angles.ToQuaternion(angles);
            Quaternion back = Angles.ToQuaternion(Angles.FromQuaternion(rotation));
            Assert.True(MathF.Abs(Quaternion.Dot(rotation, back)) > 0.99999f, $"{angles}");
        }
    }

    // ---- The script's file ----

    /// <summary>Writes the level's script file, as if some seconds ago, so that it does not count as still being written.</summary>
    private void WriteScript(string text, int secondsAgo)
    {
        string file = Path.Combine(Path.GetDirectoryName(_folder)!, "data", ScriptName);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
        File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddSeconds(-secondsAgo));
    }

    /// <summary>The data folder is beside the tags folder, and so shared by every test. This name is not.</summary>
    private string ScriptName => Path.GetFileName(_folder) + ".rsc";

    private void DeleteScript()
    {
        File.Delete(Path.Combine(Path.GetDirectoryName(_folder)!, "data", ScriptName));
    }

    [Fact]
    public void AScriptFile_LoadsWhenItIsSaved_AndNotWhileItHasMistakes()
    {
        LevelEditor editor = NewLevel();
        Place(editor, "box.crate", Vector3.Zero, "box");
        SetField(editor, "script_source", ScriptName);
        try
        {
            WriteScript("(global long a 1)", 60);
            editor.Update(0);
            editor.Document.Save();

            // The first look only says that they differ.
            Assert.Contains("not the same", Assert.Single(editor.ScriptFile.Follow()).Text);
            Assert.True(editor.ScriptFile.Differs);
            Assert.Empty(editor.ScriptFile.Follow());

            // Saved since: it goes in, and the level is saved with it because it had no other changes.
            WriteScript("(global long a 2)", 40);
            Assert.False(Assert.Single(editor.ScriptFile.Follow()).IsError);
            Assert.False(editor.IsDirty);
            Assert.False(editor.ScriptFile.Differs);
            editor.Update(0);
            Assert.Equal(2, editor.World.Scripts.GetGlobal(0).AsInteger);
            Assert.Empty(editor.ScriptFile.Follow());

            // With a mistake in it, what was running goes on, and the mistake has its line.
            WriteScript("(global long a 3)\n(script startup s (object_destroy other))", 20);
            Assert.True(Assert.Single(editor.ScriptFile.Follow()).IsError);
            Assert.Equal(2, Assert.Single(editor.ScriptFile.Errors).Line);
            Assert.Contains("a 3", editor.ScriptFile.Text);
            editor.Update(0);
            Assert.Equal(2, editor.World.Scripts.GetGlobal(0).AsInteger);
            Assert.Empty(editor.ScriptFile.Follow());

            // Once there is something of that name it loads by itself. The level has unsaved changes, so it is one more of them.
            Place(editor, "box.crate", new Vector3(3, 0, 0), "other");
            editor.Update(0);
            Assert.False(Assert.Single(editor.ScriptFile.Follow()).IsError);
            Assert.Null(editor.ScriptFile.Problem);
            Assert.True(editor.IsDirty);
            editor.Update(0);
            Assert.Equal(3, editor.World.Scripts.GetGlobal(0).AsInteger);

            // Undoing it leaves the level's copy different from the file, which can be loaded again.
            editor.Document.Undo();
            Assert.True(editor.ScriptFile.Differs);
            Assert.Empty(editor.ScriptFile.Follow());
            editor.ScriptFile.Load();
            Assert.False(editor.ScriptFile.Differs);
        }
        finally
        {
            DeleteScript();
        }
    }

    [Fact]
    public void AFileJustWritten_IsLeftForTheNextLook_AndAMissingOneIsNoTrouble()
    {
        LevelEditor editor = NewLevel();
        Assert.Empty(editor.ScriptFile.Follow());
        SetField(editor, "script_source", ScriptName);
        Assert.Empty(editor.ScriptFile.Follow());
        Assert.Null(editor.ScriptFile.File);
        try
        {
            WriteScript("(global long a 1)", 60);
            editor.ScriptFile.Follow();
            WriteScript("(global long a 2)", 0);
            Assert.Empty(editor.ScriptFile.Follow());
            WriteScript("(global long a 2)", 5);
            Assert.Single(editor.ScriptFile.Follow());
        }
        finally
        {
            DeleteScript();
        }
    }

    [Fact]
    public void ALevelWithoutAScript_CanBeGivenOne()
    {
        // Named after the folder, so that its file is this test's alone.
        string name = Path.GetFileName(_folder).ToLowerInvariant().Replace('-', '_').Replace('.', '_');
        string file = Path.Combine(Path.GetDirectoryName(_folder)!, "data", name + ".rsc");
        TagDocument document = _workspace.Create(name + ".scenario", out string? error)!;
        Assert.Null(error);
        var editor = new LevelEditor(document, new TextScriptOutput(_log));
        try
        {
            Assert.False(Assert.Single(editor.ScriptFile.Start()).IsError);
            Assert.Equal(File.ReadAllText(file), ((ScenarioTag)document.Slot.Tag).Script);
            Assert.False(editor.ScriptFile.Differs);
            editor.Update(0);
            editor.IsRunning = true;
            editor.Update(Tick);
            Assert.Contains("The level has started.", _log.ToString());

            // A file that is there already is used as it is.
            File.WriteAllText(file, "(global long a 1)");
            editor.ScriptFile.Start();
            Assert.Equal("(global long a 1)", ((ScenarioTag)document.Slot.Tag).Script);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void WhatAScriptNames_IsFoundInTheLevel()
    {
        LevelEditor editor = NewScriptedLevel();
        List<(int Line, string Name, PlacedObject Placed)> uses = editor.FindScriptUses();
        Assert.Equal([(3, "mover"), (4, "target")], uses.Select(use => (use.Line, use.Name)).Order());
        foreach ((_, string name, PlacedObject placed) in uses)
        {
            Assert.Equal(name, editor.FindScriptName(placed));
        }

        // Adding something ahead of them in the level's order changes neither.
        Place(editor, "ball.scenery", new Vector3(9, 0, 0), "ball");
        editor.Update(0);
        Assert.All(editor.FindScriptUses(), use => Assert.Equal(use.Name, editor.FindScriptName(use.Placed)));
    }
}

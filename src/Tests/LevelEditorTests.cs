using System.Diagnostics;
using System.Numerics;
using Engine.Core.Editor;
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
        _workspace = new TagWorkspace(new TagLibrary(_folder, TagTypes.Engine));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private LevelEditor NewLevel() => new(_workspace.Create("level.scenario", out _)!, new TextScriptOutput(_log));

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
        Assert.Equal(new Vector3(2, 0, 0), Where(editor, "crates", 1));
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
        var save = new byte[editor.World.State.SizeInBytes];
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
        Assert.Null(ObjectPicker.Cast(editor.World, new Vector3(0, 10, 0), Vector3.UnitY));
        Assert.Null(ObjectPicker.Cast(editor.World, new Vector3(1.1f, 10, 0), -Vector3.UnitY));

        // From inside the rock, see out to the ball.
        Expect(Vector3.Zero, Vector3.UnitZ, 1, 4.5f, -Vector3.UnitZ);

        // Turned by 45 degrees, a 2 m box reaches its corner at 1.414 m.
        editor.Selection = new PlacedObject("scenery", 0);
        editor.MoveSelected(Vector3.Zero, Angles.ToQuaternion(new Vector3(45, 0, 0)), false);
        editor.Update(0);
        Expect(new Vector3(-10, 0, 0.001f), Vector3.UnitX, 0, 10 - MathF.Sqrt(2), null);

        void Expect(Vector3 origin, Vector3 direction, int index, float distance, Vector3? normal)
        {
            PickHit hit = ObjectPicker.Cast(editor.World, origin, direction)!.Value;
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
            PickHit? hit = ObjectPicker.Cast(editor.World, point + normal * 10, -normal);
            Assert.True(hit is not null && Vector3.Distance(hit.Value.Point, point) < 0.01f, $"{vertex.Position}: {hit}");
        }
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
}

using System.Numerics;
using Engine.Core.Editor;
using Engine.Core.Objects;
using Engine.Core.Rendering;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Tests;

/// <summary>Hiding things while editing, and sending tags to Lifeworker.</summary>
public sealed class HiddenThingsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("ring-hidden-").FullName;
    private readonly LevelEditor _editor;

    /// <summary>A level with four rocks in a row, 5 meters apart.</summary>
    public HiddenThingsTests()
    {
        File.WriteAllText(Path.Combine(_folder, "rock.scenery"), """{ "tag": "scenery", "version": 1, "size": [2, 2, 2] }""");
        var workspace = new TagWorkspace(new TagLibrary(_folder, TagTypes.Engine));
        _editor = new LevelEditor(workspace.Create("level.scenario", out _)!, new TextScriptOutput(TextWriter.Null));
        for (int i = 0; i < 4; i++)
        {
            Assert.Null(_editor.Place(workspace.Library.Load("rock.scenery")!, new Vector3(i * 5, 0, 0)));
        }

        _editor.Update(0);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static PlacedObject Rock(int index) => new("scenery", index);

    private int[] FindHiddenRocks() => [.. Enumerable.Range(0, 5).Where(i => _editor.Hidden.Contains(Rock(i)))];

    [Fact]
    public void NothingIsHiddenToBeginWith()
    {
        Assert.Equal(0, _editor.Hidden.Count);
        Assert.Null(_editor.Hidden.FindInView());
    }

    [Fact]
    public void DeletingSomethingBeforeAHiddenThing_KeepsTheSameThingHidden()
    {
        _editor.Hidden.Set([Rock(2)], true);
        _editor.Selection = Rock(0);
        _editor.DeleteSelected();
        Assert.Equal([1], FindHiddenRocks());

        _editor.Document.Undo();
        Assert.Equal([2], FindHiddenRocks());
    }

    [Fact]
    public void DeletingAHiddenThing_DoesNotHideItsNeighbor()
    {
        _editor.Hidden.Set([Rock(1)], true);
        _editor.Selection = Rock(1);
        _editor.DeleteSelected();
        Assert.Empty(FindHiddenRocks());
        Assert.Equal(0, _editor.Hidden.Count);
    }

    [Fact]
    public void MovingAHiddenThing_KeepsItHidden()
    {
        _editor.Hidden.Set([Rock(1), Rock(3)], true);
        _editor.Selection = Rock(3);
        _editor.MoveSelected(new Vector3(0, 9, 0), Quaternion.Identity, continues: false);
        Assert.Equal([1, 3], FindHiddenRocks());
        _editor.Document.Undo();
        Assert.Equal([1, 3], FindHiddenRocks());
        _editor.Hidden.Set([Rock(1)], false);
        Assert.Equal([3], FindHiddenRocks());
    }

    [Fact]
    public void ACopyOfAHiddenThing_IsNotHidden()
    {
        _editor.Hidden.Set([Rock(1)], true);
        _editor.Selection = Rock(1);
        _editor.DuplicateSelected();
        Assert.Equal([1], FindHiddenRocks());
    }

    [Fact]
    public void BothEndsOfAJump_AreHiddenTogether()
    {
        Assert.Null(_editor.PlaceJump(Vector3.Zero, new Vector3(3, 0, 0)));
        _editor.Hidden.Set([new PlacedObject(LevelEditor.JumpBlock, 0, 1)], true);
        Assert.True(_editor.Hidden.Contains(new PlacedObject(LevelEditor.JumpBlock, 0, 0)));
        Assert.Equal(1, _editor.Hidden.Count);
    }

    [Fact]
    public void AClick_GoesThroughWhatIsHidden_AndTheLevelIsUnchanged()
    {
        ulong before = _editor.World.State.Checksum();
        Tag tag = _editor.Document.Slot.Tag;
        _editor.Hidden.Set([Rock(0), Rock(1)], true);
        HiddenSet hidden = _editor.Hidden.FindInView()!;
        Assert.Equal(2, hidden.Objects.Count);

        var from = new Vector3(-10, 0, 0);
        Assert.Equal(Rock(0), _editor.FindPlaced(RayCaster.Cast(_editor.World, from, Vector3.UnitX)!.Value.Handle));
        Assert.Equal(Rock(2), _editor.FindPlaced(RayCaster.Cast(_editor.World, from, Vector3.UnitX, hidden: hidden.Objects)!.Value.Handle));
        Assert.Equal(before, _editor.World.State.Checksum());
        Assert.Same(tag, _editor.Document.Slot.Tag);
    }

    [Fact]
    public void Lifeworker_IsFoundBesideBuilder_OrInItsOwnProject()
    {
        string name = OperatingSystem.IsWindows() ? "Lifeworker.exe" : "Lifeworker";
        string builder = Directory.CreateDirectory(Path.Combine(_folder, "src", "Builder", "bin", "Debug", "net10.0")).FullName;
        Assert.Null(LifeworkerLink.FindProgram(builder));

        string own = Path.Combine(Directory.CreateDirectory(Path.Combine(_folder, "src", "Lifeworker", "bin", "Debug", "net10.0")).FullName, name);
        File.WriteAllText(own, "");
        Assert.Equal(own, LifeworkerLink.FindProgram(builder + Path.DirectorySeparatorChar));

        string beside = Path.Combine(builder, name);
        File.WriteAllText(beside, "");
        Assert.Equal(beside, LifeworkerLink.FindProgram(builder));
    }

    [Fact]
    public void Lifeworker_TakesInEachTagItIsSent()
    {
        var sent = LifeworkerLink.Listen(new StringReader("a.crate\nb/c.scenery\n"));
        Assert.True(SpinWait.SpinUntil(() => sent.Count == 2, TimeSpan.FromSeconds(10)));
        Assert.Equal(["a.crate", "b/c.scenery"], sent);
    }
}

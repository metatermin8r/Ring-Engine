using Engine.Core.Editor;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Tests;

/// <summary>
/// Moving tags between folders, and keeping up when another program moves or deletes
/// their files. A tag refers to another by its path, so a move has to reach every tag
/// that refers to the one moved. Each test gets its own tags folder, with a data
/// folder beside it.
/// </summary>
public sealed class TagMoveTests : IDisposable
{
    private const string Crate = "objects/crate.scenery";
    private const string Ball = "objects/ball.scenery";
    private const string Level = "levels/test.scenario";

    private readonly string _root = Directory.CreateTempSubdirectory("ring-moves-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string Folder => Path.Combine(_root, "tags");

    private TagWorkspace NewWorkspace() => new(new TagLibrary(Folder, TagTypes.Engine));

    private string FileOf(string path) => Path.Combine(Folder, path);

    private string Read(string path) => File.ReadAllText(FileOf(path));

    private static TagField Field(TagDocument document, string name) =>
        document.Slot.Definition.Struct.Fields.First(field => field.Name == name);

    private static void Set(TagDocument document, string name, object value) =>
        document.Edit((Tag)document.Slot.Definition.Struct.With(document.Slot.Tag, Field(document, name), value));

    private static void AddElement(TagDocument document, string name, string part, object value)
    {
        TagField field = Field(document, name);
        TagStruct element = field.Element!.With(field.Element.Create(), field.Element.Fields.First(candidate => candidate.Name == part), value);
        var block = (ITagBlock)field.Get(document.Slot.Tag);
        Set(document, name, TagEdits.Insert(field, block, block.Count, element));
    }

    private static TagDocument Create(TagWorkspace workspace, string path)
    {
        TagDocument? document = workspace.Create(path, out string? error);
        Assert.True(document is not null, error);
        return document;
    }

    private static TagDocument Open(TagWorkspace workspace, string path)
    {
        TagDocument? document = workspace.Open(path, out string? error);
        Assert.True(document is not null, error);
        return document;
    }

    /// <summary>Saves a level that uses two kinds of scenery, and returns nothing: each test starts from the files.</summary>
    private void WriteLevel(params string[] alsoUses)
    {
        TagWorkspace workspace = NewWorkspace();
        TagDocument level = Create(workspace, Level);
        foreach (string path in (string[])[Crate, Ball, .. alsoUses])
        {
            TagSlot slot = workspace.Documents.FirstOrDefault(document => document.Path == path)?.Slot
                ?? (File.Exists(FileOf(path)) ? workspace.Library.Load(path)! : Create(workspace, path).Slot);
            AddElement(level, "scenery_palette", "scenery", Field(level, "scenery_palette").Element!.Fields[0].MakeReference(slot));
        }

        foreach (TagDocument document in workspace.Documents)
        {
            document.Save();
        }
    }

    private static List<TagMove> Plan(TagWorkspace workspace, string from, string toFolder)
    {
        List<TagMove>? moves = workspace.PlanMove(from, toFolder, out string? error);
        Assert.True(moves is not null, error);
        return moves;
    }

    private static TagMoveResult Move(TagWorkspace workspace, string from, string toFolder)
    {
        TagMoveResult? result = workspace.Move(Plan(workspace, from, toFolder), out string? error);
        Assert.True(result is not null, error);
        return result;
    }

    private void AssertNothingIsBroken()
    {
        var library = new TagLibrary(Folder, TagTypes.Engine);
        Assert.DoesNotContain(library.ValidateAll(), issue => issue.IsError);
    }

    // ---- Moving a tag ----

    [Fact]
    public void MovingATag_MovesItsFile_AndSavesEveryTagThatRefersToItWithTheNewPath()
    {
        WriteLevel();
        TagWorkspace workspace = NewWorkspace();
        TagMoveResult result = Move(workspace, Crate, "props/big");
        Assert.Equal([new TagMove(Crate, "props/big/crate.scenery")], result.Moved);
        Assert.Equal([Level], result.Rewritten);
        Assert.Empty(result.Problems);
        Assert.False(File.Exists(FileOf(Crate)));
        Assert.True(File.Exists(FileOf("props/big/crate.scenery")));
        Assert.Contains("\"props/big/crate.scenery\"", Read(Level));
        Assert.DoesNotContain("\"objects/crate.scenery\"", Read(Level));
        Assert.Contains("\"objects/ball.scenery\"", Read(Level));
        AssertNothingIsBroken();

        // It shows in the list where it now is, and nowhere else.
        Assert.Contains("props/big/crate.scenery", workspace.ListPaths());
        Assert.DoesNotContain(Crate, workspace.ListPaths());

        // Into the tags folder itself.
        Move(workspace, "props/big/crate.scenery", "");
        Assert.True(File.Exists(FileOf("crate.scenery")));
        Assert.False(Directory.Exists(FileOf("props")), "The folders it left empty should be gone.");
        AssertNothingIsBroken();
    }

    [Fact]
    public void OpenTags_StayOpen_AndWhatWasUndoneStillNamesTheMovedTag()
    {
        WriteLevel();
        TagWorkspace workspace = NewWorkspace();
        TagDocument crate = Open(workspace, Crate);
        TagDocument level = Open(workspace, Level);
        Set(level, "description", "first");
        level.Save();
        Set(level, "description", "second");

        // Unsaved changes in a tag that would be written stop the move, and say which.
        List<TagMove> moves = Plan(workspace, Crate, "props");
        Assert.Equal([level], workspace.FindUnsaved(moves));
        Assert.Equal(1, workspace.CountReferrers(moves));
        Assert.Null(workspace.Move(moves, out string? error));
        Assert.Contains("unsaved changes", error);
        Assert.True(File.Exists(FileOf(Crate)));

        level.Save();
        Assert.NotNull(workspace.Move(moves, out error));
        Assert.Equal(("props/crate.scenery", false, false), (crate.Path, crate.IsDirty, level.IsDirty));
        Assert.Equal([crate, level], workspace.Documents);

        // Undoing goes back to an older copy of the level. It still refers to the same tag, wherever that is.
        level.Undo();
        level.Save();
        Assert.Contains("\"description\": \"first\"", Read(Level));
        Assert.Contains("\"props/crate.scenery\"", Read(Level));
        AssertNothingIsBroken();
    }

    [Fact]
    public void AFolder_MovesWithEverythingInIt_DataFilesIncluded()
    {
        WriteLevel("objects/deep/rock.scenery");
        File.WriteAllText(FileOf(Ball) + ".data", "bulk");
        TagWorkspace workspace = NewWorkspace();
        List<TagMove> moves = Plan(workspace, "objects", "stuff");
        Assert.Equal(
            [new TagMove(Ball, "stuff/objects/ball.scenery"), new TagMove(Crate, "stuff/objects/crate.scenery"),
                new TagMove("objects/deep/rock.scenery", "stuff/objects/deep/rock.scenery")],
            moves);
        Assert.NotNull(workspace.Move(moves, out string? error));
        Assert.Null(error);
        Assert.False(Directory.Exists(FileOf("objects")));
        Assert.Equal("bulk", File.ReadAllText(FileOf("stuff/objects/ball.scenery.data")));
        Assert.Contains("\"stuff/objects/deep/rock.scenery\"", Read(Level));
        AssertNothingIsBroken();
    }

    [Fact]
    public void AMoveThatMakesNoSense_IsRefusedWithAReason_AndChangesNothing()
    {
        WriteLevel();
        TagWorkspace workspace = NewWorkspace();
        Assert.Null(workspace.PlanMove(Crate, "objects", out string? error));
        Assert.Contains("already in that folder", error);
        Assert.Null(workspace.PlanMove("objects", "objects/inner", out error));
        Assert.Contains("into itself", error);
        Assert.Null(workspace.PlanMove("nowhere", "objects", out error));
        Assert.Contains("no tags", error);

        // Onto a tag that is already there.
        Create(workspace, "props/crate.scenery").Save();
        Assert.Null(workspace.Move(Plan(workspace, Crate, "props"), out error));
        Assert.Contains("already exists", error);

        // A tag that has never been saved has no file to move.
        Create(workspace, "objects/new.scenery");
        Assert.Null(workspace.Move(Plan(workspace, "objects/new.scenery", "props"), out error));
        Assert.Contains("never been saved", error);

        // A name that is not a tag's, and a change of type.
        Assert.Null(workspace.Move([new TagMove(Crate, "Props/Crate.scenery")], out error));
        Assert.Contains("not a tag name", error);
        Assert.Null(workspace.Move([new TagMove(Crate, "props/other.scenario")], out error));
        Assert.Contains("different type", error);
        Assert.True(File.Exists(FileOf(Crate)));
        Assert.Contains("\"objects/crate.scenery\"", Read(Level));
    }

    [Fact]
    public void IfOneFileCannotBeMoved_TheOthersArePutBack()
    {
        if (!OperatingSystem.IsWindows())
        {
            // Only Windows refuses to move a file that another program holds open.
            return;
        }

        WriteLevel();
        TagWorkspace workspace = NewWorkspace();
        List<TagMove> moves = Plan(workspace, "objects", "stuff");
        string? error;
        using (new FileStream(FileOf(Crate), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Null(workspace.Move(moves, out error));
        }

        Assert.Contains("nothing was", error);
        Assert.True(File.Exists(FileOf(Ball)));
        Assert.True(File.Exists(FileOf(Crate)));
        Assert.False(Directory.Exists(FileOf("stuff")));
        Assert.Contains("\"objects/ball.scenery\"", Read(Level));
        AssertNothingIsBroken();

        // Once whatever held it lets go, the same move goes through.
        Assert.NotNull(workspace.Move(moves, out error));
        AssertNothingIsBroken();
    }

    [Fact]
    public void ATagThatNamedAPlaceWithNothingInIt_FindsWhatIsMovedThere()
    {
        WriteLevel();
        TagWorkspace workspace = NewWorkspace();
        TagDocument second = Create(workspace, "levels/second.scenario");
        TagSlot nothing = workspace.Library.Load("props/crate.scenery")!;
        Assert.Equal(TagState.Missing, nothing.State);
        AddElement(second, "scenery_palette", "scenery", Field(second, "scenery_palette").Element!.Fields[0].MakeReference(nothing));
        second.Save();

        Move(workspace, Crate, "props");
        var palette = (ITagBlock)Field(second, "scenery_palette").Get(second.Slot.Tag);
        var reference = (ITagReference)Field(second, "scenery_palette").Element!.Fields[0].Get(palette[0]);
        Assert.Equal(TagState.Loaded, reference.Slot!.State);
        AssertNothingIsBroken();
    }

    // ---- What a level's script names ----

    [Fact]
    public void ASoundThatAScriptNames_IsRenamedInTheScript_AndInItsSourceFile()
    {
        const string Script = "(script startup alarm\n  (sound_impulse_start \"sound/alarm\" none 1))\n";
        string source = Path.Combine(_root, "data", "levels", "test.rsc");
        Directory.CreateDirectory(Path.GetDirectoryName(source)!);
        File.WriteAllText(source, Script.Replace("\n", "\r\n", StringComparison.Ordinal));
        TagWorkspace first = NewWorkspace();
        TagDocument sound = Create(first, "sound/alarm.sound");
        TagDocument level = Create(first, Level);
        AddElement(level, "references", "sound", Field(level, "references").Element!.Fields.First(field => field.Name == "sound").MakeReference(sound.Slot));
        Set(level, "script", Script);
        Set(level, "script_source", "levels/test.rsc");
        sound.Save();
        level.Save();

        TagWorkspace workspace = NewWorkspace();
        TagMoveResult result = Move(workspace, "sound/alarm.sound", "audio");
        Assert.Contains("\\\"audio/alarm\\\"", Read(Level));
        Assert.DoesNotContain("sound/alarm", Read(Level));
        Assert.Equal(Script.Replace("sound/alarm", "audio/alarm", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal), File.ReadAllText(source));
        Assert.Contains(result.Notes, note => note.Contains("levels/test.rsc", StringComparison.Ordinal));
        AssertNothingIsBroken();

        // The level still makes sense of its script.
        var library = new TagLibrary(Folder, TagTypes.Engine);
        Assert.Empty(Engine.Core.Simulation.Level.Load(library.Load(Level)!).ScriptErrors);
    }

    [Fact]
    public void WordsThatCouldMeanAnotherTag_AreLeftAlone_AndSaidSo()
    {
        TagWorkspace first = NewWorkspace();
        TagDocument sound = Create(first, "sound/alarm.sound");
        Create(first, "sound/alarm.sound_looping").Save();
        TagDocument level = Create(first, Level);
        AddElement(level, "references", "sound", Field(level, "references").Element!.Fields.First(field => field.Name == "sound").MakeReference(sound.Slot));
        Set(level, "script", "(sound_impulse_start \"sound/alarm\" none 1)");
        sound.Save();
        level.Save();

        TagMoveResult result = Move(NewWorkspace(), "sound/alarm.sound", "audio");
        Assert.Contains("\\\"sound/alarm\\\"", Read(Level));
        Assert.Contains(result.Notes, note => note.Contains("left alone", StringComparison.Ordinal));
    }

    // ---- Keeping up with other programs ----

    [Fact]
    public void AFileMovedByAnotherProgram_IsFollowed_AndWhatRefersToItIsSaved()
    {
        WriteLevel();
        TagWorkspace workspace = NewWorkspace();
        TagDocument crate = Open(workspace, Crate);
        Set(crate, "color", new TagColor(1, 0, 0));
        crate.Save();
        Set(crate, "color", new TagColor(0, 1, 0));
        crate.Undo();
        Assert.True(workspace.FollowFiles().IsEmpty);
        Assert.True(workspace.FollowFiles().IsEmpty);

        Directory.CreateDirectory(FileOf("props"));
        File.Move(FileOf(Crate), FileOf("props/box.scenery"));
        TagMoveResult result = workspace.FollowFiles();
        Assert.Equal([new TagMove(Crate, "props/box.scenery")], result.Moved);
        Assert.Equal([Level], result.Rewritten);
        Assert.Empty(result.Problems);

        // It is still open, under its new name, with what could be redone.
        Assert.Equal(("props/box.scenery", false, true), (crate.Path, crate.IsDirty, crate.CanRedo));
        Assert.Contains("\"props/box.scenery\"", Read(Level));
        AssertNothingIsBroken();

        // Nothing more to do, and nothing is taken for changed.
        Assert.True(workspace.FollowFiles().IsEmpty);
        Assert.Empty(workspace.ReloadChanged());
    }

    [Fact]
    public void AMoveIsFollowed_EvenIfNothingHadReadTheTagsYet_AndIfTheFileWasCopiedBeforeItWasDeleted()
    {
        WriteLevel();
        TagWorkspace workspace = NewWorkspace();
        Assert.True(workspace.FollowFiles().IsEmpty);

        // A move across disks copies first and deletes after. A look in between sees only a new file.
        Directory.CreateDirectory(FileOf("props"));
        File.Copy(FileOf(Crate), FileOf("props/crate.scenery"));
        Assert.True(workspace.FollowFiles().IsEmpty);
        File.Delete(FileOf(Crate));
        TagMoveResult result = workspace.FollowFiles();
        Assert.Equal([new TagMove(Crate, "props/crate.scenery")], result.Moved);
        Assert.Equal([Level], result.Rewritten);
        AssertNothingIsBroken();
    }

    [Fact]
    public void ATagWithUnsavedChanges_ThatRefersToAMovedOne_IsLeftForItsUserToSave()
    {
        WriteLevel();
        TagWorkspace workspace = NewWorkspace();
        TagDocument level = Open(workspace, Level);
        Set(level, "description", "typed here");
        workspace.FollowFiles();
        Directory.CreateDirectory(FileOf("props"));
        File.Move(FileOf(Crate), FileOf("props/crate.scenery"));
        TagMoveResult result = workspace.FollowFiles();
        Assert.Single(result.Moved);
        Assert.Empty(result.Rewritten);
        Assert.True(level.IsDirty);
        Assert.Contains("\"objects/crate.scenery\"", Read(Level));

        // When they do save it, it names where the tag now is.
        level.Save();
        Assert.Contains("\"props/crate.scenery\"", Read(Level));
        Assert.Contains("typed here", Read(Level));
        AssertNothingIsBroken();
    }

    [Fact]
    public void AFileDeletedByAnotherProgram_IsClosed_UnlessItHasUnsavedChanges()
    {
        WriteLevel();
        TagWorkspace workspace = NewWorkspace();
        TagDocument crate = Open(workspace, Crate);
        TagDocument ball = Open(workspace, Ball);
        Open(workspace, Level);
        Set(ball, "color", new TagColor(0, 0, 1));
        workspace.FollowFiles();

        File.Delete(FileOf(Crate));
        File.Delete(FileOf(Ball));
        TagMoveResult result = workspace.FollowFiles();
        Assert.Empty(result.Moved);
        Assert.DoesNotContain(crate, workspace.Documents);
        Assert.Contains(ball, workspace.Documents);
        Assert.True(ball.IsDirty);
        Assert.Contains(result.Notes, note => note.StartsWith(Crate, StringComparison.Ordinal) && note.Contains("closed", StringComparison.Ordinal));
        Assert.Contains(result.Notes, note => note.StartsWith(Ball, StringComparison.Ordinal) && note.Contains("still open", StringComparison.Ordinal));

        // The level that used them is told about, once.
        Assert.Equal(2, result.Problems.Count);
        Assert.All(result.Problems, problem => Assert.Contains(Level, problem));
        Assert.DoesNotContain(Crate, workspace.ListPaths());
        Assert.True(workspace.FollowFiles().IsEmpty);
        Assert.Empty(workspace.ReloadChanged());

        // Saving the one that was kept puts it back, with what was typed.
        ball.Save();
        Assert.True(File.Exists(FileOf(Ball)));
        Assert.True(workspace.FollowFiles().IsEmpty);
    }

    [Fact]
    public void TwoFilesAlike_AreNotMistakenForOneAnother()
    {
        // Two tags written with the same contents at the same moment look the same from outside.
        WriteLevel();
        File.Copy(FileOf(Crate), FileOf("objects/twin.scenery"));
        TagWorkspace workspace = NewWorkspace();
        workspace.FollowFiles();
        Directory.CreateDirectory(FileOf("props"));
        File.Move(FileOf(Crate), FileOf("props/crate.scenery"));
        File.Move(FileOf("objects/twin.scenery"), FileOf("props/twin.scenery"));
        TagMoveResult result = workspace.FollowFiles();
        Assert.Equal(
            [new TagMove(Crate, "props/crate.scenery"), new TagMove("objects/twin.scenery", "props/twin.scenery")], result.Moved);
        Assert.Contains("\"props/crate.scenery\"", Read(Level));
        AssertNothingIsBroken();
    }

    [Fact]
    public void TheFollower_SaysWhatMoved_InWords()
    {
        WriteLevel();
        TagWorkspace workspace = NewWorkspace();
        var follower = new TagFollower(workspace);
        Assert.Empty(follower.Follow());
        Directory.CreateDirectory(FileOf("props"));
        File.Move(FileOf(Crate), FileOf("props/crate.scenery"));
        Assert.Equal(
            [new EditorMessage($"Moved on disk: {Crate} to props/crate.scenery."), new EditorMessage($"Saved 1 tag with the new path: {Level}.")],
            follower.Follow());
        Assert.Empty(follower.Follow());

        Assert.Equal(
            [new EditorMessage("Moved props/crate.scenery to crate.scenery."), new EditorMessage($"Saved 1 tag with the new path: {Level}.")],
            TagFollower.Describe(Move(workspace, "props/crate.scenery", "")));
        Assert.Empty(follower.Follow());
    }

    // ---- Renaming, several at once, and deleting ----

    [Fact]
    public void ATagGivenAnotherName_KeepsItsFolderAndItsKind_AndWhatUsesItFollows()
    {
        WriteLevel();
        TagWorkspace workspace = NewWorkspace();
        List<TagMove>? moves = workspace.PlanRename(Crate, "box", out string? error);
        Assert.Null(error);
        Assert.Equal([new TagMove(Crate, "objects/box.scenery")], moves);
        Assert.NotNull(workspace.Move(moves!, out error));
        Assert.Null(error);
        Assert.True(File.Exists(FileOf("objects/box.scenery")));
        Assert.False(File.Exists(FileOf(Crate)));
        Assert.Contains("objects/box.scenery", Read(Level), StringComparison.Ordinal);

        // The name it has, no name, and a name with a folder or a kind in it are all refused, with a reason.
        Assert.Null(workspace.PlanRename("objects/box.scenery", "box", out error));
        Assert.Contains("name it has", error);
        Assert.Null(workspace.PlanRename(Ball, " ", out error));
        Assert.Null(workspace.PlanRename(Ball, "props/ball", out error));
        Assert.Null(workspace.PlanRename(Ball, "ball.crate", out error));
        Assert.Contains("no dot", error);
    }

    [Fact]
    public void AFolderGivenAnotherName_TakesEverythingInItAlong()
    {
        WriteLevel("objects/deep/rock.scenery");
        TagWorkspace workspace = NewWorkspace();
        List<TagMove>? moves = workspace.PlanRename("objects", "things", out string? error);
        Assert.Null(error);
        Assert.Equal(
            [new TagMove(Ball, "things/ball.scenery"), new TagMove(Crate, "things/crate.scenery"), new TagMove("objects/deep/rock.scenery", "things/deep/rock.scenery")],
            moves!.OrderBy(move => move.From, StringComparer.Ordinal));
        Assert.NotNull(workspace.Move(moves!, out error));
        Assert.False(Directory.Exists(FileOf("objects")));
        Assert.Contains("things/deep/rock.scenery", Read(Level), StringComparison.Ordinal);
    }

    [Fact]
    public void SeveralTagsMovedAtOnce_AllGo_AndOneAlreadyThereIsLeftOut()
    {
        WriteLevel("props/rock.scenery");
        TagWorkspace workspace = NewWorkspace();
        List<TagMove>? moves = workspace.PlanMoves([Crate, Ball, "props/rock.scenery"], "props", out string? error);
        Assert.Null(error);
        Assert.Equal([new TagMove(Ball, "props/ball.scenery"), new TagMove(Crate, "props/crate.scenery")], moves);
        Assert.NotNull(workspace.Move(moves!, out error));
        Assert.Equal(3, Directory.GetFiles(FileOf("props")).Length);
        Assert.Null(workspace.PlanMoves(["props/rock.scenery"], "props", out error));
        Assert.Contains("already", error);
    }

    [Fact]
    public void ATagThatSomethingStillUses_CannotBeDeleted_AndOneThatNothingUsesIsMovedAside()
    {
        WriteLevel();
        TagWorkspace workspace = NewWorkspace();
        Create(workspace, "objects/spare.scenery").Save();

        // The level uses the crate, so it stays.
        Assert.Equal([Level], workspace.FindReferrers([Crate]));
        Assert.Null(workspace.Delete([Crate], out string? error));
        Assert.Contains("still used by levels/test.scenario", error);
        Assert.True(File.Exists(FileOf(Crate)));

        // Nothing uses the spare. It is open, and is closed. Its file is not destroyed: it is beside the tags folder.
        Assert.Empty(workspace.FindReferrers(["objects/spare.scenery"]));
        Assert.Contains(workspace.Documents, document => document.Path == "objects/spare.scenery");
        TagMoveResult? result = workspace.Delete(["objects/spare.scenery"], out error);
        Assert.Null(error);
        Assert.Contains("deleted_tags", result!.Notes[0]);
        Assert.False(File.Exists(FileOf("objects/spare.scenery")));
        Assert.True(File.Exists(Path.Combine(_root, TagWorkspace.DeletedFolder, "objects", "spare.scenery")));
        Assert.DoesNotContain(workspace.Documents, document => document.Path == "objects/spare.scenery");
        Assert.DoesNotContain("objects/spare.scenery", workspace.ListPaths());

        // The level and both things it uses can go together, since nothing outside them uses any of them.
        Assert.NotNull(workspace.Delete([Level, Crate, Ball], out error));
        Assert.Null(error);
        Assert.Empty(workspace.ListPaths());
        Assert.Null(workspace.Delete(["objects/never.scenery"], out error));
        Assert.Contains("no tag", error);
    }
}

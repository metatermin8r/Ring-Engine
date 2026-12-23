using System.Numerics;
using System.Text;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Tests;

/// <summary>Each test gets its own empty tags folder.</summary>
public sealed class TagTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("ring-tags-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private TagLibrary NewLibrary() => new(_folder, TagTypes.Engine);

    private TagWorkspace NewWorkspace() => new(NewLibrary());

    private void WriteFile(string path, string text)
    {
        string file = Path.Combine(_folder, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }

    private static TagField Field(TagDocument document, string name) =>
        document.Slot.Definition.Struct.Fields.First(field => field.Name == name);

    /// <summary>Sets one field directly on the tag, as the property grid does.</summary>
    private static void Set(TagDocument document, string name, object value) =>
        document.Edit((Tag)document.Slot.Definition.Struct.With(document.Slot.Tag, Field(document, name), value));

    /// <summary>Adds an element to a block, with the given fields filled in.</summary>
    private static void AddElement(TagDocument document, string name, params (string Name, object Value)[] values)
    {
        TagField field = Field(document, name);
        TagStruct element = field.Element!.Create();
        foreach ((string part, object value) in values)
        {
            element = field.Element.With(element, field.Element.Fields.First(candidate => candidate.Name == part), value);
        }

        var block = (ITagBlock)field.Get(document.Slot.Tag);
        Set(document, name, TagEdits.Insert(field, block, block.Count, element));
    }

    private static TagDocument Create(TagWorkspace workspace, string path)
    {
        TagDocument? document = workspace.Create(path, out string? error);
        Assert.True(document is not null, error);
        return document;
    }

    /// <summary>A scenario that uses physics settings and two kinds of scenery.</summary>
    private static TagDocument BuildLevel(TagWorkspace workspace)
    {
        TagDocument physics = Create(workspace, "globals/default.physics_settings");
        Set(physics, "gravity", 3.7f);
        TagDocument crate = Create(workspace, "objects/crate.scenery");
        Set(crate, "size", new Vector3(1, 2.5f, 1e-2f));
        Set(crate, "flags", SceneryFlags.NoShadow | SceneryFlags.NoCollision);
        TagDocument ball = Create(workspace, "objects/ball.scenery");
        Set(ball, "shape", ObjectShape.Sphere);
        Set(ball, "color", new TagColor(0.1f, 0.2f, 1));

        TagDocument level = Create(workspace, "levels/test.scenario");
        Set(level, "description", "A \"test\" level: café, 100%");
        Set(level, "physics", Field(level, "physics").MakeReference(physics.Slot));
        foreach (TagDocument scenery in new[] { crate, ball })
        {
            TagField entry = Field(level, "scenery_palette").Element!.Fields[0];
            AddElement(level, "scenery_palette", ("scenery", entry.MakeReference(scenery.Slot)));
        }

        AddElement(level, "scenery", ("palette", 0), ("position", new Vector3(1.1f, 2, -3)));
        AddElement(level, "scenery", ("palette", 1), ("name", "the_ball"), ("rotation", new Vector3(90, 0, 0)));
        return level;
    }

    private static void SaveAll(TagWorkspace workspace)
    {
        foreach (TagDocument document in workspace.Documents)
        {
            document.Save();
        }
    }

    // ---- The whole loop ----

    [Fact]
    public void TagGraph_SurvivesSavingAndLoading()
    {
        TagWorkspace workspace = NewWorkspace();
        BuildLevel(workspace);
        SaveAll(workspace);
        Assert.Empty(workspace.Library.ValidateAll());

        // A new library knows nothing, so everything below came from disk by following references.
        TagSlot slot = NewLibrary().Load("levels/test.scenario")!;
        var level = Assert.IsType<ScenarioTag>(slot.Tag);
        Assert.Equal(TagState.Loaded, slot.State);
        Assert.Equal("A \"test\" level: café, 100%", level.Description);
        Assert.Equal(3.7f, level.Physics.Tag!.Gravity);
        Assert.Equal(2, level.Scenery.Count);
        Assert.Equal(new Vector3(1.1f, 2, -3), level.Scenery[0].Position);
        Assert.Equal("the_ball", level.Scenery[1].Name);
        Assert.Equal(new Vector3(90, 0, 0), level.Scenery[1].Rotation);

        SceneryTag crate = level.SceneryPalette[0].Scenery.Tag!;
        Assert.Equal(new Vector3(1, 2.5f, 1e-2f), crate.Size);
        Assert.Equal(SceneryFlags.NoShadow | SceneryFlags.NoCollision, crate.Flags);
        SceneryTag ball = level.SceneryPalette[level.Scenery[1].Palette].Scenery.Tag!;
        Assert.Equal(ObjectShape.Sphere, ball.Shape);
        Assert.Equal(new TagColor(0.1f, 0.2f, 1), ball.Color);
    }

    [Fact]
    public void SavingAgain_WritesTheSameBytes()
    {
        TagWorkspace workspace = NewWorkspace();
        BuildLevel(workspace);
        SaveAll(workspace);
        string file = Path.Combine(_folder, "levels", "test.scenario");
        byte[] first = File.ReadAllBytes(file);

        NewWorkspace().Open("levels/test.scenario", out _)!.Save();
        Assert.Equal(first, File.ReadAllBytes(file));
        Assert.DoesNotContain((byte)'\r', first);
        Assert.Contains("café", Encoding.UTF8.GetString(first));
        Assert.Contains("\"position\": [1.1, 2, -3]", Encoding.UTF8.GetString(first));
    }

    // ---- Damaged files ----

    [Theory]
    [InlineData("", "not valid JSON")]
    [InlineData("\0\0\0\0", "not valid JSON")]
    [InlineData("{ \"tag\": \"scenery\",\n \"version\": 1,\n oops }", "line 3")]
    [InlineData("[]", "not a tag file")]
    [InlineData("{}", "not a tag file")]
    [InlineData("{ \"tag\": 5, \"version\": 1 }", "not a tag file")]
    [InlineData("{ \"tag\": \"scenery\", \"version\": 0 }", "not a tag file")]
    [InlineData("{ \"tag\": \"scenario\", \"version\": 1 }", "its name says 'scenery'")]
    [InlineData("{ \"tag\": \"scenery\", \"version\": 99 }", "version 99")]
    [InlineData("{ \"tag\": \"scenery\", \"version\": 1, \"colour\": [1, 1, 1] }", "no field with this name")]
    [InlineData("{ \"tag\": \"scenery\", \"version\": 1, \"size\": 5 }", "three numbers")]
    [InlineData("{ \"tag\": \"scenery\", \"version\": 1, \"size\": [1, 2] }", "three numbers")]
    [InlineData("{ \"tag\": \"scenery\", \"version\": 1, \"size\": [1, 2, 1e999] }", "three numbers")]
    [InlineData("{ \"tag\": \"scenery\", \"version\": 1, \"shape\": \"cone\" }", "box, sphere, capsule")]
    [InlineData("{ \"tag\": \"scenery\", \"version\": 1, \"flags\": [\"no_gravity\"] }", "no_collision, no_shadow")]
    [InlineData("{ \"tag\": \"scenery\", \"version\": 1, \"size\": [1,1,1], \"size\": [1,1,1] }", "not valid JSON")]
    [InlineData("{ \"tag\": \"\\ud800\", \"version\": 1 }", "text that is damaged")]
    public void DamagedFile_GivesAnError_AndAPlaceholder(string text, string message)
    {
        WriteFile("objects/bad.scenery", text);
        TagSlot slot = NewLibrary().Load("objects/bad.scenery")!;
        Assert.Equal(TagState.Invalid, slot.State);
        Assert.Equal(Vector3.One, Assert.IsType<SceneryTag>(slot.Tag).Size);
        Assert.Contains(slot.LoadIssues, issue => issue.IsError && issue.Message.Contains(message));

        Assert.Null(NewWorkspace().Open("objects/bad.scenery", out string? error));
        Assert.NotNull(error);
    }

    [Fact]
    public void RandomDamage_NeverCrashes()
    {
        TagWorkspace workspace = NewWorkspace();
        BuildLevel(workspace);
        SaveAll(workspace);
        string file = Path.Combine(_folder, "levels", "test.scenario");
        byte[] good = File.ReadAllBytes(file);
        var random = new Random(1);
        int rejected = 0;
        for (int i = 0; i < 2000; i++)
        {
            byte[] bad = [.. good];
            for (int j = random.Next(1, 6); j > 0; j--)
            {
                bad[random.Next(bad.Length)] = (byte)random.Next(256);
            }

            File.WriteAllBytes(file, random.Next(4) == 0 ? bad[..random.Next(bad.Length)] : bad);
            TagLibrary library = NewLibrary();
            TagSlot slot = library.Load("levels/test.scenario")!;
            library.ValidateAll();
            Assert.Equal(slot.State == TagState.Invalid, slot.LoadIssues.Any(issue => issue.IsError));
            rejected += slot.State == TagState.Invalid ? 1 : 0;
        }

        Assert.InRange(rejected, 1000, 2000);
    }

    [Fact]
    public void BadValues_AreReportedWhereTheyAre()
    {
        WriteFile("levels/a.scenario", """
            {
              "tag": "scenario", "version": 1,
              "physics": "globals/missing.physics_settings",
              "scenery_palette": [ { "scenery": "objects/bad.scenery" } ],
              "scenery": [
                { "palette": 0 },
                { "palette": 1, "position": [0, 99999, 0] }
              ]
            }
            """);
        WriteFile("objects/bad.scenery", "{");
        WriteFile("objects/Upper Case.scenery", "{}");
        WriteFile("objects/huge.scenery", """{ "tag": "scenery", "version": 1, "color": [0, 2, 0] }""");
        List<TagIssue> issues = NewLibrary().ValidateAll();
        Assert.Equal(
            [
                "levels/a.scenario physics",
                "levels/a.scenario scenery[1].palette",
                "levels/a.scenario scenery[1].position",
                "levels/a.scenario scenery_palette[0].scenery",
                "objects/Upper Case.scenery ",
                "objects/bad.scenery ",
                "objects/huge.scenery color",
            ],
            issues.Select(issue => $"{issue.Path} {issue.Field}").Order(StringComparer.Ordinal));
    }

    [Fact]
    public void TooManyElements_AreReported()
    {
        string entries = string.Join(",", Enumerable.Repeat("""{ "scenery": null }""", 257));
        WriteFile("a.scenario", $$"""{ "tag": "scenario", "version": 1, "scenery_palette": [{{entries}}] }""");
        Assert.Contains("257", Assert.Single(NewLibrary().ValidateAll()).Message);
    }

    // ---- Paths and references ----

    [Theory]
    [InlineData("objects/crate.scenery", true)]
    [InlineData("crate.scenery", true)]
    [InlineData("../crate.scenery", false)]
    [InlineData("objects/../../crate.scenery", false)]
    [InlineData("/crate.scenery", false)]
    [InlineData("c:/crate.scenery", false)]
    [InlineData("objects\\crate.scenery", false)]
    [InlineData("objects/Crate.scenery", false)]
    [InlineData("objects/crate", false)]
    [InlineData("objects/.scenery", false)]
    [InlineData("objects/crate.unknown", false)]
    [InlineData("crate.scenery\n", false)]
    [InlineData("", false)]
    public void Paths_MustStayInTheFolder(string path, bool valid)
    {
        Assert.Equal(valid, NewLibrary().IsValidPath(path));
        Assert.Equal(valid, NewLibrary().Load(path) is not null);
    }

    [Fact]
    public void Reference_ToTheWrongTypeOfTag_IsRejected()
    {
        WriteFile("a.scenario", """{ "tag": "scenario", "version": 1, "physics": "crate.scenery" }""");
        Assert.Contains("Expected a physics_settings", Assert.Single(NewLibrary().Load("a.scenario")!.LoadIssues).Message);

        TagWorkspace workspace = NewWorkspace();
        TagDocument crate = Create(workspace, "objects/crate.scenery");
        TagDocument level = Create(workspace, "b.scenario");
        Assert.Throws<ArgumentException>(() => Field(level, "physics").MakeReference(crate.Slot));
    }

    [Fact]
    public void FindReferences_FindsEveryUse()
    {
        TagWorkspace workspace = NewWorkspace();
        BuildLevel(workspace);
        SaveAll(workspace);
        TagLibrary library = NewLibrary();
        Assert.Equal([new TagUse("levels/test.scenario", "scenery_palette[1].scenery")], library.FindReferences("objects/ball.scenery"));
        Assert.Equal([new TagUse("levels/test.scenario", "physics")], library.FindReferences("globals/default.physics_settings"));
        Assert.Empty(library.FindReferences("levels/test.scenario"));
    }

    [Fact]
    public void Edit_IsSeenThroughExistingReferences()
    {
        TagWorkspace workspace = NewWorkspace();
        var level = (ScenarioTag)BuildLevel(workspace).Slot.Tag;
        TagDocument crate = workspace.Open("objects/crate.scenery", out _)!;
        SceneryTag before = level.SceneryPalette[0].Scenery.Tag!;
        Set(crate, "size", new Vector3(9, 9, 9));
        Assert.Equal(new Vector3(9, 9, 9), level.SceneryPalette[0].Scenery.Tag!.Size);

        // The old version is untouched, not modified in place.
        Assert.Equal(new Vector3(1, 2.5f, 1e-2f), before.Size);
    }

    // ---- Editing ----

    [Fact]
    public void UndoAndRedo_StepThroughEdits_AndTrackWhatIsSaved()
    {
        TagDocument document = Create(NewWorkspace(), "a.physics_settings");
        Assert.True(document.IsDirty);
        document.Save();
        Assert.False(document.IsDirty);

        Set(document, "gravity", 1f);
        Set(document, "gravity", 2f);
        TagField gravity = Field(document, "gravity");
        document.Edit((Tag)document.Slot.Definition.Struct.With(document.Slot.Tag, gravity, 2.5f), continues: true);
        document.Undo();
        Assert.Equal(1f, gravity.Get(document.Slot.Tag));
        document.Undo();
        Assert.Equal(9.81f, gravity.Get(document.Slot.Tag));
        Assert.False(document.IsDirty);
        Assert.False(document.CanUndo);
        document.Undo();

        document.Redo();
        document.Redo();
        Assert.Equal(2.5f, gravity.Get(document.Slot.Tag));
        document.Undo();
        Set(document, "friction", 0f);
        Assert.False(document.CanRedo);
    }

    [Fact]
    public void Closing_ThrowsAwayUnsavedChanges()
    {
        TagWorkspace workspace = NewWorkspace();
        TagDocument saved = Create(workspace, "a.physics_settings");
        saved.Save();
        Set(saved, "gravity", 1f);
        workspace.Close(saved);
        Assert.Equal(9.81f, ((PhysicsSettingsTag)saved.Slot.Tag).Gravity);

        TagDocument never = Create(workspace, "b.physics_settings");
        workspace.Close(never);
        Assert.Equal(TagState.Missing, never.Slot.State);
        Assert.Null(workspace.Open("b.physics_settings", out _));
        Assert.NotNull(workspace.Create("b.physics_settings", out _));
        Assert.Null(workspace.Create("a.physics_settings", out _));
    }

    [Fact]
    public void RearrangingAPalette_KeepsPlacementsPointingAtTheSameScenery()
    {
        TagDocument document = BuildLevel(NewWorkspace());
        Assert.Equal([0, 1], Palettes());

        // Swap the two entries.
        Renumber(old => 1 - old);
        Assert.Equal([1, 0], Palettes());

        // Remove the first entry: what used it now uses nothing.
        Renumber(old => old == 0 ? -1 : old - 1);
        Assert.Equal([0, -1], Palettes());

        void Renumber(Func<int, int> newIndex) =>
            document.Edit(TagEdits.Renumber(document.Slot.Definition, document.Slot.Tag, "scenery_palette", newIndex));

        int[] Palettes() => [.. ((ScenarioTag)document.Slot.Tag).Scenery.Select(placement => placement.Palette)];
    }

    [Fact]
    public void CheckAll_SeesFilesFixedOutsideTheEditor_AndKeepsUnsavedWork()
    {
        WriteFile("objects/a.scenery", "{");
        TagWorkspace workspace = NewWorkspace();
        TagDocument open = Create(workspace, "objects/b.scenery");
        Set(open, "color", new TagColor(5, 0, 0));
        Assert.Equal(["objects/a.scenery", "objects/b.scenery"], workspace.CheckAll().Select(issue => issue.Path));

        WriteFile("objects/a.scenery", "\uFEFF{ \"tag\": \"scenery\", \"version\": 1 }");
        Assert.Equal(["objects/b.scenery"], workspace.CheckAll().Select(issue => issue.Path));
        Assert.Equal(5, ((SceneryTag)open.Slot.Tag).Color.Red);
    }

    // ---- Versions ----

    [Tag("sample", 2)]
    private sealed class SampleTag : Tag
    {
        [TagField("Renamed from 'speed' in version 2.", OldNames = ["speed"])]
        public float MaxSpeed { get; private set; } = 5;
    }

    [Fact]
    public void OldVersion_IsUpgraded()
    {
        WriteFile("a.sample", """{ "tag": "sample", "version": 1, "speed": 12, "dropped": true }""");
        var library = new TagLibrary(_folder, new TagTypes(typeof(SampleTag)));
        TagSlot slot = library.Load("a.sample")!;
        Assert.Equal(12, ((SampleTag)slot.Tag).MaxSpeed);
        Assert.False(Assert.Single(slot.LoadIssues).IsError);

        new TagWorkspace(library).Open("a.sample", out _)!.Save();
        string text = File.ReadAllText(Path.Combine(_folder, "a.sample"));
        Assert.Contains("\"version\": 2", text);
        Assert.Contains("\"max_speed\": 12", text);

        // The old name is only understood in old files.
        WriteFile("b.sample", """{ "tag": "sample", "version": 2, "speed": 12 }""");
        Assert.Equal(TagState.Invalid, library.Load("b.sample")!.State);
    }

    [Tag("unsafe", 1)]
    private sealed class UnsafeTag : Tag
    {
        [TagField("Anyone could change this.")]
        public float Value { get; set; }
    }

    [Fact]
    public void Law1_TagsWithReachableSettersAreRefused() =>
        Assert.Contains("Law 1", Assert.Throws<ArgumentException>(() => new TagTypes(typeof(UnsafeTag))).Message);

    [Fact]
    public void Law1_OnlyEditorsAndImportersUseTheEditingNamespace()
    {
        string source = Path.Combine(Repository.Root, "src");
        string[] allowed = ["Engine.Core/Tags/", "Engine.Core/Editor/", "Engine.Core/Importing/", "Lifeworker/", "Builder/", "Tests/"];
        IEnumerable<string> users = Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)
            .Where(file => File.ReadAllText(file).Contains("Tags.Editing", StringComparison.Ordinal))
            .Select(file => Path.GetRelativePath(source, file).Replace('\\', '/'));
        Assert.DoesNotContain(users, file => !allowed.Any(file.StartsWith));
    }

    [Fact]
    public void Bounds_AreCheckedAndSaved()
    {
        WriteFile("a.actor", """{ "tag": "actor", "version": 1, "target_search_time": [3, 9.5], "pursuit_position_time": [5, 2] }""");
        WriteFile("b.actor", """{ "tag": "actor", "version": 1, "target_search_time": [3] }""");
        TagWorkspace workspace = NewWorkspace();
        TagDocument document = workspace.Open("a.actor", out _)!;
        Assert.Equal(new TagBounds(3, 9.5f), ((ActorTag)document.Slot.Tag).TargetSearchTime);
        Assert.Equal("pursuit_position_time", Assert.Single(TagValidator.Validate(document.Slot)).Field);
        document.Save();
        Assert.Contains("\"target_search_time\": [3, 9.5]", File.ReadAllText(Path.Combine(_folder, "a.actor")));
        Assert.Null(workspace.Open("b.actor", out string? error));
        Assert.Contains("two numbers", error);
    }

    // ---- The repository's own tags ----

    [Fact]
    public void EveryTagInTheRepository_IsValid()
    {
        // Speech is not kept in the repository, so a biped's dialogue and a conversation's lines may not have been made here yet.
        var library = new TagLibrary(Path.Combine(Repository.Root, "tags"), TagTypes.Engine);
        Assert.DoesNotContain(library.ValidateAll(), issue => issue.IsError || !issue.Message.Contains("made on this computer"));
        Assert.NotEmpty(library.ListFiles());
    }

    [Fact]
    public void ATagThatIsMadeLocally_IsOnlyWorthAWarningWhenItIsMissing()
    {
        WriteFile("a.biped", """{ "tag": "biped", "version": 1, "dialogue": "voice.dialogue", "weapon": "gun.weapon" }""");
        List<TagIssue> issues = NewLibrary().ValidateAll();
        Assert.Equal([("dialogue", false), ("weapon", true)], issues.Select(issue => (issue.Field, issue.IsError)).Order());
        Assert.Contains("made on this computer", issues.Single(issue => !issue.IsError).Message);

        // One that is there but broken is still an error.
        WriteFile("voice.dialogue", "{");
        Assert.Equal(3, NewLibrary().ValidateAll().Count(issue => issue.IsError));
    }

    /// <summary>Otherwise the first edit of a tag would show up in git as unrelated changes.</summary>
    [Fact]
    public void EveryTagInTheRepository_IsStoredTheWayItWouldBeSaved()
    {
        string source = Path.Combine(Repository.Root, "tags");
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string copy = Path.Combine(_folder, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }

        TagWorkspace workspace = NewWorkspace();
        foreach (string path in workspace.ListPaths())
        {
            workspace.Open(path, out _)!.Save();
            Assert.Equal(
                File.ReadAllText(Path.Combine(source, path)).ReplaceLineEndings("\n"), File.ReadAllText(Path.Combine(_folder, path)));
        }
    }
}

using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using Engine.Core.Editor;
using Engine.Core.Importing;
using Engine.Core.Rendering;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Tests;

/// <summary>A test that needs Blender. It is skipped on a computer that has none, such as the one that checks every push.</summary>
public sealed class BlenderFactAttribute : FactAttribute
{
    public BlenderFactAttribute()
    {
        if (BlenderJob.FindBlender() is null)
        {
            Skip = "Blender is not on this computer.";
        }
    }
}

/// <summary>
/// "Open in Blender": what Lifeworker hands to Blender, and what comes back when the
/// file is saved there. Also how an editor keeps up with source files and tags that
/// other programs write. These use a copy of the trooper and its weapons, with the
/// source files beside the tags as they are in the repository.
/// </summary>
public sealed class BlenderTests : IDisposable
{
    private const string Trooper = "objects/characters/trooper/trooper";
    private const string Sergeant = "objects/characters/trooper/sergeant.biped";

    private static readonly Matrix4x4 Turn = Matrix4x4.CreateRotationY(MathF.PI);

    private readonly string _folder = Directory.CreateTempSubdirectory("ring-blender-").FullName;
    private readonly TagWorkspace _workspace;

    public BlenderTests()
    {
        Copy("tags", name => !name.Contains("sentinel", StringComparison.Ordinal) && !name.Contains("raider", StringComparison.Ordinal)
            && !name.Contains("carbine", StringComparison.Ordinal) && !name.Contains("animation_test", StringComparison.Ordinal));
        Copy("data", name => name.StartsWith("objects/characters/trooper/trooper.glb", StringComparison.Ordinal)
            || name.StartsWith("objects/weapons/rifle/", StringComparison.Ordinal) || name.StartsWith("objects/weapons/pistol/", StringComparison.Ordinal));
        _workspace = new TagWorkspace(new TagLibrary(Path.Combine(_folder, "tags"), TagTypes.Engine));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private TagLibrary Library => _workspace.Library;

    private T Get<T>(string path) where T : Tag => (T)Library.Load(path)!.Tag;

    private void Copy(string top, Func<string, bool> wanted)
    {
        string source = Path.Combine(Repository.Root, top);
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string name = Path.GetRelativePath(source, file).Replace('\\', '/');
            if (wanted(name))
            {
                string copy = Path.Combine(_folder, top, name);
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                File.Copy(file, copy);
            }
        }
    }

    /// <summary>The sergeant as Lifeworker first shows it: a rifle in hand and a pistol stowed.</summary>
    private PreviewScene Show() => PreviewScene.Make(Library, Library.Load(Sergeant)!, null, null);

    private BlenderJob MakeJob(PreviewScene scene, int clip, float seconds)
    {
        BlenderJob? job = BlenderJob.Make(Library, scene, clip, seconds, out string? problem);
        Assert.Null(problem);
        return job!;
    }

    [Fact]
    public void TheJob_SaysWhatWasOnScreen()
    {
        PreviewScene scene = Show();
        int clip = scene.Graph!.Find(AnimationGraphTag.Standing, scene.Label, AnimationAction.MoveFront);
        AnimationClip moving = scene.Graph.Animations[clip];
        BlenderJob job = MakeJob(scene, clip, 10 / moving.FramesPerSecond);

        Assert.EndsWith("trooper.blend", job.WorkingFile, StringComparison.Ordinal);
        Assert.EndsWith("trooper.glb", job.Source, StringComparison.Ordinal);
        Assert.True(job.MakesWorkingFile);
        Assert.Equal(moving.Name, job.Clip);
        Assert.Equal(10, job.Frame);
        Assert.Equal(moving.FramesPerSecond, job.FramesPerSecond);
        Assert.Null(job.Note);

        // Both weapons, each hung from the bone its marker is on.
        ModelTag model = scene.Model!;
        Assert.Equal(["weapon in hand", "weapon stowed"], job.Helpers.Select(helper => helper.Name));
        Assert.EndsWith("rifle.glb", job.Helpers[0].File, StringComparison.Ordinal);
        Assert.EndsWith("pistol.glb", job.Helpers[1].File, StringComparison.Ordinal);
        Assert.Equal(model.Nodes[model.Markers[model.FindMarker(scene.Hand)].Node].Name, job.Helpers[0].Bone);
        Assert.Equal(model.Nodes[model.Markers[model.FindMarker(scene.StowAt)].Node].Name, job.Helpers[1].Bone);

        // Every marker, with what the tag stores so that the importer can tell who moved it last.
        Assert.Equal(model.Markers.Select(marker => marker.Name), job.Markers.Select(marker => marker.Name));
        Assert.All(job.Markers, (marker, index) => Assert.Equal(model.Markers[index].Position, marker.ShownPosition));

        // A file Blender can read: plain JSON with the paths whole.
        using JsonDocument json = JsonDocument.Parse(job.ToJson());
        Assert.Equal(job.Source, json.RootElement.GetProperty("make_from").GetString());
        Assert.Equal(2, json.RootElement.GetProperty("helpers").GetArrayLength());
        Assert.Equal(6, json.RootElement.GetProperty("markers")[0].GetProperty("shown").GetArrayLength());
    }

    [Fact]
    public void TheJob_OpensTheBlendFile_OnceThereIsOne()
    {
        BlenderJob first = MakeJob(Show(), -1, 0);
        Assert.Equal(["--python", "script.py", "--", "job.json"], first.ListArguments("script.py", "job.json"));

        File.WriteAllText(first.WorkingFile, "");
        BlenderJob second = MakeJob(Show(), -1, 0);
        Assert.False(second.MakesWorkingFile);
        Assert.Equal([second.WorkingFile, "--python", "script.py", "--", "job.json"], second.ListArguments("script.py", "job.json"));
        using JsonDocument json = JsonDocument.Parse(second.ToJson());
        Assert.Equal("", json.RootElement.GetProperty("make_from").GetString());
    }

    [Fact]
    public void AModelWithNoSourceFile_CannotBeOpened()
    {
        File.Delete(Path.Combine(_folder, "data", "objects", "characters", "trooper", "trooper.glb"));
        Assert.Null(BlenderJob.Make(Library, Show(), -1, 0, out string? problem));
        Assert.Contains("is not in the data folder", problem, StringComparison.Ordinal);
    }

    /// <summary>Makes a source file look as if another program wrote it a moment ago, long enough for it to have finished.</summary>
    private void Touch(string name, double secondsAgo = 2) =>
        File.SetLastWriteTimeUtc(Path.Combine(_folder, "data", name), DateTime.UtcNow.AddSeconds(-secondsAgo));

    [Fact]
    public void ASourceFileWrittenAgain_IsImportedByItself()
    {
        const string Source = "objects/characters/trooper/trooper.glb";
        ModelTag model = Get<ModelTag>(Trooper + ".model");
        AnimationGraphTag graph = Get<AnimationGraphTag>(Trooper + ".animation_graph");
        var follower = new TagFollower(_workspace);

        // The first look only takes note of how things are.
        Assert.Empty(follower.Follow());
        Assert.Empty(follower.Follow());

        // A file that is still being written is left for the next look.
        Touch(Source, secondsAgo: 0);
        Assert.Empty(follower.Follow());
        Assert.Same(model, Get<ModelTag>(Trooper + ".model"));

        // Once it has been left alone for a moment, both tags that come from it are imported.
        Touch(Source);
        List<EditorMessage> messages = follower.Follow();
        Assert.DoesNotContain(messages, message => message.IsError);
        Assert.Contains(messages, message => message.Text == $"Imported {Trooper}.model again from its source.");
        Assert.Contains(messages, message => message.Text == $"Imported {Trooper}.animation_graph again from its source.");
        Assert.NotSame(model, Get<ModelTag>(Trooper + ".model"));
        Assert.NotSame(graph, Get<AnimationGraphTag>(Trooper + ".animation_graph"));
        Assert.Equal(model.Markers.Select(marker => marker.Position), Get<ModelTag>(Trooper + ".model").Markers.Select(marker => marker.Position));

        // And that is the end of it until the file changes again.
        Assert.Empty(follower.Follow());
    }

    [Fact]
    public void UnsavedWork_KeepsItsSourceFromBeingImported_AndAnOpenTagShowsWhatWasImported()
    {
        TagDocument document = _workspace.Open(Trooper + ".model", out _)!;
        var follower = new TagFollower(_workspace);
        Assert.Empty(follower.Follow());

        // Imported while it is open and unchanged: the tab shows the new tag, and has nothing unsaved.
        Tag before = document.Slot.Tag;
        Assert.DoesNotContain(follower.ImportAgain(document.Path), message => message.IsError);
        Assert.NotSame(before, document.Slot.Tag);
        Assert.False(document.IsDirty);

        // With a marker moved and not saved, the import waits, says so once, and loses nothing.
        var model = (ModelTag)document.Slot.Tag;
        Vector3 byHand = model.Markers[0].Position + new Vector3(0.05f, 0, 0);
        document.Edit(PreviewScene.MoveMarker(document.Slot.Definition, model, 0, byHand, model.Markers[0].Rotation));
        Touch("objects/characters/trooper/trooper.glb");
        EditorMessage refused = Assert.Single(follower.Follow(), message => message.Text.StartsWith(Trooper + ".model", StringComparison.Ordinal));
        Assert.True(refused.IsError);
        Assert.Contains("unsaved changes", refused.Text, StringComparison.Ordinal);
        Assert.True(document.IsDirty);
        Assert.Empty(follower.Follow());

        // Saved, it can be imported, and the marker stays where it was put.
        document.Save();
        Assert.DoesNotContain(follower.ImportAgain(document.Path), message => message.IsError);
        Assert.Equal(byHand, ((ModelTag)document.Slot.Tag).Markers[0].Position);
        Assert.False(((ModelTag)document.Slot.Tag).Markers[0].FromSource);
    }

    [Fact]
    public void ATagSavedByAnotherProgram_IsReadAgain_AndOneWithNoSourceCannotBeImported()
    {
        const string Rifle = "objects/weapons/rifle/rifle.weapon";
        Tag before = Library.Load(Rifle)!.Tag;
        var follower = new TagFollower(_workspace);
        Assert.Empty(follower.Follow());

        string file = Path.Combine(_folder, "tags", Rifle);
        File.WriteAllText(file, File.ReadAllText(file));
        File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddSeconds(-2));
        Assert.Equal([new EditorMessage($"Reloaded {Rifle}.")], follower.Follow());
        Assert.NotSame(before, Library.Load(Rifle)!.Tag);

        // Only models and animation graphs remember a source, and it has to be in the data folder.
        Assert.True(Assert.Single(follower.ImportAgain(Rifle)).IsError);
        File.Delete(Path.Combine(_folder, "data", "objects", "weapons", "rifle", "rifle.glb"));
        EditorMessage missing = Assert.Single(follower.ImportAgain("objects/weapons/rifle/rifle.model"));
        Assert.Contains("is not in the data folder", missing.Text, StringComparison.Ordinal);
    }

    [BlenderFact]
    public void SavingInBlender_SendsTheCharacterBack_WithoutTheWeapons()
    {
        PreviewScene scene = Show();
        ModelTag before = scene.Model!;
        AnimationGraphTag graphBefore = scene.Graph!;
        int clip = graphBefore.Find(AnimationGraphTag.Standing, scene.Label, AnimationAction.MoveFront);
        float seconds = 7 / graphBefore.Animations[clip].FramesPerSecond;
        BlenderJob job = MakeJob(scene, clip, seconds);
        using JsonDocument report = RunBlender(job, save: true);

        // Blender made the working file, and kept the source as it was beside the new one.
        Assert.True(File.Exists(job.WorkingFile));
        Assert.True(File.Exists(job.Source + ".bak"));
        Assert.Contains("Made trooper.blend", report.RootElement.GetProperty("messages")[0].GetString(), StringComparison.Ordinal);

        // On the frame that was showing, each weapon is where the engine draws it. Blender shows the clip by itself, with no aiming.
        var poser = new Poser();
        var bones = new Matrix4x4[ModelTag.MaxNodes];
        poser.FindBones(before, new Playing(graphBefore, clip, seconds, -1, 0), bones);
        AssertPlaced(report, "weapon in hand", poser.FindHeld(before, scene.Hand, scene.Held, scene.Grip)!.Value, before, scene.Held!);
        AssertPlaced(report, "weapon stowed", poser.FindHeld(before, scene.StowAt, scene.Stowed, ModelTag.StowMarker)!.Value, before, scene.Stowed!);

        // What came back is the same character: bones, markers, clips, and which bones each clip moves.
        var follower = new TagFollower(_workspace);
        Assert.DoesNotContain(follower.ImportAgain(Trooper + ".model"), message => message.IsError);
        Assert.DoesNotContain(follower.ImportAgain(Trooper + ".animation_graph"), message => message.IsError);
        ModelTag after = Get<ModelTag>(Trooper + ".model");
        AnimationGraphTag graphAfter = Get<AnimationGraphTag>(Trooper + ".animation_graph");
        Assert.NotSame(before, after);
        Assert.Equal(before.Nodes.Select(node => node.Name), after.Nodes.Select(node => node.Name));
        Assert.Equal(before.Parts.Count, after.Parts.Count);
        Assert.True(Vector3.Distance(before.Size, after.Size) < 0.002f, $"The model is {after.Size} and was {before.Size}.");
        Assert.Equal(before.Markers.Count, after.Markers.Count);
        for (int i = 0; i < before.Markers.Count; i++)
        {
            Assert.Equal(before.Markers[i].Name, after.Markers[i].Name);
            AssertNear(Poser.FindRestMarker(before, i), Poser.FindRestMarker(after, i), 0.0005f);
        }

        // Blender puts the clips in order of name, so each is found by its name.
        Assert.Equal(graphBefore.Animations.Select(animation => animation.Name).Order(), graphAfter.Animations.Select(animation => animation.Name));
        Assert.Equal(graphBefore.Nodes.Select(node => node.Name), graphAfter.Nodes.Select(node => node.Name));
        int FindAfter(int animation) => graphAfter.Animations.ToList().FindIndex(found => found.Name == graphBefore.Animations[animation].Name);
        for (int i = 0; i < graphBefore.Animations.Count; i++)
        {
            Assert.Equal(graphBefore.Animations[i].FrameCount, graphAfter.Animations[FindAfter(i)].FrameCount);
            Assert.Equal(graphBefore.Animations[i].FramesPerSecond, graphAfter.Animations[FindAfter(i)].FramesPerSecond);
            for (int node = 0; node < graphBefore.Nodes.Count; node++)
            {
                Assert.True(graphBefore.Moves(i, node) == graphAfter.Moves(FindAfter(i), node),
                    $"Whether '{graphBefore.Animations[i].Name}' moves {graphBefore.Nodes[node].Name} changed.");
            }
        }

        // Every slot is still filled by the clip of the same name, and the feet still come down on the same frames.
        foreach (AnimationAction action in Enum.GetValues<AnimationAction>())
        {
            int was = graphBefore.FindExactly(AnimationGraphTag.Standing, scene.Label, action);
            Assert.Equal(was < 0 ? -1 : FindAfter(was), graphAfter.FindExactly(AnimationGraphTag.Standing, scene.Label, action));
        }

        Assert.Equal(graphBefore.Animations[clip].LeftFootFrameIndex, graphAfter.Animations[FindAfter(clip)].LeftFootFrameIndex);

        // And it stands the same way in the middle of a clip.
        var bonesAfter = new Matrix4x4[ModelTag.MaxNodes];
        new Poser().FindBones(after, new Playing(graphAfter, FindAfter(clip), seconds, -1, 0), bonesAfter);
        new Poser().FindBones(before, new Playing(graphBefore, clip, seconds, -1, 0), bones);
        for (int node = 0; node < before.Nodes.Count; node++)
        {
            AssertNear(bones[node], bonesAfter[node], 0.002f);
        }
    }

    [BlenderFact]
    public void AMarkerMovedInBlender_ComesBack_UnlessItWasMovedHereSince()
    {
        // Lined up by hand, so an ordinary import would keep them. Blender is shown where they are.
        PreviewScene scene = Show();
        ModelTag before = scene.Model!;
        Assert.All(before.Markers, marker => Assert.False(marker.FromSource));
        int back = before.FindMarker("back");
        int hip = before.FindMarker("hip");
        BlenderJob job = MakeJob(scene, -1, 0);

        // In Blender both are moved 5 cm. Then, back here, the hip is moved by hand.
        RunBlender(job, save: true, "for name in ['#back', '#hip']: bpy.data.objects[name].location.z += 0.05").Dispose();
        TagDocument document = _workspace.Open(Trooper + ".model", out _)!;
        Vector3 byHand = before.Markers[hip].Position + new Vector3(0.2f, 0, 0);
        document.Edit(PreviewScene.MoveMarker(document.Slot.Definition, before, hip, byHand, before.Markers[hip].Rotation));
        document.Save();

        Assert.DoesNotContain(new TagFollower(_workspace).ImportAgain(Trooper + ".model"), message => message.IsError);
        ModelTag after = Get<ModelTag>(Trooper + ".model");
        Assert.InRange(Vector3.Distance(after.Markers[back].Position, before.Markers[back].Position), 0.0495f, 0.0505f);
        Assert.True(after.Markers[back].FromSource);
        Assert.Equal(byHand, after.Markers[hip].Position);
        Assert.False(after.Markers[hip].FromSource);

        // The ones nobody moved are where they were, to the last digit.
        int hand = before.FindMarker("right hand");
        Assert.Equal(before.Markers[hand].Position, after.Markers[hand].Position);
        Assert.Equal(before.Markers[hand].Rotation, after.Markers[hand].Rotation);
    }

    [BlenderFact]
    public void SavingAgain_WithNothingChanged_LeavesTheTagsAsTheyAre()
    {
        // Once round, to make the working file and take in what Blender does to the numbers.
        var follower = new TagFollower(_workspace);
        RunBlender(MakeJob(Show(), -1, 0), save: true).Dispose();
        Assert.DoesNotContain(follower.ImportAgain(Trooper + ".model"), message => message.IsError);
        Assert.DoesNotContain(follower.ImportAgain(Trooper + ".animation_graph"), message => message.IsError);
        ModelTag first = Get<ModelTag>(Trooper + ".model");
        AnimationGraphTag firstGraph = Get<AnimationGraphTag>(Trooper + ".animation_graph");

        // Round again from the .blend, as every later press of the button goes.
        BlenderJob job = MakeJob(Show(), firstGraph.Find(AnimationGraphTag.Standing, "rifle", AnimationAction.Idle), 0);
        Assert.False(job.MakesWorkingFile);
        using JsonDocument report = RunBlender(job, save: true);
        Assert.Empty(report.RootElement.GetProperty("messages").EnumerateArray());
        Assert.DoesNotContain(follower.ImportAgain(Trooper + ".model"), message => message.IsError);
        List<EditorMessage> imported = follower.ImportAgain(Trooper + ".animation_graph");

        // Besides saying it was read, it only notes that the trooper's wave is in no slot, which is meant.
        Assert.Single(imported, message => !message.Text.Contains("only a script can play it", StringComparison.Ordinal));
        Assert.DoesNotContain(imported, message => message.IsError);

        ModelTag second = Get<ModelTag>(Trooper + ".model");
        AnimationGraphTag secondGraph = Get<AnimationGraphTag>(Trooper + ".animation_graph");
        Assert.Equal(firstGraph.Animations.Select(clip => clip.Name), secondGraph.Animations.Select(clip => clip.Name));
        Assert.Equal(firstGraph.Animations.Select(clip => clip.FrameCount), secondGraph.Animations.Select(clip => clip.FrameCount));
        for (int i = 0; i < first.Markers.Count; i++)
        {
            Assert.Equal(first.Markers[i].Position, second.Markers[i].Position);
            Assert.Equal(first.Markers[i].Rotation, second.Markers[i].Rotation);
            Assert.True(second.Markers[i].FromSource);
        }

        // The weapons were in the scene both times and in the file neither time.
        Assert.Equal(first.Parts.Count, second.Parts.Count);
        Assert.Equal(first.VertexCount, second.VertexCount);
    }

    private JsonDocument RunBlender(BlenderJob job, bool save, string? then = null) => Run(_folder, job, save, then);

    /// <summary>Runs Blender without a window, as the button would with one, and optionally saves the file.</summary>
    /// <param name="folder">Somewhere to put the job and the report.</param>
    /// <param name="then">Python to run in Blender before saving, or null.</param>
    /// <returns>What the script reported.</returns>
    internal static JsonDocument Run(string folder, BlenderJob job, bool save, string? then = null)
    {
        string jobFile = Path.Combine(folder, "job.json");
        string reportFile = Path.Combine(folder, "report.json");
        File.WriteAllText(jobFile, job.ToJson(reportFile));
        string script = Path.Combine(Repository.Root, "scripts", "open-in-blender.py");
        var start = new ProcessStartInfo(BlenderJob.FindBlender()!)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        string after = "import bpy\n" + (then is null ? "" : then + "\n") + (save ? "bpy.ops.wm.save_mainfile()\n" : "");
        List<string> arguments = ["-b", "--factory-startup", .. job.ListArguments(script, jobFile)];

        // Blender takes everything after -- as the script's own, so what runs afterwards goes before it.
        arguments.InsertRange(arguments.IndexOf("--"), ["--python-expr", after]);
        arguments.ForEach(start.ArgumentList.Add);
        using Process process = Process.Start(start)!;
        Task<string> errors = process.StandardError.ReadToEndAsync();
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        Assert.True(File.Exists(reportFile), $"Blender did not finish the script.\n{output}\n{errors.Result}");
        Assert.True(!save || output.Contains("open-in-blender: wrote", StringComparison.Ordinal), $"Saving did not write the glTF file.\n{output}\n{errors.Result}");
        return JsonDocument.Parse(File.ReadAllText(reportFile));
    }

    /// <summary>Checks where Blender has a weapon against where the engine draws it.</summary>
    /// <param name="place">Where the engine has it, compared with the character's model.</param>
    internal static void AssertPlaced(JsonDocument report, string name, Matrix4x4 place, ModelTag holder, ModelTag carried)
    {
        float[] numbers = [.. report.RootElement.GetProperty("helpers").GetProperty(name).EnumerateArray().Select(number => number.GetSingle())];

        // Back from Blender's axes, which have Z up, to the files', and from W first to W last.
        var position = new Vector3(numbers[0], numbers[2], -numbers[1]);
        var rotation = new Quaternion(numbers[4], numbers[6], -numbers[5], numbers[3]);
        Matrix4x4 expected = (carried.TurnAround ? Turn : Matrix4x4.Identity) * place * (holder.TurnAround ? Turn : Matrix4x4.Identity);
        AssertNear(expected, Matrix4x4.CreateFromQuaternion(rotation) * Matrix4x4.CreateTranslation(position), 0.001f);
    }

    internal static void AssertNear(Matrix4x4 expected, Matrix4x4 actual, float within)
    {
        for (int row = 0; row < 4; row++)
        {
            for (int column = 0; column < 4; column++)
            {
                Assert.True(MathF.Abs(expected[row, column] - actual[row, column]) <= within,
                    $"Row {row}, column {column}: expected {expected[row, column]}, got {actual[row, column]}.\n{expected}\n{actual}");
            }
        }
    }
}

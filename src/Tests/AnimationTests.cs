using System.Globalization;
using System.Numerics;
using Engine.Core.Editor;
using Engine.Core.Importing;
using Engine.Core.Objects;
using Engine.Core.Rendering;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Tests;

/// <summary>Skeletons, clips, and which clip a biped plays. Everything here is made in the test, so no character has to be in the repository.</summary>
public sealed class AnimationTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("ring-animation-").FullName;
    private readonly TestLevel _level = new();

    public void Dispose()
    {
        _level.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private TagLibrary NewLibrary() => new(Path.Combine(_folder, "tags"), TagTypes.Engine);

    /// <summary>
    /// A glTF with a triangle at (0,0,0), (1,0,0) and (0,2,0) on two bones: Root, and Arm
    /// one meter up it. The top corner is moved three parts by Arm and one by Root. The file
    /// lists Arm first, and hangs Root from a node that is not a bone, as Blender's files do.
    /// Its clip, if it has one, swings Arm a quarter turn about Z and back, over one second.
    /// </summary>
    /// <param name="armature">Anything to add to the node the skeleton hangs from, such as a scale.</param>
    /// <param name="hasMarker">True to hang a marker called "#Right Hand" half a meter up the arm.</param>
    private string WriteRig(
        string name, bool hasClip = true, string armature = "", string arm = "Arm", bool hasSkin = true, bool hasMarker = false,
        string clipName = "Scene")
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        foreach (float number in (float[])[0, 0, 0, 1, 0, 0, 0, 2, 0])
        {
            writer.Write(number);
        }

        // Which bones, by the file's numbering: 0 is Arm and 1 is Root.
        writer.Write((byte[])[1, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0]);
        foreach (float number in (float[])[1, 0, 0, 0, 1, 0, 0, 0, 0.75f, 0.25f, 0, 0])
        {
            writer.Write(number);
        }

        // What takes a corner to each bone: for Arm, down one meter. Then for Root, nothing.
        foreach (float number in (float[])[1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, -1, 0, 1, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1])
        {
            writer.Write(number);
        }

        float half = MathF.Sqrt(0.5f);
        foreach (float number in (float[])[0, 0.5f, 1, 0, 0, 0, 1, 0, 0, half, half, 0, 0, 0, 1])
        {
            writer.Write(number);
        }

        writer.Flush();
        string data = Convert.ToBase64String(stream.ToArray());
        string clip = hasClip
            ? $$"""
              "animations": [{ "name": "{{clipName}}", "samplers": [{ "input": 4, "output": 5 }], "channels": [{ "sampler": 0, "target": { "node": 2, "path": "rotation" } }] }],
              """
            : "";
        string skin = hasSkin ? """ "skins": [{ "joints": [2, 1], "inverseBindMatrices": 3 }], """ : "";
        string file = Path.Combine(_folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, $$"""
            {
              "asset": { "version": "2.0" }, "scene": 0, "scenes": [{ "nodes": [0, 3] }],
              "nodes": [
                { "name": "Armature", "children": [1] {{armature}} },
                { "name": "Root", "children": [2] },
                { "name": "{{arm}}", "translation": [0, 1, 0] {{(hasMarker ? ", \"children\": [4]" : "")}} },
                { "name": "Body", "mesh": 0 {{(hasSkin ? ", \"skin\": 0" : "")}} }
                {{(hasMarker ? ", { \"name\": \"#Right Hand\", \"translation\": [0, 0.5, 0] }" : "")}}
              ],
              {{skin}} {{clip}}
              "meshes": [{ "primitives": [{ "attributes": { "POSITION": 0 {{(hasSkin ? ", \"JOINTS_0\": 1, \"WEIGHTS_0\": 2" : "")}} } }] }],
              "buffers": [{ "byteLength": {{stream.Length}}, "uri": "data:application/octet-stream;base64,{{data}}" }],
              "bufferViews": [
                { "buffer": 0, "byteLength": 36 }, { "buffer": 0, "byteOffset": 36, "byteLength": 12 },
                { "buffer": 0, "byteOffset": 48, "byteLength": 48 }, { "buffer": 0, "byteOffset": 96, "byteLength": 128 },
                { "buffer": 0, "byteOffset": 224, "byteLength": 12 }, { "buffer": 0, "byteOffset": 236, "byteLength": 48 }
              ],
              "accessors": [
                { "bufferView": 0, "componentType": 5126, "count": 3, "type": "VEC3", "min": [0, 0, 0], "max": [1, 2, 0] },
                { "bufferView": 1, "componentType": 5121, "count": 3, "type": "VEC4" },
                { "bufferView": 2, "componentType": 5126, "count": 3, "type": "VEC4" },
                { "bufferView": 3, "componentType": 5126, "count": 2, "type": "MAT4" },
                { "bufferView": 4, "componentType": 5126, "count": 3, "type": "SCALAR", "min": [0], "max": [1] },
                { "bufferView": 5, "componentType": 5126, "count": 3, "type": "VEC4" }
              ]
            }
            """);
        return file;
    }

    /// <summary>Where each corner of the triangle ends up with the model's bones as a clip has them.</summary>
    private static Vector3[] PlaceCorners(ModelTag model, AnimationGraphTag? graph = null, int animation = -1, float seconds = 0)
    {
        var bones = new Matrix4x4[model.Nodes.Count];
        new Poser().FindBones(model, graph, animation, seconds, -1, 0, bones);
        return [.. Enumerable.Range(0, model.VertexCount).Select(i =>
        {
            (Vector3 at, ModelSkin skin) = (model.Vertices[i].Position, model.Skin[i]);
            return (Vector3.Transform(at, bones[skin.Bone0]) * skin.Weight0 + Vector3.Transform(at, bones[skin.Bone1]) * skin.Weight1) / 255;
        })];
    }

    private static void AssertNear(Vector3 expected, Vector3 actual) =>
        Assert.True(Vector3.Distance(expected, actual) < 0.01f, $"Expected {expected}, and it is {actual}.");

    // ---- Skeletons ----

    [Fact]
    public void AModel_KeepsItsBones_ParentsFirst_AndWhatMovesEachCorner()
    {
        ImportResult result = Importer.ImportModel(NewLibrary(), WriteRig("rig.gltf"), "rig", "rig.gltf");
        Assert.Empty(result.Warnings);
        var model = (ModelTag)NewLibrary().Load("rig.model")!.Tag;
        Assert.Equal([("Root", -1), ("Arm", 0)], model.Nodes.Select(node => (node.Name, node.Parent)));
        Assert.Equal(new ModelSkin(0, 0, 0, 0, 255, 0, 0, 0), model.Skin[0]);

        // The heavier bone comes first, and the shares always add up to 255.
        Assert.Equal(new ModelSkin(1, 0, 0, 0, 191, 64, 0, 0), model.Skin[2]);
        Assert.Equal(new Vector3(0, 1, 0), model.NodeData[1].Rest.Translation);
        Assert.Equal(-1, model.NodeData[1].InverseBind.M42);
        Assert.Equal(new Vector3(1, 2, 0), model.Size);
        Assert.Empty(NewLibrary().ValidateAll());

        // At rest, every corner is where it was made.
        Assert.Equal([Vector3.Zero, Vector3.UnitX, new Vector3(0, 2, 0)], PlaceCorners(model));
    }

    [Fact]
    public void TurningAModelAround_IsRemembered_UntilToldOtherwise()
    {
        string file = WriteRig("rig.gltf");
        Importer.ImportModel(NewLibrary(), file, "rig", "rig.gltf", turn: true);
        var model = (ModelTag)NewLibrary().Load("rig.model")!.Tag;
        Assert.True(model.TurnAround);
        AssertNear(new Vector3(-1, 0, 0), PlaceCorners(model)[1]);
        AssertNear(new Vector3(0, 2, 0), PlaceCorners(model)[2]);

        Importer.ImportModel(NewLibrary(), file, "rig", "rig.gltf");
        AssertNear(new Vector3(-1, 0, 0), PlaceCorners((ModelTag)NewLibrary().Load("rig.model")!.Tag)[1]);
        Importer.ImportModel(NewLibrary(), file, "rig", "rig.gltf", turn: false);
        AssertNear(new Vector3(1, 0, 0), PlaceCorners((ModelTag)NewLibrary().Load("rig.model")!.Tag)[1]);

        // A model with no bones is turned too.
        Importer.ImportModel(NewLibrary(), WriteRig("stiff.gltf", hasClip: false, hasSkin: false), "stiff", "stiff.gltf", turn: true);
        var stiff = (ModelTag)NewLibrary().Load("stiff.model")!.Tag;
        Assert.False(stiff.HasSkeleton);
        AssertNear(new Vector3(-1, 0, 0), stiff.Vertices[1].Position);
    }

    [Fact]
    public void WhatASkeletonHangsFrom_IsCountedIn()
    {
        // Programs often put a scale on the node above the bones. It has to reach the model and its size.
        Importer.ImportModel(NewLibrary(), WriteRig("rig.gltf", armature: ", \"scale\": [2, 2, 2]"), "rig", "rig.gltf");
        var model = (ModelTag)NewLibrary().Load("rig.model")!.Tag;
        AssertNear(new Vector3(0, 4, 0), PlaceCorners(model)[2]);
        AssertNear(new Vector3(2, 4, 0), model.Size);
    }

    [Fact]
    public void DamagedBones_AreReported()
    {
        Importer.ImportModel(NewLibrary(), WriteRig("rig.gltf"), "rig", "rig.gltf");
        string file = Path.Combine(_folder, "tags", "rig.model");
        string good = File.ReadAllText(file);
        File.WriteAllText(file, good.Replace("\"parent\": 0", "\"parent\": 1", StringComparison.Ordinal));
        Assert.Contains("before its parent", Assert.Single(NewLibrary().ValidateAll()).Message);

        // With a bone taken away, the data no longer fits and a corner is moved by nothing.
        int last = good.LastIndexOf("    {\n      \"name\": \"Arm\"", StringComparison.Ordinal);
        Assert.True(last > 0);
        File.WriteAllText(file, good[..good.LastIndexOf(',', last)] + "\n  ]" + good[(good.IndexOf(']', last) + 1)..]);
        Assert.Contains("does not match", Assert.Single(NewLibrary().ValidateAll()).Message);
    }

    // ---- Clips ----

    [Fact]
    public void AClip_IsNamedByItsFile_AndReadFrameByFrame()
    {
        Importer.ImportModel(NewLibrary(), WriteRig("rig.gltf"), "rig", "rig.gltf");
        ImportResult result = Importer.ImportAnimations(NewLibrary(), WriteRig("Wave.gltf"), "rig", "Wave.gltf");
        Assert.Contains("not named for a slot", Assert.Single(result.Warnings));
        var graph = (AnimationGraphTag)NewLibrary().Load("rig.animation_graph")!.Tag;
        AnimationClip clip = Assert.Single(graph.Animations);

        // Keys half a second apart make two frames a second. The third frame is the first again.
        Assert.Equal(("wave", 3, 2f), (clip.Name, clip.FrameCount, clip.FramesPerSecond));
        Assert.Equal(["Root", "Arm"], graph.Nodes.Select(node => node.Name));
        Assert.Empty(graph.Units);
        Assert.Empty(NewLibrary().ValidateAll());

        var model = (ModelTag)NewLibrary().Load("rig.model")!.Tag;
        AssertNear(new Vector3(0, 2, 0), PlaceCorners(model, graph, 0, 0)[2]);

        // A quarter turn of the arm carries its three parts of the corner over, and Root keeps its one part.
        AssertNear(new Vector3(-0.749f, 1.251f, 0), PlaceCorners(model, graph, 0, 0.5f)[2]);
        AssertNear(PlaceCorners(model, graph, 0, 0.25f)[2], PlaceCorners(model, graph, 0, 0.75f)[2]);
        Assert.InRange(PlaceCorners(model, graph, 0, 0.25f)[2].X, -0.6f, -0.4f);

        // It goes round for ever, and the bottom corners never move.
        AssertNear(PlaceCorners(model, graph, 0, 0.5f)[2], PlaceCorners(model, graph, 0, 7.5f)[2]);
        AssertNear(Vector3.UnitX, PlaceCorners(model, graph, 0, 0.5f)[1]);
    }

    [Fact]
    public void ClipsForDying_AreSlottedByKindSideAndPart()
    {
        WriteRig("clips/stand rifle idle.gltf");
        WriteRig("clips/stand s-kill front gut.gltf");
        WriteRig("clips/Stand H-Kill Back Left-Arm.gltf");
        WriteRig("clips/stand s-kill up gut.gltf");
        WriteRig("clips/stand s-ping left right-foot.gltf");
        ImportResult result = Importer.ImportAnimations(NewLibrary(), Path.Combine(_folder, "clips"), "rig", "clips");

        // A side there is no such thing as names no slot.
        Assert.Contains("'stand s-kill up gut'", Assert.Single(result.Warnings));
        var graph = (AnimationGraphTag)NewLibrary().Load("rig.animation_graph")!.Tag;
        Assert.Equal(
            [
                (DamageKind.HardKill, DamageDirection.Back, DamageRegion.LeftArm), (DamageKind.SoftKill, DamageDirection.Front, DamageRegion.Gut),
                (DamageKind.SoftPing, DamageDirection.Left, DamageRegion.RightFoot),
            ],
            graph.Units[0].Damage.Select(slot => (slot.Kind, slot.Direction, slot.Region)));
        Assert.Equal("stand s-kill front gut", graph.Animations[graph.FindDamage("stand", DamageKind.SoftKill, DamageDirection.Left, DamageRegion.Head)].Name);

        // A hand gives way to its arm. A clip for an arm never does for the middle of the body, so that gets the other kind of death.
        Assert.Equal("stand h-kill back left-arm", graph.Animations[graph.FindDamage("stand", DamageKind.HardKill, DamageDirection.Front, DamageRegion.LeftHand)].Name);
        Assert.Equal("stand s-kill front gut", graph.Animations[graph.FindDamage("stand", DamageKind.HardKill, DamageDirection.Front, DamageRegion.Gut)].Name);
        Assert.Equal("s-kill", AnimationGraphTag.GetName(DamageKind.SoftKill));
        Assert.Equal("h-ping", AnimationGraphTag.GetName(DamageKind.HardPing));
        Assert.Equal("left-arm", AnimationGraphTag.GetName(DamageRegion.LeftArm));
        Assert.Empty(NewLibrary().ValidateAll());
    }

    [Fact]
    public void AFileWithOneFirstPersonClip_KeepsTheClipsOwnName()
    {
        ImportResult result = Importer.ImportAnimations(
            NewLibrary(), WriteRig("first_person.gltf", clipName: "first-person idle"), "rig", "first_person.gltf");

        Assert.Empty(result.Warnings);
        var graph = (AnimationGraphTag)NewLibrary().Load("rig.animation_graph")!.Tag;
        Assert.Equal("first-person idle", Assert.Single(graph.Animations).Name);
        Assert.Equal(0, graph.FindFirstPerson(FirstPersonAction.Idle));
    }

    [Fact]
    public void ClipsAreSlottedByName_AndARenameFileAddsNames()
    {
        WriteRig("clips/Stand Rifle Move-Front.gltf");
        WriteRig("clips/wave.gltf");
        WriteRig("clips/still.gltf", hasClip: false);
        File.WriteAllText(Path.Combine(_folder, "clips", "rename.txt"), """
            # Halo's Tool reads a file like this.
            stand rifle idle = wave
            stand pistol idle=WAVE
            crouch rifle idle = nothing
            stand rifle dance = wave
            """);
        ImportResult result = Importer.ImportAnimations(NewLibrary(), Path.Combine(_folder, "clips"), "rig", "clips");
        Assert.Equal(3, result.Warnings.Count);
        Assert.Contains(result.Warnings, warning => warning.Contains("still.gltf has no clips", StringComparison.Ordinal));
        Assert.Contains(result.Warnings, warning => warning.Contains("'nothing'", StringComparison.Ordinal));
        Assert.Contains(result.Warnings, warning => warning.Contains("'stand rifle dance'", StringComparison.Ordinal));

        var graph = (AnimationGraphTag)NewLibrary().Load("rig.animation_graph")!.Tag;
        Assert.Equal(["stand rifle move-front", "wave"], graph.Animations.Select(clip => clip.Name));
        Assert.Equal((1, 2), (graph.Units.Count, graph.Units[0].Weapons.Count));
        Assert.Equal(0, graph.Find("stand", "rifle", AnimationAction.MoveFront));
        Assert.Equal(1, graph.Find("stand", "rifle", AnimationAction.Idle));
        Assert.Equal(1, graph.Find("stand", "pistol", AnimationAction.Idle));

        // Sideways and backwards make do with forwards. Anything else, and any other stance or weapon, makes do with what there is.
        Assert.Equal(0, graph.Find("stand", "rifle", AnimationAction.MoveLeft));
        Assert.Equal(1, graph.Find("stand", "rifle", AnimationAction.Airborne));
        Assert.Equal(1, graph.Find("stand", "pistol", AnimationAction.MoveFront));
        Assert.Equal(0, graph.Find("crouch", "unarmed", AnimationAction.MoveFront));
        Assert.Equal(-1, new AnimationGraphTag().Find("stand", "rifle", AnimationAction.Idle));
    }

    [Fact]
    public void ClipsThatCannotBeUsed_AreRefused_AndLeaveNothingBehind()
    {
        WriteRig("mixed/a.gltf");
        WriteRig("mixed/b.gltf", arm: "Leg");
        Refuse("different bones", Path.Combine(_folder, "mixed"));
        Refuse("no skeleton", WriteRig("stiff.gltf", hasClip: false, hasSkin: false));
        Refuse("no glTF or GLB files", Directory.CreateDirectory(Path.Combine(_folder, "empty")).FullName);
        Refuse("could not be read", Path.Combine(_folder, "missing.glb"));
        Assert.Empty(NewLibrary().ListFiles());

        void Refuse(string message, string path) => Assert.Contains(message,
            Assert.Throws<ImportException>(() => Importer.ImportAnimations(NewLibrary(), path, "x", "x")).Message);
    }

    [Fact]
    public void AModelIsMovedByTheBonesItSharesWithItsClips_ByName()
    {
        // The clips know of a bone called Leg, and the model does not: its Arm stays at rest.
        Importer.ImportModel(NewLibrary(), WriteRig("rig.gltf"), "rig", "rig.gltf");
        Importer.ImportAnimations(NewLibrary(), WriteRig("stand rifle idle.gltf", arm: "Leg"), "other", "x");
        var model = (ModelTag)NewLibrary().Load("rig.model")!.Tag;
        var graph = (AnimationGraphTag)NewLibrary().Load("other.animation_graph")!.Tag;
        AssertNear(new Vector3(0, 2, 0), PlaceCorners(model, graph, 0, 0.5f)[2]);
    }

    // ---- Clips laid over others, aiming, and markers ----

    /// <summary>A model and a graph whose one clip swings the arm a quarter turn at half a second, slotted as a clip to lay over.</summary>
    private (ModelTag Model, AnimationGraphTag Graph) ImportRig()
    {
        Importer.ImportModel(NewLibrary(), WriteRig("rig.gltf", hasMarker: true), "rig", "rig.gltf");
        Importer.ImportAnimations(NewLibrary(), WriteRig("clips/Stand Rifle Fire-1.gltf"), "rig", "clips");
        return ((ModelTag)NewLibrary().Load("rig.model")!.Tag, (AnimationGraphTag)NewLibrary().Load("rig.animation_graph")!.Tag);
    }

    private static Vector3 PlaceTop(ModelTag model, in Playing playing)
    {
        var bones = new Matrix4x4[model.Nodes.Count];
        new Poser().FindBones(model, playing, bones);
        (Vector3 at, ModelSkin skin) = (model.Vertices[2].Position, model.Skin[2]);
        return (Vector3.Transform(at, bones[skin.Bone0]) * skin.Weight0 + Vector3.Transform(at, bones[skin.Bone1]) * skin.Weight1) / 255;
    }

    [Fact]
    public void HalosNamesWithDashes_FindTheirSlots_AndAClipKnowsWhichBonesItMoves()
    {
        (_, AnimationGraphTag graph) = ImportRig();
        Assert.Equal(0, graph.FindExactly("stand", "rifle", AnimationAction.Fire1));
        Assert.Equal(-1, graph.FindExactly("stand", "rifle", AnimationAction.Reload1));
        Assert.Equal(-1, graph.FindExactly("stand", "rifle", AnimationAction.Idle));

        // The clip only turns the arm, so that is all it would take over.
        Assert.Equal([false, true], Enumerable.Range(0, 2).Select(bone => graph.Moves(0, bone)));
        Assert.Equal(1, graph.GetDuration(0));
    }

    [Fact]
    public void AClipAScriptStarted_TakesItsBones_FromAnyGraphWithTheSameNames()
    {
        (ModelTag model, AnimationGraphTag graph) = ImportRig();

        // A second graph, as a cutscene's clips would be. Its one clip swings the arm the same way.
        Importer.ImportAnimations(NewLibrary(), WriteRig("cutscene/wave.gltf"), "cutscene", "cutscene");
        var cutscene = (AnimationGraphTag)NewLibrary().Load("cutscene.animation_graph")!.Tag;
        Assert.Equal((0, -1), (cutscene.FindNamed("WAVE"), cutscene.FindNamed("salute")));

        var still = new Playing(graph, Animation: 0);
        Playing waving = still with { CustomGraph = cutscene, Custom = 0, CustomSeconds = 0.5f, CustomShare = 1 };
        AssertNear(new Vector3(-0.749f, 1.251f, 0), PlaceTop(model, waving));

        // With part of the say, it is part of the way there. With none, or no such clip, nothing changes.
        Assert.InRange(PlaceTop(model, waving with { CustomShare = 0.5f }).X, -0.6f, -0.2f);
        AssertNear(new Vector3(0, 2, 0), PlaceTop(model, waving with { CustomShare = 0 }));
        AssertNear(new Vector3(0, 2, 0), PlaceTop(model, waving with { Custom = 5 }));

        // It stops on its last frame unless it goes round, and a model with no clips of its own can still play it.
        AssertNear(new Vector3(0, 2, 0), PlaceTop(model, waving with { CustomSeconds = 1.5f }));
        AssertNear(new Vector3(-0.749f, 1.251f, 0), PlaceTop(model, waving with { CustomSeconds = 1.5f, CustomLoops = true }));
        AssertNear(new Vector3(-0.749f, 1.251f, 0), PlaceTop(model, new Playing(null, CustomGraph: cutscene, Custom: 0, CustomSeconds: 0.5f, CustomShare: 1)));
    }

    [Fact]
    public void AClipLaidOver_EasesIn_PlaysOnce_AndGoesAgain()
    {
        (ModelTag model, AnimationGraphTag graph) = ImportRig();

        // Underneath, the same clip held at its start, where nothing is turned.
        var still = new Playing(graph, Animation: 0);
        AssertNear(new Vector3(0, 2, 0), PlaceTop(model, still));
        AssertNear(new Vector3(-0.749f, 1.251f, 0), PlaceTop(model, still with { Overlay = 0, OverlaySeconds = 0.5f }));

        // Coming in and going out, it has only part of its say.
        float early = PlaceTop(model, still with { Overlay = 0, OverlaySeconds = 0.03f }).X;
        Assert.InRange(early, -0.05f, -0.001f);
        float late = PlaceTop(model, still with { Overlay = 0, OverlaySeconds = 0.93f }).X;
        Assert.InRange(late, -0.1f, -0.001f);

        // Before it starts and once it is over, it has none.
        AssertNear(new Vector3(0, 2, 0), PlaceTop(model, still with { Overlay = 0, OverlaySeconds = 1 }));
        AssertNear(new Vector3(0, 2, 0), PlaceTop(model, still with { Overlay = 0, OverlaySeconds = 40 }));
        AssertNear(new Vector3(0, 2, 0), PlaceTop(model, still with { Overlay = 0, OverlaySeconds = -0.1f }));
        AssertNear(new Vector3(0, 2, 0), PlaceTop(model, still with { Overlay = 7, OverlaySeconds = 0.5f }));
    }

    [Fact]
    public void Aiming_IsLookedUpByPitch_AndAddedToWhateverIsPlaying()
    {
        // As an aiming clip, its three frames are looking down, level and up. Level is the quarter turn,
        // so looking up or down differs from level by a quarter turn the other way.
        (ModelTag model, AnimationGraphTag graph) = ImportRig();
        var still = new Playing(graph, Animation: 0, Aim: 0);
        AssertNear(new Vector3(0, 2, 0), PlaceTop(model, still));
        AssertNear(new Vector3(0.749f, 1.251f, 0), PlaceTop(model, still with { Pitch = MathF.PI / 2 }));
        AssertNear(new Vector3(0.749f, 1.251f, 0), PlaceTop(model, still with { Pitch = -MathF.PI / 2 }));
        AssertNear(PlaceTop(model, still with { Pitch = MathF.PI / 4 }), PlaceTop(model, still with { Pitch = -MathF.PI / 4 }));
        Assert.InRange(PlaceTop(model, still with { Pitch = MathF.PI / 4 }).X, 0.4f, 0.6f);

        // It is added after a clip laid over the arm, not lost to it.
        AssertNear(new Vector3(0, 2, 0), PlaceTop(model, still with { Pitch = MathF.PI / 2, Overlay = 0, OverlaySeconds = 0.5f }));
    }

    [Fact]
    public void AMarker_ComesFromANodeNamedWithAHash_MovesWithItsBone_AndKeepsWhatIsSetByHand()
    {
        (ModelTag model, AnimationGraphTag graph) = ImportRig();
        ModelMarker marker = Assert.Single(model.Markers);
        Assert.Equal(("right hand", 1, new Vector3(0, 0.5f, 0), Vector3.Zero), (marker.Name, marker.Node, marker.Position, marker.Rotation));
        Assert.True(marker.FromSource);
        Assert.Equal((0, -1), (model.FindMarker(ModelTag.HandMarker), model.FindMarker(ModelTag.GripMarker)));

        var poser = new Poser();
        var bones = new Matrix4x4[2];
        poser.FindBones(model, new Playing(graph, Animation: 0), bones);
        AssertNear(new Vector3(0, 1.5f, 0), poser.FindMarker(model, 0).Translation);
        poser.FindBones(model, new Playing(graph, Animation: 0, Seconds: 0.5f), bones);
        AssertNear(new Vector3(-0.5f, 1, 0), poser.FindMarker(model, 0).Translation);

        // Lining one up by hand is the point of it, so importing again leaves it alone.
        MoveByHand(new Vector3(0.1f, 0.4f, 0));
        Importer.ImportModel(NewLibrary(), Path.Combine(_folder, "rig.gltf"), "rig", "rig.gltf");
        marker = Assert.Single(((ModelTag)NewLibrary().Load("rig.model")!.Tag).Markers);
        Assert.Equal((new Vector3(0.1f, 0.4f, 0), false), (marker.Position, marker.FromSource));

        // On a model with no bones it is measured from the model itself.
        Importer.ImportModel(NewLibrary(), WriteRig("stiff.gltf", hasClip: false, hasSkin: false, hasMarker: true), "stiff", "stiff.gltf");
        ModelMarker loose = Assert.Single(((ModelTag)NewLibrary().Load("stiff.model")!.Tag).Markers);
        Assert.Equal((-1, new Vector3(0, 1.5f, 0)), (loose.Node, loose.Position));
        Assert.Empty(NewLibrary().ValidateAll());
    }

    [Fact]
    public void AMarker_BelongsToWhoeverMovedItLast()
    {
        ImportRig();
        ModelMarker Import()
        {
            Importer.ImportModel(NewLibrary(), Path.Combine(_folder, "rig.gltf"), "rig", "rig.gltf");
            return Assert.Single(((ModelTag)NewLibrary().Load("rig.model")!.Tag).Markers);
        }

        // Moved in the source file, it moves here, and still follows the file.
        string file = Path.Combine(_folder, "rig.gltf");
        string was = "\"name\": \"#Right Hand\", \"translation\": [0, 0.5, 0]";
        void MoveInSource(string place, string extras = "")
        {
            string now = $"\"name\": \"#Right Hand\", \"translation\": {place}{extras}";
            File.WriteAllText(file, File.ReadAllText(file).Replace(was, now, StringComparison.Ordinal));
            was = now;
        }

        MoveInSource("[0, 0.6, 0]");
        Assert.Equal((new Vector3(0, 0.6f, 0), true), (Import().Position, Import().FromSource));

        // A trip through another program changes the last digits. That is not a move, and the tag keeps its numbers.
        MoveInSource("[0.00004, 0.60005, 0]");
        Assert.Equal(new Vector3(0, 0.6f, 0), Import().Position);

        // Moved by hand, it stays put whatever the file says.
        MoveByHand(new Vector3(0.1f, 0.4f, 0));
        MoveInSource("[0, 0.7, 0]");
        Assert.Equal((new Vector3(0.1f, 0.4f, 0), false), (Import().Position, Import().FromSource));

        // Blender was shown where it is, which it notes on the marker, and it was then moved there. That is the later move.
        MoveInSource("[0, 0.8, 0]", $", \"extras\": {{ \"{BlenderJob.ShownName}\": [0.1, 0.4, 0, 0, 0, 0] }}");
        Assert.Equal((new Vector3(0, 0.8f, 0), true), (Import().Position, Import().FromSource));

        // Moved by hand after Blender was shown it, the hand is the later move, until Blender is shown it again.
        MoveByHand(new Vector3(0.2f, 0.4f, 0));
        MoveInSource("[0, 0.9, 0]", $", \"extras\": {{ \"{BlenderJob.ShownName}\": [0.1, 0.4, 0, 0, 0, 0] }}");
        Assert.Equal((new Vector3(0.2f, 0.4f, 0), false), (Import().Position, Import().FromSource));

        // Starting again from the file takes the file's.
        Importer.ImportModel(NewLibrary(), file, "rig", "rig.gltf", fresh: true);
        Assert.Equal(new Vector3(0, 0.9f, 0), Assert.Single(((ModelTag)NewLibrary().Load("rig.model")!.Tag).Markers).Position);
    }

    /// <summary>Moves the rig's one marker as dragging its handle in Lifeworker does, and saves.</summary>
    private void MoveByHand(Vector3 position)
    {
        var workspace = new TagWorkspace(NewLibrary());
        TagDocument document = workspace.Open("rig.model", out _)!;
        document.Edit(PreviewScene.MoveMarker(document.Slot.Definition, (ModelTag)document.Slot.Tag, 0, position, Vector3.Zero));
        document.Save();
    }

    [Fact]
    public void TheMarkersThatMeet_AreNamedByTheGraph_AndKeptWhenImportingAgain()
    {
        (_, AnimationGraphTag graph) = ImportRig();
        Assert.Equal(("right hand", "grip"), graph.FindMarkers("stand", "rifle"));

        // As in Halo, each kind of weapon can be held at its own marker, by its own marker.
        string file = Path.Combine(_folder, "tags", "rig.animation_graph");
        string text = File.ReadAllText(file);
        Assert.Contains("\"hand_marker\": \"right hand\"", text, StringComparison.Ordinal);
        File.WriteAllText(file, text
            .Replace("\"hand_marker\": \"right hand\"", "\"hand_marker\": \"left hand\"", StringComparison.Ordinal)
            .Replace("\"grip_marker\": \"grip\"", "\"grip_marker\": \"stock\"", StringComparison.Ordinal)
            .Replace("\"ik_points\": []", "\"ik_points\": [{ \"marker\": \"left hand\", \"attach_to_marker\": \"barrel\" }]", StringComparison.Ordinal)
            .Replace("\"first_person_ik_points\": []", "\"first_person_ik_points\": [{ \"marker\": \"a\", \"attach_to_marker\": \"b\" }]", StringComparison.Ordinal));
        Importer.ImportAnimations(NewLibrary(), Path.Combine(_folder, "clips"), "rig", "clips");
        graph = (AnimationGraphTag)NewLibrary().Load("rig.animation_graph")!.Tag;
        Assert.Equal(("left hand", "stock"), graph.FindMarkers("stand", "rifle"));

        // So are the limbs that reach for it, which are set by hand as well.
        AnimationIkPoint point = Assert.Single(graph.FindIkPoints("stand", "rifle"));
        Assert.Equal(("left hand", "barrel"), (point.Marker, point.AttachToMarker));
        Assert.Equal("a", Assert.Single(graph.FirstPersonIkPoints).Marker);
        Assert.Empty(new AnimationGraphTag().FindIkPoints("stand", "rifle"));

        // A weapon it has no clips for is held the way its first is, as its clips are.
        Assert.Equal(("left hand", "stock"), graph.FindMarkers("stand", "pistol"));
        Assert.Equal(("right hand", "grip"), new AnimationGraphTag().FindMarkers("stand", "rifle"));
        Assert.Empty(NewLibrary().ValidateAll());
    }

    [Fact]
    public void AnActionsName_IsHalos_AndFindsItsSlotAgain()
    {
        Assert.Equal("move-front", AnimationGraphTag.GetName(AnimationAction.MoveFront));
        Assert.Equal("fire-1", AnimationGraphTag.GetName(AnimationAction.Fire1));
        Assert.Equal("idle", AnimationGraphTag.GetName(AnimationAction.Idle));
        foreach (AnimationAction action in Enum.GetValues<AnimationAction>())
        {
            // The importer compares names without their dashes.
            Assert.Equal(action.ToString().ToLowerInvariant(), AnimationGraphTag.GetName(action).Replace("-", "", StringComparison.Ordinal));
        }
    }

    // ---- Which clip a biped plays ----

    /// <summary>A graph with slots and no bones, which is all the simulation looks at.</summary>
    private const string Moves = """
        {
          "tag": "animation_graph", "version": 1,
          "animations": [{ "name": "idle" }, { "name": "run" }, { "name": "jump" }, { "name": "pistol idle" },
            { "name": "fire" }, { "name": "reload" }, { "name": "throw" }],
          "units": [{ "label": "stand", "weapons": [
            { "label": "rifle", "animations": [
              { "action": "idle", "animation": 0 }, { "action": "move_front", "animation": 1 }, { "action": "airborne", "animation": 2 },
              { "action": "fire1", "animation": 4 }, { "action": "reload1", "animation": 5 }, { "action": "throw_grenade", "animation": 6 }] },
            { "label": "pistol", "animations": [{ "action": "idle", "animation": 3 }] }] }]
        }
        """;

    private World StartBiped(string graph = "\"moves.animation_graph\"")
    {
        _level.Write("moves.animation_graph", Moves);
        _level.Write("bullet.projectile", """{ "tag": "projectile", "version": 1, "speed": 120 }""");
        _level.Write("frag.projectile", """{ "tag": "projectile", "version": 1, "speed": 8, "gravity": 1, "fuse": "timer", "lifetime": 1 }""");
        _level.Write("rifle.weapon", """
            {
              "tag": "weapon", "version": 3, "label": "rifle", "projectile": "bullet.projectile",
              "magazine": 2, "spare_ammo": 2, "shots_per_second": 10, "reload_time": 0.5
            }
            """);
        _level.Write("pistol.weapon", """{ "tag": "weapon", "version": 3, "label": "pistol", "projectile": "bullet.projectile" }""");
        _level.Write("trooper.biped", string.Create(CultureInfo.InvariantCulture, $$"""
            {
              "tag": "biped", "version": 1, "weapon": "rifle.weapon", "second_weapon": "pistol.weapon", "grenade": "frag.projectile",
              "animation_graph": {{graph}}
            }
            """));
        _level.AddFloor();
        _level.SetPlayer("trooper.biped", Vector3.Zero);
        World world = _level.Start();
        Run(world, 30);
        return world;
    }

    private static void Run(World world, int ticks, float forward = 0, float right = 0, PlayerButtons buttons = PlayerButtons.None)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(PlayerInput.From(new Vector2(right, forward), 0, 0, buttons));
        }
    }

    private static BipedData Body(World world) => world.Bipeds.Get(world.Player.Biped);

    [Fact]
    public void ABiped_PlaysTheClipForWhatItIsDoing_AndRemembersTheOneBefore()
    {
        // It drops in from just above the floor, so the first thing it does is land.
        World world = StartBiped();
        Assert.Equal((1, 3), (Body(world).Animation, Body(world).LastAnimation));
        int started = world.Tick;
        Run(world, 30, forward: 1);
        Assert.Equal((2, 1), (Body(world).Animation, Body(world).LastAnimation));
        Assert.InRange(Body(world).AnimationStart, started, started + 3);

        // It has no clip for going sideways, so forwards does.
        Run(world, 30, right: 1);
        Assert.Equal(2, Body(world).Animation);
        Run(world, 30);
        Assert.Equal((1, 2), (Body(world).Animation, Body(world).LastAnimation));
        Assert.True(Body(world).LastAnimationStart < Body(world).AnimationStart);
    }

    [Fact]
    public void ABiped_HasAClipForBeingInTheAir_AndAnotherSetForAnotherWeapon()
    {
        World world = StartBiped();
        Run(world, 1, buttons: PlayerButtons.Jump);
        Run(world, 10);
        Assert.Equal(3, Body(world).Animation);
        Run(world, 90);
        Assert.Equal(1, Body(world).Animation);

        // The pistol's set has nothing for moving, so its idle does.
        Run(world, 1, buttons: PlayerButtons.SwapWeapon);
        Run(world, 5);
        Assert.Equal(4, Body(world).Animation);
        Run(world, 30, forward: 1);
        Assert.Equal(4, Body(world).Animation);
    }

    [Fact]
    public void Firing_Reloading_AndThrowing_EachLayAClipOver()
    {
        World world = StartBiped();
        Assert.Equal(0, Body(world).Overlay);
        Run(world, 1, buttons: PlayerButtons.Fire);
        Assert.Equal((5, world.Tick - 1), (Body(world).Overlay, Body(world).OverlayStart));

        // Every shot starts it again. The second empties the rifle, and the reload takes its place.
        Run(world, 6, buttons: PlayerButtons.Fire);
        Assert.Equal(5, Body(world).Overlay);
        Assert.True(Body(world).OverlayStart > 31);
        Run(world, 3, buttons: PlayerButtons.Fire);
        Assert.Equal(6, Body(world).Overlay);
        Run(world, 40);
        Run(world, 1, buttons: PlayerButtons.Grenade);
        Assert.Equal((7, world.Tick - 1), (Body(world).Overlay, Body(world).OverlayStart));

        // The pistol's set has no clip for firing, so nothing is laid over and what was there is left.
        Run(world, 1, buttons: PlayerButtons.SwapWeapon);
        Run(world, 2);
        Run(world, 1, buttons: PlayerButtons.Fire);
        Assert.Equal(7, Body(world).Overlay);
    }

    [Fact]
    public void AMachinesClip_IsFoundByHalosName_OrByARename()
    {
        // A file with one clip names it, so this one is called "device position".
        Importer.ImportModel(NewLibrary(), WriteRig("rig.gltf"), "rig", "rig.gltf");
        ImportResult named = Importer.ImportAnimations(NewLibrary(), WriteRig("clips/Device Position.gltf"), "rig", "clips");
        Assert.Empty(named.Warnings);
        var graph = (AnimationGraphTag)NewLibrary().Load("rig.animation_graph")!.Tag;
        Assert.Equal((0, -1), (graph.DevicePosition, graph.DevicePower));
        Assert.Empty(graph.Units);

        // The poser holds it on its last frame, where a clip that is played would have come round to its first.
        var model = (ModelTag)NewLibrary().Load("rig.model")!.Tag;
        Vector3 open = PlaceTop(model, Poser.FindDevicePlaying(graph, 1));
        Vector3 shut = PlaceTop(model, Poser.FindDevicePlaying(graph, 0));
        AssertNear(shut, open);
        AssertNear(PlaceTop(model, new Playing(graph, 0, 0.5f)), PlaceTop(model, Poser.FindDevicePlaying(graph, 0.5f)));
        Assert.True(Vector3.Distance(shut, PlaceTop(model, Poser.FindDevicePlaying(graph, 0.5f))) > 0.5f);

        // Under any other name, a rename file can say which clip it is.
        Directory.CreateDirectory(Path.Combine(_folder, "other"));
        File.Move(Path.Combine(_folder, "clips", "Device Position.gltf"), Path.Combine(_folder, "other", "slide.gltf"));
        File.WriteAllText(Path.Combine(_folder, "other", "rename.txt"), "device position = slide\ndevice power = slide\n");
        ImportResult renamed = Importer.ImportAnimations(NewLibrary(), Path.Combine(_folder, "other"), "rig", "other");
        Assert.Empty(renamed.Warnings);
        graph = (AnimationGraphTag)NewLibrary().Load("rig.animation_graph")!.Tag;
        Assert.Equal((0, 0, "slide"), (graph.DevicePosition, graph.DevicePower, graph.Animations[0].Name));
        Assert.Empty(NewLibrary().ValidateAll());
    }

    // ---- Footsteps ----

    /// <summary>Runs a level and lists each footstep effect as it appears: how long the clip had been playing, and which side of the biped it is on.</summary>
    private static List<(int Ticks, int Side)> ListSteps(World world, int ticks, float forward)
    {
        var steps = new List<(int, int)>();
        var seen = new HashSet<DatumHandle>();
        for (int i = 0; i < ticks; i++)
        {
            world.Update(PlayerInput.From(new Vector2(0, forward), 0, 0, PlayerButtons.None));
            BipedData body = Body(world);
            foreach (DatumHandle handle in world.Objects)
            {
                ObjectData made = world.Objects.Get(handle);
                if (made.Type == ObjectType.EffectInstance && seen.Add(handle))
                {
                    // It faces along negative Z, so its right is positive X. The effect is at its feet.
                    ObjectData biped = world.Objects.Get(world.Player.Biped);
                    Assert.InRange(made.Position.Y, biped.Position.Y - 1.1f, biped.Position.Y - 0.8f);
                    steps.Add((world.Tick - 1 - body.AnimationStart, MathF.Sign(made.Position.X - biped.Position.X)));
                }
            }
        }

        return steps;
    }

    private World StartStepper(string run = "\"left_foot_frame_index\": 13, \"right_foot_frame_index\": 4")
    {
        _level.Write("step.effect", """{ "tag": "effect", "version": 1 }""");
        _level.Write("steps.material_effects", """{ "tag": "material_effects", "version": 1, "effects": [ { "type": "walk", "default_effect": "step.effect" } ] }""");
        _level.Write("steps.animation_graph", Moves.Replace(
            "{ \"name\": \"run\" }", $"{{ \"name\": \"run\", \"frame_count\": 19, {run} }}", StringComparison.Ordinal));
        return StartBiped("\"steps.animation_graph\", \"footsteps\": \"steps.material_effects\"");
    }

    [Fact]
    public void AClipPassesAFrame_OnTheTickItReachesIt_EachTimeRound()
    {
        _level.Write("steps.animation_graph", Moves.Replace("{ \"name\": \"run\" }", "{ \"name\": \"run\", \"frame_count\": 19 }", StringComparison.Ordinal));
        var graph = (AnimationGraphTag)_level.FindTag("steps.animation_graph").Tag;

        // 19 frames at 30 a second is half a frame a tick, and 36 ticks to come round.
        Assert.Equal([8, 44, 80], Enumerable.Range(0, 100).Where(tick => graph.Passes(1, 4, tick)));
        Assert.Equal([0, 36, 72], Enumerable.Range(0, 100).Where(tick => graph.Passes(1, 0, tick)));
        Assert.Equal([34, 70], Enumerable.Range(0, 100).Where(tick => graph.Passes(1, 17, tick)));

        // No frame, the last frame (which is the first again), and a clip that is one still pose.
        Assert.DoesNotContain(Enumerable.Range(0, 100), tick => graph.Passes(1, -1, tick) || graph.Passes(1, 18, tick) || graph.Passes(0, 0, tick));
    }

    [Fact]
    public void AFootComingDown_MakesTheBipedsFootstepEffect_UnderThatFoot()
    {
        World world = StartStepper();
        Assert.Empty(ListSteps(world, 60, forward: 0));

        // The right foot comes down on frame 4 and the left on frame 13, half a frame a tick.
        List<(int Ticks, int Side)> steps = ListSteps(world, 90, forward: 1);
        Assert.Equal(2, Body(world).Animation);
        Assert.Equal([(8, 1), (26, -1), (44, 1), (62, -1), (80, 1)], steps);

        // Standing again, it stops.
        ListSteps(world, 30, forward: 0);
        Assert.Empty(ListSteps(world, 60, forward: 0));
    }

    [Fact]
    public void AClipWithNoFootFrames_MakesNoSteps()
    {
        Assert.Empty(ListSteps(StartStepper("\"left_foot_frame_index\": -1"), 90, forward: 1));
    }

    [Fact]
    public void ABipedWithNoFootstepEffect_MakesNone()
    {
        _level.Write("steps.animation_graph", Moves.Replace(
            "{ \"name\": \"run\" }", "{ \"name\": \"run\", \"frame_count\": 19, \"right_foot_frame_index\": 4 }", StringComparison.Ordinal));
        Assert.Empty(ListSteps(StartBiped("\"steps.animation_graph\""), 90, forward: 1));
    }

    [Fact]
    public void FootFramesSetByHand_AreKeptWhenImportingAgain()
    {
        ImportRig();
        string file = Path.Combine(_folder, "tags", "rig.animation_graph");
        string text = File.ReadAllText(file);
        Assert.Contains("\"left_foot_frame_index\": -1", text, StringComparison.Ordinal);
        File.WriteAllText(file, text
            .Replace("\"left_foot_frame_index\": -1", "\"left_foot_frame_index\": 7", StringComparison.Ordinal)
            .Replace("\"right_foot_frame_index\": -1", "\"right_foot_frame_index\": 22", StringComparison.Ordinal));
        Importer.ImportAnimations(NewLibrary(), Path.Combine(_folder, "clips"), "rig", "clips");
        AnimationClip clip = Assert.Single(((AnimationGraphTag)NewLibrary().Load("rig.animation_graph")!.Tag).Animations);
        Assert.Equal((7, 22), (clip.LeftFootFrameIndex, clip.RightFootFrameIndex));
        Assert.Empty(NewLibrary().ValidateAll());
    }

    // ---- A second character ----

    /// <summary>
    /// Brings a character in from source files and starts a level with it as the player.
    /// Everything about it is a tag: its model, its clips, the frames its feet land on, and its biped.
    /// </summary>
    /// <param name="arm">What its second bone is called, so that no two characters need share a skeleton.</param>
    /// <param name="feet">The frames of its run on which its left and right feet land.</param>
    private (World World, ModelTag Model, AnimationGraphTag Graph) StartCharacter(TestLevel level, string name, string arm, (int Left, int Right) feet)
    {
        Importer.ImportModel(NewLibrary(), WriteRig($"{name}/{name}.gltf", arm: arm, hasMarker: true), name, $"{name}.gltf");
        WriteRig($"{name}/clips/Stand Rifle Idle.gltf", arm: arm);
        WriteRig($"{name}/clips/Stand Rifle Move-Front.gltf", arm: arm);
        Assert.Empty(Importer.ImportAnimations(NewLibrary(), Path.Combine(_folder, name, "clips"), name, "clips").Warnings);

        TagSlot slot = NewLibrary().Load($"{name}.animation_graph")!;
        var graph = (AnimationGraphTag)slot.Tag;
        int run = graph.Find("stand", "rifle", AnimationAction.MoveFront);
        level.WriteTag($"{name}.model", NewLibrary().Load($"{name}.model")!.Tag);
        level.WriteTag($"{name}.animation_graph", Engine.Core.Editor.PreviewScene.SetFootFrames(slot.Definition, graph, run, feet.Left, feet.Right));
        level.Write("step.effect", """{ "tag": "effect", "version": 1 }""");
        level.Write("steps.material_effects", """{ "tag": "material_effects", "version": 1, "effects": [ { "type": "walk", "default_effect": "step.effect" } ] }""");
        level.Write("bullet.projectile", """{ "tag": "projectile", "version": 1 }""");
        level.Write("rifle.weapon", """{ "tag": "weapon", "version": 3, "label": "rifle", "projectile": "bullet.projectile" }""");
        level.Write($"{name}.biped", $$"""
            {
              "tag": "biped", "version": 1, "model": "{{name}}.model", "animation_graph": "{{name}}.animation_graph",
              "weapon": "rifle.weapon", "footsteps": "steps.material_effects"
            }
            """);
        level.AddFloor();
        level.SetPlayer($"{name}.biped", Vector3.Zero);
        World world = level.Start();
        Run(world, 30);
        return (world, (ModelTag)level.FindTag($"{name}.model").Tag, (AnimationGraphTag)level.FindTag($"{name}.animation_graph").Tag);
    }

    /// <summary>
    /// The exit for the animation phase: swapping characters requires zero code. Two
    /// characters with different skeletons are brought in from files and each is run
    /// through the same level by the same engine. Nothing here but tags tells them apart.
    /// </summary>
    [Theory]
    [InlineData("one", "Arm", -1, 1)]
    [InlineData("two", "Limb", 1, -1)]
    public void ACharacterIsOnlyTags_SoAnotherNeedsNoCode(string name, string arm, int leftFoot, int rightFoot)
    {
        using var level = new TestLevel();
        (World world, ModelTag model, AnimationGraphTag graph) = StartCharacter(level, name, arm, (leftFoot, rightFoot));
        Assert.Equal(["Root", arm], model.Nodes.Select(node => node.Name));
        Assert.Equal(["Root", arm], graph.Nodes.Select(node => node.Name));

        // It stands in its own idle and runs in its own run.
        Assert.Equal("stand rifle idle", graph.Animations[Body(world).Animation - 1].Name);
        List<(int Ticks, int Side)> steps = ListSteps(world, 120, forward: 1);
        Assert.Equal("stand rifle move-front", graph.Animations[Body(world).Animation - 1].Name);

        // Its feet are heard when its own clip says they land: this clip is three frames at two a second.
        Assert.Equal([(30, leftFoot >= 0 ? -1 : 1), (90, leftFoot >= 0 ? -1 : 1)], steps);

        // Its bones move by its clip, and it holds its weapon at its own hand marker.
        BipedData body = Body(world);
        var playing = new Playing(graph, body.Animation - 1, 0.5f);
        Assert.True(Vector3.Distance(PlaceTop(model, default), PlaceTop(model, playing)) > 0.5f);
        var poser = new Poser();
        poser.FindBones(model, playing, new Matrix4x4[model.Nodes.Count]);
        AssertNear(new Vector3(-0.5f, 1, 0), poser.FindHeld(model, ModelTag.HandMarker, null, ModelTag.GripMarker)!.Value.Translation);
    }

    [Fact]
    public void WithNoClips_NothingIsKept()
    {
        World world = StartBiped("null");
        Run(world, 60, forward: 1);
        Run(world, 1, buttons: PlayerButtons.Fire);
        Assert.Equal((0, 0, 0, 0), (Body(world).Animation, Body(world).AnimationStart, Body(world).LastAnimation, Body(world).LastAnimationStart));
        Assert.Equal((0, 0), (Body(world).Overlay, Body(world).OverlayStart));
    }

    [Fact]
    public void WhichClipIsPlaying_ComesBackWithACheckpoint_AndCostsNoMemory()
    {
        World world = StartBiped();
        Run(world, 20, forward: 1);
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        BipedData saved = Body(world);
        Run(world, 60);
        ulong later = world.Checksum();
        Assert.NotEqual(saved.Animation, Body(world).Animation);
        Assert.True(world.TryRestore(snapshot));
        Assert.Equal((saved.Animation, saved.AnimationStart, saved.LastAnimation), (Body(world).Animation, Body(world).AnimationStart, Body(world).LastAnimation));
        Run(world, 60);
        Assert.Equal(later, world.Checksum());

        int step = 0;
        SteadyState.AssertNoAllocation(() =>
        {
            for (int i = 0; i < 300; i++)
            {
                Run(world, 1, forward: step++ / 40 % 2, right: step / 90 % 2);
            }
        });
    }

    [Fact]
    public void ClipsAreNotArt_SoChangingThemMakesOldCheckpointsUnusable()
    {
        World world = StartBiped();
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        ulong before = world.Level.Fingerprint;
        _level.Write("moves.animation_graph", Moves.Replace("\"action\": \"airborne\"", "\"action\": \"move_back\"", StringComparison.Ordinal));
        _level.ReloadTags();
        Level changed = _level.Load();
        Assert.NotEqual(before, changed.Fingerprint);
        Assert.False(_level.Start(changed).TryRestore(snapshot));
    }
}

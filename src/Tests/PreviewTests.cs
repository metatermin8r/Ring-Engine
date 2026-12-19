using System.Numerics;
using Engine.Core.Editor;
using Engine.Core.Importing;
using Engine.Core.Rendering;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Tests;

/// <summary>
/// What Lifeworker's 3D view works out before anything is drawn: who to show, in which
/// clip, holding what, and what a dragged handle does to a marker. These use the
/// trooper and its weapons from the repository, copied so that they can be changed.
/// </summary>
public sealed class PreviewTests : IDisposable
{
    private const string Trooper = "objects/characters/trooper/trooper";
    private const string Sergeant = "objects/characters/trooper/sergeant.biped";
    private const string Rifle = "objects/weapons/rifle/rifle";
    private const string Pistol = "objects/weapons/pistol/pistol";

    private readonly string _folder = Directory.CreateTempSubdirectory("ring-preview-").FullName;
    private readonly TagWorkspace _workspace;

    public PreviewTests()
    {
        // Only what every copy of the repository has, so that the first biped to use a model is the same everywhere.
        string source = Path.Combine(Repository.Root, "tags");
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string name = Path.GetRelativePath(source, file).Replace('\\', '/');
            if (!name.Contains("sentinel", StringComparison.Ordinal) && !name.Contains("animation_test", StringComparison.Ordinal))
            {
                string copy = Path.Combine(_folder, name);
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                File.Copy(file, copy);
            }
        }

        _workspace = new TagWorkspace(new TagLibrary(_folder, TagTypes.Engine));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private TagLibrary Library => _workspace.Library;

    private TagSlot Load(string path) => Library.Load(path)!;

    private T Get<T>(string path) where T : Tag => (T)Load(path).Tag;

    /// <summary>What is shown for a tag when it is first opened.</summary>
    private PreviewScene Show(string path)
    {
        (string? holder, string? weapon) = PreviewScene.FindHolder(Library, Load(path));
        return PreviewScene.Make(Library, Load(path), holder, weapon);
    }

    private static void AssertNear(Matrix4x4 expected, Matrix4x4 actual)
    {
        for (int row = 0; row < 4; row++)
        {
            for (int column = 0; column < 4; column++)
            {
                Assert.True(MathF.Abs(expected[row, column] - actual[row, column]) < 0.002f, $"Expected {expected}, got {actual}.");
            }
        }
    }

    [Fact]
    public void ACharactersModel_IsShownWithTheFirstBipedThatUsesIt_HoldingItsWeapon()
    {
        Assert.Equal((Sergeant, null), PreviewScene.FindHolder(Library, Load($"{Trooper}.model")));
        PreviewScene scene = Show($"{Trooper}.model");
        Assert.Same(Get<ModelTag>($"{Trooper}.model"), scene.Model);
        Assert.Same(Get<AnimationGraphTag>($"{Trooper}.animation_graph"), scene.Graph);
        Assert.Same(Get<ModelTag>($"{Rifle}.model"), scene.Held);
        Assert.Equal(("rifle", "right hand", "grip", null), (scene.Label, scene.Hand, scene.Grip, scene.Problem));
        Assert.Equal(scene.Graph!.Find("stand", "rifle", AnimationAction.Idle), scene.IdleClip);
    }

    [Fact]
    public void AGraph_IsShownOnItsBipedsModel_AndItsClipsAreListedBySlot()
    {
        PreviewScene scene = Show($"{Trooper}.animation_graph");
        Assert.Same(Get<ModelTag>($"{Trooper}.model"), scene.Model);
        Assert.Same(Get<AnimationGraphTag>($"{Trooper}.animation_graph"), scene.Graph);

        List<PreviewClip> clips = scene.ListClips();
        Assert.Contains(clips, clip => clip.Name == "stand rifle move-front");
        Assert.Contains(clips, clip => clip.Name == "stand rifle fire-1");
        Assert.Equal(scene.Graph!.FindExactly("stand", "rifle", AnimationAction.Reload1), clips.Find(clip => clip.Name == "stand rifle reload-1")!.Animation);

        // Every clip is there at least once, whether or not it fills a slot.
        Assert.Equal(Enumerable.Range(0, scene.Graph.Animations.Count), clips.Select(clip => clip.Animation).Distinct().Order());
    }

    [Fact]
    public void ABiped_ShowsItsOwnModelClipsAndWeapon_AndCanBeHandedAnother()
    {
        TagSlot biped = Load($"{Trooper}.biped");
        Assert.Equal(($"{Trooper}.biped", null), PreviewScene.FindHolder(Library, biped));
        Assert.Same(Get<ModelTag>($"{Rifle}.model"), PreviewScene.Make(Library, biped, null, null).Held);

        PreviewScene armed = PreviewScene.Make(Library, biped, null, $"{Pistol}.weapon");
        Assert.Equal(("pistol", Get<ModelTag>($"{Pistol}.model")), (armed.Label, armed.Held));
        PreviewScene unarmed = PreviewScene.Make(Library, biped, null, PreviewScene.NoWeapon);
        Assert.Equal(("", null), (unarmed.Label, unarmed.Held));
        Assert.NotNull(unarmed.Model);
    }

    [Fact]
    public void AWeaponsModel_IsShownInTheHandOfWhoeverCarriesIt_AndAnythingElseByItself()
    {
        Assert.Equal((Sergeant, $"{Rifle}.weapon"), PreviewScene.FindHolder(Library, Load($"{Rifle}.model")));
        PreviewScene held = Show($"{Rifle}.model");
        Assert.Same(Get<ModelTag>($"{Trooper}.model"), held.Model);
        Assert.Same(Get<ModelTag>($"{Rifle}.model"), held.Held);
        Assert.Equal("rifle", held.Label);

        Assert.Equal((null, null), PreviewScene.FindHolder(Library, Load("objects/crate/crate.model")));
        PreviewScene alone = Show("objects/crate/crate.model");
        Assert.Same(Get<ModelTag>("objects/crate/crate.model"), alone.Model);
        Assert.Equal((null, null, null), (alone.Graph, alone.Held, alone.Problem));

        // A weapon's model with nobody picked to hold it is shown by itself too.
        Assert.Same(Get<ModelTag>($"{Rifle}.model"), PreviewScene.Make(Library, Load($"{Rifle}.model"), null, $"{Rifle}.weapon").Model);
    }

    [Fact]
    public void WhatCannotBeShown_SaysWhy()
    {
        File.WriteAllText(Path.Combine(_folder, "lonely.animation_graph"), """{ "tag": "animation_graph", "version": 1 }""");
        PreviewScene scene = Show("lonely.animation_graph");
        Assert.Null(scene.Model);
        Assert.Contains("No biped uses this", scene.Problem, StringComparison.Ordinal);
        Assert.True(PreviewScene.Supports(Load("lonely.animation_graph").Tag));
        Assert.True(PreviewScene.Supports(Load($"{Rifle}.weapon").Tag));
        Assert.False(PreviewScene.Supports(Load("objects/weapons/rifle/rifle_bullet.projectile").Tag));
    }

    [Fact]
    public void TheViewPlaysWhatTheGameWould_WithAimingFromTheWeaponsOwnClips()
    {
        PreviewScene scene = Show($"{Trooper}.model");
        AnimationGraphTag graph = scene.Graph!;
        int aim = graph.FindExactly("stand", "rifle", AnimationAction.AimStill);
        Assert.True(aim >= 0);
        Assert.Equal(new Playing(graph, 1, 0.25f, -1, 0, 2, 0.1f, aim, 0.5f), scene.GetPlaying(1, 0.25f, 2, 0.1f, 0.5f));

        // Something with no bones plays nothing.
        Assert.Equal(default, Show("objects/crate/crate.model").GetPlaying(0, 0, -1, 0, 0));
    }

    [Fact]
    public void AnEditIsSeenAtOnce_BeforeItIsSaved_AndADragIsOneUndo()
    {
        TagDocument document = _workspace.Open($"{Trooper}.model", out _)!;
        var before = (ModelTag)document.Slot.Tag;
        int hand = before.FindMarker("right hand");
        string onDisk = File.ReadAllText(Path.Combine(_folder, $"{Trooper}.model"));

        // Two steps of one drag.
        document.Edit(PreviewScene.MoveMarker(document.Slot.Definition, before, hand, new Vector3(0.1f, 0, 0), Vector3.Zero));
        document.Edit(
            PreviewScene.MoveMarker(document.Slot.Definition, (ModelTag)document.Slot.Tag, hand, new Vector3(0.2f, 0, 0), new Vector3(10, 20, 30)),
            continues: true);

        PreviewScene scene = Show($"{Trooper}.model");
        Assert.Equal((new Vector3(0.2f, 0, 0), new Vector3(10, 20, 30)), (scene.Model!.Markers[hand].Position, scene.Model.Markers[hand].Rotation));
        Assert.Equal(before.Markers[hand].Node, scene.Model.Markers[hand].Node);
        Assert.Same(before.Geometry, scene.Model.Geometry);
        Assert.True(document.IsDirty);
        Assert.Equal(onDisk, File.ReadAllText(Path.Combine(_folder, $"{Trooper}.model")));

        // The same model seen from another tag has changed too.
        Assert.Same(scene.Model, Show($"{Rifle}.model").Model);

        document.Undo();
        Assert.Same(before, document.Slot.Tag);
        Assert.False(document.IsDirty);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.4f)]
    [InlineData(1.1f)]
    public void AMarkerPutSomewhereByAHandle_StoresNumbersThatPutItThere(float seconds)
    {
        TagDocument document = _workspace.Open($"{Trooper}.model", out _)!;
        var model = (ModelTag)document.Slot.Tag;
        PreviewScene scene = Show($"{Trooper}.model");
        int hand = model.FindMarker("right hand");
        var poser = new Poser();
        var bones = new Matrix4x4[model.Nodes.Count];
        poser.FindBones(model, scene.GetPlaying(scene.IdleClip, seconds, -1, 0, 0.3f), bones);

        // Turned and moved in the world, as a handle would.
        Matrix4x4 wanted = poser.FindMarker(model, hand)
            * Matrix4x4.CreateFromYawPitchRoll(0.7f, -0.4f, 0.2f) * Matrix4x4.CreateTranslation(0.05f, -0.12f, 0.2f);
        (Vector3 position, Vector3 rotation) = PreviewScene.ToMarker(wanted, poser.FindNode(model.Markers[hand].Node))!.Value;
        var moved = (ModelTag)PreviewScene.MoveMarker(document.Slot.Definition, model, hand, position, rotation);

        poser.FindBones(moved, scene.GetPlaying(scene.IdleClip, seconds, -1, 0, 0.3f), bones);
        AssertNear(wanted, poser.FindMarker(moved, hand));
    }

    [Fact]
    public void AWeaponPutSomewhereByAHandle_MovesItsGripSoThatItSitsThere()
    {
        TagDocument document = _workspace.Open($"{Rifle}.model", out _)!;
        var rifle = (ModelTag)document.Slot.Tag;
        PreviewScene scene = Show($"{Rifle}.model");
        ModelTag body = scene.Model!;
        var poser = new Poser();
        var bones = new Matrix4x4[body.Nodes.Count];
        poser.FindBones(body, scene.GetPlaying(scene.IdleClip, 0.2f, -1, 0, 0), bones);
        Matrix4x4 hand = poser.FindMarker(body, body.FindMarker(scene.Hand));
        Matrix4x4 place = poser.FindHeld(body, scene.Hand, rifle, scene.Grip)!.Value;

        // Where it starts, its grip is on the hand.
        AssertNear(hand, Poser.FindRestMarker(rifle, rifle.FindMarker("grip")) * place);

        Matrix4x4 wanted = Matrix4x4.CreateFromYawPitchRoll(0.3f, 0.1f, -0.5f) * place * Matrix4x4.CreateTranslation(0, 0.08f, -0.05f);
        (Vector3 position, Vector3 rotation) = PreviewScene.ToMarker(PreviewScene.FindGrip(hand, wanted)!.Value, Matrix4x4.Identity)!.Value;
        var moved = (ModelTag)PreviewScene.MoveMarker(document.Slot.Definition, rifle, rifle.FindMarker("grip"), position, rotation);
        AssertNear(wanted, poser.FindHeld(body, scene.Hand, moved, scene.Grip)!.Value);
    }

    [Fact]
    public void ASpareWeapon_IsShownStowedAtTheMarkerItsTagNames()
    {
        // The troopers carry a rifle and a pistol, and the pistol's tag says it stows at the hip.
        PreviewScene scene = Show($"{Trooper}.model");
        Assert.Equal((Get<ModelTag>($"{Pistol}.model"), "hip"), (scene.Stowed, scene.StowAt));

        TagSlot biped = Load($"{Trooper}.biped");
        PreviewScene swapped = PreviewScene.Make(Library, biped, null, $"{Pistol}.weapon", $"{Rifle}.weapon");
        Assert.Equal((Get<ModelTag>($"{Pistol}.model"), Get<ModelTag>($"{Rifle}.model"), "back"), (swapped.Held, swapped.Stowed, swapped.StowAt));
        Assert.Null(PreviewScene.Make(Library, biped, null, null, PreviewScene.NoWeapon).Stowed);

        // A weapon that names no place, or a place the character does not have, is not shown stowed.
        string pistol = File.ReadAllText(Path.Combine(_folder, $"{Pistol}.weapon"));
        File.WriteAllText(Path.Combine(_folder, "nowhere.weapon"), pistol.Replace("\"stow_marker\": \"hip\"", "\"stow_marker\": \"\"", StringComparison.Ordinal));
        File.WriteAllText(Path.Combine(_folder, "shoulder.weapon"), pistol.Replace("\"stow_marker\": \"hip\"", "\"stow_marker\": \"shoulder\"", StringComparison.Ordinal));
        Assert.Null(PreviewScene.Make(Library, biped, null, null, "nowhere.weapon").Stowed);
        Assert.Null(PreviewScene.Make(Library, biped, null, null, "shoulder.weapon").Stowed);

        // A weapon's own model is shown in the hand and stowed, both at once.
        PreviewScene rifle = Show($"{Rifle}.model");
        Assert.Same(rifle.Held, rifle.Stowed);
        Assert.Equal((Get<ModelTag>($"{Rifle}.model"), "back"), (rifle.Stowed, rifle.StowAt));
        Assert.Null(Show("objects/crate/crate.model").Stowed);
    }

    [Fact]
    public void AStowedWeapon_HasItsStowMarkerOnTheCarriers_AndAHandleMovesThatMarker()
    {
        TagDocument document = _workspace.Open($"{Rifle}.model", out _)!;
        var rifle = (ModelTag)document.Slot.Tag;
        PreviewScene scene = Show($"{Rifle}.model");
        ModelTag body = scene.Model!;
        var poser = new Poser();
        var bones = new Matrix4x4[body.Nodes.Count];
        poser.FindBones(body, scene.GetPlaying(scene.IdleClip, 0.3f, -1, 0, 0), bones);
        Matrix4x4 back = poser.FindMarker(body, body.FindMarker(scene.StowAt));
        Matrix4x4 place = poser.FindHeld(body, scene.StowAt, rifle, ModelTag.StowMarker)!.Value;
        int stow = rifle.FindMarker(ModelTag.StowMarker);
        AssertNear(back, Poser.FindRestMarker(rifle, stow) * place);

        // It rides on the bone the marker is on, so it is somewhere else a moment later.
        poser.FindBones(body, scene.GetPlaying(scene.Graph!.Find("stand", "rifle", AnimationAction.MoveFront), 0.2f, -1, 0, 0), bones);
        Assert.NotEqual(back, poser.FindMarker(body, body.FindMarker(scene.StowAt)));
        poser.FindBones(body, scene.GetPlaying(scene.IdleClip, 0.3f, -1, 0, 0), bones);

        Matrix4x4 wanted = Matrix4x4.CreateFromYawPitchRoll(-0.2f, 0.4f, 0.1f) * place * Matrix4x4.CreateTranslation(0.03f, 0.1f, 0.02f);
        (Vector3 position, Vector3 rotation) = PreviewScene.ToMarker(PreviewScene.FindGrip(back, wanted)!.Value, Matrix4x4.Identity)!.Value;
        var moved = (ModelTag)PreviewScene.MoveMarker(document.Slot.Definition, rifle, stow, position, rotation);
        AssertNear(wanted, poser.FindHeld(body, scene.StowAt, moved, ModelTag.StowMarker)!.Value);

        // Where it sits in the hand has not changed.
        Assert.Same(rifle.Markers[rifle.FindMarker("grip")], moved.Markers[moved.FindMarker("grip")]);
    }

    [Fact]
    public void ImportingTheTrooperAgain_AddsMarkersItHasLost_AndKeepsOnesMovedByHand()
    {
        TagDocument document = _workspace.Open($"{Trooper}.model", out _)!;
        var model = (ModelTag)document.Slot.Tag;
        TagField markers = document.Slot.Definition.Struct.Fields.First(field => field.Name == "markers");
        var moved = (ModelTag)PreviewScene.MoveMarker(document.Slot.Definition, model, model.FindMarker("back"), new Vector3(0, 0.3f, 0.2f), new Vector3(1, 2, 3));
        document.Edit((Tag)document.Slot.Definition.Struct.With(moved, markers, TagEdits.Remove(moved.Markers, moved.FindMarker("hip"))));
        document.Save();

        string source = Path.Combine(Repository.Root, "data", "objects", "characters", "trooper", "trooper.glb");
        Importer.ImportModel(new TagLibrary(_folder, TagTypes.Engine), source, Trooper, "objects/characters/trooper/trooper.glb");
        var again = (ModelTag)new TagLibrary(_folder, TagTypes.Engine).Load($"{Trooper}.model")!.Tag;
        ModelMarker back = again.Markers[again.FindMarker("back")];
        Assert.Equal((new Vector3(0, 0.3f, 0.2f), new Vector3(1, 2, 3)), (back.Position, back.Rotation));
        ModelMarker hip = again.Markers[again.FindMarker("hip")];
        Assert.Equal("r thigh", again.Nodes[hip.Node].Name);
        Assert.True(Vector3.Distance(new Vector3(0.11f, -0.16f, 0), hip.Position) < 0.001f);
        ModelMarker hand = model.Markers[model.FindMarker("right hand")];
        ModelMarker handAgain = again.Markers[again.FindMarker("right hand")];
        Assert.Equal((hand.Node, hand.Position, hand.Rotation), (handAgain.Node, handAgain.Position, handAgain.Rotation));
    }

    [Fact]
    public void TheFrameAFootComesDownOn_IsSetOnOneClip_AndLeavesTheRestAlone()
    {
        TagDocument document = _workspace.Open($"{Trooper}.animation_graph", out _)!;
        var graph = (AnimationGraphTag)document.Slot.Tag;
        int run = graph.Find("stand", "rifle", AnimationAction.MoveFront);
        Assert.Equal((13, 4), (graph.Animations[run].LeftFootFrameIndex, graph.Animations[run].RightFootFrameIndex));

        var changed = (AnimationGraphTag)PreviewScene.SetFootFrames(document.Slot.Definition, graph, run, 2, -1);
        Assert.Equal((2, -1), (changed.Animations[run].LeftFootFrameIndex, changed.Animations[run].RightFootFrameIndex));
        Assert.Equal(graph.Animations[run].Name, changed.Animations[run].Name);
        Assert.Same(graph.Frames, changed.Frames);
        for (int i = 0; i < graph.Animations.Count; i++)
        {
            Assert.True(i == run || ReferenceEquals(graph.Animations[i], changed.Animations[i]));
        }
    }

    [Fact]
    public void AMachine_ItsModelAndItsClips_AreShownByHowOpenItIs()
    {
        const string Door = "objects/machines/door/door";
        var model = Get<ModelTag>($"{Door}.model");
        var graph = Get<AnimationGraphTag>($"{Door}.animation_graph");
        foreach (string path in (string[])[$"{Door}.device_machine", $"{Door}.model", $"{Door}.animation_graph"])
        {
            Assert.Equal($"{Door}.device_machine", PreviewScene.FindHolder(Library, Load(path)).Holder);
            PreviewScene scene = Show(path);
            Assert.True(scene.IsDevice);
            Assert.Equal((model, graph, null, null, null), (scene.Model, scene.Graph, scene.Held, scene.Stowed, scene.Problem));
            Assert.Equal(Poser.FindDevicePlaying(graph, 0.25f), scene.GetDevicePlaying(0.25f));
        }

        // Shut, the leaves meet in the middle. Open, each has slid away from it.
        var poser = new Poser();
        var bones = new Matrix4x4[model.Nodes.Count];
        int leaf = Enumerable.Range(0, model.Nodes.Count).First(node => model.Nodes[node].Name == "left leaf");
        poser.FindBones(model, Poser.FindDevicePlaying(graph, 0), bones);
        float shut = poser.FindNode(leaf).Translation.X;
        poser.FindBones(model, Poser.FindDevicePlaying(graph, 1), bones);
        Assert.InRange(shut - poser.FindNode(leaf).Translation.X, 1.1f, 1.2f);

        // A machine with no model has nothing to show, and says so.
        File.WriteAllText(Path.Combine(_folder, "slab.device_machine"), """{ "tag": "device_machine", "version": 1 }""");
        Assert.Contains("has no model", Show("slab.device_machine").Problem, StringComparison.Ordinal);
        Assert.False(Show($"{Trooper}.model").IsDevice);
    }

    [Fact]
    public void WhatIsHeld_GoesToTheMarkersItIsTold_OrNowhereIfTheHolderHasNone()
    {
        var body = Get<ModelTag>($"{Trooper}.model");
        var rifle = Get<ModelTag>($"{Rifle}.model");
        var poser = new Poser();
        var bones = new Matrix4x4[body.Nodes.Count];
        poser.FindBones(body, default, bones);
        Matrix4x4 hand = poser.FindMarker(body, body.FindMarker("right hand"));

        Assert.Null(poser.FindHeld(body, "left hand", rifle, "grip"));

        // With no such grip, or nothing held, the place is the hand itself.
        AssertNear(hand, poser.FindHeld(body, "right hand", rifle, "handle")!.Value);
        AssertNear(hand, poser.FindHeld(body, "right hand", null, "grip")!.Value);
    }
}

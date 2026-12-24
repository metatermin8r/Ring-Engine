using System.Numerics;
using System.Text.Json;
using Engine.Core;
using Engine.Core.Editor;
using Engine.Core.Importing;
using Engine.Core.Objects;
using Engine.Core.Rendering;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Tests;

/// <summary>
/// The arms a player sees, as in Halo: a biped names its arms, and each weapon has
/// clips for them. These use a copy of the trooper's box arms and the two weapons'
/// clips from the repository, with their source files beside the tags.
/// </summary>
public sealed class FirstPersonTests : IDisposable
{
    private const string Arms = "objects/characters/trooper/arms.model";
    private const string Trooper = "objects/characters/trooper/trooper.biped";
    private const string Rifle = "objects/weapons/rifle/rifle.weapon";
    private const string RifleClips = "objects/weapons/rifle/first_person.animation_graph";
    private const string PistolClips = "objects/weapons/pistol/first_person.animation_graph";

    private readonly string _folder = Directory.CreateTempSubdirectory("ring-arms-").FullName;
    private readonly TagWorkspace _workspace;

    public FirstPersonTests()
    {
        Copy("tags", name => !name.Contains("sentinel", StringComparison.Ordinal) && !name.Contains("raider", StringComparison.Ordinal)
            && !name.Contains("carbine", StringComparison.Ordinal) && !name.Contains("animation_test", StringComparison.Ordinal));
        Copy("data", name => name.StartsWith("objects/characters/trooper/", StringComparison.Ordinal)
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

    /// <summary>Changes one line of a tag's file, as editing it by hand would.</summary>
    private void Rewrite(string path, string from, string to)
    {
        string file = Path.Combine(_folder, "tags", path);
        string text = File.ReadAllText(file);
        Assert.Contains(from, text, StringComparison.Ordinal);
        File.WriteAllText(file, text.Replace(from, to, StringComparison.Ordinal));
    }

    private PreviewScene Show(string path)
    {
        (string? holder, string? weapon) = PreviewScene.FindHolder(Library, Library.Load(path)!);
        return PreviewScene.Make(Library, Library.Load(path)!, holder, weapon);
    }

    // ---- Tags and importing ----

    [Fact]
    public void AClipNamedForFirstPerson_FillsItsSlot_AsInHalo()
    {
        AnimationGraphTag graph = Get<AnimationGraphTag>(RifleClips);
        Assert.Equal(
            ["first-person idle", "first-person moving", "first-person fire-1", "first-person reload-full", "first-person throw-grenade", "first-person ready"],
            Enum.GetValues<FirstPersonAction>().Where(action => action != FirstPersonAction.Melee)
                .Select(action => graph.Animations[graph.FindFirstPerson(action)].Name));

        // This rifle has no clip for a melee, which is allowed: the arms are swung without one.
        Assert.Equal(-1, graph.FindFirstPerson(FirstPersonAction.Melee));
        Assert.Equal("first-person reload-full", AnimationGraphTag.GetName(FirstPersonAction.ReloadFull));

        // They are not a character's clips, so they fill none of a character's slots, and the other way round.
        Assert.Empty(graph.Units);
        Assert.Equal(-1, Get<AnimationGraphTag>("objects/characters/trooper/trooper.animation_graph").FindFirstPerson(FirstPersonAction.Idle));

        // A name that starts the right way and is no slot is reported, whether it is a clip's own or from the rename file.
        string data = Path.Combine(_folder, "data", "objects", "weapons", "rifle");
        File.WriteAllText(Path.Combine(data, "rename.txt"), "first-person put-away = first-person ready\n");
        ImportResult result = Importer.ImportAgain(Library, RifleClips);
        Assert.Contains(result.Warnings, warning => warning.Contains("'first-person put-away' is not named for a first-person slot", StringComparison.Ordinal));
        Assert.DoesNotContain(result.Warnings, warning => warning.Contains("stand rifle idle", StringComparison.Ordinal));
        Assert.Equal(6, Get<AnimationGraphTag>(RifleClips).FirstPerson.Count);
        Assert.DoesNotContain(Library.ValidateAll(), issue => issue.IsError);
    }

    // ---- Which clips play ----

    [Fact]
    public void TheArms_PlayWhatThePlayerIsDoing()
    {
        AnimationGraphTag graph = Get<AnimationGraphTag>(RifleClips);
        int Clip(FirstPersonAction action) => graph.FindFirstPerson(action);
        Playing Find(FirstPersonState state) => Poser.FindFirstPersonPlaying(graph, state);

        // Standing: idle, with none of the run mixed in, and nothing over it.
        Playing still = Find(new FirstPersonState(3));
        Assert.Equal((Clip(FirstPersonAction.Moving), Clip(FirstPersonAction.Idle), 0f, -1), (still.Animation, still.LastAnimation, still.Mix, still.Overlay));
        Assert.Equal((3f, 3f), (still.Seconds, still.LastSeconds));

        // Running: more of the run the faster, and never more than all of it.
        Assert.Equal(0.5f, Find(new FirstPersonState(3, Speed: 0.5f)).Mix);
        Assert.Equal(1f, Find(new FirstPersonState(3, Speed: 1.4f)).Mix);

        // A shot is laid over for as long as its clip lasts.
        Playing fired = Find(new FirstPersonState(3, SinceShot: 0.05f));
        Assert.Equal((Clip(FirstPersonAction.Fire1), 0.05f), (fired.Overlay, fired.OverlaySeconds));
        Assert.Equal(-1, Find(new FirstPersonState(3, SinceShot: 1)).Overlay);

        // Reloading comes before anything else, and is stretched to take as long as reloading does.
        Playing reloading = Find(new FirstPersonState(3, SinceShot: 0.05f, Reloaded: 0.5f));
        Assert.Equal(Clip(FirstPersonAction.ReloadFull), reloading.Overlay);
        Assert.Equal(graph.GetDuration(reloading.Overlay) / 2, reloading.OverlaySeconds, 4);

        // Of the rest, whichever started last and is still going.
        Assert.Equal(Clip(FirstPersonAction.ThrowGrenade), Find(new FirstPersonState(3, SinceShot: 0.5f, SinceThrow: 0.1f)).Overlay);
        Assert.Equal(Clip(FirstPersonAction.Fire1), Find(new FirstPersonState(3, SinceShot: 0.02f, SinceThrow: 0.1f)).Overlay);
        Assert.Equal(Clip(FirstPersonAction.Ready), Find(new FirstPersonState(3, SinceReady: 0.1f)).Overlay);

        // Clips with no first-person idle are not for arms at all.
        Assert.Null(Poser.FindFirstPersonPlaying(Get<AnimationGraphTag>("objects/characters/trooper/trooper.animation_graph"), new FirstPersonState(3)).Graph);
        Assert.Null(Poser.FindFirstPersonPlaying(null, new FirstPersonState(3)).Graph);
    }

    [Fact]
    public void TheRunIsMixedIn_BySpeed_AndTheWeaponIsWhereItAlwaysWas()
    {
        ModelTag arms = Get<ModelTag>(Arms);
        AnimationGraphTag graph = Get<AnimationGraphTag>(RifleClips);
        ModelTag rifle = Get<ModelTag>("objects/weapons/rifle/rifle.model");
        int idle = graph.FindFirstPerson(FirstPersonAction.Idle);
        int moving = graph.FindFirstPerson(FirstPersonAction.Moving);
        var poser = new Poser();
        var bones = new Matrix4x4[ModelTag.MaxNodes];
        Matrix4x4 Hold(Playing playing)
        {
            poser.FindBones(arms, playing, bones);
            return poser.FindHeld(arms, ModelTag.HandMarker, rifle, ModelTag.GripMarker)!.Value;
        }

        // A quarter of the way through the run the weapon is at its farthest to one side.
        const float Seconds = 0.15f;
        Matrix4x4 standing = Hold(new Playing(graph, idle, Seconds));
        Matrix4x4 running = Hold(new Playing(graph, moving, Seconds));
        Assert.True(Vector3.Distance(standing.Translation, running.Translation) > 0.01f);
        BlenderTests.AssertNear(standing, Hold(Poser.FindFirstPersonPlaying(graph, new FirstPersonState(Seconds))), 1e-5f);
        BlenderTests.AssertNear(running, Hold(Poser.FindFirstPersonPlaying(graph, new FirstPersonState(Seconds, Speed: 1))), 1e-5f);
        Vector3 half = Hold(Poser.FindFirstPersonPlaying(graph, new FirstPersonState(Seconds, Speed: 0.5f))).Translation;
        Assert.InRange(Vector3.Distance(half, standing.Translation) / Vector3.Distance(running.Translation, standing.Translation), 0.3f, 0.7f);

        // Held still, the weapon is where the engine drew it before there were arms, pointing straight
        // ahead. That is also where its shots are drawn from, so they still leave the barrel.
        Matrix4x4 rest = Hold(new Playing(graph, idle, 0));
        Assert.True(Vector3.Distance(BipedSystem.HandPosition, rest.Translation) < 0.005f, $"The weapon is at {rest.Translation}.");
        Assert.True(Vector3.Distance(-Vector3.UnitZ, Vector3.TransformNormal(-Vector3.UnitZ, rest)) < 0.01f);
    }

    [Fact]
    public void InALevel_ThePlayersArms_FollowTheWeapon()
    {
        using var world = new World(Level.Load(Library.Load("levels/demo.scenario")!), new ScriptLog());
        var clock = new WorldClock(world);
        var player = new PlayerView(clock);
        var buttons = PlayerButtons.None;
        void Run(int ticks, PlayerButtons held = PlayerButtons.None)
        {
            buttons = held;
            for (int i = 0; i < ticks; i++)
            {
                clock.Advance(EngineInfo.SecondsPerTick, () => PlayerInput.From(Vector2.Zero, 0, 0, buttons));
            }
        }

        Run(30);
        Assert.True(player.Enter());
        AnimationGraphTag rifle = Get<AnimationGraphTag>(RifleClips);
        (ModelTag hands, Playing playing) = player.FindFirstPerson()!.Value;
        Assert.Same(Get<ModelTag>(Arms), hands);
        Assert.Same(rifle, playing.Graph);

        // It has just come to hand, so it is being readied. Then it is only held.
        Assert.Equal(rifle.FindFirstPerson(FirstPersonAction.Ready), playing.Overlay);
        Run(60);
        Assert.Equal(-1, player.FindFirstPerson()!.Value.Playing.Overlay);

        // Firing, then reloading, then throwing.
        Run(3, PlayerButtons.Fire);
        Assert.Equal(rifle.FindFirstPerson(FirstPersonAction.Fire1), player.FindFirstPerson()!.Value.Playing.Overlay);
        Run(1, PlayerButtons.Reload);
        Run(10);
        Assert.Equal(rifle.FindFirstPerson(FirstPersonAction.ReloadFull), player.FindFirstPerson()!.Value.Playing.Overlay);
        Run(200);
        Run(1, PlayerButtons.Grenade);
        Run(4);
        Assert.Equal(rifle.FindFirstPerson(FirstPersonAction.ThrowGrenade), player.FindFirstPerson()!.Value.Playing.Overlay);

        // The other weapon has its own clips, and is readied in its turn.
        Run(120);
        Run(1, PlayerButtons.SwapWeapon);
        Run(2);
        AnimationGraphTag pistol = Get<AnimationGraphTag>(PistolClips);
        playing = player.FindFirstPerson()!.Value.Playing;
        Assert.Same(pistol, playing.Graph);
        Assert.Equal(pistol.FindFirstPerson(FirstPersonAction.Ready), playing.Overlay);

        // None of this is kept in the level, which plays out the same with nobody looking.
        using var unseen = new World(Level.Load(Library.Load("levels/demo.scenario")!), new ScriptLog());
        (PlayerButtons Held, int Ticks)[] played =
        [
            (PlayerButtons.None, 90), (PlayerButtons.Fire, 3), (PlayerButtons.Reload, 1), (PlayerButtons.None, 210), (PlayerButtons.Grenade, 1),
            (PlayerButtons.None, 124), (PlayerButtons.SwapWeapon, 1), (PlayerButtons.None, 2),
        ];
        foreach ((PlayerButtons held, int ticks) in played)
        {
            for (int i = 0; i < ticks; i++)
            {
                unseen.Update(PlayerInput.From(Vector2.Zero, 0, 0, held));
            }
        }

        Assert.Equal(unseen.Tick, world.Tick);
        Assert.Equal(unseen.Checksum(), world.Checksum());
    }

    [Fact]
    public void WithNoArms_OrNoClipsForThem_TheWeaponIsDrawnByItself()
    {
        Rewrite(Rifle, "\"first_person_animations\": \"objects/weapons/rifle/first_person.animation_graph\"", "\"first_person_animations\": null");
        using var world = new World(Level.Load(Library.Load("levels/demo.scenario")!), new ScriptLog());
        var clock = new WorldClock(world);
        var player = new PlayerView(clock);
        for (int i = 0; i < 30; i++)
        {
            clock.Advance(EngineInfo.SecondsPerTick, () => PlayerInput.From(Vector2.Zero, 0, 0, PlayerButtons.None));
        }

        Assert.True(player.Enter());
        Assert.Null(player.FindFirstPerson());

        // And a weapon that has clips is no use to a biped that has no arms.
        Rewrite(Trooper, "\"first_person_hands\": \"objects/characters/trooper/arms.model\"", "\"first_person_hands\": null");
        var other = new TagLibrary(Path.Combine(_folder, "tags"), TagTypes.Engine);
        using var armless = new World(Level.Load(other.Load("levels/demo.scenario")!), new ScriptLog());
        var armlessClock = new WorldClock(armless);
        var armlessPlayer = new PlayerView(armlessClock);
        for (int i = 0; i < 30; i++)
        {
            armlessClock.Advance(EngineInfo.SecondsPerTick, () => PlayerInput.From(Vector2.Zero, 0, 0, PlayerButtons.SwapWeapon));
        }

        Assert.True(armlessPlayer.Enter());
        Assert.Null(armlessPlayer.FindFirstPerson());
    }

    [Fact]
    public void ClipsMadeForOtherArms_MoveNothing_SoTheWeaponIsDrawnByItself()
    {
        // The pistol's clips, with every bone given a name these arms do not have.
        string folder = Path.Combine(_folder, "tags", "objects", "weapons", "pistol");
        string text = File.ReadAllText(Path.Combine(folder, "first_person.animation_graph"));
        File.WriteAllText(Path.Combine(folder, "other.animation_graph"), text
            .Replace("\"name\": \"r ", "\"name\": \"right ", StringComparison.Ordinal)
            .Replace("\"name\": \"l ", "\"name\": \"left ", StringComparison.Ordinal)
            .Replace("\"name\": \"root\"", "\"name\": \"base\"", StringComparison.Ordinal));
        File.Copy(Path.Combine(folder, "first_person.animation_graph.data"), Path.Combine(folder, "other.animation_graph.data"));
        Rewrite("objects/weapons/pistol/pistol.weapon", "pistol/first_person.animation_graph", "pistol/other.animation_graph");

        ModelTag arms = Get<ModelTag>(Arms);
        AnimationGraphTag other = Get<AnimationGraphTag>("objects/weapons/pistol/other.animation_graph");
        Assert.True(other.FindFirstPerson(FirstPersonAction.Idle) >= 0);
        var poser = new Poser();
        Assert.False(poser.CanMove(arms, other));
        Assert.True(poser.CanMove(arms, Get<AnimationGraphTag>(RifleClips)));

        // Lifeworker shows the arms at rest and says why.
        PreviewScene scene = Show("objects/weapons/pistol/pistol.weapon");
        Assert.True(scene.IsFirstPerson);
        Assert.Null(scene.Graph);
        Assert.Contains("made for other arms", scene.Problem, StringComparison.Ordinal);
    }

    // ---- Lifeworker's view ----

    [Fact]
    public void AWeapon_ItsClips_AndTheArms_AreAllShownAsThePlayerSeesThem()
    {
        ModelTag arms = Get<ModelTag>(Arms);
        AnimationGraphTag clips = Get<AnimationGraphTag>(RifleClips);
        ModelTag rifle = Get<ModelTag>("objects/weapons/rifle/rifle.model");
        foreach (string path in (string[])[Rifle, RifleClips, Arms])
        {
            PreviewScene scene = Show(path);
            Assert.True(scene.IsFirstPerson, path);
            Assert.Null(scene.Problem);
            Assert.Same(arms, scene.Model);
            Assert.Same(clips, scene.Graph);
            Assert.Same(rifle, scene.Held);
            Assert.Null(scene.Stowed);
            Assert.Equal((ModelTag.HandMarker, ModelTag.GripMarker), (scene.Hand, scene.Grip));
            Assert.Equal(clips.FindFirstPerson(FirstPersonAction.Idle), scene.IdleClip);
            Assert.Equal(-1, scene.AimClip);
            Assert.Equal("first-person idle", scene.ListClips()[0].Name);
            Assert.Equal(6, scene.ListClips().Count);
        }

        // The biped itself is still shown from outside, and so is its body.
        Assert.False(Show(Trooper).IsFirstPerson);
        Assert.False(Show("objects/characters/trooper/trooper.model").IsFirstPerson);

        // Another weapon can be put in the arms, and brings its own clips.
        PreviewScene withPistol = PreviewScene.Make(Library, Library.Load(Arms)!, Trooper, "objects/weapons/pistol/pistol.weapon");
        Assert.Same(Get<AnimationGraphTag>(PistolClips), withPistol.Graph);
    }

    [Fact]
    public void AWeaponWithNoClipsForArms_IsShownInSomebodysHand()
    {
        Rewrite(Rifle, "\"first_person_animations\": \"objects/weapons/rifle/first_person.animation_graph\"", "\"first_person_animations\": null");
        PreviewScene scene = Show(Rifle);
        Assert.False(scene.IsFirstPerson);
        Assert.Same(Get<ModelTag>("objects/characters/trooper/trooper.model"), scene.Model);
        Assert.Same(Get<ModelTag>("objects/weapons/rifle/rifle.model"), scene.Held);
        Assert.Equal("rifle", scene.Label);
    }

    // ---- Blender ----

    [Fact]
    public void TheJobForArms_OpensTheWeaponsOwnFile_WithACameraAtTheEye()
    {
        PreviewScene scene = Show(Rifle);
        BlenderJob job = BlenderJob.Make(Library, scene, scene.IdleClip, 0.5f, out string? problem)!;
        Assert.Null(problem);

        // Each weapon's clips are a file of their own, which holds the arms again.
        Assert.EndsWith(Path.Combine("weapons", "rifle", "first_person.blend"), job.WorkingFile, StringComparison.Ordinal);
        Assert.EndsWith(Path.Combine("weapons", "rifle", "first_person.glb"), job.Source, StringComparison.Ordinal);
        Assert.Equal(("first-person idle", 15), (job.Clip, job.Frame));
        Assert.Null(job.Note);
        Assert.True(job.HasEye);
        Assert.False(job.IsTurned);

        // The weapon rides on the hand. Markers belong to the arms' own file, so they are not in this one.
        BlenderHelper weapon = Assert.Single(job.Helpers);
        Assert.Equal(("weapon in hand", "r hand"), (weapon.Name, weapon.Bone));
        Assert.Empty(job.Markers);
        using JsonDocument json = JsonDocument.Parse(job.ToJson());
        Assert.Equal(60, json.RootElement.GetProperty("camera").GetProperty("field_of_view").GetDouble(), 3);

        // The arms opened by themselves are their own file, with their markers and no clips of their own.
        BlenderJob alone = BlenderJob.Make(Library, PreviewScene.Make(Library, Library.Load(Arms)!, null, PreviewScene.NoWeapon), -1, 0, out _)!;
        Assert.EndsWith(Path.Combine("trooper", "arms.blend"), alone.WorkingFile, StringComparison.Ordinal);
        Assert.Equal(["right hand", "left hand"], alone.Markers.Select(marker => marker.Name));
        Assert.Empty(alone.Helpers);

        // A character seen from outside gets no camera.
        using JsonDocument outside = JsonDocument.Parse(BlenderJob.Make(Library, Show(Trooper), -1, 0, out _)!.ToJson());
        Assert.False(outside.RootElement.TryGetProperty("camera", out _));
    }

    [BlenderFact]
    public void SavingInBlender_SendsTheArmsClipsBack_AndTheEyeLooksWhereThePlayerDoes()
    {
        PreviewScene scene = Show(Rifle);
        ModelTag arms = scene.Model!;
        AnimationGraphTag before = scene.Graph!;
        int clip = before.FindFirstPerson(FirstPersonAction.ReloadFull);
        float seconds = 12 / before.Animations[clip].FramesPerSecond;
        BlenderJob job = BlenderJob.Make(Library, scene, clip, seconds, out _)!;
        using JsonDocument report = BlenderTests.Run(_folder, job, save: true);

        // The camera looks the way the arms face, which in Blender is along +Y for a file that faces -Z.
        float[] looks = [.. report.RootElement.GetProperty("eye_looks").EnumerateArray().Select(number => number.GetSingle())];
        Assert.True(Vector3.Distance(new Vector3(0, 1, 0), new Vector3(looks[0], looks[1], looks[2])) < 1e-4f);

        // Part of the way through reloading, the weapon is where the engine draws it.
        var poser = new Poser();
        var bones = new Matrix4x4[ModelTag.MaxNodes];
        poser.FindBones(arms, new Playing(before, clip, seconds), bones);
        BlenderTests.AssertPlaced(report, "weapon in hand", poser.FindHeld(arms, scene.Hand, scene.Held, scene.Grip)!.Value, arms, scene.Held!);

        // What came back fills the same slots with clips that move the arms the same way.
        Assert.DoesNotContain(new TagFollower(_workspace).ImportAgain(RifleClips), message => message.IsError);
        AnimationGraphTag after = Get<AnimationGraphTag>(RifleClips);
        Assert.NotSame(before, after);
        foreach (FirstPersonAction action in Enum.GetValues<FirstPersonAction>().Where(action => action != FirstPersonAction.Melee))
        {
            AnimationClip was = before.Animations[before.FindFirstPerson(action)];
            AnimationClip now = after.Animations[after.FindFirstPerson(action)];
            Assert.Equal((was.Name, was.FrameCount, was.FramesPerSecond), (now.Name, now.FrameCount, now.FramesPerSecond));
        }

        var bonesAfter = new Matrix4x4[ModelTag.MaxNodes];
        new Poser().FindBones(arms, new Playing(after, after.FindFirstPerson(FirstPersonAction.ReloadFull), seconds), bonesAfter);
        for (int node = 0; node < arms.Nodes.Count; node++)
        {
            BlenderTests.AssertNear(bones[node], bonesAfter[node], 0.002f);
        }

        // The arms' own model was not touched: it comes from another file.
        Assert.Same(arms, Get<ModelTag>(Arms));
    }
}

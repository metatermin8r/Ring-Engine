using System.Numerics;
using Engine.Core.Importing;
using Engine.Core.Objects;
using Engine.Core.Rendering;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Tests;

/// <summary>
/// Clips that scripts have a character play, for cutscenes. The level has a
/// player and a guard who share a character, a crate, the character's own graph
/// with a clip named for no slot, and a second graph of clips for cutscenes: a
/// salute one second long and a sit half a second long.
/// </summary>
public sealed class CustomAnimationTests : IDisposable
{
    private const string Player = "(list_get (players) 0)";

    /// <summary>Graphs with no bones, which is all the simulation looks at.</summary>
    private const string Own = """
        {
          "tag": "animation_graph", "version": 1,
          "animations": [{ "name": "idle" }, { "name": "wave", "frame_count": 46 }],
          "units": [{ "label": "stand", "weapons": [{ "label": "rifle", "animations": [{ "action": "idle", "animation": 0 }] }] }]
        }
        """;

    private const string Cutscene = """
        {
          "tag": "animation_graph", "version": 1,
          "animations": [{ "name": "salute", "frame_count": 31 }, { "name": "sit", "frame_count": 31, "frames_per_second": 60 }]
        }
        """;

    private readonly TestLevel _level = new();

    public CustomAnimationTests()
    {
        _level.Write("trooper.animation_graph", Own);
        _level.Write("cutscene.animation_graph", Cutscene);
        _level.Write("bullet.projectile", """{ "tag": "projectile", "version": 1, "speed": 120 }""");
        _level.Write("rifle.weapon", """{ "tag": "weapon", "version": 3, "label": "rifle", "projectile": "bullet.projectile", "magazine": 30 }""");
        _level.Write("trooper.biped", """
            { "tag": "biped", "version": 1, "weapon": "rifle.weapon", "animation_graph": "trooper.animation_graph" }
            """);
        _level.AddFloor();
        _level.SetPlayer("trooper.biped", new Vector3(0, 0, 6));
        _level.Place("bipeds", "trooper.biped", new Vector3(3, 1, 6), "guard");
        _level.Place("crates", "box.crate", new Vector3(2, 0.5f, 2), "box");
        Refer("cutscene", "trooper");
    }

    public void Dispose() => _level.Dispose();

    /// <summary>Lists the animation graphs the level's script may name, as importing a script would.</summary>
    private void Refer(params string[] graphs)
    {
        TagField field = _level.Field("references");
        TagField graph = field.Element!.Fields.First(part => part.Name == "animation_graph");
        var block = (ITagBlock)field.Get(_level.Document.Slot.Tag);
        foreach (string name in graphs)
        {
            TagStruct element = TagEdits.Set(
                field.Element, field.Element.Create(), "animation_graph", graph.MakeReference(_level.FindTag(name + ".animation_graph")));
            block = TagEdits.Insert(field, block, block.Count, element);
        }

        _level.Set("references", block);
    }

    private static bool IsTrue(World world, string source) => Ask(world, source) != 0;

    private static int Ask(World world, string source)
    {
        Engine.Core.Scripting.ScriptEvaluation result = world.Evaluate(source);
        Assert.Null(result.Error);
        return result.Value.AsInteger;
    }

    private static void Step(World world, int ticks = 1, Vector2 move = default, PlayerButtons buttons = PlayerButtons.None)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(PlayerInput.From(move, 0, 0, buttons));
        }
    }

    private BipedData Guard(World world) => world.Bipeds.Get(_level.FindHandle(world, "guard"));

    [Fact]
    public void AClip_PlaysOnce_AndSaysHowLongItHasLeft()
    {
        World world = _level.Start();
        Step(world, 30);
        Assert.False(IsTrue(world, "(unit_is_playing_custom_animation guard)"));
        Assert.Equal(0, Ask(world, "(unit_get_custom_animation_time guard)"));

        Assert.True(IsTrue(world, """(custom_animation guard "cutscene" "salute" true)"""));
        Assert.True(IsTrue(world, "(unit_is_playing_custom_animation guard)"));
        Assert.Equal(60, Ask(world, "(unit_get_custom_animation_time guard)"));
        BipedData guard = Guard(world);
        Assert.Equal((1, 1, 30, 90, CustomAnimationFlags.EasesIn), (guard.Custom, guard.CustomGraph, guard.CustomStart, guard.CustomEnd, guard.CustomFlags));

        Step(world, 20);
        Assert.Equal(40, Ask(world, "(unit_get_custom_animation_time guard)"));
        Step(world, 40);
        Assert.False(IsTrue(world, "(unit_is_playing_custom_animation guard)"));
        Assert.Equal(0, Ask(world, "(unit_get_custom_animation_time guard)"));

        // Which clip it was stays, so that drawing can ease out of it.
        Assert.Equal(1, Guard(world).Custom);

        // A clip is found by the name it came in under, in whichever graph is named. A clip plays at its own rate.
        Assert.True(IsTrue(world, """(custom_animation guard "trooper" "Wave" false)"""));
        Assert.Equal((2, 2, 90), (Guard(world).Custom, Guard(world).CustomGraph, Ask(world, "(unit_get_custom_animation_time guard)")));
        Assert.True(IsTrue(world, """(custom_animation guard "cutscene" "sit" false)"""));
        Assert.Equal(30, Ask(world, "(unit_get_custom_animation_time guard)"));
    }

    [Fact]
    public void WhatCannotPlayAClip_SaysSo()
    {
        World world = _level.Start();
        Assert.False(IsTrue(world, """(custom_animation guard "cutscene" "dance" true)"""));
        Assert.False(IsTrue(world, """(custom_animation box "cutscene" "salute" true)"""));
        Assert.False(IsTrue(world, """(custom_animation none "cutscene" "salute" true)"""));
        Assert.False(IsTrue(world, "(unit_is_playing_custom_animation box)"));
        Assert.Null(world.Evaluate("(unit_stop_custom_animation box)").Error);
        Assert.Contains("not one of the animation graphs", world.Evaluate("""(custom_animation guard "elsewhere" "salute" true)""").Error);
        Assert.Contains("path of an animation graph in quotes", world.Evaluate("(custom_animation guard cutscene \"salute\" true)").Error);
    }

    [Fact]
    public void WhileAClipPlays_ABipedDoesNothingElse()
    {
        World world = _level.Start();
        Step(world, 30);
        DatumHandle player = world.Player.Biped;
        Vector3 start = world.Objects.Get(player).Position;
        int rounds = world.Bipeds.GetWeapon(player)!.Value.Data.Rounds;
        Assert.True(IsTrue(world, $"""(custom_animation {Player} "cutscene" "salute" false)"""));
        Step(world, 59, move: new Vector2(0, 1), buttons: PlayerButtons.Fire);
        Assert.True(Vector3.Distance(start, world.Objects.Get(player).Position) < 0.01f);
        Assert.Equal(rounds, world.Bipeds.GetWeapon(player)!.Value.Data.Rounds);

        // Once it is over, the controls are theirs again.
        Step(world, 30, move: new Vector2(0, 1), buttons: PlayerButtons.Fire);
        Assert.True(Vector3.Distance(start, world.Objects.Get(player).Position) > 0.5f);
        Assert.True(world.Bipeds.GetWeapon(player)!.Value.Data.Rounds < rounds);
    }

    [Fact]
    public void AClip_CanStartPartWayIn()
    {
        World world = _level.Start();
        Step(world, 100);
        Assert.True(IsTrue(world, """(unit_custom_animation_at_frame guard "cutscene" "salute" false 15)"""));
        Assert.Equal((70, 130), (Guard(world).CustomStart, Guard(world).CustomEnd));
        Assert.Equal(30, Ask(world, "(unit_get_custom_animation_time guard)"));

        // Past its end, it starts on its last tick.
        Assert.True(IsTrue(world, """(unit_custom_animation_at_frame guard "cutscene" "salute" false 900)"""));
        Assert.Equal(1, Ask(world, "(unit_get_custom_animation_time guard)"));
    }

    [Fact]
    public void AClipThatGoesRound_PlaysUntilItIsStopped()
    {
        World world = _level.Start();
        Assert.True(IsTrue(world, """(custom_animation_loop guard "cutscene" "sit" true)"""));
        Step(world, 500);
        Assert.True(IsTrue(world, "(unit_is_playing_custom_animation guard)"));
        Assert.Equal(0, Ask(world, "(unit_get_custom_animation_time guard)"));

        Assert.Null(world.Evaluate("(unit_stop_custom_animation guard)").Error);
        Assert.False(IsTrue(world, "(unit_is_playing_custom_animation guard)"));
        Assert.Equal((500, CustomAnimationFlags.EasesIn), (Guard(world).CustomEnd, Guard(world).CustomFlags));

        // Stopping one that plays once ends it there too.
        Assert.True(IsTrue(world, """(custom_animation guard "cutscene" "salute" false)"""));
        Step(world, 10);
        Assert.Null(world.Evaluate("(unit_stop_custom_animation guard)").Error);
        Assert.Equal((510, 0), (Guard(world).CustomEnd, Ask(world, "(unit_get_custom_animation_time guard)")));
    }

    [Fact]
    public void AListOfUnits_AllPlayAClip()
    {
        _level.Set("script", $"""
            (script startup go
              (sleep 5)
              (if (custom_animation_list (players) "cutscene" "salute" true) (print "all"))
              (if (not (custom_animation_list (players) "cutscene" "dance" true)) (print "none"))
              (sleep (unit_get_custom_animation_time {Player}))
              (print "over"))
            """);
        World world = _level.Start();
        Step(world, 10);
        Assert.True(world.Bipeds.IsPlayingCustom(world.Player.Biped));
        Assert.Contains("all", _level.Log.ToString());
        Assert.Contains("none", _level.Log.ToString());
        Assert.DoesNotContain("over", _level.Log.ToString());

        // A script waits for a clip by sleeping for the ticks it has left.
        Step(world, 56);
        Assert.Contains("over", _level.Log.ToString());
        Assert.False(world.Bipeds.IsPlayingCustom(world.Player.Biped));
    }

    [Fact]
    public void Drawing_EasesIntoAClipWhenAsked_AndAlwaysOutOfIt()
    {
        var clip = new BipedData { Custom = 1, CustomGraph = 1, CustomStart = 100, CustomEnd = 160 };
        Assert.Equal(0, LevelRenderer.FindCustomShare(clip, 99));
        Assert.Equal(1, LevelRenderer.FindCustomShare(clip, 100));
        Assert.Equal(1, LevelRenderer.FindCustomShare(clip, 160));

        // It holds its last frame while everything else comes back, over a little under a fifth of a second.
        Assert.InRange(LevelRenderer.FindCustomShare(clip, 165), 0.3f, 0.7f);
        Assert.Equal(0, LevelRenderer.FindCustomShare(clip, 171));

        clip.CustomFlags = CustomAnimationFlags.EasesIn;
        Assert.Equal(0, LevelRenderer.FindCustomShare(clip, 100));
        Assert.InRange(LevelRenderer.FindCustomShare(clip, 105), 0.3f, 0.7f);
        Assert.Equal(1, LevelRenderer.FindCustomShare(clip, 120));

        // One that goes round never ends by itself.
        clip.CustomFlags = CustomAnimationFlags.Loops;
        Assert.Equal(1, LevelRenderer.FindCustomShare(clip, 100_000));
        Assert.Equal(0, LevelRenderer.FindCustomShare(default, 50));
    }

    [Fact]
    public void AClip_IsSavedAndRestoredPartWayThrough_AndGoesWithAReset()
    {
        World world = _level.Start();
        Step(world, 30);
        Assert.True(IsTrue(world, """(custom_animation guard "cutscene" "salute" true)"""));
        Step(world, 20);
        byte[] snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        Step(world, 100);
        ulong end = world.Checksum();
        Assert.False(world.Bipeds.IsPlayingCustom(_level.FindHandle(world, "guard")));

        Assert.True(world.TryRestore(snapshot));
        Assert.Equal(40, Ask(world, "(unit_get_custom_animation_time guard)"));
        Step(world, 100);
        Assert.Equal(end, world.Checksum());

        world.Reset(0);
        Assert.Equal(0, Guard(world).Custom);
    }

    [Fact]
    public void PlayingAClip_DoesNotAllocate()
    {
        World world = _level.Start();
        Step(world, 30);
        Assert.True(IsTrue(world, """(custom_animation_loop guard "cutscene" "sit" true)"""));
        Assert.True(IsTrue(world, $"""(custom_animation_loop {Player} "trooper" "wave" true)"""));
        DatumHandle guard = _level.FindHandle(world, "guard");
        SteadyState.AssertNoAllocation(() =>
        {
            for (int i = 0; i < 30; i++)
            {
                world.Update(PlayerInput.From(new Vector2(0, 1), 0, 0, PlayerButtons.Fire));
                Assert.True(world.Bipeds.IsPlayingCustom(guard));
                Assert.True(world.Bipeds.FindCustomTimeLeft(guard) == 0);
            }
        });
    }

    [Fact]
    public void ImportingAScript_ListsTheGraphsItNames_AfterItsSounds()
    {
        string wave = Path.Combine(_level.Folder, "beep.wav");
        File.WriteAllBytes(wave, ImportTests.MakeWave(22_050, 1, 16, new short[2205]));
        Importer.ImportSound(new TagLibrary(_level.Folder, TagTypes.Engine), wave, "beep", "beep.wav");
        File.Delete(wave);
        _level.Document.Save();
        var library = new TagLibrary(_level.Folder, TagTypes.Engine);
        string folder = Directory.CreateTempSubdirectory("ring-clips-").FullName;
        try
        {
            string script = Path.Combine(folder, "level.rsc");
            File.WriteAllText(script, """
                (script startup a
                  (custom_animation guard "cutscene" "salute" true)
                  (sound_impulse_start "beep" none 1)
                  (custom_animation guard "trooper" "wave" true)
                  (custom_animation guard "cutscene" "sit" true))
                """);
            Importer.ImportScript(library, script, "level", "level.rsc");
            var loaded = new TagLibrary(_level.Folder, TagTypes.Engine);
            var scenario = (ScenarioTag)loaded.Load("level.scenario")!.Tag;
            Assert.Equal(
                [("beep", ""), ("", "cutscene"), ("", "trooper")],
                scenario.References.Select(reference => (reference.SoundName, reference.GraphName)));

            // The level then plays the right clip of the right graph.
            using var world = new World(Level.Load(loaded.Load("level.scenario")!), new ScriptLog());
            world.Update();
            world.Update();
            BipedData guard = Guard(world);
            Assert.Equal((2, 2), (guard.Custom, guard.CustomGraph));
            Assert.Equal("sit", world.Level.ScriptGraphs[guard.CustomGraph - 1]!.Animations[guard.Custom - 1].Name);

            File.WriteAllText(script, """(script startup a (custom_animation guard "nowhere/dance" "salute" true))""");
            Assert.Contains("no animation graph tag at nowhere/dance.animation_graph",
                Assert.Throws<ImportException>(() => Importer.ImportScript(library, script, "level", "level.rsc")).Message);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}

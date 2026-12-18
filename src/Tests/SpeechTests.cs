using System.Numerics;
using Engine.Core;
using Engine.Core.Actors;
using Engine.Core.Audio;
using Engine.Core.Rendering;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>What actors say as things happen to them, and how that reaches a front-end.</summary>
public sealed class SpeechTests : IDisposable
{
    private const float HalfHeight = 0.97f;

    private readonly TestLevel _level = new();

    public SpeechTests()
    {
        _level.Write("slug.damage_effect", """{ "tag": "damage_effect", "version": 1, "damage": 8 }""");
        _level.Write("slug.projectile", """{ "tag": "projectile", "version": 1, "speed": 120, "impact_damage": "slug.damage_effect" }""");
        _level.Write("rifle.weapon", """{ "tag": "weapon", "version": 1, "projectile": "slug.projectile", "spread": 0 }""");
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "weapon": "rifle.weapon", "health": 1000 }""");
        _level.Write("nerves.animation_graph", """
            {
              "tag": "animation_graph", "version": 1,
              "animations": [{ "name": "idle" }, { "name": "berserk" }, { "name": "panic" }, { "name": "surprise" }],
              "units": [{ "label": "stand", "weapons": [{ "label": "rifle", "animations": [
                { "action": "idle", "animation": 0 }, { "action": "berserk", "animation": 1 },
                { "action": "panic", "animation": 2 }, { "action": "surprise_front", "animation": 3 }] }] }]
            }
            """);
        _level.Write("guard.biped", """
            {
              "tag": "biped", "version": 1, "default_team": "enemy", "weapon": "rifle.weapon", "health": 100, "shield": 0,
              "animation_graph": "nerves.animation_graph"
            }
            """);
        _level.Write("boss.actor", """{ "tag": "actor", "version": 1, "idle_facing_range": 0, "noncombat_idle_speech_time": [600, 600] }""");
        _level.Write("boss.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "boss.actor", "unit": "guard.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        WriteActor();
        _level.Write("guard.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "guard.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.Write("shielded.actor_variant", """
            {
              "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "guard.biped",
              "flags": ["cannot_use_ranged_weapons"], "shield_vitality": 50
            }
            """);
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    /// <summary>A guard that notices at once, never hides, and says nothing unless something happens.</summary>
    /// <param name="settings">Fields to add or change, as they are written in files.</param>
    private void WriteActor(params (string Field, string Value)[] settings)
    {
        var fields = new Dictionary<string, string>
        {
            ["non_combat_perception_time"] = "0.1",
            ["surprise_distance"] = "0",
            ["idle_facing_range"] = "0",
            ["dive_from_grenade_chance"] = "0",
            ["hide_shield_fraction"] = "0",
            ["cover_damage_threshold"] = "0",
            ["leader_type"] = "\"boss.actor\"",
            ["retreat_time"] = "[2, 2]",
            ["cowering_time"] = "[1, 1]",
            ["uncover_delay_time"] = "[1, 1]",
            ["target_search_time"] = "[3, 3]",
            ["noncombat_idle_speech_time"] = "[600, 600]",
            ["combat_idle_speech_time"] = "[600, 600]",
        };
        foreach ((string field, string value) in settings)
        {
            fields[field] = value;
        }

        string body = string.Join(", ", fields.Select(field => $"\"{field.Key}\": {field.Value}"));
        _level.Write("guard.actor", $"{{ \"tag\": \"actor\", \"version\": 1, {body} }}");
    }

    /// <summary>Adds a squad of guards to the encounter "yard", facing along negative Z.</summary>
    private void AddGuards(string name, IEnumerable<Vector3> feet, params (string Field, object Value)[] settings) => _level.AddSquad(
        "yard", name, "guard.actor_variant", feet.Select(place => (place + new Vector3(0, HalfHeight, 0), 0f)), settings);

    /// <summary>Starts the level with the player out of everyone's sight.</summary>
    private World Start()
    {
        _level.SetPlayer("player.biped", new Vector3(45, 0, 45));
        _level.GeneratePathfinding();
        return _level.Start();
    }

    private static void Tell(World world, string script) => Assert.Null(world.Evaluate(script).Error);

    private static void Run(World world, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update();
        }
    }

    /// <summary>What has been said since the last tick began.</summary>
    private static List<DialogueSlot> Heard(World world)
    {
        List<DialogueSlot> heard = [];
        foreach (SpeechData line in world.Actors.Spoken)
        {
            heard.Add(line.Slot);
        }

        return heard;
    }

    /// <summary>Runs the level, and returns everything that was said with the tick it was said in.</summary>
    private static List<(int Tick, DialogueSlot Slot, DatumHandle Speaker)> Listen(World world, int ticks)
    {
        List<(int, DialogueSlot, DatumHandle)> heard = [];
        for (int i = 0; i < ticks; i++)
        {
            world.Update();
            foreach (SpeechData line in world.Actors.Spoken)
            {
                heard.Add((world.Tick, line.Slot, line.Speaker));
            }
        }

        return heard;
    }

    private static List<DatumHandle> FindGuards(World world)
    {
        List<DatumHandle> guards = [];
        foreach (DatumHandle details in world.State.Bipeds)
        {
            if (world.State.Actors.Items[details.Index].IsActive)
            {
                guards.Add(world.State.Bipeds.Get(details).Object);
            }
        }

        return guards;
    }

    private static void Hurt(World world, float damage, int index = 0) =>
        world.Bipeds.Hurt(FindGuards(world)[index], damage, Vector3.Zero, DatumHandle.None);

    private static void PutPlayer(World world, Vector3 feet) =>
        world.Objects.SetTransform(world.Player.Biped, feet + new Vector3(0, 0.96f, 0), Quaternion.Identity);

    // ---- What makes them speak ----

    [Fact]
    public void SeeingAnEnemy_OneOfThemCallsItOut()
    {
        AddGuards("gate", [new Vector3(-2, 0, 0), new Vector3(2, 0, 0), new Vector3(0, 0, 2)]);
        World world = Start();
        Assert.Empty(Listen(world, 60));
        PutPlayer(world, new Vector3(0, 0, -10));

        // All three see the player. One says so, and the others have no need to.
        Assert.Equal([DialogueSlot.NewCombatAlone], Listen(world, 120).Select(line => line.Slot));
    }

    [Fact]
    public void AnEnemyTurningUpClose_StartlesIt()
    {
        WriteActor(("surprise_distance", "8"));
        AddGuards("gate", [Vector3.Zero]);
        World world = Start();
        Run(world, 30);
        PutPlayer(world, new Vector3(0, 0, -5));
        Assert.Equal([DialogueSlot.Surprise], Listen(world, 60).Select(line => line.Slot));

        // It has a clip for being startled, and that is laid over whatever it was doing.
        Assert.Equal(4, world.Bipeds.Get(FindGuards(world)[0]).Overlay);
    }

    [Fact]
    public void LosingItsEnemy_ItSaysSo_ThenLooks_ThenGivesUp()
    {
        WriteActor(("uncover_delay_time", "[2, 2]"));
        AddGuards("gate", [Vector3.Zero]);
        World world = Start();
        Run(world, 30);
        PutPlayer(world, new Vector3(0, 0, -10));
        Run(world, 150);
        PutPlayer(world, new Vector3(45, 0, 45));
        Assert.Equal(
            [DialogueSlot.LostContact, DialogueSlot.SearchStart, DialogueSlot.SearchAbandon],
            Listen(world, 600).Select(line => line.Slot));

        // Much later, it is new all over again.
        PutPlayer(world, new Vector3(0, 0, -10));
        Assert.Contains(DialogueSlot.NewCombatAlone, Listen(world, 300).Select(line => line.Slot));
    }

    [Theory]
    [InlineData("guard.actor_variant", 10, DialogueSlot.PainBodyMinor)]
    [InlineData("guard.actor_variant", 30, DialogueSlot.PainBodyMajor)]
    [InlineData("shielded.actor_variant", 10, DialogueSlot.PainShield)]
    [InlineData("shielded.actor_variant", 60, DialogueSlot.PainBodyMinor)]
    [InlineData("guard.actor_variant", 500, DialogueSlot.DeathViolent)]
    public void BeingHurt_ItSaysHowBadly(string variant, float damage, DialogueSlot expected)
    {
        _level.AddSquad("yard", "gate", variant, [(new Vector3(0, HalfHeight, 0), 0f)]);
        World world = Start();
        Run(world, 5);
        DatumHandle guard = FindGuards(world)[0];
        Vector3 place = world.Objects.Get(guard).Position;
        Hurt(world, damage);
        SpeechData line = Assert.Single(world.Actors.Spoken.ToArray());
        Assert.Equal((expected, guard, place), (line.Slot, line.Speaker, line.Position));

        // A line is only there for the tick it is said in.
        world.Update();
        Assert.Empty(Heard(world));
    }

    [Fact]
    public void WornDownBySmallHits_ItDiesQuietly()
    {
        AddGuards("gate", [Vector3.Zero]);
        World world = Start();
        Run(world, 5);
        Hurt(world, 80);
        Assert.Equal([DialogueSlot.PainBodyMajor], Heard(world));
        Run(world, 5);
        Hurt(world, 30);
        Assert.Equal([DialogueSlot.DeathQuiet], Heard(world));
    }

    [Fact]
    public void KillingAnEnemy_ItSaysSo_AndTheOneThatDiedHasTheLastWord()
    {
        AddGuards("gate", [Vector3.Zero]);
        World world = Start();
        Run(world, 5);

        // The player has no mind to speak with, but anyone can cry out as they die.
        world.Bipeds.Hurt(world.Player.Biped, 10, Vector3.Zero, FindGuards(world)[0]);
        Assert.Empty(Heard(world));
        world.Bipeds.Hurt(world.Player.Biped, 5000, Vector3.Zero, FindGuards(world)[0]);
        Assert.Equal([DialogueSlot.DeathViolent, DialogueSlot.KilledEnemy], Heard(world));
    }

    [Theory]
    [InlineData("0", DialogueSlot.FriendDied)]
    [InlineData("1", DialogueSlot.FleeLeaderDied)]
    public void SeeingTheirLeaderDie_TheySayWhatTheyMakeOfIt(string chance, DialogueSlot expected)
    {
        WriteActor(("leader_killed_panic_chance", chance));
        AddGuards("gate", [Vector3.Zero]);
        _level.AddSquad("yard", "boss", "boss.actor_variant", [(new Vector3(0, HalfHeight, -4), 0f)]);
        World world = Start();
        Run(world, 30);
        world.Bipeds.Hurt(_level.FindHandle(world, "boss"), 120, Vector3.Zero, DatumHandle.None);
        Assert.Equal([DialogueSlot.DeathViolent, expected], Heard(world));
    }

    [Fact]
    public void ABigHit_ItCriesOut_ThenSaysItIsRunning()
    {
        WriteActor(("panic_damage_threshold", "0.5"));
        AddGuards("gate", [Vector3.Zero]);
        World world = Start();
        Run(world, 5);
        Hurt(world, 60);
        Assert.Equal([DialogueSlot.PainBodyMajor], Heard(world));

        // Panic cuts in on the cry of pain.
        Assert.Equal([DialogueSlot.Flee], Listen(world, 30).Select(line => line.Slot));
        Assert.Equal(3, world.Bipeds.Get(FindGuards(world)[0]).Overlay);
    }

    [Fact]
    public void GoingBerserk_ItSaysSoOnce()
    {
        WriteActor(("berserk_damage_threshold", "0.5"), ("berserk_damage_amount", "0.2"));
        AddGuards("gate", [Vector3.Zero]);
        World world = Start();
        Run(world, 5);
        Hurt(world, 60);
        Assert.Equal([DialogueSlot.Berserk], Listen(world, 30).Select(line => line.Slot));
        Assert.Equal(2, world.Bipeds.Get(FindGuards(world)[0]).Overlay);
        Tell(world, "(ai_berserk yard true)");
        Assert.Empty(Heard(world));
    }

    [Fact]
    public void ScriptsThatMoveASquad_HaveOneOfThemCallIt()
    {
        AddGuards("gate", [Vector3.Zero, new Vector3(3, 0, 0), new Vector3(6, 0, 0)], ("maneuver_to_squad", 1));
        AddGuards("rear", [new Vector3(0, 0, 20)]);
        World world = Start();
        Run(world, 5);

        // They start out attacking, so being told to attack is nothing new.
        Tell(world, "(ai_attack yard/gate)");
        Tell(world, "(ai_defend yard/gate)");
        Assert.Empty(Heard(world));
        Tell(world, "(ai_attack yard/gate)");
        Assert.Equal([DialogueSlot.Advance], Heard(world));
        Run(world, 120);
        Tell(world, "(ai_maneuver yard/gate)");
        Assert.Equal([DialogueSlot.Retreat], Heard(world));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WithNothingGoingOn_ItSaysSomethingNowAndThen(bool isFighting)
    {
        WriteActor((isFighting ? "combat_idle_speech_time" : "noncombat_idle_speech_time", "[2, 3]"));
        AddGuards("gate", [Vector3.Zero]);
        World world = Start();
        if (isFighting)
        {
            PutPlayer(world, new Vector3(0, 0, -30));
        }

        List<(int Tick, DialogueSlot Slot, DatumHandle Speaker)> heard = Listen(world, 900);
        heard.RemoveAll(line => line.Slot == DialogueSlot.NewCombatAlone);
        Assert.All(heard, line => Assert.Equal(isFighting ? DialogueSlot.IdleCombat : DialogueSlot.IdleNoncombat, line.Slot));
        Assert.InRange(heard.Count, 4, 7);
        Assert.All(heard.Zip(heard.Skip(1)), pair => Assert.InRange(pair.Second.Tick - pair.First.Tick, 120, 181));
    }

    // ---- Who gets to speak ----

    [Fact]
    public void WhileItIsSpeaking_OnlySomethingMoreUrgentCutsIn()
    {
        AddGuards("gate", [Vector3.Zero]);
        World world = Start();
        Run(world, 5);
        Hurt(world, 5);
        Assert.Equal([DialogueSlot.PainBodyMinor], Heard(world));
        Run(world, 30);
        Hurt(world, 5);
        Assert.Empty(Heard(world));
        Hurt(world, 30);
        Assert.Equal([DialogueSlot.PainBodyMajor], Heard(world));

        // It takes small hits in silence for a while, and then one is worth a grunt again.
        Run(world, 120);
        Hurt(world, 5);
        Assert.Empty(Heard(world));
        Run(world, 200);
        Hurt(world, 5);
        Assert.Equal([DialogueSlot.PainBodyMinor], Heard(world));
    }

    [Fact]
    public void AGrunt_GivesWayToAnythingWorthSaying()
    {
        AddGuards("gate", [Vector3.Zero, new Vector3(3, 0, 0)]);
        World world = Start();
        Run(world, 5);
        Hurt(world, 5);
        Tell(world, "(ai_defend yard/gate)");
        Tell(world, "(ai_attack yard/gate)");
        Assert.Equal([DialogueSlot.PainBodyMinor, DialogueSlot.Advance], Heard(world));
        Assert.Equal(world.Actors.Spoken[0].Speaker, world.Actors.Spoken[1].Speaker);
    }

    [Fact]
    public void PainIsEachOnesOwn()
    {
        AddGuards("gate", [Vector3.Zero, new Vector3(3, 0, 0)]);
        World world = Start();
        Run(world, 5);
        Hurt(world, 5, 0);
        Hurt(world, 5, 1);
        Assert.Equal([DialogueSlot.PainBodyMinor, DialogueSlot.PainBodyMinor], Heard(world));
    }

    [Fact]
    public void AScriptCanKeepThemQuiet()
    {
        AddGuards("gate", [Vector3.Zero]);
        World world = Start();
        Tell(world, "(ai_dialogue_triggers false)");
        Hurt(world, 5);
        PutPlayer(world, new Vector3(0, 0, -10));
        Assert.Empty(Listen(world, 120));
        Tell(world, "(ai_dialogue_triggers true)");
        Hurt(world, 5);
        Assert.Equal([DialogueSlot.PainBodyMinor], Heard(world));
    }

    // ---- Determinism ----

    [Fact]
    public void ACheckpoint_SaysTheSameThingsAgain()
    {
        WriteActor(("combat_idle_speech_time", "[1, 4]"), ("panic_damage_threshold", "0.5"));
        AddGuards("gate", [Vector3.Zero, new Vector3(3, 0, 0), new Vector3(-3, 0, 0)]);
        World world = Start();
        PutPlayer(world, new Vector3(0, 0, -30));
        Run(world, 100);
        Hurt(world, 5);
        var snapshot = new byte[world.State.SizeInBytes];
        world.Save(snapshot);
        List<DialogueSlot> saved = Heard(world);
        var first = Listen(world, 600);
        ulong end = world.Checksum();
        Assert.True(first.Count > 3);

        Assert.True(world.TryRestore(snapshot));
        Assert.Equal(saved, Heard(world));
        Assert.Equal(first, Listen(world, 600));
        Assert.Equal(end, world.Checksum());
    }

    [Fact]
    public void WhatTheySound_MakesNoDifferenceToWhatHappens()
    {
        WriteActor(("combat_idle_speech_time", "[1, 2]"), ("panic_damage_threshold", "0.5"));
        AddGuards("gate", [Vector3.Zero, new Vector3(3, 0, 0)]);
        _level.SetPlayer("player.biped", new Vector3(45, 0, 45));
        _level.GeneratePathfinding();
        ulong silent = Play();
        _level.Write("voice.dialogue", """{ "tag": "dialogue", "version": 1 }""");
        _level.Write("guard.biped", """
            {
              "tag": "biped", "version": 1, "default_team": "enemy", "weapon": "rifle.weapon", "health": 100, "shield": 0,
              "animation_graph": "nerves.animation_graph", "dialogue": "voice.dialogue"
            }
            """);
        _level.ReloadTags();
        Assert.Equal(silent, Play());

        ulong Play()
        {
            World world = _level.Start(_level.Load());
            PutPlayer(world, new Vector3(0, 0, -30));
            Run(world, 100);
            Hurt(world, 60);
            Run(world, 300);
            return world.Checksum();
        }
    }

    [Fact]
    public void KeepingThemQuiet_ChangesNothingElse()
    {
        WriteActor(("combat_idle_speech_time", "[1, 2]"), ("panic_damage_threshold", "0.5"));
        AddGuards("gate", [Vector3.Zero, new Vector3(3, 0, 0), new Vector3(-3, 0, 0)]);
        _level.SetPlayer("player.biped", new Vector3(45, 0, 45));
        _level.GeneratePathfinding();
        Level level = _level.Load();
        World talking = _level.Start(level, 5);
        World quiet = _level.Start(level, 5);
        Tell(quiet, "(ai_dialogue_triggers false)");
        int lines = 0;
        foreach (World world in (World[])[talking, quiet])
        {
            PutPlayer(world, new Vector3(0, 0, -30));
            Run(world, 100);
            Hurt(world, 60);
            lines += Listen(world, 500).Count;
        }

        // Only one of them said anything, and everyone ended up in the same place all the same.
        Assert.True(lines > 5);
        Assert.Equal(FindGuards(talking), FindGuards(quiet));
        Assert.All(FindGuards(talking), guard =>
            Assert.Equal((talking.Objects.Get(guard).Position, talking.Bipeds.Get(guard).Health), (quiet.Objects.Get(guard).Position, quiet.Bipeds.Get(guard).Health)));
        Assert.Equal(talking.State.Random.NextUnit(), quiet.State.Random.NextUnit());
    }

    // ---- Reaching a front-end ----

    [Fact]
    public void WithNoSoundForALine_ItsNameIsShown_AndThenItFades()
    {
        AddGuards("gate", [Vector3.Zero]);
        World world = Start();
        var clock = new WorldClock(world);
        clock.Advance(5 * EngineInfo.SecondsPerTick);
        Hurt(world, 5);
        DatumHandle guard = FindGuards(world)[0];

        // Something said between ticks is still heard, because it stays until the next tick starts.
        clock.Speech.Collect(world, clock.Listener);
        SpokenLine line = Assert.Single(clock.Speech.Recent);
        Assert.Equal((guard, "(pain_body_minor)"), (line.Speaker, line.Text));
        for (int i = 0; i < 100; i++)
        {
            clock.Advance(EngineInfo.SecondsPerTick);
        }

        Assert.Single(clock.Speech.Recent);
        for (int i = 0; i < 60; i++)
        {
            clock.Advance(EngineInfo.SecondsPerTick);
        }

        Assert.Empty(clock.Speech.Recent);
    }

    [Fact]
    public void TheDemo_IsFullOfTalk()
    {
        var library = new TagLibrary(Path.Combine(Repository.Root, "tags"), TagTypes.Engine);
        using var world = new World(Level.Load(library.Load("levels/demo.scenario")!), new ScriptLog());
        var clock = new WorldClock(world);
        var said = new HashSet<string>();
        for (int i = 0; i < 3600; i++)
        {
            clock.Advance(EngineInfo.SecondsPerTick);
            foreach (SpokenLine line in clock.Speech.Recent)
            {
                said.Add(line.Text);
            }
        }

        // The sounds are not kept in the repository. Where they have been made, the words are
        // shown, from both voices. Where they have not, the name of each line is.
        Assert.True(said.Count >= 8, $"Only {said.Count} different lines were said.");
        string[] lines = [.. new[] { "trooper", "sergeant" }.SelectMany(voice =>
            File.ReadAllLines(Path.Combine(Repository.Root, "data", "sound", "dialog", voice, "lines.txt")))];
        if (Directory.Exists(Path.Combine(Repository.Root, "tags", "sound", "dialog", "trooper")))
        {
            Assert.All(said, text => Assert.Contains(lines, line => line.EndsWith(": " + text, StringComparison.Ordinal)));
        }
        else
        {
            Assert.All(said, text => Assert.Contains(lines, line => line.StartsWith(text.Trim('(', ')') + ":", StringComparison.Ordinal)));
        }
    }

    [Fact]
    public void WhichVersionIsHeard_FollowsFromTheTickAndTheSpeaker()
    {
        const uint Speaker = 7 << 16 | 3;
        var picked = new HashSet<int>();
        for (int tick = 0; tick < 200; tick++)
        {
            int version = SoundListener.FindVersion(3, tick, Speaker);
            Assert.InRange(version, 0, 2);
            Assert.Equal(version, SoundListener.FindVersion(3, tick, Speaker));
            picked.Add(version);
        }

        Assert.Equal(3, picked.Count);
        Assert.Contains(Enumerable.Range(0, 50), tick =>
            SoundListener.FindVersion(3, tick, Speaker) != SoundListener.FindVersion(3, tick, Speaker + 1));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(5, 1)]
    [InlineData(25, 0.5f)]
    [InlineData(45, 0)]
    [InlineData(200, 0)]
    public void ASound_FadesWithDistance(float distance, float expected)
    {
        var sound = new SoundTag();
        Assert.Equal(expected, SoundListener.FindVolume(sound, distance), 3);
        Assert.InRange(SoundListener.FindPitch(sound, 12, 99), 0.97f, 1.03f);
    }

    [Fact]
    public void TheListener_IsWhereTheCameraIs()
    {
        var listener = new SoundListener();
        listener.Listen(Matrix4x4.CreateLookAt(new Vector3(3, 2, 1), new Vector3(3, 2, -9), Vector3.UnitY));
        Assert.True(Vector3.Distance(listener.Position, new Vector3(3, 2, 1)) < 0.001f);
        Assert.True(Vector3.Distance(listener.Right, Vector3.UnitX) < 0.001f);
    }
}

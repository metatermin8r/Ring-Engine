using System.Numerics;
using Engine.Core.Actors;
using Engine.Core.Audio;
using Engine.Core.Objects;
using Engine.Core.Rendering;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// What a hit, a flashlight or camouflage leaves someone with for a while: being
/// stunned, hidden, lit or jolted, and what is said and heard because of it. The
/// level is a floor, a shielded player with a flashlight, and a friend.
/// </summary>
public sealed class StatusTests : IDisposable
{
    private const float HalfHeight = 0.95f;

    private readonly TestLevel _level = new();

    public StatusTests()
    {
        foreach (string name in (string[])["fall", "burn", "fly", "blade", "shell", "plain", "ouch", "hit", "charge", "low", "empty", "heart"])
        {
            _level.Write($"{name}.sound", $$"""{ "tag": "sound", "version": 1, "permutations": [{ "name": "{{name}}" }] }""");
        }

        _level.Write("voice.dialogue", """
            {
              "tag": "dialogue", "version": 1, "pain_falling": "ouch.sound", "death_falling": "fall.sound", "death_agonizing": "burn.sound",
              "death_flying": "fly.sound", "killed_enemy": "plain.sound", "killed_enemy_melee": "blade.sound", "killed_enemy_grenade": "shell.sound"
            }
            """);
        _level.Write("slug.damage_effect", """{ "tag": "damage_effect", "version": 2, "damage_upper_bound": [1, 1], "category": "bullet", "active_camouflage_damage": 0.5 }""");
        _level.Write("slug.projectile", """{ "tag": "projectile", "version": 1, "speed": 120, "impact_damage": "slug.damage_effect" }""");
        _level.Write("rifle.weapon", """{ "tag": "weapon", "version": 3, "projectile": "slug.projectile", "magazine": 0, "active_camo_ding": 0.3 }""");
        _level.Write("zap.damage_effect", """{ "tag": "damage_effect", "version": 2, "stun": 0.5, "maximum_stun": 1, "stun_time": 0.5 }""");
        _level.Write("kick.damage_effect", """{ "tag": "damage_effect", "version": 2, "permanent_camera_impulse_angle": 10 }""");
        _level.Write("drop.damage_effect", """{ "tag": "damage_effect", "version": 2, "category": "falling" }""");
        _level.Write("fire.damage_effect", """{ "tag": "damage_effect", "version": 2, "category": "flame" }""");
        _level.Write("knife.damage_effect", """{ "tag": "damage_effect", "version": 2, "category": "melee" }""");
        _level.Write("frag.damage_effect", """{ "tag": "damage_effect", "version": 2, "category": "grenade" }""");
        _level.Write("gas.damage_effect", """{ "tag": "damage_effect", "version": 2, "category": "sniper" }""");
        _level.Write("player.biped", """
            {
              "tag": "biped", "version": 1, "health": 100, "shield": 50, "weapon": "rifle.weapon", "dialogue": "voice.dialogue",
              "flashlight_time": 2, "flashlight_recharge_time": 1
            }
            """);
        _level.Write("friend.biped", """{ "tag": "biped", "version": 1, "default_team": "ally", "health": 100, "shield": 0, "dialogue": "voice.dialogue" }""");
        _level.Write("enemy.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "health": 100, "shield": 0, "dialogue": "voice.dialogue" }""");
        _level.Write("hidden.actor", """{ "tag": "actor", "version": 1, "idle_facing_range": 0, "noncombat_idle_speech_time": [600, 600] }""");
        _level.Write("hidden.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "hidden.actor", "unit": "enemy.biped", "flags": ["active_camouflage", "cannot_use_ranged_weapons"] }
            """);
        _level.Write("test.globals", """
            {
              "tag": "globals", "version": 1, "shield_hit_sound": "hit.sound", "shield_charging_sound": "charge.sound",
              "shield_low_sound": "low.sound", "shield_empty_sound": "empty.sound", "health_low_sound": "heart.sound"
            }
            """);
        _level.Set("globals", _level.Field("globals").MakeReference(_level.FindTag("test.globals")));
        _level.AddFloor();
        _level.SetPlayer("player.biped", Vector3.Zero);
    }

    public void Dispose() => _level.Dispose();

    private static PlayerInput Input(float forward = 0, PlayerButtons buttons = PlayerButtons.None) =>
        PlayerInput.From(new Vector2(0, forward), 0, 0, buttons);

    private static void Run(World world, int ticks, PlayerInput input = default)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(input);
        }
    }

    private World Start()
    {
        World world = _level.Start();
        Run(world, 30);
        return world;
    }

    private DamageHit Hit(string effect, float amount = 1, DatumHandle attacker = default, Team team = Team.Enemy) =>
        new() { Effect = (DamageEffectTag)_level.FindTag(effect).Tag!, Amount = amount, Attacker = attacker, Team = team };

    private static List<DialogueSlot> Heard(World world)
    {
        List<DialogueSlot> heard = [];
        foreach (SpeechData line in world.Actors.Spoken)
        {
            heard.Add(line.Slot);
        }

        return heard;
    }

    // ---- Stun ----

    [Fact]
    public void HitsThatStun_AddUp_SlowWhoeverIsHit_AndEndAllAtOnce()
    {
        World world = Start();
        DatumHandle player = world.Player.Biped;
        Assert.Equal(0, world.Bipeds.FindStun(world.Bipeds.Get(player)));

        // Unstunned, a second and a half of running covers a good distance.
        Run(world, 90, Input(forward: 1));
        float free = -world.Objects.Get(player).Position.Z;
        Run(world, 60);

        world.Bipeds.Hurt(player, Hit("zap.damage_effect"));
        Assert.Equal(0.5f, world.Bipeds.FindStun(world.Bipeds.Get(player)));
        world.Bipeds.Hurt(player, Hit("zap.damage_effect"));
        world.Bipeds.Hurt(player, Hit("zap.damage_effect"));
        Assert.Equal(1, world.Bipeds.FindStun(world.Bipeds.Get(player)));

        // Three hits of half a second each would be a second and a half, but the globals allow 1.2 s.
        Assert.Equal(world.Tick + 72, world.Bipeds.Get(player).StunEnd);

        // Fully stunned they move at three tenths of their speed, by the usual penalty of 0.7.
        float before = world.Objects.Get(player).Position.Z;
        Run(world, 60, Input(forward: 1));
        float stunned = before - world.Objects.Get(player).Position.Z;
        Assert.True(stunned < free * 0.6f * 0.4f, $"Stunned they covered {stunned} m in a second, and free {free} m in a second and a half.");
        Assert.Equal(1, world.Bipeds.FindStun(world.Bipeds.Get(player)));

        // When the time is up it is over at once, with no fading.
        Run(world, 13);
        Assert.Equal(0, world.Bipeds.FindStun(world.Bipeds.Get(player)));
    }

    // ---- Camouflage ----

    [Fact]
    public void Camouflage_FadesIn_IsTakenOffByFiringAndBeingHit_AndHidesFromTheTracker()
    {
        _level.Place("bipeds", "friend.biped", new Vector3(4, HalfHeight, 0), "friend");
        World world = Start();
        DatumHandle player = world.Player.Biped;
        DatumHandle friend = _level.FindHandle(world, "friend");
        var blips = new Blip[MotionTracker.MaxBlips];
        Assert.Null(world.Evaluate("(cheat_active_camouflage true)").Error);
        Run(world, 90);
        Assert.Equal(0.5f, world.Bipeds.Get(player).Camo, 2);
        Run(world, 100);
        Assert.Equal(1, world.Bipeds.Get(player).Camo);
        Assert.Equal(0, BipedSystem.FindVisibility(world.Bipeds.Get(player)));

        // Running about, they do not show on a friend's tracker.
        Run(world, 20, Input(forward: 1));
        Assert.Equal(0, MotionTracker.FindBlips(world, friend, blips));

        // A shot takes off what the weapon says, and many shots never take the last of it.
        Run(world, 1, Input(buttons: PlayerButtons.Fire));
        Assert.Equal(0.7f, world.Bipeds.Get(player).Camo, 1);
        Run(world, 60, Input(buttons: PlayerButtons.Fire));
        Assert.InRange(world.Bipeds.Get(player).Camo, 0.05f, 0.35f);

        // More seen than hidden now, and firing, they are back on the tracker.
        Assert.Equal(1, MotionTracker.FindBlips(world, friend, blips));

        // It grows back, and a hit takes off what its damage effect says.
        Run(world, 200);
        Assert.Equal(1, world.Bipeds.Get(player).Camo);
        world.Bipeds.Hurt(player, Hit("slug.damage_effect"));
        Assert.Equal(0.5f, world.Bipeds.Get(player).Camo, 2);

        // Turned off, it fades away. A script can say how long that takes.
        Assert.Null(world.Evaluate("(unit_set_active_camo (list_get (players) 0) false 0.5)").Error);
        Run(world, 31);
        Assert.Equal(0, world.Bipeds.Get(player).Camo);
        Assert.Null(world.Evaluate("(unit_set_active_camo (list_get (players) 0) true 1)").Error);
        Run(world, 60);
        Assert.Equal(1, world.Bipeds.Get(player).Camo, 2);

        // With a flashlight on, there is no hiding.
        Run(world, 1, Input(buttons: PlayerButtons.Flashlight));
        Assert.Equal(1, BipedSystem.FindVisibility(world.Bipeds.Get(player)));
    }

    [Fact]
    public void ARankCanStartCamouflaged_AndNobodySeesWhoIsFullyHidden()
    {
        _level.Place("actors", "hidden.actor_variant", new Vector3(0, HalfHeight, -6), "ghost", new Vector3(180, 0, 0));
        World world = Start();
        DatumHandle ghost = _level.FindHandle(world, "ghost");
        Assert.Equal(1, world.Bipeds.Get(ghost).Camo);

        // The ghost looks straight at the player from six meters and knows about them. Camouflaged, the player is not seen.
        Run(world, 120);
        Assert.NotEqual(Alertness.NonCombat, world.Actors.Get(ghost).Alertness);

        World hidden = _level.Start();
        hidden.Evaluate("(cheat_active_camouflage true)");
        hidden.Bipeds.SetCamouflage(hidden.Player.Biped, true, 0, 0.01f);
        Run(hidden, 150);
        Assert.Equal(Alertness.NonCombat, hidden.Actors.Get(_level.FindHandle(hidden, "ghost")).Alertness);
    }

    // ---- The flashlight ----

    [Fact]
    public void TheFlashlight_RunsDown_GoesOut_AndChargesAgain()
    {
        _level.Place("bipeds", "friend.biped", new Vector3(4, HalfHeight, 0), "friend");
        World world = Start();
        DatumHandle player = world.Player.Biped;
        Assert.False(world.Evaluate("(unit_get_current_flashlight_state (list_get (players) 0))").Value.AsBoolean);

        // The button turns it on, and holding it does not turn it off again.
        Run(world, 30, Input(buttons: PlayerButtons.Flashlight));
        Assert.True(world.Evaluate("(unit_get_current_flashlight_state (list_get (players) 0))").Value.AsBoolean);
        Assert.Equal(0.25f, world.Bipeds.Get(player).LightUsed, 2);

        // Two seconds of light, and it goes out by itself.
        Run(world, 92);
        Assert.Equal(0, world.Bipeds.Get(player).IsLightOn);
        Assert.True(world.Bipeds.Get(player).LightUsed > 0.95f);

        // It charges in a second while it is off, and a script can turn it on.
        Run(world, 28);
        Assert.Equal(0.5f, world.Bipeds.Get(player).LightUsed, 1);
        Assert.Null(world.Evaluate("(unit_set_desired_flashlight_state (list_get (players) 0) true)").Error);
        Assert.Equal(1, world.Bipeds.Get(player).IsLightOn);

        // Someone with no flashlight stays dark whatever a script says.
        Assert.Null(world.Evaluate("(unit_set_desired_flashlight_state friend true)").Error);
        Assert.Equal(0, world.Bipeds.Get(_level.FindHandle(world, "friend")).IsLightOn);
    }

    // ---- The jolt to aim ----

    [Fact]
    public void ABigHit_JoltsThePlayersAim_ForGood_AndTheViewFollows()
    {
        _level.Place("bipeds", "friend.biped", new Vector3(4, HalfHeight, 0), "friend");
        World world = Start();
        var clock = new WorldClock(world);
        var view = new PlayerView(clock);
        Assert.True(view.Enter());
        Assert.Equal((0, 0), world.Player.AimKick);

        // Someone else being hit jolts nobody's aim.
        world.Bipeds.Hurt(_level.FindHandle(world, "friend"), Hit("kick.damage_effect"));
        Assert.Equal((0, 0), world.Player.AimKick);

        world.Bipeds.Hurt(world.Player.Biped, Hit("kick.damage_effect"));
        (float yaw, float pitch) = world.Player.AimKick;
        const float Most = 10 * MathF.PI / 180;
        Assert.InRange(pitch, Most / 2, Most);
        Assert.InRange(yaw, -Most / 2, Most / 2);

        // The controls still say straight ahead, and the biped now looks up from there. So does the view.
        Run(world, 2);
        Assert.Equal(pitch, world.Bipeds.Get(world.Player.Biped).Pitch, 4);
        Assert.Equal(yaw, world.Bipeds.Get(world.Player.Biped).Yaw, 4);
        Vector3 ahead = Vector3.Transform(-Vector3.UnitZ, view.Aim);
        Assert.Equal(MathF.Sin(pitch), ahead.Y, 3);

        // It is part of the level, so going back to before the hit takes it back.
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        world.Bipeds.Hurt(world.Player.Biped, Hit("kick.damage_effect"));
        Assert.True(world.Player.AimKick.Pitch > pitch);
        Assert.True(world.TryRestore(snapshot));
        Assert.Equal((yaw, pitch), world.Player.AimKick);
    }

    // ---- What did the damage chooses what is said ----

    [Fact]
    public void WhatDidIt_ChoosesTheLastWords_AndWhatTheKillerSays()
    {
        _level.Write("talker.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "hidden.actor", "unit": "enemy.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.Write("ally.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "hidden.actor", "unit": "friend.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.Place("actors", "talker.actor_variant", new Vector3(3, HalfHeight, -3), "one");
        // The friend faces away from everyone, so that it has said nothing when its turn comes.
        _level.Place("actors", "ally.actor_variant", new Vector3(-6, HalfHeight, 6), "ally", new Vector3(180, 0, 0));
        _level.Place("bipeds", "enemy.biped", new Vector3(6, HalfHeight, -3), "two");
        _level.Place("bipeds", "enemy.biped", new Vector3(9, HalfHeight, -3), "three");
        _level.Place("bipeds", "enemy.biped", new Vector3(12, HalfHeight, -3), "four");
        _level.Place("bipeds", "enemy.biped", new Vector3(15, HalfHeight, -3), "five");
        World world = Start();

        // A fall that hurts, and a fall that kills.
        world.Bipeds.Hurt(_level.FindHandle(world, "one"), Hit("drop.damage_effect", 10));
        Assert.Contains(DialogueSlot.PainFalling, Heard(world));
        world.Bipeds.Hurt(_level.FindHandle(world, "one"), Hit("drop.damage_effect", 500));
        Assert.Contains(DialogueSlot.DeathFalling, Heard(world));
        Run(world, 1);

        // Fire, and a hit hard enough to throw them.
        world.Bipeds.Hurt(_level.FindHandle(world, "two"), Hit("fire.damage_effect", 500));
        Assert.Equal([DialogueSlot.DeathAgonizing], Heard(world));
        Run(world, 1);
        world.Bipeds.Hurt(_level.FindHandle(world, "three"), new DamageHit { Amount = 500, Push = new Vector3(600, 0, 0) });
        Assert.Equal([DialogueSlot.DeathFlying], Heard(world));
        Run(world, 1);

        // A friend kills one with a blow, and has a line for that. Each time from a fresh start, before it has said anything else.
        world = _level.Start();
        Run(world, 2);
        world.Bipeds.Hurt(_level.FindHandle(world, "four"), Hit("knife.damage_effect", 500, _level.FindHandle(world, "ally"), Team.Ally));
        Assert.Equal([DialogueSlot.DeathViolent, DialogueSlot.KilledEnemyMelee], Heard(world));

        // For a sniper's shot it has none, and says the plain one.
        world = _level.Start();
        Run(world, 2);
        world.Bipeds.Hurt(_level.FindHandle(world, "five"), Hit("gas.damage_effect", 500, _level.FindHandle(world, "ally"), Team.Ally));
        Assert.Equal([DialogueSlot.DeathViolent, DialogueSlot.KilledEnemy], Heard(world));
    }

    // ---- Warning sounds ----

    [Fact]
    public void ThePlayersWarnings_AreHeardForTheirShieldAndHealth_AndStopWhenTheyShould()
    {
        World world = Start();
        DatumHandle player = world.Player.Biped;
        var listener = new SoundListener();
        List<string> Listen()
        {
            world.Update();
            listener.Listen(Matrix4x4.Identity);
            listener.HearEffects(world);
            listener.HearWarnings(world);
            return [.. listener.Heard.Select(sound => sound.Path)];
        }

        Assert.Empty(Listen());

        // A hit on the shield is heard once. Below a quarter, the low-shield sound starts going round, and is not started twice.
        world.Bipeds.Hurt(player, 10, Vector3.Zero, DatumHandle.None);
        Assert.Equal(["hit.sound"], Listen());
        Assert.Empty(Listen());
        world.Bipeds.Hurt(player, 30, Vector3.Zero, DatumHandle.None);
        Assert.Equal(["hit.sound", "low.sound"], Listen());
        Assert.Empty(Listen());

        // Gone, it is the empty-shield sound instead. Badly hurt as well, the heartbeat joins it.
        world.Bipeds.Hurt(player, 20, Vector3.Zero, DatumHandle.None);
        Assert.Equal(["hit.sound", "empty.sound"], Listen());
        world.Bipeds.Hurt(player, 80, Vector3.Zero, DatumHandle.None);
        Assert.Equal(["heart.sound"], Listen());

        // Left alone, the shield comes back: its charging sound is heard, and only while it rises.
        var all = new List<string>();
        for (int i = 0; i < 900; i++)
        {
            all.AddRange(Listen());
        }

        Assert.Contains("charge.sound", all);
        Assert.Equal(50, world.Bipeds.Get(player).Shield);
        Assert.Empty(Listen());

        // None of it is the level's business.
        ulong before = world.Checksum();
        listener.HearWarnings(world);
        Assert.Equal(before, world.Checksum());
    }
}

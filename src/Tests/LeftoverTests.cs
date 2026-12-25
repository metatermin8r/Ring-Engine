using System.Numerics;
using Engine.Core.Actors;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Xunit.Abstractions;

namespace Tests;

/// <summary>
/// The small things that were left over from melee, falls, difficulty and speech,
/// each of them one of Halo's that had nothing here to act on until now.
/// </summary>
public sealed class LeftoverTests : IDisposable
{
    private readonly TestLevel _level = new();
    private readonly ITestOutputHelper _report;

    public LeftoverTests(ITestOutputHelper report)
    {
        _report = report;
        _level.Write("swing.damage_response", """
            { "tag": "damage_response", "version": 1, "responses": [ { "response_type": "all", "camera_shake_duration": 0.3, "camera_shake_random_rotation": 1 } ] }
            """);
        _level.Write("butt.damage_effect", """{ "tag": "damage_effect", "version": 2, "damage_lower_bound": 20, "damage_upper_bound": [20, 20] }""");
        _level.Write("slug.damage_effect", """{ "tag": "damage_effect", "version": 2, "damage_lower_bound": 5, "damage_upper_bound": [5, 5] }""");
        _level.Write("slug.projectile", """{ "tag": "projectile", "version": 1, "speed": 120, "impact_damage": "slug.damage_effect" }""");
        _level.Write("rifle.weapon", """
            {
              "tag": "weapon", "version": 1, "projectile": "slug.projectile", "spread": 0, "magazine": 10, "reload_time": 1,
              "melee_damage": "butt.damage_effect", "player_melee_response": "swing.damage_response"
            }
            """);
        _level.Write("plain.weapon", """
            { "tag": "weapon", "version": 1, "projectile": "slug.projectile", "spread": 0, "melee_damage": "butt.damage_effect" }
            """);
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "weapon": "rifle.weapon", "health": 100000 }""");
        _level.Write("fall.damage_effect", """{ "tag": "damage_effect", "version": 2, "damage_lower_bound": 10, "damage_upper_bound": [1000, 1000], "push": 0 }""");
        _level.Write("game.globals", """
            { "tag": "globals", "version": 1, "harmful_falling_distance": [5, 10], "falling_damage": "fall.damage_effect" }
            """);
        _level.Write("friend.biped", """{ "tag": "biped", "version": 1, "default_team": "ally", "health": 100, "shield": 0 }""");
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    private static void Step(World world, int ticks, PlayerButtons buttons = PlayerButtons.None)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(PlayerInput.From(Vector2.Zero, 0, 0, buttons));
        }
    }

    private World StartAsPlayer(string biped = "player.biped")
    {
        _level.SetPlayer(biped, new Vector3(20, 0, 20));
        World world = _level.Start();
        Step(world, 5);
        return world;
    }

    private static WeaponData Held(World world) =>
        world.State.Weapons.Get(world.Objects.Get(world.Bipeds.Get(world.Player.Biped).Weapon).Details);

    // ---- Melee ----

    [Fact]
    public void SwingingAWeaponThatNamesOne_ShowsThePlayerItsMeleeResponse()
    {
        World world = StartAsPlayer();
        Assert.Null(world.Hud.FindResponse());
        Step(world, 1, PlayerButtons.Melee);
        Assert.True(world.Hud.FindResponse() is var (response, tick) && response.CameraShakeDuration == 0.3f && tick == world.Tick - 1);
    }

    [Fact]
    public void AWeaponThatNamesNone_ShowsNothing()
    {
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "weapon": "plain.weapon", "health": 100000 }""");
        World world = StartAsPlayer();
        Step(world, 1, PlayerButtons.Melee);
        Assert.Null(world.Hud.FindResponse());
    }

    [Theory]
    [InlineData(40, true)]
    [InlineData(15, false)]
    public void AMelee_FinishesAReloadThatIsMoreThanHalfDone_AndLosesOneThatIsNot(int ticksIn, bool finishes)
    {
        World world = StartAsPlayer();
        Step(world, 20, PlayerButtons.Fire);
        Step(world, 3);
        int rounds = Held(world).Rounds;
        Assert.InRange(rounds, 1, 9);

        // A reload takes a second, which is 60 ticks.
        Step(world, 1, PlayerButtons.Reload);
        Assert.NotEqual(0, Held(world).ReloadDone);
        Step(world, ticksIn - 1);
        Step(world, 1, PlayerButtons.Melee);
        Assert.Equal((finishes ? 10 : rounds, 0), (Held(world).Rounds, Held(world).ReloadDone));
    }

    // ---- Falls ----

    private World StartWithSomeoneUpHigh()
    {
        _level.Set("globals", _level.Field("globals").MakeReference(_level.FindTag("game.globals")));
        _level.Place("bipeds", "friend.biped", new Vector3(0, 0.97f, 0), "faller");
        return StartAsPlayer();
    }

    /// <summary>True once someone is dead. A body with no clip to fall by is taken away at once.</summary>
    private static bool IsGone(World world, DatumHandle biped) => !world.Objects.Exists(biped) || world.Bipeds.Get(biped).IsDead;

    private static void Lift(World world, DatumHandle biped) =>
        world.Objects.SetTransform(biped, new Vector3(0, 15, 0), Quaternion.Identity);

    [Fact]
    public void AFallSoonAfterBeingHurt_IsTheDoingOfWhoeverHurtThem()
    {
        World world = StartWithSomeoneUpHigh();
        DatumHandle faller = _level.FindHandle(world, "faller");
        Lift(world, faller);
        world.Bipeds.Hurt(faller, 1, Vector3.Zero, world.Player.Biped);
        Step(world, 150);
        Assert.True(IsGone(world, faller));

        // The player hurt a friend, who then fell to their death: that is a friend the player killed.
        Assert.Equal(1, world.Actors.Allegiances.All[0].Kills);
    }

    [Fact]
    public void AFallLongAfter_OrWithNobodyToBlame_IsNobodysDoing()
    {
        World world = StartWithSomeoneUpHigh();
        DatumHandle faller = _level.FindHandle(world, "faller");
        world.Bipeds.Hurt(faller, 1, Vector3.Zero, world.Player.Biped);
        Step(world, 400);
        Lift(world, faller);
        Step(world, 150);
        Assert.True(IsGone(world, faller));
        Assert.Equal(0, world.Actors.Allegiances.All[0].Kills);
    }

    [Fact]
    public void AScript_CanStopFallsHurtingSomeone_AndLetThemAgain()
    {
        World world = StartWithSomeoneUpHigh();
        DatumHandle faller = _level.FindHandle(world, "faller");
        Assert.Null(world.Evaluate("(unit_falling_damage_disable faller true)").Error);
        Lift(world, faller);
        Step(world, 150);
        Assert.Equal(100, world.Bipeds.Get(faller).Health);

        Assert.Null(world.Evaluate("(unit_falling_damage_disable faller false)").Error);
        Lift(world, faller);
        Step(world, 150);
        Assert.True(IsGone(world, faller));
    }

    // ---- Actors ----

    /// <summary>
    /// Writes a guard that sees the player at once, and its rank. The player stands
    /// six meters in front of wherever a guard is put, at negative Z.
    /// </summary>
    private void WriteGuard(string flags = "", string variant = "", string dialogue = "")
    {
        _level.Write("guard.biped", $$"""
            { "tag": "biped", "version": 1, "default_team": "enemy", "weapon": "rifle.weapon", "health": 100, "shield": 0{{dialogue}} }
            """);
        _level.Write("guard.actor", $$"""
            { "tag": "actor", "version": 1, "non_combat_perception_time": 0.1, "surprise_distance": 0, "idle_facing_range": 0, "flags": [{{flags}}] }
            """);
        _level.Write("guard.actor_variant", $$"""
            { "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "guard.biped"{{variant}} }
            """);
    }

    private World StartFacingAGuard(Difficulty difficulty = Difficulty.Normal, params (string Field, object Value)[] squad)
    {
        _level.AddSquad("yard", "gate", "guard.actor_variant", [(new Vector3(0, 0.97f, 0), 0f)], squad);
        _level.SetPlayer("player.biped", new Vector3(0, 0, -6));
        World world = _level.Start(difficulty: difficulty);
        Step(world, 5);
        return world;
    }

    private DatumHandle Guard(World world) => _level.FindHandle(world, "gate");

    private static ActorData Mind(World world, DatumHandle guard) => world.State.Actors.Items[world.Objects.Get(guard).Details.Index];

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 2)]
    [InlineData(2, 4)]
    public void TheDifficultysBurstError_ScalesHowFarToOneSideABurstStarts(float scale, float expected)
    {
        _level.Write("game.globals", $$"""{ "tag": "globals", "version": 1, "hard_burst_error": {{scale}} }""");
        _level.Set("globals", _level.Field("globals").MakeReference(_level.FindTag("game.globals")));
        WriteGuard(variant: """, "burst_origin_radius": 2, "burst_origin_angle": 0 """);
        World world = StartFacingAGuard(Difficulty.Hard);
        for (int i = 0; i < 300 && Mind(world, Guard(world)).Attack.BurstEnd == 0; i++)
        {
            Step(world, 1);
        }

        Assert.NotEqual(0, Mind(world, Guard(world)).Attack.BurstEnd);
        Assert.Equal(expected, Mind(world, Guard(world)).Attack.Origin.Length(), 0.001f);
    }

    [Theory]
    [InlineData(MajorUpgrade.All, 0, 4)]
    [InlineData(MajorUpgrade.None, 1, 0)]
    [InlineData(MajorUpgrade.Normal, 1, 4)]
    [InlineData(MajorUpgrade.Normal, 0, 0)]
    [InlineData(MajorUpgrade.Few, 0, 0)]
    public void ASquad_PlacesSomeOfItsActorsAsTheNextRankUp_ByItsSettingAndTheDifficultysShare(MajorUpgrade setting, float normalShare, int expected)
    {
        _level.Write("game.globals", $$"""{ "tag": "globals", "version": 1, "normal_major_upgrade": {{normalShare}} }""");
        _level.Set("globals", _level.Field("globals").MakeReference(_level.FindTag("game.globals")));
        _level.Write("major.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "weapon": "rifle.weapon", "health": 300, "shield": 0 }""");
        _level.Write("major.actor_variant", """{ "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "major.biped" }""");
        WriteGuard(variant: """, "major_variant": "major.actor_variant" """);
        _level.AddSquad("yard", "gate", "guard.actor_variant", Enumerable.Range(0, 4).Select(i => (new Vector3(i * 2, 0.97f, 0), 0f)),
            ("major_upgrade", setting));
        _level.SetPlayer("player.biped", new Vector3(0, 0, -30));
        World world = _level.Start();
        Step(world, 2);
        int majors = 0;
        Tag major = _level.FindTag("major.actor_variant").Tag;
        foreach (DatumHandle details in world.State.Bipeds)
        {
            ActorData actor = world.State.Actors.Items[details.Index];
            if (actor.IsActive && world.Actors.GetTags(actor).Variant == major)
            {
                // It has the next rank's body as well as its mind.
                Assert.Equal(300, world.State.Bipeds.Get(details).Health);
                majors++;
            }
        }

        Assert.Equal(expected, majors);
    }

    [Fact]
    public void WithAShareBetweenNoneAndAll_LuckDecides_TheSameWayEveryTime()
    {
        _level.Write("game.globals", """{ "tag": "globals", "version": 1, "normal_major_upgrade": 0.5 }""");
        _level.Set("globals", _level.Field("globals").MakeReference(_level.FindTag("game.globals")));
        _level.Write("major.actor_variant", """{ "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "guard.biped" }""");
        WriteGuard(variant: """, "major_variant": "major.actor_variant" """);
        _level.AddSquad("yard", "gate", "guard.actor_variant", Enumerable.Range(0, 16).Select(i => (new Vector3(i * 2, 0.97f, 0), 0f)));
        _level.SetPlayer("player.biped", new Vector3(0, 0, -30));
        Tag major = _level.FindTag("major.actor_variant").Tag;
        int Count(World world)
        {
            Step(world, 2);
            int majors = 0;
            foreach (DatumHandle details in world.State.Bipeds)
            {
                ActorData actor = world.State.Actors.Items[details.Index];
                majors += actor.IsActive && world.Actors.GetTags(actor).Variant == major ? 1 : 0;
            }

            return majors;
        }

        int first = Count(_level.Start(seed: 7));
        _report.WriteLine($"{first} of 16 were placed as the next rank up.");
        Assert.InRange(first, 2, 14);
        Assert.Equal(first, Count(_level.Start(seed: 7)));
    }

    [Fact]
    public void AnActorThatHurtsAnEnemy_SaysItsLineForThat_IfItsCharacterHasOne()
    {
        _level.Write("oof.sound", """{ "tag": "sound", "version": 1 }""");
        _level.Write("guard.dialogue", """{ "tag": "dialogue", "version": 1, "hurt_enemy": "oof.sound" }""");
        WriteGuard(variant: """, "flags": ["cannot_use_ranged_weapons"] """, dialogue: """, "dialogue": "guard.dialogue" """);
        World world = StartFacingAGuard();
        // Long enough after it first saw the player for it to have finished saying so.
        Step(world, 600);
        world.Bipeds.Hurt(world.Player.Biped, 5, Vector3.Zero, Guard(world));
        bool said = false;
        foreach (SpeechData line in world.Actors.Spoken)
        {
            said |= line.Slot == DialogueSlot.HurtEnemy && line.Speaker == Guard(world);
        }

        Assert.True(said, "It should have said its line for hurting an enemy.");
    }

    [Fact]
    public void ACharacterWithNoSuchLine_SaysNothing_AndIsNotKeptFromSayingAnythingElse()
    {
        WriteGuard(variant: """, "flags": ["cannot_use_ranged_weapons"] """);
        World world = StartFacingAGuard();
        Step(world, 30);
        int next = Mind(world, Guard(world)).NextSpeech;
        world.Bipeds.Hurt(world.Player.Biped, 5, Vector3.Zero, Guard(world));
        Assert.Equal(next, Mind(world, Guard(world)).NextSpeech);
    }

    [Theory]
    [InlineData("\"knock_onto_target\"", true)]
    [InlineData("", false)]
    public void WithALooseCrateBetweenItAndItsEnemy_AnActorThatDoes_ShovesItAtThem(string flags, bool shoves)
    {
        _level.Write("light.crate", """{ "tag": "crate", "version": 1, "size": [0.6, 0.6, 0.6], "mass": 20 }""");
        _level.Place("crates", "light.crate", new Vector3(0, 0.3f, -1), "crate");
        WriteGuard(flags, """, "flags": ["cannot_use_ranged_weapons"] """);
        World world = StartFacingAGuard();
        float furthest = 0;
        for (int i = 0; i < 120; i++)
        {
            Step(world, 1);
            furthest = Math.Min(furthest, _level.Find(world, "crate").Position.Z);
        }

        _report.WriteLine($"The crate got to z = {furthest:F2}.");
        Assert.Equal(shoves, furthest < -3);
    }

    // ---- The display ----

    [Fact]
    public void AScript_CanPutTheTimerSomewhereElse_FlashTheHelpText_AndClearTheObjective()
    {
        _level.Set("script", """
            (script startup show
              (hud_set_timer_position 40 30 bottom_left)
              (enable_hud_help_flash true))
            """);
        World world = StartAsPlayer();
        Assert.Equal((40, 30, HudCorner.BottomLeft), world.Hud.TimerPlace);

        // Lit for half a second, dark for half a second, and lit again from the moment it is restarted.
        Assert.True(world.Hud.IsHelpLit);
        Step(world, 30);
        Assert.False(world.Hud.IsHelpLit);
        Assert.Null(world.Evaluate("(hud_help_flash_restart)").Error);
        Assert.True(world.Hud.IsHelpLit);
        Assert.Null(world.Evaluate("(enable_hud_help_flash false)").Error);
        Step(world, 45);
        Assert.True(world.Hud.IsHelpLit);
        Assert.Contains("corner of the screen", world.Evaluate("(hud_set_timer_position 1 1 middle)").Error);
    }

    [Fact]
    public void AMarkerForTheSideThePlayerIsOn_IsShown_AndOneForAnotherSideIsNot()
    {
        _level.Place("bipeds", "friend.biped", new Vector3(3, 0.97f, 3), "mate");
        World world = StartAsPlayer();
        int Count()
        {
            int count = 0;
            foreach (NavpointData navpoint in world.Hud.Navpoints)
            {
                count += navpoint.IsUsed;
            }

            return count;
        }

        Assert.Null(world.Evaluate("(activate_team_nav_point_object default enemy mate 0.5)").Error);
        Assert.Equal(0, Count());
        Assert.Null(world.Evaluate("(activate_team_nav_point_object default player mate 0.5)").Error);
        Assert.Equal(1, Count());
        Assert.Null(world.Evaluate("(deactivate_team_nav_point_object enemy mate)").Error);
        Assert.Equal(1, Count());
        Assert.Null(world.Evaluate("(deactivate_team_nav_point_object player mate)").Error);
        Assert.Equal(0, Count());
    }
}

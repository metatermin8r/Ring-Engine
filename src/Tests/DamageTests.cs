using System.Numerics;
using Engine.Core;
using Engine.Core.Actors;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>What a hit does to a shield and a body, by what was hit and what hit it, and what difficulty changes.</summary>
public sealed class DamageTests : IDisposable
{
    /// <summary>A body in armor all over, with a head.</summary>
    private const string Parts = """
        "materials": [
          { "name": "head", "flags": ["head"], "material_type": "armor", "heights": [1.5, 10] },
          { "name": "body", "material_type": "armor", "heights": [0, 10] }
        ]
        """;

    private readonly TestLevel _level = new();

    public DamageTests()
    {
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "health": 100, "shield": 50 }""");
        _level.Write("plain.damage_effect", """{ "tag": "damage_effect", "version": 2 }""");
        _level.AddFloor();
        _level.SetPlayer("player.biped", new Vector3(0, 0, 30));
    }

    public void Dispose() => _level.Dispose();

    /// <summary>Starts a level with one enemy biped in it, with 100 health and a shield of 50.</summary>
    /// <param name="fields">More fields of its tag.</param>
    private (World World, DatumHandle Target) Start(string fields = "")
    {
        _level.Write("target.biped", $$"""
            {
              "tag": "biped", "version": 1, "default_team": "enemy", "health": 100, "shield": 50,
              "shield_delay": 1, "shield_recharge": 60{{(fields.Length > 0 ? ", " + fields : "")}}
            }
            """);
        _level.Place("bipeds", "target.biped", new Vector3(0, 0.97f, 0), "target");
        World world = _level.Start();
        return (world, _level.FindHandle(world, "target"));
    }

    private DamageEffectTag Effect(string name, string fields)
    {
        _level.Write(name + ".damage_effect", $$"""{ "tag": "damage_effect", "version": 2, {{fields}} }""");
        return (DamageEffectTag)_level.FindTag(name + ".damage_effect").Tag;
    }

    /// <summary>A hit that lands on one place.</summary>
    /// <param name="height">How far above the target's feet.</param>
    private static void Hit(
        World world, DatumHandle target, float amount, DamageEffectTag? effect = null, float height = 1, Team team = Team.Player)
    {
        var tag = (BipedTag)world.Objects.GetDefinition(target);
        Vector3 feet = world.Objects.Get(target).Position - new Vector3(0, tag.Size.Y / 2, 0);
        world.Bipeds.Hurt(target, new DamageHit
        {
            Effect = effect,
            Amount = amount,
            Point = feet + new Vector3(0, height, 0),
            IsDirect = true,
            Team = team,
        });
    }

    private static (float Health, float Shield) Read(World world, DatumHandle target)
    {
        BipedData biped = world.Bipeds.Get(target);
        return (biped.Health, biped.Shield);
    }

    // ---- Shield, then body ----

    [Fact]
    public void ABipedWithNoParts_TakesAHitAsItIs()
    {
        (World world, DatumHandle target) = Start();
        Hit(world, target, 30);
        Assert.Equal((100, 20), Read(world, target));
        Hit(world, target, 30);
        Assert.Equal((90, 0), Read(world, target));
    }

    [Fact]
    public void WhatBreaksThroughAShield_IsCountedOnce()
    {
        DamageEffectTag bolt = Effect("bolt", """
            "modifiers": [ { "material": "energy_shield", "scale": 2 }, { "material": "armor", "scale": 0.5 } ]
            """);
        (World world, DatumHandle target) = Start(Parts);

        // 40 is 80 to this shield, which has 50. The 30 left over was 15 before the shield doubled it, and armor halves that.
        Hit(world, target, 40, bolt);
        Assert.Equal((92.5f, 0), Read(world, target));

        // With the shield gone, only the armor's modifier counts.
        Hit(world, target, 40, bolt);
        Assert.Equal((72.5f, 0), Read(world, target));
    }

    [Fact]
    public void APart_HasItsOwnMultipliers_AndCanLetAHitPastTheShield()
    {
        (World world, DatumHandle target) = Start("""
            "materials": [
              { "name": "arm", "heights": [1, 10], "shield_leak": 0.25, "shield_damage_multiplier": 0.5, "body_damage_multiplier": 2 },
              { "name": "legs", "heights": [0, 1], "shield_leak": 1, "body_damage_multiplier": 0 }
            ]
            """);

        // A quarter goes past the shield and is doubled. The shield takes half of the rest.
        Hit(world, target, 40, height: 1.2f);
        Assert.Equal((80, 35), Read(world, target));

        // The shield does not cover the legs, and nothing hurts them.
        Hit(world, target, 40, height: 0.5f);
        Assert.Equal((80, 35), Read(world, target));
    }

    [Fact]
    public void AMaterialAnEffectDoesNothingTo_FeelsNothing()
    {
        DamageEffectTag slug = Effect("slug", """
            "modifiers": [ { "material": "energy_shield", "scale": 0 }, { "material": "armor", "scale": 0 } ]
            """);
        (World world, DatumHandle target) = Start(Parts);
        world.Update();
        Hit(world, target, 1000, slug);
        Assert.Equal((100, 50), Read(world, target));
        Assert.Equal(0, world.Bipeds.Get(target).LastHurt);

        // Whatever it is made of, it can still be removed.
        world.Bipeds.Kill(target);
        Assert.False(world.Objects.Exists(target));
    }

    [Fact]
    public void AHitFromAFriend_AllGoesToTheShield_AndTheBodyShrugsSomeOff()
    {
        (World world, DatumHandle target) = Start("""
            "friendly_damage_resistance": 0.5,
            "materials": [ { "name": "all", "shield_leak": 1 } ]
            """);
        Hit(world, target, 40, team: Team.Enemy);
        Assert.Equal((100, 10), Read(world, target));
        Hit(world, target, 40, team: Team.Enemy);
        Assert.Equal((85, 0), Read(world, target));

        // From an enemy, a hit on this part goes straight to the body, all of it.
        Hit(world, target, 40);
        Assert.Equal((45, 0), Read(world, target));
    }

    [Fact]
    public void ABipedDies_WhenItsHealthReachesNothing()
    {
        (World world, DatumHandle target) = Start();
        Hit(world, target, 150);
        Assert.False(world.Objects.Exists(target));
    }

    // ---- Flags ----

    [Fact]
    public void AHeadshot_KillsIfAnythingGetsPastTheShield()
    {
        DamageEffectTag round = Effect("round", "\"flags\": [\"can_cause_headshots\"]");
        (World world, DatumHandle target) = Start(Parts);

        // The shield takes all of this one, so it is only a hit.
        Hit(world, target, 20, round, height: 1.7f);
        Assert.Equal((100, 30), Read(world, target));

        // Anywhere else, what gets through is all that is lost.
        Hit(world, target, 31, round, height: 1);
        Assert.Equal((99, 0), Read(world, target));

        // An effect that cannot cause headshots does the same to the head.
        Hit(world, target, 1, height: 1.7f);
        Assert.Equal((98, 0), Read(world, target));
        Hit(world, target, 1, round, height: 1.7f);
        Assert.False(world.Objects.Exists(target));
    }

    [Fact]
    public void AHeadshot_NeverKillsAPlayerOutright()
    {
        DamageEffectTag round = Effect("round", "\"flags\": [\"can_cause_headshots\"]");
        _level.Write("player.biped", $$"""{ "tag": "biped", "version": 1, "health": 100, "shield": 0, {{Parts}} }""");
        _level.ReloadTags();
        (World world, _) = Start();
        Hit(world, world.Player.Biped, 1, round, height: 1.7f, team: Team.Enemy);
        Assert.Equal((99, 0), Read(world, world.Player.Biped));
    }

    [Fact]
    public void AShot_LandsOnThePartItReaches()
    {
        _level.Write("round.damage_effect", """
            { "tag": "damage_effect", "version": 2, "damage_upper_bound": [60, 60], "push": 0, "flags": ["can_cause_headshots"] }
            """);
        _level.Write("round.projectile", """{ "tag": "projectile", "version": 1, "speed": 100, "impact_damage": "round.damage_effect" }""");
        _level.Write("gun.weapon", """{ "tag": "weapon", "version": 3, "projectile": "round.projectile" }""");
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "weapon": "gun.weapon" }""");
        _level.ReloadTags();
        (World world, DatumHandle target) = Start(Parts);
        TagSlot round = _level.FindTag("round.projectile");

        // At the chest: the shield goes, and the rest is only a wound.
        world.Projectiles.Fire(round, world.Player.Biped, new Vector3(0, 1, 5), -Vector3.UnitZ);
        Run(world, 10);
        Assert.Equal((90, 0), Read(world, target));

        // At the head.
        world.Projectiles.Fire(round, world.Player.Biped, new Vector3(0, 1.75f, 5), -Vector3.UnitZ);
        Run(world, 10);
        Assert.False(world.Objects.Exists(target));
    }

    [Fact]
    public void AnEffect_CanSkipTheShield_OrHurtNothingElse()
    {
        DamageEffectTag needle = Effect("needle", "\"flags\": [\"skips_shields\"]");
        DamageEffectTag pulse = Effect("pulse", "\"flags\": [\"only_hurts_shields\"]");
        (World world, DatumHandle target) = Start();
        world.Update();
        Hit(world, target, 10, needle);
        Assert.Equal((90, 50), Read(world, target));
        Assert.Equal(0, world.Bipeds.Get(target).LastShieldHit);
        Hit(world, target, 500, pulse);
        Assert.Equal((90, 0), Read(world, target));
    }

    // ---- The shield coming back ----

    [Fact]
    public void AShield_ComesBackAfterItsDelay_UnlessAHitHoldsItUp()
    {
        (World world, DatumHandle target) = Start("\"minimum_stun_damage\": 20");
        Hit(world, target, 40);
        Run(world, 55);
        Assert.Equal(10, Read(world, target).Shield);

        // Too small a hit to hold it up, so it starts to come back on time.
        Hit(world, target, 5);
        Run(world, 10);
        Assert.InRange(Read(world, target).Shield, 6, 15);

        // A big enough hit stops it where it is.
        Hit(world, target, 20);
        float shield = Read(world, target).Shield;
        Run(world, 55);
        Assert.Equal(shield, Read(world, target).Shield);
        Run(world, 120);
        Assert.Equal(50, Read(world, target).Shield);
    }

    [Fact]
    public void AnyHitOnAnEmptyShield_HoldsItUp()
    {
        (World world, DatumHandle target) = Start("\"minimum_stun_damage\": 20");
        Hit(world, target, 60);
        Run(world, 50);
        Hit(world, target, 1);
        Run(world, 50);
        Assert.Equal(0, Read(world, target).Shield);
    }

    // ---- Explosions ----

    [Fact]
    public void AnExplosion_LandsOnThePartSetAsideForIt()
    {
        DamageEffectTag blast = Effect("blast", "\"damage_upper_bound\": [40, 40], \"damage_lower_bound\": 40, \"radius\": 5, \"push\": 0");
        (World world, DatumHandle target) = Start("""
            "indirect_damage_material": 1,
            "materials": [ { "name": "front", "body_damage_multiplier": 0 }, { "name": "soft", "shield_leak": 1, "body_damage_multiplier": 2 } ]
            """);
        Damage.Explode(world, blast, world.Objects.Get(target).Position + new Vector3(1, 0, 0), 1, DatumHandle.None, Team.Player);
        Assert.Equal((20, 50), Read(world, target));
    }

    [Fact]
    public void AnExplosion_CanSpareWhoeverSetItOff_AndTheirFriends()
    {
        DamageEffectTag kind = Effect("kind", """
            "damage_upper_bound": [40, 40], "damage_lower_bound": 40, "radius": 50, "push": 0,
            "flags": ["does_not_hurt_owner", "does_not_hurt_friends"]
            """);
        DamageEffectTag blast = Effect("blast", "\"damage_upper_bound\": [40, 40], \"damage_lower_bound\": 40, \"radius\": 50, \"push\": 0");
        _level.Write("other.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "health": 100, "shield": 50 }""");
        _level.Place("bipeds", "other.biped", new Vector3(3, 0.97f, 0), "other");
        (World world, DatumHandle target) = Start();
        DatumHandle other = _level.FindHandle(world, "other");
        Vector3 middle = world.Objects.Get(target).Position + new Vector3(1.5f, 0, 0);

        // Set off by one of the two enemies: only the player is hurt.
        Damage.Explode(world, kind, middle, 1, target, Team.Enemy);
        Assert.Equal((100, 50), Read(world, target));
        Assert.Equal((100, 50), Read(world, other));
        Assert.Equal((100, 10), Read(world, world.Player.Biped));

        // An ordinary one hurts everybody, whoever set it off included.
        Damage.Explode(world, blast, middle, 1, target, Team.Enemy);
        Assert.Equal((100, 10), Read(world, target));
        Assert.Equal((100, 10), Read(world, other));
    }

    // ---- Difficulty ----

    [Fact]
    public void Difficulty_ChangesActors_AndNobodyElse()
    {
        _level.Write("hard.globals", """
            {
              "tag": "globals", "version": 1, "impossible_enemy_damage": 3, "impossible_enemy_vitality": 1.5,
              "impossible_enemy_shield": 2, "impossible_enemy_recharge": 4, "impossible_friend_vitality": 0.5
            }
            """);
        _level.Set("globals", _level.Field("globals").MakeReference(_level.FindTag("hard.globals")));
        _level.Write("target.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "health": 100, "shield": 50 }""");
        _level.Write("friend.biped", """{ "tag": "biped", "version": 1, "default_team": "ally", "health": 100, "shield": 50 }""");
        _level.Write("guard.actor", """{ "tag": "actor", "version": 1 }""");
        _level.Write("guard.actor_variant", """{ "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "target.biped" }""");
        _level.Write("friend.actor_variant", """{ "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "friend.biped" }""");
        _level.Place("actors", "guard.actor_variant", new Vector3(0, 0.97f, 0), "guard");
        _level.Place("actors", "friend.actor_variant", new Vector3(40, 0.97f, 40), "friend");
        _level.Place("bipeds", "target.biped", new Vector3(-40, 0.97f, 40), "alone");
        _level.GeneratePathfinding();

        World world = _level.Start(difficulty: Difficulty.Impossible);
        DatumHandle guard = _level.FindHandle(world, "guard");
        Assert.Equal((150, 100), world.Bipeds.FindVitality(guard));
        Assert.Equal((150, 100), Read(world, guard));
        Assert.Equal(3, world.Bipeds.FindDamageScale(guard));
        Assert.Equal((50, 50), Read(world, _level.FindHandle(world, "friend")));

        // A biped placed by itself, and a player, are as their tags say.
        Assert.Equal((100, 50), Read(world, _level.FindHandle(world, "alone")));
        Assert.Equal((100, 50), Read(world, world.Player.Biped));
        Assert.Equal(1, world.Bipeds.FindDamageScale(world.Player.Biped));

        // On normal the same level changes nobody.
        World normal = _level.Start();
        Assert.Equal((100, 50), Read(normal, _level.FindHandle(normal, "guard")));
        Assert.Equal(1, normal.Bipeds.FindDamageScale(_level.FindHandle(normal, "guard")));
    }

    [Fact]
    public void Difficulty_IsSetForTheNextStart_AndKeptAfterThat()
    {
        (World world, _) = Start();
        Assert.Equal("normal", world.Evaluate("(game_difficulty_get)").Text);
        world.Evaluate("(game_difficulty_set hard)");
        Assert.Equal(Difficulty.Normal, world.Difficulty);
        world.Reset(0);
        Assert.Equal(Difficulty.Hard, world.Difficulty);
        Assert.True(world.Evaluate("(= (game_difficulty_get) hard)").Value.AsBoolean);
        ScriptEvaluation asked = world.Evaluate("(game_difficulty_get)");
        Assert.Equal("hard", TextScriptOutput.Format(asked.Value, asked.Text));
        world.Reset(0);
        Assert.Equal(Difficulty.Hard, world.Difficulty);
        world.Reset(0, Difficulty.Easy);
        world.Reset(0);
        Assert.Equal(Difficulty.Easy, world.Difficulty);
        Assert.NotNull(world.Evaluate("(game_difficulty_set 2)").Error);
    }

    [Fact]
    public void Difficulty_GoesWithASnapshot()
    {
        (World world, _) = Start();
        var snapshot = new byte[world.SnapshotSize];
        world.Reset(0, Difficulty.Hard);
        world.Save(snapshot);
        ulong checksum = world.Checksum();
        world.Reset(0, Difficulty.Easy);
        Assert.NotEqual(checksum, world.Checksum());
        Assert.True(world.TryRestore(snapshot));
        Assert.Equal(Difficulty.Hard, world.Difficulty);
        Assert.Equal(checksum, world.Checksum());
    }

    // ---- Tags, and Law 2 ----

    [Fact]
    public void AMaterialListedTwice_IsAMistake()
    {
        _level.Write("twice.damage_effect", """
            { "tag": "damage_effect", "version": 2, "modifiers": [ { "material": "armor", "scale": 2 }, { "material": "armor", "scale": 3 } ] }
            """);
        TagSlot slot = _level.FindTag("twice.damage_effect");
        Assert.Contains(TagValidator.Validate(slot), issue => issue.IsError && issue.Field == "modifiers[1].material");
        Assert.Equal(2, ((DamageEffectTag)slot.Tag).FindModifier(MaterialType.Armor));
        Assert.Equal(1, ((DamageEffectTag)slot.Tag).FindModifier(MaterialType.Flesh));
    }

    [Fact]
    public void Hurting_DoesNotAllocate()
    {
        DamageEffectTag bolt = Effect("bolt", """
            "flags": ["can_cause_headshots"], "modifiers": [ { "material": "energy_shield", "scale": 2 }, { "material": "armor", "scale": 0.5 } ]
            """);
        (World world, DatumHandle target) = Start(Parts);
        SteadyState.AssertNoAllocation(() =>
        {
            for (int i = 0; i < 20; i++)
            {
                Hit(world, target, 0.01f, bolt, height: 1 + i % 2 * 0.7f);
                world.Update();
            }
        });
    }

    private static void Run(World world, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update();
        }
    }
}

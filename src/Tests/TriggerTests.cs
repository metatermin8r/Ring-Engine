using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// Triggers that must be charged, and a weapon's second trigger, as in Halo: Combat
/// Evolved. A trigger with a charging time fires when it is let go, and does what its
/// overcharged action says if it is held too long. A first trigger with a second behind
/// it fires its own shot if it is let go early and the second's once it is charged, as
/// Halo's plasma pistol does. A second trigger can also go by the first's button, if it
/// is slaved to it, or by the grenade button, if the weapon takes that over. Actors use
/// both as their special fire.
/// </summary>
public sealed class TriggerTests : IDisposable
{
    private readonly TestLevel _level = new();

    public TriggerTests()
    {
        _level.Write("small.damage_effect", """{ "tag": "damage_effect", "version": 2, "damage_upper_bound": [1, 1] }""");
        _level.Write("blast.damage_effect", """{ "tag": "damage_effect", "version": 2, "damage_upper_bound": [40, 40], "radius": 4 }""");
        _level.Write("bolt.projectile", """{ "tag": "projectile", "version": 1, "speed": 20, "lifetime": 3, "impact_damage": "small.damage_effect" }""");
        _level.Write("big.projectile", """{ "tag": "projectile", "version": 1, "speed": 20, "lifetime": 3, "impact_damage": "small.damage_effect" }""");
        _level.Write("frag.projectile", """{ "tag": "projectile", "version": 1, "speed": 10, "gravity": 1, "fuse": "timer", "lifetime": 3 }""");

        // Its one trigger must be held for half a second, and then stays charged.
        _level.Write("charger.weapon", """
            { "tag": "weapon", "version": 3, "projectile": "big.projectile", "error_angle": [0, 0], "magazine": 0, "charging_time": 0.5 }
            """);

        // A bolt for each pull, let go early. Held half a second it is charged, and fires its second trigger's shot when it is
        // let go, or by itself half a second later. That shot makes it as hot as it gets.
        _level.Write("pistol.weapon", """
            {
              "tag": "weapon", "version": 3, "projectile": "bolt.projectile", "error_angle": [0, 0], "magazine": 0, "shots_per_second": 10,
              "is_automatic": false, "charging_time": 0.5, "charged_time": 0.5, "overcharged_action": "discharge",
              "secondary_trigger": [ { "projectile": "big.projectile", "shots_per_second": 2, "heat_generated_per_round": 1 } ],
              "heat_loss_per_second": 1, "overheated_heat_loss_per_second": 1, "heat_recovery_threshold": 0.5
            }
            """);

        // Both its triggers go by the one button.
        _level.Write("twin.weapon", """
            {
              "tag": "weapon", "version": 3, "projectile": "bolt.projectile", "error_angle": [0, 0], "magazine": 0, "shots_per_second": 10,
              "is_automatic": false, "secondary_trigger_mode": "slaved_to_primary",
              "secondary_trigger": [ { "projectile": "big.projectile", "shots_per_second": 1 } ]
            }
            """);

        // Held a quarter of a second past charged, it blows up.
        _level.Write("bomb.weapon", """
            {
              "tag": "weapon", "version": 3, "projectile": "big.projectile", "magazine": 0, "charging_time": 0.25, "charged_time": 0.25,
              "overcharged_action": "explode", "detonation_damage_effect": "blast.damage_effect"
            }
            """);

        // The grenade button fires its second trigger, which takes six rounds a shot.
        _level.Write("launcher.weapon", """
            {
              "tag": "weapon", "version": 3, "projectile": "bolt.projectile", "error_angle": [0, 0], "magazine": 20, "spare_ammo": 0, "shots_per_second": 10,
              "secondary_trigger_overrides_grenades": true,
              "secondary_trigger": [ { "projectile": "big.projectile", "shots_per_second": 1, "rounds_per_shot": 6 } ]
            }
            """);

        // The same, but nothing says the grenade button is for it, and holding it stops the first trigger.
        _level.Write("other.weapon", """
            {
              "tag": "weapon", "version": 3, "projectile": "bolt.projectile", "error_angle": [0, 0], "magazine": 0, "shots_per_second": 10,
              "secondary_trigger_mode": "inhibits_primary",
              "secondary_trigger": [ { "projectile": "big.projectile", "shots_per_second": 5, "is_automatic": true } ]
            }
            """);
        foreach (string kind in (string[])["charger", "pistol", "twin", "bomb", "launcher", "other"])
        {
            _level.Write($"{kind}.biped", $$"""
                { "tag": "biped", "version": 1, "weapon": "{{kind}}.weapon", "health": 1000, "shield": 0, "grenade": "frag.projectile", "grenade_count": 2 }
                """);
        }

        _level.Write("guard.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "health": 100000, "shield": 0, "weapon": "pistol.weapon" }""");
        _level.Write("guard.actor", """
            { "tag": "actor", "version": 1, "non_combat_perception_time": 0.1, "surprise_distance": 0, "idle_facing_range": 0, "central_vision_angle": 180, "max_vision_angle": 180 }
            """);
        foreach ((string name, string more) in ((string, string)[])
            [
                ("plain", ""),
                ("overcharger", """, "special_fire_mode": "overcharge", "special_fire_situation": "enemy_visible", "special_fire_chance": 1, "special_fire_delay": 2"""),
                ("hidden", """, "special_fire_mode": "overcharge", "special_fire_situation": "enemy_out_of_sight", "special_fire_chance": 1"""),
                ("second", """, "weapon": "other.weapon", "special_fire_mode": "secondary_trigger", "special_fire_situation": "enemy_visible", "special_fire_chance": 1"""),
            ])
        {
            _level.Write($"{name}.actor_variant", $$"""
                {
                  "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "guard.biped", "grenade_stimulus": "never",
                  "rate_of_fire": 4, "burst_duration": [1, 1], "burst_separation": [0.5, 0.5], "first_burst_delay_time": [0, 0],
                  "maximum_firing_distance": 100{{more}}
                }
                """);
        }

        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    private World Start(string player, Difficulty difficulty = Difficulty.Normal)
    {
        _level.SetPlayer(player, Vector3.Zero);
        World world = _level.Start(difficulty: difficulty);
        Run(world, 5);
        return world;
    }

    /// <summary>Starts a level whose player carries a weapon written here, with these fields besides a bolt to fire and no error.</summary>
    private World StartWith(string fields)
    {
        _level.Write("own.weapon", $$"""{ "tag": "weapon", "version": 3, "projectile": "bolt.projectile", "error_angle": [0, 0], {{fields}} }""");
        _level.Write("own.biped", """{ "tag": "biped", "version": 1, "weapon": "own.weapon", "health": 1000, "shield": 0 }""");
        return Start("own.biped");
    }

    private static void Run(World world, int ticks, PlayerButtons buttons = PlayerButtons.None)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(PlayerInput.From(Vector2.Zero, 0, 0, buttons));
        }
    }

    /// <summary>How many shots of a kind are in flight.</summary>
    private static int Count(World world, string projectile)
    {
        int count = 0;
        foreach (DatumHandle handle in world.Objects)
        {
            ObjectData data = world.Objects.Get(handle);
            count += data.Type == ObjectType.Projectile && world.Level.Definitions[data.Definition].Path == projectile ? 1 : 0;
        }

        return count;
    }

    private static float? FindCharge(World world, int trigger)
    {
        (WeaponData weapon, WeaponTag tag, _) = world.Bipeds.GetWeaponInUse(world.State.Player.Biped)!.Value;
        return world.Bipeds.FindCharge(weapon, tag, trigger);
    }

    // ---- Charging ----

    [Fact]
    public void ATriggerThatCharges_FiresWhenItIsLetGo_IfItWasHeldLongEnough()
    {
        // Half a second is 30 ticks. Let go after 20, nothing comes out.
        World world = Start("charger.biped");
        Run(world, 20, PlayerButtons.Fire);
        Assert.Equal(0, Count(world, "big.projectile"));
        Assert.InRange(FindCharge(world, 0)!.Value, 0.6f, 0.7f);
        Run(world, 2);
        Assert.Equal(0, Count(world, "big.projectile"));
        Assert.Null(FindCharge(world, 0));

        // Held again, it starts from nothing: twenty ticks and twenty more are not forty.
        Run(world, 20, PlayerButtons.Fire);
        Run(world, 2);
        Assert.Equal(0, Count(world, "big.projectile"));

        // Held for long enough, it waits, charged, for as long as it is held, and fires once when it is let go.
        Run(world, 90, PlayerButtons.Fire);
        Assert.Equal(0, Count(world, "big.projectile"));
        Assert.Equal(1, FindCharge(world, 0));
        Run(world, 1);
        Assert.Equal(1, Count(world, "big.projectile"));
        Run(world, 5);
        Assert.Equal(1, Count(world, "big.projectile"));
    }

    [Fact]
    public void AFirstTriggerWithASecondBehindIt_FiresItsOwnShotLetGoEarly_AndTheSecondsOnceCharged()
    {
        // A tap is one bolt, as the trigger is let go, and nothing else.
        World world = Start("pistol.biped");
        Run(world, 1, PlayerButtons.Fire);
        Assert.Equal(0, Count(world, "bolt.projectile"));
        Run(world, 1);
        Assert.Equal(1, Count(world, "bolt.projectile"));
        Run(world, 10);
        Assert.Equal(1, Count(world, "bolt.projectile"));
        Assert.Equal(0, Count(world, "big.projectile"));

        // Held past half a second: nothing while it is held, and the second trigger's shot when it is let go. No bolt with it.
        Run(world, 35, PlayerButtons.Fire);
        Assert.Equal(1, Count(world, "bolt.projectile"));
        Assert.Equal(0, Count(world, "big.projectile"));
        Assert.Equal(1, FindCharge(world, 0));
        Run(world, 1);
        Assert.Equal(1, Count(world, "big.projectile"));
        Assert.Equal(1, Count(world, "bolt.projectile"));

        // The charged shot made the weapon as hot as it gets, so it will not fire or charge until it has cooled.
        Assert.True(world.Bipeds.FindHeat(world.Bipeds.GetWeaponInUse(world.State.Player.Biped)!.Value.Data, (WeaponTag)_level.FindTag("pistol.weapon").Tag).IsOverheated);
        Run(world, 10, PlayerButtons.Fire);
        Assert.Null(FindCharge(world, 0));
        Run(world, 2);
        Assert.Equal(1, Count(world, "bolt.projectile"));
    }

    [Fact]
    public void ASecondTriggerSlavedToTheFirst_IsPulledByTheSameButton()
    {
        World world = Start("twin.biped");
        Run(world, 1, PlayerButtons.Fire);
        Assert.Equal(1, Count(world, "bolt.projectile"));
        Assert.Equal(1, Count(world, "big.projectile"));
    }

    [Fact]
    public void HeldTooLong_ATriggerThatDischarges_FiresByItself_AndMustBeLetGoBeforeItChargesAgain()
    {
        // Charged in 30 ticks, and it can be held charged for 30 more.
        World world = Start("pistol.biped");
        Run(world, 59, PlayerButtons.Fire);
        Assert.Equal(0, Count(world, "big.projectile"));
        Run(world, 1, PlayerButtons.Fire);
        Assert.Equal(1, Count(world, "big.projectile"));

        // Still held, long after the weapon has cooled and that shot has gone: nothing more, and nothing when it is let go at last.
        Run(world, 200, PlayerButtons.Fire);
        Assert.Equal(0, Count(world, "big.projectile"));
        Assert.Null(FindCharge(world, 0));
        Run(world, 3);
        Assert.Equal(0, Count(world, "big.projectile"));
        Assert.Equal(0, Count(world, "bolt.projectile"));

        // Let go and pulled again, it charges as before.
        Run(world, 35, PlayerButtons.Fire);
        Run(world, 1);
        Assert.Equal(1, Count(world, "big.projectile"));
    }

    [Fact]
    public void HeldTooLong_ATriggerThatExplodes_BlowsTheWeaponUpInItsHoldersHands()
    {
        World world = Start("bomb.biped");
        DatumHandle player = world.State.Player.Biped;
        Run(world, 29, PlayerButtons.Fire);
        Assert.False(world.Bipeds.Get(player).Weapon.IsNone);
        Assert.Equal(1000, world.Bipeds.Get(player).Health);
        Run(world, 1, PlayerButtons.Fire);
        Assert.True(world.Bipeds.Get(player).Weapon.IsNone);
        Assert.True(world.Bipeds.Get(player).Health < 1000);
        Assert.Equal(0, Count(world, "big.projectile"));

        // Let go in time, it only fires.
        world = Start("bomb.biped");
        Run(world, 20, PlayerButtons.Fire);
        Run(world, 1);
        Assert.Equal(1, Count(world, "big.projectile"));
        Assert.False(world.Bipeds.Get(world.State.Player.Biped).Weapon.IsNone);
    }

    // ---- The second trigger ----

    [Fact]
    public void TheGrenadeButton_FiresTheSecondTrigger_OfAWeaponThatTakesItOver()
    {
        World world = Start("launcher.biped");
        DatumHandle player = world.State.Player.Biped;
        Run(world, 1, PlayerButtons.Grenade);
        Assert.Equal(1, Count(world, "big.projectile"));
        Assert.Equal(0, Count(world, "frag.projectile"));
        Assert.Equal(2, world.Bipeds.Get(player).Grenades);

        // Each shot takes six of the twenty rounds. With two left it will not fire, and the first trigger still does.
        Assert.Equal(14, world.Bipeds.GetWeaponInUse(player)!.Value.Data.Rounds);
        for (int i = 0; i < 2; i++)
        {
            Run(world, 65);
            Run(world, 1, PlayerButtons.Grenade);
        }

        Assert.Equal(2, world.Bipeds.GetWeaponInUse(player)!.Value.Data.Rounds);
        Run(world, 200);
        Run(world, 1, PlayerButtons.Grenade);
        Assert.Equal(0, Count(world, "big.projectile"));
        Run(world, 1, PlayerButtons.Fire);
        Assert.Equal(1, Count(world, "bolt.projectile"));
    }

    [Fact]
    public void WithAnyOtherWeapon_TheGrenadeButtonThrowsAGrenade()
    {
        // This one has a second trigger, but nothing says the grenade button is for it.
        World world = Start("other.biped");
        Run(world, 1, PlayerButtons.Grenade);
        Assert.Equal(0, Count(world, "big.projectile"));
        Assert.Equal(1, Count(world, "frag.projectile"));
        Assert.Equal(1, world.Bipeds.Get(world.State.Player.Biped).Grenades);
    }

    [Fact]
    public void ASecondTriggerThatInhibitsTheFirst_FiresAlone_WhileBothAreHeld()
    {
        World world = Start("other.biped");
        Run(world, 20, PlayerButtons.Fire | PlayerButtons.SecondaryTrigger);
        Assert.Equal(0, Count(world, "bolt.projectile"));
        Assert.InRange(Count(world, "big.projectile"), 2, 3);

        // The first alone fires as it always does.
        Run(world, 200);
        Run(world, 20, PlayerButtons.Fire);
        Assert.Equal(0, Count(world, "big.projectile"));
        Assert.InRange(Count(world, "bolt.projectile"), 3, 4);
    }

    // ---- Actors ----

    /// <summary>Stands an actor of a rank 12 m from the player, facing them, and counts the most of each kind of shot seen in flight over some seconds.</summary>
    private (int Bolts, int Bigs) Watch(string rank, int ticks = 600, Difficulty difficulty = Difficulty.Normal)
    {
        _level.Place("actors", $"{rank}.actor_variant", new Vector3(0, 0.97f, 12), "guard");
        World world = Start("charger.biped", difficulty);
        (int bolts, int bigs) = (0, 0);
        for (int i = 0; i < ticks; i++)
        {
            Run(world, 1);
            (bolts, bigs) = (Math.Max(bolts, Count(world, "bolt.projectile")), Math.Max(bigs, Count(world, "big.projectile")));
        }

        return (bolts, bigs);
    }

    [Fact]
    public void AnActorWithNoSpecialFire_TapsTheTrigger_AndNeverFiresCharged()
    {
        (int bolts, int bigs) = Watch("plain");
        Assert.True(bolts > 0);
        Assert.Equal(0, bigs);
    }

    [Fact]
    public void AnActorThatOvercharges_HoldsTheTriggerForABurst_AndFiresChargedWhenTheBurstEnds()
    {
        // Its bursts last a second and the weapon charges in half of one.
        (int bolts, int bigs) = Watch("overcharger");
        Assert.True(bolts > 0);
        Assert.True(bigs > 0);
    }

    [Fact]
    public void AnActorThatOverchargesOnlyAtAnEnemyOutOfSight_DoesNotWhileItCanSeeThem()
    {
        (int bolts, int bigs) = Watch("hidden");
        Assert.True(bolts > 0);
        Assert.Equal(0, bigs);
    }

    [Fact]
    public void AnActorWhoseSpecialFireIsTheSecondTrigger_FiresIt()
    {
        (_, int bigs) = Watch("second");
        Assert.True(bigs > 0);
    }

    [Fact]
    public void HowHardTheGameIs_ScalesHowOftenAnEnemyOvercharges()
    {
        // On impossible these globals say never, and on easy as often as its rank says.
        _level.Write("game.globals", """{ "tag": "globals", "version": 1, "impossible_overcharge_chance": 0, "easy_special_fire_delay": 1 }""");
        _level.Set("globals", _level.Field("globals").MakeReference(_level.FindTag("game.globals")));
        (int bolts, int bigs) = Watch("overcharger", difficulty: Difficulty.Impossible);
        Assert.True(bolts > 0);
        Assert.Equal(0, bigs);

        using var other = new TriggerTests();
        other._level.Write("game.globals", """{ "tag": "globals", "version": 1, "impossible_overcharge_chance": 0 }""");
        other._level.Set("globals", other._level.Field("globals").MakeReference(other._level.FindTag("game.globals")));
        Assert.True(other.Watch("overcharger", difficulty: Difficulty.Easy).Bigs > 0);
    }

    // ---- Trigger flags, spewing and heat ----

    [Theory]
    [InlineData(false, 20)]
    [InlineData(true, 0)]
    public void ATriggerThatCanFireWithPartialAmmo_FiresWithFewerRoundsThanAShotTakes(bool canFire, int left)
    {
        // Twenty rounds, and each shot takes twelve. The second shot has eight to take.
        World world = StartWith($$"""
            "magazine": 20, "spare_ammo": 0, "is_automatic": false, "shots_per_second": 10, "secondary_trigger_overrides_grenades": true,
            "secondary_trigger": [ { "projectile": "big.projectile", "shots_per_second": 10, "rounds_per_shot": 12{{(canFire ? ", \"flags\": [\"can_fire_with_partial_ammo\"]" : "")}} } ]
            """);
        Run(world, 1, PlayerButtons.Grenade);
        Run(world, 10);
        Assert.Equal(8, world.Bipeds.GetWeaponInUse(world.State.Player.Biped)!.Value.Data.Rounds);
        Run(world, 1, PlayerButtons.Grenade);
        Assert.Equal(canFire ? 2 : 1, Count(world, "big.projectile"));
        Assert.Equal(canFire ? 0 : 8, world.Bipeds.GetWeaponInUse(world.State.Player.Biped)!.Value.Data.Rounds);
        Assert.Equal(left == 0 ? 0 : 8, world.Bipeds.GetWeaponInUse(world.State.Player.Biped)!.Value.Data.Rounds);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ProjectilesWithIdenticalError_FlyTogether_AndOthersScatter(bool isTogether)
    {
        // Six to a shot, each free to stray ten degrees.
        _level.Write("own.weapon", $$"""
            {
              "tag": "weapon", "version": 3, "projectile": "bolt.projectile", "error_angle": [10, 10], "minimum_error": 10, "magazine": 0,
              "projectiles_per_shot": 6{{(isTogether ? ", \"trigger_flags\": [\"projectiles_have_identical_error\"]" : "")}}
            }
            """);
        _level.Write("own.biped", """{ "tag": "biped", "version": 1, "weapon": "own.weapon", "health": 1000, "shield": 0 }""");
        World world = Start("own.biped");
        Run(world, 1, PlayerButtons.Fire);
        var ways = new HashSet<Vector3>();
        foreach (DatumHandle details in world.State.Projectiles)
        {
            ways.Add(world.State.Projectiles.Get(details).Velocity);
        }

        Assert.Equal(6, Count(world, "bolt.projectile"));
        Assert.Equal(isTogether ? 1 : 6, ways.Count);
    }

    [Theory]
    [InlineData(false, 4, 7)]
    [InlineData(true, 28, 32)]
    public void ATriggerThatDischarges_GoesOnFiringForItsSpewTime_AtItsRate_OrEveryTick(bool spews, int least, int most)
    {
        // Charged in a quarter of a second, it goes off by itself a quarter later, and then spews for half a second.
        // Its rate is ten a second, so that is five more shots, or thirty if it spews every tick.
        World world = StartWith($$"""
            "magazine": 0, "is_automatic": false, "shots_per_second": 10, "charging_time": 0.25, "charged_time": 0.25,
            "overcharged_action": "discharge", "spew_time": 0.5{{(spews ? ", \"trigger_flags\": [\"discharging_spews\"]" : "")}}
            """);
        Run(world, 29, PlayerButtons.Fire);
        Assert.Equal(0, Count(world, "bolt.projectile"));
        Run(world, 1, PlayerButtons.Fire);
        Assert.Equal(1, Count(world, "bolt.projectile"));

        // The trigger is let go, and it goes on by itself until its time is up.
        Run(world, 45);
        Assert.InRange(Count(world, "bolt.projectile") - 1, least, most);
        int fired = Count(world, "bolt.projectile");
        Run(world, 20);
        Assert.Equal(fired, Count(world, "bolt.projectile"));
    }

    [Fact]
    public void AChargedWeapon_DoesNotCool_WhileItIsHeldCharged()
    {
        // The first tap puts it at half its heat. It loses a tenth a second.
        const string Fields = """
            "magazine": 0, "is_automatic": false, "shots_per_second": 10, "charging_time": 0.25, "heat_generated_per_round": 0.5,
            "heat_loss_per_second": 0.1, "secondary_trigger": [ { "projectile": "big.projectile", "shots_per_second": 2 } ]
            """;
        World world = StartWith(Fields);
        float Heat() => world.Bipeds.FindHeat(world.Bipeds.GetWeaponInUse(world.State.Player.Biped)!.Value.Data, (WeaponTag)_level.FindTag("own.weapon").Tag).Heat;
        Run(world, 1, PlayerButtons.Fire);
        Run(world, 1);
        Assert.Equal(0.5f, Heat(), 2);

        // A second with nothing held: it has lost a tenth.
        Run(world, 60);
        float cooled = Heat();
        Assert.Equal(0.4f, cooled, 2);

        // Held for two seconds. It cools for the quarter of a second it takes to charge, and not at all after that.
        Run(world, 120, PlayerButtons.Fire);
        Assert.InRange(Heat(), cooled - 0.035f, cooled - 0.015f);
    }

    // ---- Saving ----

    [Fact]
    public void AGameSavedHalfWayThroughACharge_GoesOnChargingWhenItIsRestored()
    {
        World world = Start("charger.biped");
        Run(world, 20, PlayerButtons.Fire);
        byte[] saved = new byte[world.SnapshotSize];
        world.Save(saved);
        Run(world, 15, PlayerButtons.Fire);
        Run(world, 1);
        Assert.Equal(1, Count(world, "big.projectile"));
        ulong after = world.Checksum();

        Assert.True(world.TryRestore(saved));
        Assert.Equal(0, Count(world, "big.projectile"));
        Run(world, 15, PlayerButtons.Fire);
        Run(world, 1);
        Assert.Equal(1, Count(world, "big.projectile"));
        Assert.Equal(after, world.Checksum());
    }
}

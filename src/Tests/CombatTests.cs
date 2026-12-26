using System.Numerics;
using Engine.Core;
using Engine.Core.Actors;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Xunit.Abstractions;

namespace Tests;

/// <summary>Actors shooting, throwing grenades and running from them, and weapons that get less accurate.</summary>
public sealed class CombatTests : IDisposable
{
    private readonly TestLevel _level = new();
    private readonly ITestOutputHelper _report;

    public CombatTests(ITestOutputHelper report)
    {
        _report = report;
        _level.Write("slug.damage_effect", """{ "tag": "damage_effect", "version": 2, "damage_upper_bound": [10, 10] }""");
        _level.Write("slug.projectile", """{ "tag": "projectile", "version": 1, "speed": 120, "impact_damage": "slug.damage_effect" }""");
        _level.Write("blast.damage_effect", """{ "tag": "damage_effect", "version": 2, "damage_upper_bound": [100, 100], "radius": 5 }""");
        _level.Write("frag.projectile", """
            {
              "tag": "projectile", "version": 1, "radius": 0.1, "speed": 14, "gravity": 1, "fuse": "timer", "lifetime": 2.5,
              "detonation_damage": "blast.damage_effect", "danger_radius": 6
            }
            """);
        _level.Write("rifle.weapon", """
            { "tag": "weapon", "version": 2, "projectile": "slug.projectile", "error_angle": [0, 0], "magazine": 30, "spare_ammo": 30 }
            """);
        _level.Write("pistol.weapon", """
            { "tag": "weapon", "version": 2, "projectile": "slug.projectile", "error_angle": [0, 0], "is_automatic": false, "shots_per_second": 6 }
            """);
        _level.Write("player.biped", """
            { "tag": "biped", "version": 1, "health": 100000, "shield": 0, "weapon": "rifle.weapon", "grenade": "frag.projectile" }
            """);
        _level.Write("guard.biped", """
            {
              "tag": "biped", "version": 1, "default_team": "enemy", "health": 100000, "shield": 10,
              "weapon": "rifle.weapon", "grenade": "frag.projectile"
            }
            """);
        _level.Write("guard.actor", """
            {
              "tag": "actor", "version": 1, "non_combat_perception_time": 0.1, "surprise_distance": 0, "dive_from_grenade_chance": 1,
              "uncover_delay_time": [3, 3], "idle_facing_range": 0, "central_vision_angle": 180, "max_vision_angle": 180
            }
            """);
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    /// <summary>Places a guard at the middle, facing a player. Its shots go exactly where it aims.</summary>
    /// <param name="settings">Fields of its actor variant, after the usual ones.</param>
    private World Start(float distance, string settings = "", Action? add = null)
    {
        WriteVariant("guard", settings);
        _level.Place("actors", "guard.actor_variant", new Vector3(0, 0.97f, 0), "guard", new Vector3(180, 0, 0));
        _level.SetPlayer("player.biped", new Vector3(0, 0, distance));
        add?.Invoke();
        _level.GeneratePathfinding();
        return _level.Start();
    }

    private void WriteVariant(string name, string settings)
    {
        // Whatever the test sets replaces the usual value.
        string usual = string.Join(", ", new[]
        {
            "\"first_burst_delay_time\": [0.5, 0.5]", "\"burst_duration\": [0.5, 0.5]", "\"burst_separation\": [1, 1]",
            "\"burst_origin_radius\": 0", "\"burst_return_length\": [0, 0]", "\"target_tracking\": 1", "\"target_leading\": 1",
        }.Where(field => !settings.Contains(field[..field.IndexOf(':')], StringComparison.Ordinal)).Append(settings).Where(part => part.Length > 0));
        _level.Write(name + ".actor_variant",
            $$"""{ "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "guard.biped", {{usual}} }""");
    }

    private DatumHandle Guard => _level.FindHandle(_world!, "guard");

    private World? _world;

    private static PlayerInput Hold(Vector2 move = default, PlayerButtons buttons = PlayerButtons.None, float yaw = 0) =>
        PlayerInput.From(move, yaw * (MathF.PI / 180), 0, buttons);

    /// <summary>Runs a level, noting each tick on which a projectile of some kind was fired, and where it was heading.</summary>
    private List<(int Tick, Vector3 Velocity)> Watch(World world, int ticks, PlayerInput input = default, string what = "slug.projectile")
    {
        _world = world;
        var shots = new List<(int, Vector3)>();
        var seen = new HashSet<DatumHandle>();
        for (int i = 0; i < ticks; i++)
        {
            world.Update(input);
            foreach (DatumHandle details in world.State.Projectiles)
            {
                ProjectileData projectile = world.State.Projectiles.Get(details);
                if (world.Level.Definitions[world.Objects.Get(projectile.Object).Definition].Path == what && seen.Add(projectile.Object))
                {
                    shots.Add((world.Tick, projectile.Velocity));
                }
            }
        }

        return shots;
    }

    private static float Vitality(World world, DatumHandle biped) => world.Bipeds.Get(biped).Health + world.Bipeds.Get(biped).Shield;

    // ---- Bursts and aim ----

    [Fact]
    public void Guard_FiresInBursts_AndHits()
    {
        World world = Start(12);
        float before = Vitality(world, world.Player.Biped);
        List<int> ticks = [.. Watch(world, 600).Select(shot => shot.Tick)];
        List<int> gaps = [.. ticks.Zip(ticks.Skip(1), (a, b) => b - a)];

        // Ten shots a second for half a second, then a second without.
        Assert.InRange(ticks[0], 30, 60);
        Assert.Equal(6, gaps.Min());
        Assert.InRange(gaps.Count(gap => gap > 30), 4, 7);

        // One of the pauses is longer, because it reloads.
        Assert.All(gaps, gap => Assert.True(gap == 6 || gap is >= 60 and <= 110, $"A gap of {gap} ticks."));
        Assert.Equal(before - ticks.Count * 10, Vitality(world, world.Player.Biped), 30f);
    }

    [Fact]
    public void Bursts_StartBeside_AndComeBack()
    {
        World world = Start(20, """
            "burst_origin_radius": 2, "burst_origin_angle": 0, "burst_return_length": [2, 2], "burst_return_angle": 0, "burst_duration": [1, 1]
            """);
        _world = world;
        var misses = new List<float>();
        var sides = new HashSet<int>();
        foreach ((int tick, Vector3 velocity) in Watch(world, 1500))
        {
            // Where each shot passes the player, 20 meters away.
            float aside = velocity.X / velocity.Z * 20;
            misses.Add(MathF.Abs(aside));
            if (MathF.Abs(aside) > 1)
            {
                sides.Add(MathF.Sign(aside));
            }
        }

        Assert.Equal(2, sides.Count);
        Assert.InRange(misses.Max(), 1.5f, 2.1f);
        Assert.True(misses.Min() < 0.3f);

        // Within a burst, each shot is nearer than the last.
        int nearer = misses.Zip(misses.Skip(1), (a, b) => b < a).Count(isNearer => isNearer);
        Assert.True(nearer > misses.Count * 0.8f);
    }

    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(1, 0, false)]
    [InlineData(0, 0, false)]
    public void Leading_HitsSomeoneRunning(float tracking, float leading, bool hits)
    {
        _level.Write("slow.projectile", """{ "tag": "projectile", "version": 1, "speed": 30, "impact_damage": "slug.damage_effect" }""");
        _level.Write("slow.weapon", """{ "tag": "weapon", "version": 2, "projectile": "slow.projectile", "error_angle": [0, 0] }""");
        World world = Start(20, FormattableString.Invariant(
            $"\"weapon\": \"slow.weapon\", \"target_tracking\": {tracking}, \"target_leading\": {leading}, \"burst_duration\": [1, 1]"));
        float before = Vitality(world, world.Player.Biped);
        int shots = 0;
        for (int i = 0; i < 6; i++)
        {
            // Back and forth, but turning only now and then.
            shots += Watch(world, 150, Hold(new Vector2(i % 2 == 0 ? 1 : -1, 0)), "slow.projectile").Count;
        }

        float hit = (before - Vitality(world, world.Player.Biped)) / 10 / shots;
        _report.WriteLine($"{hit:P0} of {shots} shots hit");

        // Even perfect aim misses around each turn, because those shots are already on their way.
        Assert.True(hits ? hit > 0.3f : hit < 0.1f, $"{hit:P0}");
    }

    [Fact]
    public void RateOfFire_TapsTheTrigger_AndHalfAutomaticWeaponsWorkToo()
    {
        World slow = Start(12, "\"rate_of_fire\": 4, \"burst_duration\": [3, 3]");
        List<int> ticks = [.. Watch(slow, 200).Select(shot => shot.Tick)];
        Assert.All(ticks.Zip(ticks.Skip(1), (a, b) => b - a), gap => Assert.Equal(15, gap));

        WriteVariant("guard", "\"weapon\": \"pistol.weapon\", \"burst_duration\": [3, 3]");
        _level.ReloadTags();
        World pistol = _level.Start();
        ticks = [.. Watch(pistol, 200).Select(shot => shot.Tick)];
        Assert.True(ticks.Count > 10);
        Assert.All(ticks.Zip(ticks.Skip(1), (a, b) => b - a), gap => Assert.Equal(10, gap));
    }

    [Fact]
    public void NewTargets_ChangeHowItShoots_ForAWhile()
    {
        World world = Start(12, """
            "new_target_firing_pattern_time": 5, "new_target_burst_duration": 0.2, "new_target_burst_separation": 2,
            "burst_duration": [1, 1], "burst_separation": [0.5, 0.5]
            """);
        List<int> ticks = [.. Watch(world, 1200).Select(shot => shot.Tick)];
        int early = ticks.Count(tick => tick < 300);
        int late = ticks.Count(tick => tick >= 900);
        Assert.True(late > early * 2, $"{early} shots in the first 5 seconds, and {late} in the last.");
    }

    [Fact]
    public void ProjectileError_ReplacesTheWeapons()
    {
        World world = Start(12, "\"projectile_error\": 5, \"burst_duration\": [2, 2]");
        double[] angles = [.. Watch(world, 900).Select(shot => Math.Atan2(
            new Vector2(shot.Velocity.X, shot.Velocity.Y).Length(), shot.Velocity.Z) * 180 / Math.PI)];
        Assert.InRange(angles.Max(), 3, 9);
        Assert.True(angles.Average() > 1.5);
    }

    [Fact]
    public void Guard_HoldsItsFire_WhenItShould()
    {
        Assert.Empty(Watch(Start(12, "\"flags\": [\"cannot_use_ranged_weapons\"]"), 300));
        Assert.Equal(ActorAction.Fight, _world!.Actors.Get(Guard).Action);
        WriteVariant("guard", "\"maximum_firing_distance\": 8");
        _level.ReloadTags();
        Assert.Empty(Watch(_level.Start(), 300));
        WriteVariant("guard", "\"maximum_firing_distance\": 14");
        _level.ReloadTags();
        Assert.NotEmpty(Watch(_level.Start(), 300));
    }

    [Fact]
    public void Guard_DoesNotShootFriends_UnlessItDoesNotCare()
    {
        _level.Write("careless.actor", """
            { "tag": "actor", "version": 1, "non_combat_perception_time": 0.1, "flags": [] }
            """);
        World world = Start(16, add: () => _level.Place("bipeds", "guard.biped", new Vector3(0, 0.97f, 8), "friend"));
        Assert.Empty(Watch(world, 400));
        Assert.Equal(ActorAction.Fight, world.Actors.Get(Guard).Action);

        // Once the friend is out of the way, it starts.
        world.Evaluate("(object_set_position friend 6 1 8)");
        Assert.NotEmpty(Watch(world, 200));

        _level.Write("guard.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "careless.actor", "unit": "guard.biped", "burst_origin_radius": 0 }
            """);
        _level.ReloadTags();
        Assert.NotEmpty(Watch(_level.Start(), 300));
    }

    [Fact]
    public void Guard_ShootsWhereItLastSawThem_ButOnlyOnce()
    {
        World world = Start(12);
        Watch(world, 80);
        DatumHandle player = world.Player.Biped;
        world.Objects.SetTransform(player, new Vector3(0, 0.96f, -45), Quaternion.Identity);
        List<(int Tick, Vector3 Velocity)> shots = Watch(world, 170);
        Assert.Equal(ActorAction.Alert, world.Actors.Get(Guard).Action);
        Assert.InRange(shots.Count, 3, 12);
        Assert.All(shots, shot => Assert.True(Vector3.Dot(Vector3.Normalize(shot.Velocity), Vector3.UnitZ) > 0.99f));
    }

    [Fact]
    public void Guard_ReloadsAndNeverRunsOut()
    {
        World world = Start(12, "\"burst_separation\": [0.1, 0.1], \"burst_duration\": [2, 2]");
        int shots = Watch(world, 3600).Count;
        Assert.True(shots > 200, $"It only fired {shots} times. It carried 60 rounds.");
        Assert.Equal(30, world.Bipeds.GetWeapon(Guard)!.Value.Data.SpareRounds);
    }

    // ---- Rank ----

    [Fact]
    public void Variant_ChangesWeaponHealthAndDamage()
    {
        World world = Start(12, """
            "weapon": "pistol.weapon", "body_vitality": 35, "shield_vitality": 60, "weapon_damage_modifier": 2.5, "grenade_count": [3, 3]
            """);
        _world = world;
        BipedData guard = world.Bipeds.Get(Guard);
        Assert.Equal((35f, 60f, 3), (guard.Health, guard.Shield, guard.Grenades));
        Assert.Equal("pistol.weapon", world.Level.Definitions[world.Objects.Get(guard.Weapon).Definition].Path);

        // Its shield fills up to its own limit, and not its body's.
        world.Bipeds.Hurt(Guard, 50, Vector3.Zero, DatumHandle.None);
        float before = Vitality(world, world.Player.Biped);
        int shots = Watch(world, 900).Count;
        Assert.Equal(60, world.Bipeds.Get(Guard).Shield);
        Assert.Equal(before - shots * 25, Vitality(world, world.Player.Biped), 30f);
    }

    [Fact]
    public void APossessedGuard_ShootsLikeAPlayer()
    {
        World world = Start(12, "\"weapon_damage_modifier\": 5, \"projectile_error\": 20");
        _world = world;
        DatumHandle player = world.Player.Biped;
        world.Player.Possess(Guard);
        float before = Vitality(world, player);
        int shots = Watch(world, 120, Hold(buttons: PlayerButtons.Fire, yaw: 180)).Count;
        Assert.True(shots > 10);
        Assert.Equal(before - shots * 10, Vitality(world, player), 30f);
    }

    // ---- Grenades ----

    [Theory]
    [InlineData(GrenadeTrajectory.Toss)]
    [InlineData(GrenadeTrajectory.Lob)]
    public void Throws_LandWhereTheyAreMeantTo(GrenadeTrajectory trajectory)
    {
        foreach (Vector3 to in (ReadOnlySpan<Vector3>)[new(10, -1.7f, 0), new(-6, 2, 8), new(0, -5, -14)])
        {
            (Vector3 velocity, float time) = Combat.FindThrow(to, 15, 9.81f, trajectory)!.Value;
            Assert.Equal(15, velocity.Length(), 0.01f);
            Vector3 lands = velocity * time + new Vector3(0, -0.5f * 9.81f * time * time, 0);
            Assert.True(Vector3.Distance(lands, to) < 0.02f, $"{lands} and not {to}");
        }

        Assert.Null(Combat.FindThrow(new Vector3(40, 0, 0), 15, 9.81f, trajectory));
        Assert.True(Combat.FindThrow(new Vector3(10, 0, 0), 15, 9.81f, GrenadeTrajectory.Lob)!.Value.Time
            > Combat.FindThrow(new Vector3(10, 0, 0), 15, 9.81f, GrenadeTrajectory.Toss)!.Value.Time);
    }

    private const string Thrower = """
        "flags": ["cannot_use_ranged_weapons"], "grenade_stimulus": "visible_target", "grenade_chance": 1, "grenade_check_time": 1,
        "grenade_count": [2, 2], "grenade_ranges": [7, 20], "collateral_damage_radius": 6
        """;

    [Fact]
    public void Guard_ThrowsGrenades_UntilItRunsOut()
    {
        World world = Start(14, Thrower);
        float before = Vitality(world, world.Player.Biped);
        List<(int Tick, Vector3 Velocity)> thrown = Watch(world, 900, what: "frag.projectile");
        Assert.Equal(2, thrown.Count);
        Assert.True(thrown[1].Tick - thrown[0].Tick >= 60);
        Assert.Equal(0, world.Bipeds.Get(Guard).Grenades);
        Assert.True(before - Vitality(world, world.Player.Biped) > 60, "At least one should have gone off nearby.");
    }

    [Theory]
    [InlineData(5, "")]
    [InlineData(24, "")]
    [InlineData(14, ", \"minimum_enemy_count\": 2")]
    [InlineData(14, ", \"enemy_radius\": 10")]
    [InlineData(14, ", \"grenade_stimulus\": \"never\"")]
    public void Guard_DoesNotThrow_WhenItIsNotWorthIt(float distance, string change)
    {
        // A setting given twice is an error, so take the usual one out first.
        string settings = change.Contains("stimulus") ? Thrower.Replace("\"grenade_stimulus\": \"visible_target\", ", "") : Thrower;
        Assert.Empty(Watch(Start(distance, settings + change), 400, what: "frag.projectile"));
    }

    [Fact]
    public void Guard_DoesNotThrow_AtFriends()
    {
        World world = Start(14, Thrower, () => _level.Place("bipeds", "guard.biped", new Vector3(4, 0.97f, 14), "friend"));
        Assert.Empty(Watch(world, 400, what: "frag.projectile"));
        world.Evaluate("(object_destroy friend)");
        Assert.NotEmpty(Watch(world, 200, what: "frag.projectile"));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void Guard_RunsFromGrenades_IfItIsThatKind(float chance, bool runs)
    {
        _level.Write("guard.actor", FormattableString.Invariant(
            $$"""{ "tag": "actor", "version": 1, "non_combat_perception_time": 0.1, "surprise_distance": 0, "dive_from_grenade_chance": {{chance}} }"""));
        World world = Start(14, "\"shield_vitality\": 0.01");
        _world = world;

        // A few ticks for it to come to rest on the floor: nobody dives who is not on their feet.
        Watch(world, 8);
        world.Projectiles.Fire(_level.FindTag("frag.projectile"), world.Player.Biped, new Vector3(0.5f, 0.5f, 1.5f), Vector3.UnitY, 1);
        float before = Vitality(world, Guard);
        bool wasRunning = false;
        bool wasDiving = false;
        int shotsWhileRunning = 0;
        for (int i = 0; i < 170; i++)
        {
            int shots = Watch(world, 1).Count;
            bool isRunning = world.Actors.Get(Guard).Action == ActorAction.Avoid;
            wasRunning |= isRunning;

            // One that runs throws itself clear first: off the ground, and faster than it can run.
            BipedData body = world.Bipeds.Get(Guard);
            wasDiving |= isRunning && body.IsOnGround == 0 && new Vector2(body.Velocity.X, body.Velocity.Z).Length() > 6;
            shotsWhileRunning += isRunning ? shots : 0;
        }

        Assert.Equal(runs, wasRunning);
        Assert.Equal(runs, wasDiving);
        Assert.Equal(runs, shotsWhileRunning > 0);
        Assert.Equal(runs, before - Vitality(world, Guard) < 15);

        // Back to where it belongs, or at least back to the fight.
        Assert.NotEqual(ActorAction.Avoid, world.Actors.Get(Guard).Action);
    }

    // ---- What changed for everyone ----

    [Fact]
    public void Weapons_GetLessAccurate_ThenSettle()
    {
        _level.Write("bloom.weapon", """
            {
              "tag": "weapon", "version": 2, "projectile": "slug.projectile", "error_angle": [0, 6], "minimum_error": 0,
              "error_acceleration_time": 1, "error_deceleration_time": 0.5, "shots_per_second": 20, "magazine": 1000
            }
            """);
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "weapon": "bloom.weapon" }""");
        _level.SetPlayer("player.biped", Vector3.Zero);
        World world = _level.Start();
        double[] angles = [.. Watch(world, 300, Hold(buttons: PlayerButtons.Fire)).Select(shot => Math.Atan2(
            new Vector2(shot.Velocity.X, shot.Velocity.Y).Length(), -shot.Velocity.Z) * 180 / Math.PI)];
        Assert.True(angles[..3].Max() < 1.2, $"The first shots strayed {angles[..3].Max()}°.");
        Assert.InRange(angles[40..].Max(), 4, 6.01);
        Assert.Equal(1, Error());
        Watch(world, 15);
        Assert.InRange(Error(), 0.3f, 0.7f);
        Watch(world, 30);
        Assert.Equal(0, Error());

        float Error() => world.Bipeds.GetWeapon(world.Player.Biped)!.Value.Data.Error;
    }

    [Fact]
    public void OldWeaponsAndDamage_StillLoad()
    {
        _level.Write("old.weapon", """{ "tag": "weapon", "version": 1, "spread": 2.5 }""");
        _level.Write("old.damage_effect", """{ "tag": "damage_effect", "version": 1, "damage": 40, "radius": 3 }""");
        Assert.Equal(new TagBounds(2.5f, 2.5f), ((WeaponTag)_level.FindTag("old.weapon").Tag).ErrorAngle);
        var damage = (DamageEffectTag)_level.FindTag("old.damage_effect").Tag;

        // Explosions used to fade to nothing at the edge, and old ones still do.
        Assert.Equal((0, new TagBounds(40, 40)), (damage.DamageLowerBound, damage.DamageUpperBound));
        _level.Write("new.weapon", """{ "tag": "weapon", "version": 3, "error_angle": 2.5 }""");
        Assert.Equal(TagState.Invalid, _level.FindTag("new.weapon").State);
    }

    [Fact]
    public void Damage_IsPickedFromItsRange()
    {
        _level.Write("vary.damage_effect", """
            { "tag": "damage_effect", "version": 2, "damage_lower_bound": 5, "damage_upper_bound": [20, 30] }
            """);
        var damage = (DamageEffectTag)_level.FindTag("vary.damage_effect").Tag;
        World world = _level.Start();
        float[] direct = [.. Enumerable.Range(0, 200).Select(_ => Damage.Pick(world, damage, 1))];
        Assert.InRange(direct.Min(), 20, 21);
        Assert.InRange(direct.Max(), 29, 30);
        Assert.Equal(5, Damage.Pick(world, damage, 0));
        Assert.InRange(Damage.Pick(world, damage, 0.5f), 12.5f, 17.5f);
    }

    // ---- Keeping it repeatable (Laws 2 and 3) ----

    private World StartBattle(int seed)
    {
        _level.Write("ally.biped", """
            { "tag": "biped", "version": 1, "default_team": "ally", "weapon": "pistol.weapon", "grenade": "frag.projectile" }
            """);
        _level.Write("foe.biped", """
            { "tag": "biped", "version": 1, "default_team": "enemy", "weapon": "rifle.weapon", "grenade": "frag.projectile" }
            """);
        foreach (string side in (ReadOnlySpan<string>)["ally", "foe"])
        {
            _level.Write(side + ".actor_variant", $$"""
                {
                  "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "{{side}}.biped",
                  "projectile_error": 2, "weapon_damage_modifier": 0.3, "grenade_stimulus": "visible_target", "grenade_chance": 0.7,
                  "grenade_check_time": 1, "grenade_count": [3, 5], "moving_burst_duration": 0.5
                }
                """);
        }

        _level.Write("screen.scenery", """{ "tag": "scenery", "version": 1, "size": [6, 4, 0.5] }""");
        var random = new SimulationRandom((ulong)seed);
        for (int i = 0; i < 24; i++)
        {
            _level.Place("scenery", "screen.scenery", Pick(40) + new Vector3(0, 2, 0), "", new Vector3(random.NextUnit() * 180, 0, 0));
            _level.Place("crates", "box.crate", Pick(40) + new Vector3(0, 5, 0));
        }

        for (int i = 0; i < 40; i++)
        {
            float side = i % 2 == 0 ? -1 : 1;
            _level.Place("actors", side < 0 ? "ally.actor_variant" : "foe.actor_variant",
                Pick(16) + new Vector3(0, 5, side * 20), "", new Vector3(side < 0 ? 180 : 0, 0, 0));
        }

        _level.SetPlayer("player.biped", new Vector3(0, 0, -45));
        _level.GeneratePathfinding();
        return _level.Start();

        Vector3 Pick(float reach) => new(random.NextUnit() * reach * 2 - reach, 0, random.NextUnit() * reach * 2 - reach);
    }

    private static int CountActors(World world)
    {
        int count = 0;
        foreach (ActorData actor in world.State.Actors.Items)
        {
            count += actor.IsActive ? 1 : 0;
        }

        return count;
    }

    [Fact]
    public void ABattle_RestoresExactly_FromAnyMoment_AndPeopleDie()
    {
        const int Ticks = 1500;
        World whole = StartBattle(1);
        World other = _level.Start(whole.Level, 77);
        var checksums = new ulong[Ticks + 1];
        var saves = new List<(int Tick, byte[] Data)>();
        var seen = new HashSet<ActorAction>();
        int before = CountActors(whole);
        for (int tick = 0; tick < Ticks; tick++)
        {
            checksums[tick] = whole.Checksum();
            if (tick % 47 == 0)
            {
                saves.Add((tick, new byte[whole.SnapshotSize]));
                whole.Save(saves[^1].Data);
            }

            foreach (ActorData actor in whole.State.Actors.Items)
            {
                if (actor.IsActive)
                {
                    seen.Add(actor.Action);
                }
            }

            whole.Update();
        }

        _report.WriteLine($"{before - CountActors(whole)} of {before} died");
        // Fewer die than before actors dived for cover and away from grenades, which is the point of diving.
        Assert.True(CountActors(whole) <= before - 4);
        Assert.Contains(ActorAction.Avoid, seen);
        Assert.Contains(ActorAction.Fight, seen);
        foreach ((int start, byte[] save) in saves)
        {
            Assert.True(other.TryRestore(save));
            for (int tick = start; tick < Math.Min(start + 120, Ticks); tick++)
            {
                Assert.True(checksums[tick] == other.Checksum(), $"From {start}, tick {tick} is different.");
                other.Update();
            }
        }
    }

    [Fact]
    public void ABattle_DoesNotAllocate_AndIsQuick()
    {
        World world = StartBattle(2);
        var snapshot = new byte[world.SnapshotSize];
        for (int i = 0; i < 60; i++)
        {
            world.Update();
        }

        world.Save(snapshot);
        var watch = new System.Diagnostics.Stopwatch();
        int ticks = 0;
        SteadyState.AssertNoAllocation(() =>
        {
            // Start over each time, while both sides are still at full strength.
            world.TryRestore(snapshot);
            watch.Start();
            for (int i = 0; i < 400; i++, ticks++)
            {
                world.Update();
            }

            watch.Stop();
        });
        _report.WriteLine($"{watch.Elapsed.TotalMilliseconds / ticks:F3} ms a tick");
    }
}

/// <summary>
/// Diving where there is no ground to come down on. An actor dives only where it would
/// land on ground it could have walked to, unless it has Halo's flag to dive off ledges.
/// This level has no pathfinding at all, so nowhere counts as such ground.
/// </summary>
public sealed class DiveTests : IDisposable
{
    private readonly TestLevel _level = new();

    public void Dispose() => _level.Dispose();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyOneThatDivesOffLedges_DivesWhereThereIsNoGroundItCouldWalkTo(bool mayLeaveGround)
    {
        _level.Write("soldier.biped", """{ "tag": "biped", "version": 1 }""");
        _level.AddFloor();
        _level.Place("bipeds", "soldier.biped", new Vector3(0, 0.97f, 0), "soldier");
        _level.SetPlayer("soldier.biped", new Vector3(10, 0, 10));
        World world = _level.Start();
        for (int i = 0; i < 20; i++)
        {
            world.Update();
        }

        DatumHandle soldier = _level.FindHandle(world, "soldier");
        Assert.NotEqual(0, world.Bipeds.Get(soldier).IsOnGround);
        world.Actors.Fighting.Dive(world.Bipeds.Get(soldier), new Vector3(0, 0, -6), mayLeaveGround);
        bool left = false;
        for (int i = 0; i < 10; i++)
        {
            world.Update();
            left |= world.Bipeds.Get(soldier).IsOnGround == 0;
        }

        Assert.Equal(mayLeaveGround, left);
    }
}

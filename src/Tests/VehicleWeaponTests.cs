using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// A vehicle's own weapon and firing from seats: the weapon is made with the
/// vehicle, follows its gunner's aim at the seat's rates and within its limits,
/// and never runs out. A passenger fires their own weapon where the seat allows.
/// Actors do both. The level is a floor, a buggy with a gun on the back, and
/// something to shoot at.
/// </summary>
public sealed class VehicleWeaponTests : IDisposable
{
    private const float HalfHeight = 0.95f;
    private const string Player = "(list_get (players) 0)";

    private readonly TestLevel _level = new();

    public VehicleWeaponTests()
    {
        _level.Write("slug.damage_effect", """{ "tag": "damage_effect", "version": 1, "damage": 5 }""");
        _level.Write("slug.projectile", """{ "tag": "projectile", "version": 1, "speed": 120, "impact_damage": "slug.damage_effect" }""");
        _level.Write("slow.projectile", """{ "tag": "projectile", "version": 1, "speed": 6, "lifetime": 5, "impact_damage": "slug.damage_effect" }""");
        _level.Write("rifle.weapon", """
            { "tag": "weapon", "version": 1, "projectile": "slug.projectile", "error_angle": [0, 0], "magazine": 30, "spare_ammo": 60 }
            """);
        _level.Write("slow.weapon", """
            { "tag": "weapon", "version": 1, "projectile": "slow.projectile", "error_angle": [0, 0], "is_automatic": false }
            """);

        // Its own rank cannot shoot. The gun says to fire as a rank that can.
        _level.Write("mind.actor", """
            {
              "tag": "actor", "version": 1, "max_vision_distance": 60, "central_vision_angle": 360, "max_vision_angle": 360,
              "peripheral_vision_angle": 360, "hearing_distance": 60, "combat_perception_time": 0.1, "guard_perception_time": 0.1,
              "non_combat_perception_time": 0.1, "idle_facing_range": 0
            }
            """);
        _level.Write("gunner.actor_variant", """
            {
              "tag": "actor_variant", "version": 1, "actor_definition": "mind.actor", "unit": "soldier.biped",
              "maximum_firing_distance": 80, "burst_duration": [2, 2], "burst_separation": [0.2, 0.2], "first_burst_delay_time": [0.1, 0.1]
            }
            """);
        _level.Write("gun.weapon", """
            {
              "tag": "weapon", "version": 1, "projectile": "slug.projectile", "size": [0.15, 0.15, 1], "error_angle": [0, 0],
              "magazine": 0, "spare_ammo": 0, "shots_per_second": 10, "actor_firing_parameters": "gunner.actor_variant"
            }
            """);
        _level.Write("buggy.vehicle", """
            {
              "tag": "vehicle", "version": 1, "size": [2.2, 1.1, 4.2], "mass": 1400,
              "mass_points": [
                { "name": "front left", "flags": ["powered", "front_turning"], "position": [-1, -0.45, -1.45], "radius": 0.4 },
                { "name": "front right", "flags": ["powered", "front_turning"], "position": [1, -0.45, -1.45], "radius": 0.4 },
                { "name": "rear left", "flags": ["powered", "rear_turning"], "position": [-1, -0.45, 1.45], "radius": 0.4 },
                { "name": "rear right", "flags": ["powered", "rear_turning"], "position": [1, -0.45, 1.45], "radius": 0.4 }],
              "seats": [
                { "label": "driver", "type": "driver", "position": [-0.5, 0.45, 0.2] },
                { "label": "passenger", "type": "passenger", "position": [0.5, 0.45, 0.2], "flags": ["allows_weapons"] },
                { "label": "gunner", "type": "gunner", "position": [0, 1.2, 1.6], "yaw_rate": 180, "pitch_rate": 90, "pitch_range": [-10, 45] }],
              "weapons": [{ "weapon": "gun.weapon", "position": [0, 1.7, 1] }]
            }
            """);
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "health": 100000, "weapon": "rifle.weapon", "second_weapon": "slow.weapon" }""");
        _level.Write("target.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "health": 100000, "shield": 0 }""");
        _level.Write("soldier.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "health": 100, "shield": 0, "weapon": "rifle.weapon" }""");
        _level.Write("friend.biped", """{ "tag": "biped", "version": 1, "default_team": "ally", "health": 100000, "shield": 0, "weapon": "rifle.weapon" }""");
        _level.Write("soldier.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "mind.actor", "unit": "soldier.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.Write("friend.actor_variant", """
            {
              "tag": "actor_variant", "version": 1, "actor_definition": "mind.actor", "unit": "friend.biped", "maximum_firing_distance": 80,
              "burst_duration": [2, 2], "burst_separation": [0.2, 0.2], "first_burst_delay_time": [0.1, 0.1]
            }
            """);
        _level.AddFloor();
        _level.Place("vehicles", "buggy.vehicle", new Vector3(0, 1.2f, 0), "buggy");
    }

    public void Dispose() => _level.Dispose();

    private (World World, DatumHandle Buggy) Start(Vector3? player = null)
    {
        _level.SetPlayer("player.biped", player ?? new Vector3(-2.2f, 0, 0.2f));
        World world = _level.Start();
        Run(world, 60);
        return (world, _level.FindHandle(world, "buggy"));
    }

    private static void Run(World world, int ticks, PlayerInput input = default)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(input);
        }
    }

    private static PlayerInput Look(float yaw, float pitch, PlayerButtons buttons = PlayerButtons.None) =>
        PlayerInput.From(Vector2.Zero, yaw, pitch, buttons);

    private static void Tell(World world, string script) => Assert.Null(world.Evaluate(script).Error);

    private static bool IsTrue(World world, string script)
    {
        ScriptEvaluation result = world.Evaluate(script);
        Assert.Null(result.Error);
        return result.Value.AsBoolean;
    }

    private static WeaponData Mounted(World world, DatumHandle buggy)
    {
        (WeaponData Data, WeaponTag Tag, bool IsMounted)? inUse =
            world.Bipeds.GetWeaponInUse(world.Vehicles.FindRider(buggy, VehicleSeatType.Gunner));
        Assert.True(inUse is { IsMounted: true });
        return inUse!.Value.Data;
    }

    /// <summary>How far up or down to look from one place to hit another.</summary>
    private static float PitchTo(Vector3 from, Vector3 to) =>
        MathF.Atan2(to.Y - from.Y, new Vector2(to.X - from.X, to.Z - from.Z).Length());

    // ---- A seat that drives and fires, and a vehicle that enlists ----

    /// <summary>A one-seat vehicle with a gun, whose driver may or may not be flagged to work it.</summary>
    private void WriteScout(bool driverFires) =>
        _level.Write("scout.vehicle", $$"""
            {
              "tag": "vehicle", "version": 1, "size": [1.6, 1, 3], "mass": 600,
              "mass_points": [
                { "name": "front left", "flags": ["powered", "front_turning"], "position": [-0.7, -0.4, -1], "radius": 0.4 },
                { "name": "front right", "flags": ["powered", "front_turning"], "position": [0.7, -0.4, -1], "radius": 0.4 },
                { "name": "rear left", "flags": ["powered"], "position": [-0.7, -0.4, 1], "radius": 0.4 },
                { "name": "rear right", "flags": ["powered"], "position": [0.7, -0.4, 1], "radius": 0.4 }],
              "seats": [ { "label": "driver", "type": "driver", "position": [0, 0.5, 0.3], "flags": [{{(driverFires ? "\"gunner\"" : "")}}],
                           "pitch_range": [-10, 20], "yaw_minimum": -20, "yaw_maximum": 20 } ],
              "weapons": [{ "weapon": "gun.weapon", "position": [0, 0.6, -1.2] }]
            }
            """);

    [Fact]
    public void ADriversSeat_CanWorkTheVehiclesWeaponToo()
    {
        WriteScout(driverFires: true);
        Assert.Empty(((VehicleTag)_level.FindTag("scout.vehicle").Tag).FindWarnings());
        _level.Place("vehicles", "scout.vehicle", new Vector3(8, 1.2f, 0), "scout");
        (World world, DatumHandle _) = Start();
        DatumHandle scout = _level.FindHandle(world, "scout");
        Tell(world, $"(vehicle_load_magic scout \"driver\" {Player})");
        Run(world, 5);

        // The one rider is both, and the weapon in use is the vehicle's.
        DatumHandle player = world.State.Player.Biped;
        Assert.Equal((player, player), (world.Vehicles.FindRider(scout, VehicleSeatType.Driver), world.Vehicles.FindRider(scout, VehicleSeatType.Gunner)));
        Assert.Equal(0, Mounted(world, scout).LastShot);
        Run(world, 10, Look(0, 0, PlayerButtons.Fire));
        Assert.True(Mounted(world, scout).LastShot > 0, "The driver should have fired the vehicle's weapon.");
    }

    [Theory]
    [InlineData(8, -25, true)]
    [InlineData(40, 2, false)]
    public void AnActorAtTheWheel_FiresTheWeaponItsSeatWorks_OnlyWhileItBearsOnItsEnemy(float x, float z, bool fires)
    {
        // The scout faces along negative Z, and its gun cannot turn far from that. The player is either dead
        // ahead of it or off to one side.
        WriteScout(driverFires: true);
        _level.Place("vehicles", "scout.vehicle", new Vector3(8, 1.2f, 0), "scout");
        _level.AddSquad("foes", "one", "soldier.actor_variant", [(new Vector3(11, HalfHeight, 0), 0f)]);
        (World world, DatumHandle _) = Start(player: new Vector3(x, 0, z));
        DatumHandle scout = _level.FindHandle(world, "scout");
        Tell(world, "(vehicle_load_magic scout \"driver\" (ai_actors foes))");
        Run(world, 300);
        Assert.Equal(world.Evaluate("(list_get (ai_actors foes) 0)").Value.AsHandle, world.Vehicles.FindRider(scout, VehicleSeatType.Gunner));
        Assert.Equal(fires, Mounted(world, scout).LastShot > 0);
    }

    [Fact]
    public void AWeaponNobodyCanWork_IsAProblem()
    {
        WriteScout(driverFires: false);
        Assert.Contains(((VehicleTag)_level.FindTag("scout.vehicle").Tag).FindWarnings(), problem => problem.Field == "weapons");
    }

    [Fact]
    public void WhoeverGetsIntoAVehicleThatBelongsToAnEncounter_JoinsIt()
    {
        _level.AddSquad("foes", "one", "soldier.actor_variant", [(new Vector3(6, HalfHeight, 6), 0f), (new Vector3(8, HalfHeight, 6), 0f)]);
        _level.AddSquad("crew", "ride", "soldier.actor_variant", []);
        (World world, DatumHandle buggy) = Start();
        Assert.Equal((2, 0), (Count(world, "(ai_living_count foes)"), Count(world, "(ai_living_count crew)")));

        // One was in already when the vehicle was given to the encounter, and one gets in afterwards.
        Tell(world, "(vehicle_load_magic buggy \"gunner\" (list_get (ai_actors foes) 0))");
        Tell(world, "(ai_vehicle_encounter buggy crew/ride)");
        Assert.Equal((1, 1), (Count(world, "(ai_living_count foes)"), Count(world, "(ai_living_count crew)")));
        Tell(world, "(vehicle_load_magic buggy \"passenger\" (ai_actors foes))");
        Assert.Equal((0, 2), (Count(world, "(ai_living_count foes)"), Count(world, "(ai_living_count crew/ride)")));

        // The player is nobody's actor, and getting in changes nothing.
        Tell(world, $"(vehicle_load_magic buggy \"driver\" {Player})");
        Assert.Equal(2, Count(world, "(ai_living_count crew)"));
    }

    private static int Count(World world, string script)
    {
        ScriptEvaluation result = world.Evaluate(script);
        Assert.Null(result.Error);
        return result.Value.AsInteger;
    }

    // ---- The weapon itself ----

    [Fact]
    public void AVehiclesWeapon_IsMadeWithIt_AndGoesWithIt()
    {
        (World world, DatumHandle buggy) = Start();
        DatumHandle weapon = world.Vehicles.Get(buggy).Weapon;
        Assert.True(world.Objects.Exists(weapon));
        Assert.Equal(ObjectType.Weapon, world.Objects.Get(weapon).Type);

        // It sits where the tag mounts it, and is nobody's to pick up, though the player is standing beside it.
        Vector3 offset = world.Objects.Get(weapon).Position - world.Objects.Get(buggy).Position;
        Assert.True(Vector3.Distance(offset, new Vector3(0, 1.7f, 1)) < 0.05f, $"It is {offset} from the middle.");
        Assert.True(world.Hud.ActionWeapon.IsNone);

        // Moved by a script, it is there at once.
        world.Objects.SetTransform(buggy, new Vector3(20, 1, 20), Quaternion.CreateFromYawPitchRoll(MathF.PI / 2, 0, 0));
        Assert.True(Vector3.Distance(world.Objects.Get(weapon).Position, new Vector3(21, 2.7f, 20)) < 0.05f);

        // It goes when the vehicle does, and comes back with a new one.
        int count = world.Objects.Count;
        Tell(world, "(object_destroy buggy)");
        Assert.False(world.Objects.Exists(weapon));
        Assert.Equal(count - 2, world.Objects.Count);
        Tell(world, "(object_create buggy)");
        Assert.Equal(count, world.Objects.Count);
    }

    [Fact]
    public void AVehicleTag_IsWarnedAbout_IfItsWeaponAndItsGunnersSeatDoNotGoTogether()
    {
        _level.Write("unarmed.vehicle", """
            {
              "tag": "vehicle", "version": 1,
              "mass_points": [{ "name": "a", "flags": ["powered"] }],
              "seats": [{ "label": "driver", "type": "driver" }, { "label": "gunner", "type": "gunner" }]
            }
            """);
        _level.Write("unmanned.vehicle", """
            {
              "tag": "vehicle", "version": 1,
              "mass_points": [{ "name": "a", "flags": ["powered"] }],
              "seats": [{ "label": "driver", "type": "driver" }],
              "weapons": [{ "weapon": "gun.weapon" }]
            }
            """);
        Assert.Equal(["seats"], ((VehicleTag)_level.FindTag("unarmed.vehicle").Tag).FindWarnings().Select(warning => warning.Field));
        Assert.Equal(["weapons"], ((VehicleTag)_level.FindTag("unmanned.vehicle").Tag).FindWarnings().Select(warning => warning.Field));
        Assert.Empty(((VehicleTag)_level.FindTag("buggy.vehicle").Tag).FindWarnings());
    }

    // ---- The player in the seats ----

    [Fact]
    public void TheGunner_FiresTheVehiclesWeapon_WhichNeverRunsOut()
    {
        _level.Place("bipeds", "target.biped", new Vector3(0, HalfHeight, -25), "target");
        (World world, DatumHandle buggy) = Start();
        DatumHandle target = _level.FindHandle(world, "target");
        Tell(world, $"(unit_enter_vehicle {Player} buggy \"gunner\")");
        Assert.True(IsTrue(world, $"(= (vehicle_gunner buggy) {Player})"));
        Run(world, 5);

        // The view is from behind the weapon, and there is no ammunition to count.
        Assert.True(world.Bipeds.GetWeaponInUse(world.Player.Biped) is { IsMounted: true, Tag.Magazine: 0 });
        float health = world.Bipeds.Get(target).Health;
        Vector3 from = world.Objects.Get(world.Vehicles.Get(buggy).Weapon).Position;
        float pitch = PitchTo(from, world.Objects.Get(target).Position);
        Run(world, 600, Look(0, pitch, PlayerButtons.Fire));

        // Sixty seconds' worth of a magazine has gone through it and it is still firing.
        Assert.True(world.Bipeds.Get(target).Health < health - 200, $"The target has {world.Bipeds.Get(target).Health} left.");
        Assert.Equal((0, 0), (Mounted(world, buggy).Rounds, Mounted(world, buggy).ReloadDone));
        Assert.True(Mounted(world, buggy).NextShot >= world.Tick);

        // The gunner's own weapon was not touched.
        Assert.Equal(30, world.Bipeds.GetWeapon(world.Player.Biped)!.Value.Data.Rounds);
    }

    [Fact]
    public void TheWeapon_TurnsNoFasterThanItsSeatAllows_AndNoFurther()
    {
        (World world, DatumHandle buggy) = Start();
        Tell(world, $"(unit_enter_vehicle {Player} buggy \"gunner\")");
        Run(world, 30, Look(0, 0));
        Assert.Equal(0, world.Vehicles.Get(buggy).WeaponYaw, 3);
        Vector3 before = world.Objects.Get(world.Player.Biped).Position - world.Objects.Get(buggy).Position;
        Assert.True(before.Z > 1.2f, $"The gunner starts {before} from the middle.");

        // A quarter turn to the left takes half a second at 180 degrees a second.
        Run(world, 1, Look(MathF.PI / 2, 0));
        Assert.Equal(MathF.PI / 60, world.Vehicles.Get(buggy).WeaponYaw, 3);
        Run(world, 14, Look(MathF.PI / 2, 0));
        Assert.Equal(MathF.PI / 4, world.Vehicles.Get(buggy).WeaponYaw, 2);
        Run(world, 30, Look(MathF.PI / 2, 0));
        Assert.Equal(MathF.PI / 2, world.Vehicles.Get(buggy).WeaponYaw, 3);

        // The gunner has gone round with it, to stay behind it.
        Vector3 after = world.Objects.Get(world.Player.Biped).Position - world.Objects.Get(buggy).Position;
        Assert.True(after.X > 0.5f && MathF.Abs(after.Z - 1) < 0.1f, $"The gunner is now {after} from the middle.");

        // And its shots go the way it points: along negative X.
        Vector3 pointing = Vector3.Transform(-Vector3.UnitZ, world.Objects.Get(world.Vehicles.Get(buggy).Weapon).Rotation);
        Assert.True(pointing.X < -0.99f, $"It points along {pointing}.");

        // It stops at its limits however far the gunner looks.
        Run(world, 120, Look(MathF.PI / 2, 1.4f));
        Assert.Equal(45 * MathF.PI / 180, world.Vehicles.Get(buggy).WeaponPitch, 3);
        Run(world, 120, Look(MathF.PI / 2, -1.4f));
        Assert.Equal(-10 * MathF.PI / 180, world.Vehicles.Get(buggy).WeaponPitch, 3);

        // With nobody at it, it stays as it was left.
        Tell(world, $"(unit_exit_vehicle {Player})");
        Run(world, 60);
        Assert.Equal(MathF.PI / 2, world.Vehicles.Get(buggy).WeaponYaw, 3);
    }

    [Fact]
    public void APassenger_FiresTheirOwnWeapon_AndADriverDoesNot()
    {
        (World world, DatumHandle _) = Start();
        Tell(world, $"(unit_enter_vehicle {Player} buggy \"driver\")");
        Run(world, 30, Look(0, 0, PlayerButtons.Fire));
        Assert.Equal(30, world.Bipeds.GetWeapon(world.Player.Biped)!.Value.Data.Rounds);
        Assert.Null(world.Bipeds.GetWeaponInUse(world.Player.Biped));

        Tell(world, $"(unit_exit_vehicle {Player})");
        Tell(world, $"(unit_enter_vehicle {Player} buggy \"passenger\")");
        Run(world, 30, Look(0, 0, PlayerButtons.Fire));
        Assert.True(world.Bipeds.GetWeapon(world.Player.Biped)!.Value.Data.Rounds < 30);
        Assert.True(world.Bipeds.GetWeaponInUse(world.Player.Biped) is { IsMounted: false });

        // It reloads there too, but nobody throws or strikes from a seat.
        Run(world, 1, Look(0, 0, PlayerButtons.Reload));
        Assert.NotEqual(0, world.Bipeds.GetWeapon(world.Player.Biped)!.Value.Data.ReloadDone);
        int grenades = world.Bipeds.Get(world.Player.Biped).Grenades;
        Run(world, 30, Look(0, 0, PlayerButtons.Grenade | PlayerButtons.Melee));
        Assert.Equal(grenades, world.Bipeds.Get(world.Player.Biped).Grenades);
        Assert.Equal(0, world.Bipeds.Get(world.Player.Biped).MeleeEnd);
    }

    [Fact]
    public void AShotFromASeat_PassesThroughTheVehicleItCameFrom()
    {
        (World world, DatumHandle buggy) = Start();
        Tell(world, $"(unit_enter_vehicle {Player} buggy \"passenger\")");

        // The slow weapon, fired steeply down through the floor of the vehicle.
        Run(world, 2, Look(0, 0, PlayerButtons.SwapWeapon));
        Run(world, 2, Look(0, -1.2f));
        Run(world, 1, Look(0, -1.2f, PlayerButtons.Fire));
        Run(world, 12, Look(0, -1.2f));
        DatumHandle shot = DatumHandle.None;
        foreach (DatumHandle handle in world.Objects)
        {
            shot = world.Objects.Get(handle).Type == ObjectType.Projectile ? handle : shot;
        }

        // It is still going, and by now is inside the box that stops everyone else's shots.
        Assert.False(shot.IsNone);
        Vector3 inside = world.Objects.Get(shot).Position - world.Objects.Get(buggy).Position;
        Assert.True(MathF.Abs(inside.Y) < 0.55f && MathF.Abs(inside.X) < 1.1f && MathF.Abs(inside.Z) < 2.1f, $"It is {inside} from the middle.");
    }

    // ---- Actors in the seats ----

    [Fact]
    public void AnActorInTheGunnersSeat_FiresTheVehiclesWeapon_AsTheWeaponSaysTo()
    {
        _level.AddSquad("foes", "one", "soldier.actor_variant", [(new Vector3(6, HalfHeight, 6), 0f)]);
        (World world, DatumHandle buggy) = Start(player: new Vector3(3, 0, -22));

        // On foot, its rank cannot shoot.
        float health = world.Bipeds.Get(world.Player.Biped).Health;
        Run(world, 240);
        Assert.Equal(health, world.Bipeds.Get(world.Player.Biped).Health);

        // The gun says to fire as a rank that can.
        Tell(world, "(vehicle_load_magic buggy \"gunner\" (ai_actors foes))");
        Run(world, 300);
        Assert.True(world.Bipeds.Get(world.Player.Biped).Health < health, "The gunner never hit the player.");
        Assert.True(Mounted(world, buggy).NextShot > 0);

        // Its own weapon was not fired.
        DatumHandle gunner = world.Vehicles.FindRider(buggy, VehicleSeatType.Gunner);
        Assert.Equal(30, world.Bipeds.GetWeapon(gunner)!.Value.Data.Rounds);
    }

    [Fact]
    public void AnActor_FiresItsOwnWeaponFromASeatThatAllowsIt_AndNotFromTheDriversSeat()
    {
        _level.Place("bipeds", "target.biped", new Vector3(14, HalfHeight, -14), "target");
        _level.AddSquad("friends", "one", "friend.actor_variant", [(new Vector3(-6, HalfHeight, 6), 0f)]);
        (World world, DatumHandle buggy) = Start(player: new Vector3(-30, 0, 30));
        DatumHandle target = _level.FindHandle(world, "target");
        DatumHandle friend = world.Vehicles.FindRider(buggy, VehicleSeatType.Passenger);
        Assert.True(friend.IsNone);
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);

        Tell(world, "(vehicle_load_magic buggy \"passenger\" (ai_actors friends))");
        float health = world.Bipeds.Get(target).Health;
        Run(world, 300);
        Assert.True(world.Bipeds.Get(target).Health < health, "The passenger never hit the target.");

        // The same friend at the wheel sees the same target and does not fire a shot.
        Assert.True(world.TryRestore(snapshot));
        Tell(world, "(vehicle_load_magic buggy \"driver\" (ai_actors friends))");
        int rounds = world.Bipeds.GetWeapon(world.Vehicles.FindDriver(buggy))!.Value.Data.Rounds;
        Run(world, 300);
        Assert.Equal(health, world.Bipeds.Get(target).Health);
        Assert.Equal(rounds, world.Bipeds.GetWeapon(world.Vehicles.FindDriver(buggy))!.Value.Data.Rounds);
    }

    [Fact]
    public void AFriendRidingAlong_TakesTheGunnersSeatFirst()
    {
        _level.AddSquad("friends", "one", "friend.actor_variant", [(new Vector3(4, HalfHeight, 5), 0f)]);
        _level.GeneratePathfinding();
        (World world, DatumHandle buggy) = Start();
        Tell(world, "(ai_vehicle_enterable_distance buggy 20)");
        Tell(world, $"(unit_enter_vehicle {Player} buggy \"driver\")");
        for (int i = 0; i < 900 && world.Vehicles.FindRider(buggy, VehicleSeatType.Gunner).IsNone; i++)
        {
            world.Update(default(PlayerInput));
        }

        Assert.True(IsTrue(world, "(vehicle_test_seat_list buggy \"gunner\" (ai_actors friends))"));
        Assert.True(world.Vehicles.FindRider(buggy, VehicleSeatType.Passenger).IsNone);
    }

    [Fact]
    public void AGunnerRidingWithThePlayer_GoesFirstForWhoeverThePlayerLooksAt()
    {
        _level.Place("bipeds", "target.biped", new Vector3(-9, HalfHeight, -9), "near");
        _level.Place("bipeds", "target.biped", new Vector3(22, HalfHeight, -22), "far");
        _level.AddSquad("friends", "one", "friend.actor_variant", [(new Vector3(-6, HalfHeight, 6), 0f)]);
        (World world, DatumHandle buggy) = Start();
        DatumHandle near = _level.FindHandle(world, "near");
        DatumHandle far = _level.FindHandle(world, "far");
        Tell(world, "(vehicle_load_magic buggy \"gunner\" (ai_actors friends))");
        Tell(world, $"(unit_enter_vehicle {Player} buggy \"driver\")");

        // The player looks at the one that is further away, which is 45 degrees to the right.
        float toFar = -MathF.PI / 4;
        Run(world, 300, Look(toFar, 0));
        Assert.True(world.Bipeds.Get(far).Health < 100000, "The gunner never fired at the one the player was looking at.");
        float nearBefore = world.Bipeds.Get(near).Health;
        float farBefore = world.Bipeds.Get(far).Health;

        // And then at the nearer one, to the left.
        Run(world, 300, Look(MathF.PI / 4, 0));
        Assert.True(world.Bipeds.Get(near).Health < nearBefore, "The gunner never turned to the one the player looked at next.");

        // Looking at nobody, it is the nearest that is shot at.
        farBefore = world.Bipeds.Get(far).Health;
        Run(world, 60, Look(MathF.PI, 0));
        farBefore = world.Bipeds.Get(far).Health;
        Run(world, 240, Look(MathF.PI, 0));
        Assert.Equal(farBefore, world.Bipeds.Get(far).Health);
        Assert.True(Mounted(world, buggy).NextShot > 0);
    }

    // ---- The laws ----

    [Fact]
    public void AGunnerFiring_GoesTheSameWayFromASnapshot_AndCostsNoMemory()
    {
        _level.AddSquad("foes", "one", "soldier.actor_variant", [(new Vector3(6, HalfHeight, 6), 0f)]);
        (World world, DatumHandle buggy) = Start(player: new Vector3(3, 0, -22));
        Tell(world, "(vehicle_load_magic buggy \"gunner\" (ai_actors foes))");
        Run(world, 120);
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        Run(world, 600);
        ulong after = world.Checksum();
        Assert.True(Mounted(world, buggy).NextShot > 0);
        Assert.True(world.TryRestore(snapshot));
        Run(world, 600);
        Assert.Equal(after, world.Checksum());
        SteadyState.AssertNoAllocation(() => Run(world, 300));
    }
}

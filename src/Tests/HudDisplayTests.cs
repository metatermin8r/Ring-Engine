using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Rendering;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// The parts of the display that are drawn from the level and never kept: who the
/// motion tracker shows, which side a hit came from, and how a flash pulses. The
/// level is a floor, the player, a friend, an enemy and a ship.
/// </summary>
public sealed class HudDisplayTests : IDisposable
{
    private const float HalfHeight = 0.95f;

    private readonly TestLevel _level = new();

    public HudDisplayTests()
    {
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "health": 100, "shield": 0 }""");
        _level.Write("friend.biped", """{ "tag": "biped", "version": 1, "default_team": "ally", "health": 100, "shield": 0 }""");
        _level.Write("enemy.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "health": 100, "shield": 0 }""");
        _level.Write("down.damage_effect", """{ "tag": "damage_effect", "version": 1, "flags": ["indicator_points_down"] }""");
        _level.Write("ship.vehicle", DropshipTests.Ship);
        _level.AddFloor();
        _level.SetPlayer("player.biped", Vector3.Zero);
    }

    public void Dispose() => _level.Dispose();

    private static PlayerInput Walk(float forward = 0, float yaw = 0) => PlayerInput.From(new Vector2(0, forward), yaw, 0, PlayerButtons.None);

    private static void Run(World world, int ticks, PlayerInput input)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(input);
        }
    }

    private static Blip[] Look(World world, DatumHandle viewer)
    {
        var blips = new Blip[MotionTracker.MaxBlips];
        return blips[..MotionTracker.FindBlips(world, viewer, blips)];
    }

    // ---- The motion tracker ----

    [Fact]
    public void TheTracker_ShowsWhoIsMoving_AndNobodyStandingStill()
    {
        _level.Place("bipeds", "friend.biped", new Vector3(4, HalfHeight, 0), "friend");
        _level.Place("bipeds", "enemy.biped", new Vector3(-4, HalfHeight, 0), "enemy");
        World world = _level.Start();
        Run(world, 30, Walk());
        DatumHandle player = world.Player.Biped;
        DatumHandle friend = _level.FindHandle(world, "friend");
        DatumHandle enemy = _level.FindHandle(world, "enemy");

        // Everyone is standing still.
        Assert.Empty(Look(world, player));
        Assert.Empty(Look(world, friend));

        // The player runs: their friend's tracker and their enemy's both show them, and theirs shows nobody.
        Run(world, 20, Walk(forward: 1));
        Blip seen = Assert.Single(Look(world, friend));
        Assert.False(seen.IsEnemy);
        Assert.False(seen.IsVehicle);
        Assert.Equal(world.Objects.Get(player).Position, seen.Position);
        Assert.True(Assert.Single(Look(world, enemy)).IsEnemy);
        Assert.Empty(Look(world, player));

        // Slower than the globals ask for is still.
        Run(world, 60, Walk());
        Assert.Empty(Look(world, friend));
    }

    [Fact]
    public void TheTracker_ReachesOnlySoFar_AndHeightDoesNotCount()
    {
        _level.Place("bipeds", "friend.biped", new Vector3(0, HalfHeight, -30), "far");
        _level.Place("bipeds", "friend.biped", new Vector3(3, HalfHeight, 3), "near");
        World world = _level.Start();
        Run(world, 30, Walk());
        Run(world, 10, Walk(forward: 1));
        Assert.Empty(Look(world, _level.FindHandle(world, "far")));
        Assert.Single(Look(world, _level.FindHandle(world, "near")));

        // Falling from twenty meters up is moving, and is no further away than on the ground.
        world.Objects.SetTransform(world.Player.Biped, new Vector3(0, 20, 0), Quaternion.Identity);
        Run(world, 20, Walk());
        Assert.True(world.Objects.Get(world.Player.Biped).Position.Y > 15);
        Assert.Single(Look(world, _level.FindHandle(world, "near")));

        // A dead one shows nobody, and is shown to nobody.
        world.Bipeds.Hurt(world.Player.Biped, 1_000, Vector3.Zero, DatumHandle.None);
        Assert.Empty(Look(world, _level.FindHandle(world, "near")));
    }

    [Fact]
    public void AVehicle_ShowsForWhoeverRidesIt_AndNotToThem()
    {
        _level.Place("vehicles", "ship.vehicle", new Vector3(6, 2.25f, 0), "ship");
        _level.Place("bipeds", "enemy.biped", new Vector3(-4, HalfHeight, 0), "enemy");
        World world = _level.Start();
        Run(world, 60, Walk());
        DatumHandle ship = _level.FindHandle(world, "ship");
        DatumHandle enemy = _level.FindHandle(world, "enemy");
        Assert.True(world.Vehicles.Enter(world.Player.Biped, ship, 0));
        Assert.Empty(Look(world, enemy));

        // Flown, it is one large dot on the pilot's side. The pilot is not a dot of their own.
        Run(world, 30, PlayerInput.From(new Vector2(0, 1), 0, 0, PlayerButtons.Jump));
        Blip seen = Assert.Single(Look(world, enemy));
        Assert.True(seen.IsVehicle);
        Assert.True(seen.IsEnemy);
        Assert.Equal(world.Objects.Get(ship).Position, seen.Position);
        Assert.Empty(Look(world, world.Player.Biped));
    }

    [Fact]
    public void LookingAtTheTracker_ChangesNothing_AndCostsNoMemory()
    {
        _level.Place("bipeds", "friend.biped", new Vector3(4, HalfHeight, 0), "friend");
        World world = _level.Start();
        Run(world, 40, Walk(forward: 1));
        DatumHandle friend = _level.FindHandle(world, "friend");
        ulong before = world.Checksum();
        var blips = new Blip[MotionTracker.MaxBlips];
        SteadyState.AssertNoAllocation(() => MotionTracker.FindBlips(world, friend, blips));
        Assert.Equal(before, world.Checksum());

        // Room for fewer is filled and no more.
        Assert.Equal(0, MotionTracker.FindBlips(world, friend, []));
    }

    // ---- Where a hit came from ----

    private static int[] FindEdges(World world) =>
        [.. Enum.GetValues<HurtEdge>().Select(edge => world.Hud.FindHurtTick(edge))];

    [Fact]
    public void AHit_SetsTheEdgeItCameFrom_ByTheWayThePlayerFacesThen()
    {
        _level.Place("bipeds", "enemy.biped", new Vector3(5, HalfHeight, 0), "enemy");
        World world = _level.Start();
        Run(world, 30, Walk());
        DatumHandle player = world.Player.Biped;
        DatumHandle enemy = _level.FindHandle(world, "enemy");
        Assert.Equal([0, 0, 0, 0], FindEdges(world));

        // They face along -Z. A hit that pushes them that way came from behind.
        world.Bipeds.Hurt(player, 1, new Vector3(0, 0, -50), DatumHandle.None);
        Assert.Equal([0, world.Tick, 0, 0], FindEdges(world));

        // One that pushes nowhere is from wherever whoever did it stands: here, to the right.
        Run(world, 5, Walk());
        world.Bipeds.Hurt(player, 1, Vector3.Zero, enemy);
        Assert.Equal(world.Tick, world.Hud.FindHurtTick(HurtEdge.Right));
        Assert.Equal(world.Tick - 5, world.Hud.FindHurtTick(HurtEdge.Back));

        // Turned a quarter of the way round to the left, the same enemy is behind them.
        Run(world, 5, Walk(yaw: 90));
        world.Bipeds.Hurt(player, 1, Vector3.Zero, enemy);
        Assert.Equal(world.Tick, world.Hud.FindHurtTick(HurtEdge.Back));

        // And a hit from in front, and one from the left.
        Run(world, 5, Walk(yaw: 90));
        world.Bipeds.Hurt(player, 1, new Vector3(50, 0, 0), DatumHandle.None);
        Assert.Equal(world.Tick, world.Hud.FindHurtTick(HurtEdge.Front));
        world.Bipeds.Hurt(player, 1, new Vector3(0, 0, -50), DatumHandle.None);
        Assert.Equal(world.Tick, world.Hud.FindHurtTick(HurtEdge.Left));
    }

    [Fact]
    public void AHitFromNowhere_SetsNoEdge_AndOnlyThePlayersHitsCount()
    {
        _level.Place("bipeds", "enemy.biped", new Vector3(5, HalfHeight, 0), "enemy");
        World world = _level.Start();
        Run(world, 30, Walk());
        DatumHandle player = world.Player.Biped;
        DatumHandle enemy = _level.FindHandle(world, "enemy");

        // A fall pushes nowhere and nobody did it.
        world.Bipeds.Hurt(player, 1, Vector3.Zero, DatumHandle.None);
        Assert.Equal(world.Tick, world.Bipeds.Get(player).LastHurt);
        Assert.Equal([0, 0, 0, 0], FindEdges(world));

        // Nor does hurting oneself point anywhere, or what happens to someone else.
        world.Bipeds.Hurt(player, 1, Vector3.Zero, player);
        world.Bipeds.Hurt(enemy, 1, new Vector3(0, 0, -50), player);
        Assert.Equal([0, 0, 0, 0], FindEdges(world));

        // A damage effect can say its arrow always points down, wherever it came from.
        var down = (DamageEffectTag)_level.FindTag("down.damage_effect").Tag!;
        world.Bipeds.Hurt(player, new DamageHit { Effect = down, Amount = 1, Push = new Vector3(0, 0, 50), Attacker = enemy, Team = Team.Enemy });
        Assert.Equal([0, world.Tick, 0, 0], FindEdges(world));

        // The edges are part of the level, so going back to a snapshot takes the arrows back too.
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        Run(world, 5, Walk());
        world.Bipeds.Hurt(player, 1, new Vector3(50, 0, 0), DatumHandle.None);
        Assert.NotEqual(0, world.Hud.FindHurtTick(HurtEdge.Left));
        Assert.True(world.TryRestore(snapshot));
        Assert.Equal(0, world.Hud.FindHurtTick(HurtEdge.Left));
    }

    // ---- Damage responses ----

    /// <summary>Starts with a shielded player, and globals that name a default response and one for a friend's hit.</summary>
    private World StartWithResponses()
    {
        _level.Write("hit.damage_response", """
            {
              "tag": "damage_response", "version": 1, "responses": [
                { "response_type": "shielded", "screen_flash_maximum_intensity": 0.2, "screen_flash_duration": 0.25 },
                { "response_type": "unshielded", "screen_flash_maximum_intensity": 0.5, "screen_flash_duration": 0.5,
                  "camera_shake_duration": 0.5, "camera_shake_random_translation": 0.05, "camera_shake_random_rotation": 2 }
              ]
            }
            """);
        _level.Write("big.damage_response", """
            {
              "tag": "damage_response", "version": 1, "responses": [
                { "response_type": "all", "screen_flash_maximum_intensity": 1, "screen_flash_duration": 2, "screen_flash_priority": "high" }
              ]
            }
            """);
        _level.Write("friend.damage_response", """
            { "tag": "damage_response", "version": 1, "responses": [ { "screen_flash_maximum_intensity": 0.1, "screen_flash_duration": 0.2 } ] }
            """);
        _level.Write("quiet.damage_response", """{ "tag": "damage_response", "version": 1, "responses": [ { } ] }""");
        _level.Write("big.damage_effect", """{ "tag": "damage_effect", "version": 2, "damage_response": "big.damage_response" }""");
        _level.Write("quiet.damage_effect", """{ "tag": "damage_effect", "version": 2, "damage_response": "quiet.damage_response" }""");
        _level.Write("test.globals", """
            { "tag": "globals", "version": 1, "default_damage_response": "hit.damage_response", "friendly_fire_damage_response": "friend.damage_response" }
            """);
        _level.Write("shielded.biped", """{ "tag": "biped", "version": 1, "health": 100, "shield": 50, "weapon": "carrier.weapon" }""");

        // A damage effect is only part of the level if something in it leads there.
        _level.Write("big.projectile", """{ "tag": "projectile", "version": 1, "impact_damage": "big.damage_effect", "detonation_damage": "quiet.damage_effect" }""");
        _level.Write("carrier.weapon", """{ "tag": "weapon", "version": 3, "projectile": "big.projectile" }""");
        _level.Set("globals", _level.Field("globals").MakeReference(_level.FindTag("test.globals")));
        _level.SetPlayer("shielded.biped", Vector3.Zero);
        World world = _level.Start();
        Run(world, 30, Walk());
        return world;
    }

    private DamageHit Hit(string effect, Team team = Team.Enemy) =>
        new() { Effect = (DamageEffectTag)_level.FindTag(effect).Tag!, Amount = 1, Team = team };

    [Fact]
    public void AHit_ShowsTheResponseForAShieldOrABody_FromItsDamageEffectOrTheGlobals()
    {
        World world = StartWithResponses();
        DatumHandle player = world.Player.Biped;
        Assert.Equal(4, world.Level.DamageResponses.Length);
        Assert.Null(world.Hud.FindResponse());

        // With nothing named by the hit, the globals' default: its part for a shield while there is one.
        world.Bipeds.Hurt(player, 1, Vector3.Zero, DatumHandle.None);
        Assert.Equal((0.2f, world.Tick), (world.Hud.FindResponse()!.Value.Response.ScreenFlashMaximumIntensity, world.Hud.FindResponse()!.Value.Tick));

        // And its part for the body once the shield is gone.
        world.Bipeds.Hurt(player, 60, Vector3.Zero, DatumHandle.None);
        Run(world, 5, Walk());
        world.Bipeds.Hurt(player, 1, Vector3.Zero, DatumHandle.None);
        Assert.Equal((0.5f, world.Tick), (world.Hud.FindResponse()!.Value.Response.ScreenFlashMaximumIntensity, world.Hud.FindResponse()!.Value.Tick));

        // A friend's hit takes the globals' response for that, whatever the damage effect names.
        Run(world, 60, Walk());
        world.Bipeds.Hurt(player, Hit("big.damage_effect", Team.Ally));
        Assert.Equal(0.1f, world.Hud.FindResponse()!.Value.Response.ScreenFlashMaximumIntensity);

        // An enemy's takes the damage effect's own.
        Run(world, 60, Walk());
        world.Bipeds.Hurt(player, Hit("big.damage_effect"));
        Assert.Equal(1, world.Hud.FindResponse()!.Value.Response.ScreenFlashMaximumIntensity);
        int big = world.Tick;

        // One that matters less does not take over while the big one has longer to go than it lasts.
        Run(world, 30, Walk());
        world.Bipeds.Hurt(player, 1, Vector3.Zero, DatumHandle.None);
        Assert.Equal(big, world.Hud.FindResponse()!.Value.Tick);

        // Nor does one with nothing to show ever take over. Near the big one's end, the small one does.
        world.Bipeds.Hurt(player, Hit("quiet.damage_effect"));
        Assert.Equal(big, world.Hud.FindResponse()!.Value.Tick);
        Run(world, 70, Walk());
        world.Bipeds.Hurt(player, 1, Vector3.Zero, DatumHandle.None);
        Assert.Equal(world.Tick, world.Hud.FindResponse()!.Value.Tick);
    }

    [Fact]
    public void AHitThatShakes_ShakesOnlyTheView_AndOnlyForAWhile()
    {
        World world = StartWithResponses();
        var clock = new WorldClock(world);
        var view = new PlayerView(clock);
        Assert.True(view.Enter());
        Assert.Equal(Matrix4x4.Identity, view.FindShake());

        // On the shield there is no shake in this response. On the body there is.
        world.Bipeds.Hurt(world.Player.Biped, 60, Vector3.Zero, DatumHandle.None);
        Assert.Equal(Matrix4x4.Identity, view.FindShake());
        world.Bipeds.Hurt(world.Player.Biped, 1, Vector3.Zero, DatumHandle.None);
        Run(world, 6, Walk());
        ulong shaken = world.Checksum();
        Matrix4x4 shake = view.FindShake();
        Assert.NotEqual(Matrix4x4.Identity, shake);
        Assert.True(shake.Translation.Length() is > 0 and < 0.08f, $"It moved the view {shake.Translation.Length()} m.");
        Assert.Equal(shake, view.FindShake());
        Assert.Equal(shaken, world.Checksum());

        Run(world, 30, Walk());
        Assert.Equal(Matrix4x4.Identity, view.FindShake());
    }

    // ---- Flashing, and what scripts switch ----

    [Fact]
    public void AFlash_IsThreePulsesAndARest_OverAndOver()
    {
        Assert.Equal(0, PlayerView.FindFlash(0), 3);
        Assert.Equal(1, PlayerView.FindFlash(PlayerView.SecondsOfPulse / 2), 3);
        Assert.Equal(0, PlayerView.FindFlash(PlayerView.SecondsOfPulse), 3);
        Assert.Equal(1, PlayerView.FindFlash(PlayerView.SecondsOfPulse * 2.5f), 3);

        // After the third pulse it rests until the round is over.
        Assert.Equal(0, PlayerView.FindFlash(PlayerView.SecondsOfPulse * 3 + 0.01f));
        Assert.Equal(0, PlayerView.FindFlash(PlayerView.SecondsOfFlashRound - 0.01f));
        Assert.Equal(1, PlayerView.FindFlash(PlayerView.SecondsOfFlashRound + PlayerView.SecondsOfPulse / 2), 3);
    }

    [Fact]
    public void Scripts_HideTheTracker_AndSetPartsFlashing()
    {
        World world = _level.Start();
        Assert.True(world.Hud.IsMotionSensorShown);
        Assert.False(world.Hud.IsHealthBlinking || world.Hud.IsShieldBlinking || world.Hud.IsMotionSensorBlinking);

        Assert.Null(world.Evaluate("(hud_show_motion_sensor false)").Error);
        Assert.Null(world.Evaluate("(hud_blink_health true)").Error);
        Assert.Null(world.Evaluate("(hud_blink_shield true)").Error);
        Assert.Null(world.Evaluate("(hud_blink_motion_sensor true)").Error);
        Assert.False(world.Hud.IsMotionSensorShown);
        Assert.True(world.Hud.IsHealthBlinking && world.Hud.IsShieldBlinking && world.Hud.IsMotionSensorBlinking);

        Assert.Null(world.Evaluate("(hud_show_motion_sensor true)").Error);
        Assert.Null(world.Evaluate("(hud_blink_shield false)").Error);
        Assert.True(world.Hud.IsMotionSensorShown);
        Assert.False(world.Hud.IsShieldBlinking);
        Assert.True(world.Hud.IsHealthBlinking);
    }
}

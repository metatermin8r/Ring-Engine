using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// A weapon's zoom, as in Halo: Combat Evolved. Each press of the button goes to the
/// next step and from the last back to none. Zoom ends on a reload, a swap, a throw and
/// any damage, and a melee cannot start in it. Zoomed, things look nearer by the weapon's
/// magnification, the view turns that much slower, and aim assist reaches that much
/// further inside that much narrower an angle. Then the rest of what a trigger can do:
/// error only when not zoomed, a trigger that is a switch, shots from the barrel, a rate
/// of fire that spins up, and a second trigger that loads shots for the first.
/// </summary>
public sealed class ZoomTests : IDisposable
{
    private const float Degree = MathF.PI / 180;
    private readonly TestLevel _level = new();

    public ZoomTests()
    {
        _level.Write("small.damage_effect", """{ "tag": "damage_effect", "version": 2, "damage_upper_bound": [1, 1] }""");
        _level.Write("hit.damage_effect", """{ "tag": "damage_effect", "version": 2, "damage_lower_bound": 20, "damage_upper_bound": [40, 40], "push": 0 }""");
        _level.Write("bolt.projectile", """{ "tag": "projectile", "version": 1, "speed": 20, "lifetime": 3, "impact_damage": "small.damage_effect" }""");
        _level.Write("big.projectile", """{ "tag": "projectile", "version": 1, "speed": 20, "lifetime": 3, "impact_damage": "small.damage_effect" }""");
        _level.Write("frag.projectile", """{ "tag": "projectile", "version": 1, "speed": 10, "gravity": 1, "fuse": "timer", "lifetime": 3 }""");
        _level.Write("plain.weapon", """{ "tag": "weapon", "version": 3, "projectile": "bolt.projectile", "error_angle": [0, 0] }""");
        _level.Write("target.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "health": 1000, "shield": 0 }""");
        _level.Write("game.globals", """
            {
              "tag": "globals", "version": 1, "look_yaw_rate": 120, "look_pitch_rate": 60, "look_acceleration_scale": 1,
              "look_acceleration_time": 0, "look_peg_threshold": 0.95
            }
            """);
        _level.Set("globals", _level.Field("globals").MakeReference(_level.FindTag("game.globals")));
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    /// <summary>Starts a level whose player carries a weapon with these fields, besides a bolt to fire.</summary>
    private World StartWith(string fields, string biped = "")
    {
        _level.Write("own.weapon", $$"""{ "tag": "weapon", "version": 3, "projectile": "bolt.projectile", {{fields}} }""");
        _level.Write("own.biped", $$"""
            { "tag": "biped", "version": 1, "weapon": "own.weapon", "health": 1000, "shield": 0, "grenade": "frag.projectile", "grenade_count": 2{{biped}} }
            """);
        _level.SetPlayer("own.biped", Vector3.Zero);
        World world = _level.Start();
        Run(world, 5);
        return world;
    }

    /// <summary>A rifle with two steps of zoom, at twice and at eight times, and no error.</summary>
    private const string Scoped = """ "error_angle": [0, 0], "zoom_levels": 2, "zoom_magnification_range": [2, 8] """;

    private static void Run(World world, int ticks, PlayerButtons buttons = PlayerButtons.None, Vector2 move = default, float yaw = 0, float pitch = 0)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(PlayerInput.From(move, yaw, pitch, buttons));
        }
    }

    /// <summary>Presses a button for one tick and lets it go for one.</summary>
    private static void Tap(World world, PlayerButtons button)
    {
        Run(world, 1, button);
        Run(world, 1);
    }

    private static int Zoom(World world) => world.Bipeds.Get(world.State.Player.Biped).Zoom;

    private static WeaponData Weapon(World world) => world.Bipeds.GetWeaponInUse(world.State.Player.Biped)!.Value.Data;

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

    /// <summary>Where the first shot in flight is.</summary>
    private static Vector3 FindShot(World world)
    {
        foreach (DatumHandle handle in world.Objects)
        {
            ObjectData data = world.Objects.Get(handle);
            if (data.Type == ObjectType.Projectile)
            {
                return data.Position;
            }
        }

        throw new InvalidOperationException("Nothing was fired.");
    }

    /// <summary>How many shots the weapon fires over some ticks with the trigger held.</summary>
    private static int CountShots(World world, int ticks, PlayerButtons buttons = PlayerButtons.Fire)
    {
        int shots = 0;
        for (int i = 0; i < ticks; i++)
        {
            int before = Weapon(world).LastShot;
            Run(world, 1, buttons);
            shots += Weapon(world).LastShot != before ? 1 : 0;
        }

        return shots;
    }

    // ---- Stepping in and out ----

    [Fact]
    public void EachPress_GoesToTheNextStep_AndFromTheLastBackToNone()
    {
        World world = StartWith(Scoped);
        DatumHandle player = world.State.Player.Biped;
        Assert.Equal((0, 1f), (Zoom(world), world.Bipeds.FindMagnification(player)));
        Tap(world, PlayerButtons.Zoom);
        Assert.Equal((1, 2f), (Zoom(world), world.Bipeds.FindMagnification(player)));

        // Holding the button is one press.
        Run(world, 20, PlayerButtons.Zoom);
        Assert.Equal((2, 8f), (Zoom(world), world.Bipeds.FindMagnification(player)));
        Run(world, 1);
        Tap(world, PlayerButtons.Zoom);
        Assert.Equal((0, 1f), (Zoom(world), world.Bipeds.FindMagnification(player)));
    }

    [Fact]
    public void StepsBetweenTheFirstAndTheLast_AreEachAsManyTimesTheOneBefore()
    {
        // By equal ratios, as in Halo, and not by equal steps: from 2 to 16 in four is 2, 4, 8 and 16, not 2, 6.7, 11.3 and 16.
        World world = StartWith(""" "zoom_levels": 4, "zoom_magnification_range": [2, 16] """);
        var tag = (WeaponTag)world.Objects.GetDefinition(world.Bipeds.Get(world.State.Player.Biped).Weapon);
        float[] steps = [.. Enumerable.Range(0, 6).Select(tag.FindMagnification)];
        Assert.Equal([1f, 2f, 4f, 8f, 16f, 16f], steps, (a, b) => MathF.Abs(a - b) < 0.001f);
    }

    [Fact]
    public void AWeaponWithNoZoom_IgnoresTheButton()
    {
        World world = StartWith(""" "error_angle": [0, 0] """);
        Tap(world, PlayerButtons.Zoom);
        Assert.Equal(0, Zoom(world));
    }

    [Fact]
    public void AReload_EndsZoom_AndThereIsNoneUntilItIsDone()
    {
        World world = StartWith(Scoped + """, "magazine": 8, "spare_ammo": 16, "reload_time": 1, "is_automatic": false """);
        Tap(world, PlayerButtons.Fire);
        Tap(world, PlayerButtons.Zoom);
        Assert.Equal(1, Zoom(world));
        Tap(world, PlayerButtons.Reload);
        Assert.Equal(0, Zoom(world));
        Tap(world, PlayerButtons.Zoom);
        Assert.Equal(0, Zoom(world));
        Run(world, 70);
        Tap(world, PlayerButtons.Zoom);
        Assert.Equal(1, Zoom(world));
    }

    [Fact]
    public void AnyDamage_EndsZoom()
    {
        World world = StartWith(Scoped);
        Tap(world, PlayerButtons.Zoom);
        world.Bipeds.Hurt(world.State.Player.Biped, 1, Vector3.Zero, DatumHandle.None);
        Assert.Equal(0, Zoom(world));
    }

    [Fact]
    public void ASwapAndAThrow_EndZoom()
    {
        World world = StartWith(Scoped, """, "second_weapon": "plain.weapon" """);
        Tap(world, PlayerButtons.Zoom);
        Tap(world, PlayerButtons.Grenade);
        Assert.Equal(0, Zoom(world));
        Run(world, 90);
        Tap(world, PlayerButtons.Zoom);
        Assert.Equal(1, Zoom(world));
        Tap(world, PlayerButtons.SwapWeapon);
        Assert.Equal(0, Zoom(world));

        // The other weapon has no zoom, and coming back to the first it starts from none.
        Tap(world, PlayerButtons.Zoom);
        Assert.Equal(0, Zoom(world));
    }

    [Fact]
    public void AMelee_CannotStartWhileZoomed()
    {
        World world = StartWith(Scoped + """, "melee_damage": "hit.damage_effect" """);
        Tap(world, PlayerButtons.Zoom);
        Run(world, 3, PlayerButtons.Melee);
        Assert.Equal(0, world.Bipeds.Get(world.State.Player.Biped).MeleeEnd);
        Assert.Equal(1, Zoom(world));
        Run(world, 1);
        Tap(world, PlayerButtons.Zoom);
        Tap(world, PlayerButtons.Zoom);
        Assert.Equal(0, Zoom(world));
        Run(world, 1, PlayerButtons.Melee);
        Assert.NotEqual(0, world.Bipeds.Get(world.State.Player.Biped).MeleeEnd);
    }

    [Fact]
    public void AScript_TakesThePlayerOutOfZoom_AndCanTellTheButtonWasPressed()
    {
        World world = StartWith(Scoped);
        Assert.Null(world.Evaluate("(player_action_test_reset)").Error);
        Assert.False(world.Evaluate("(player_action_test_zoom)").Value.AsBoolean);
        Tap(world, PlayerButtons.Zoom);
        Assert.True(world.Evaluate("(player_action_test_zoom)").Value.AsBoolean);
        Assert.Null(world.Evaluate("(players_unzoom_all)").Error);
        Assert.Equal(0, Zoom(world));
    }

    [Fact]
    public void ZoomIsSavedWithTheLevel()
    {
        World world = StartWith(Scoped);
        Tap(world, PlayerButtons.Zoom);
        byte[] saved = new byte[world.SnapshotSize];
        world.Save(saved);
        Tap(world, PlayerButtons.Zoom);
        Assert.Equal(2, Zoom(world));
        Assert.True(world.TryRestore(saved));
        Assert.Equal(1, Zoom(world));
    }

    // ---- What zoom changes ----

    [Fact]
    public void Zoomed_TheViewSeesAsMuchLessAsThingsLookNearer_AndSlidesThere()
    {
        World world = StartWith(Scoped);
        var clock = new Engine.Core.Rendering.WorldClock(world);
        var view = new Engine.Core.Rendering.PlayerView(clock);
        Assert.True(view.Enter());
        void Frame(PlayerButtons buttons = PlayerButtons.None)
        {
            clock.Advance(Engine.Core.EngineInfo.SecondsPerTick, () => PlayerInput.From(Vector2.Zero, 0, 0, buttons));
            view.SlideZoom();
        }

        Frame();
        Assert.False(view.IsZoomed);
        Assert.Equal(CameraView.UsualFieldOfView, view.FieldOfView);
        Frame(PlayerButtons.Zoom);
        Frame();

        // It is on its way after a frame or two, and there within a quarter of a second.
        Assert.True(view.IsZoomed);
        Assert.InRange(view.Magnification, 1.2f, 1.9f);
        for (int i = 0; i < 15; i++)
        {
            Frame();
        }

        Assert.Equal(2f, view.Magnification);
        Assert.Equal(CameraView.UsualFieldOfView / 2, view.FieldOfView, 0.0001f);

        // Hurt, the player is out of it, and the view slides back.
        world.Bipeds.Hurt(world.State.Player.Biped, 1, Vector3.Zero, DatumHandle.None);
        for (int i = 0; i < 15; i++)
        {
            Frame();
        }

        Assert.False(view.IsZoomed);
        Assert.Equal(CameraView.UsualFieldOfView, view.FieldOfView);
    }

    [Fact]
    public void Zoomed_AStickTurnsTheViewAsMuchSlowerAsThingsLookNearer()
    {
        static float Turn(World world)
        {
            float before = world.Player.Look.Yaw;
            for (int i = 0; i < 20; i++)
            {
                world.Update(PlayerInput.FromController(Vector2.Zero, new Vector2(0.5f, 0), PlayerButtons.None));
            }

            return MathF.Abs(MathF.IEEERemainder(world.Player.Look.Yaw - before, MathF.Tau));
        }

        World world = StartWith(Scoped);
        float plain = Turn(world);
        world.Update(PlayerInput.FromController(Vector2.Zero, Vector2.Zero, PlayerButtons.Zoom));
        world.Update(PlayerInput.FromController(Vector2.Zero, Vector2.Zero, PlayerButtons.None));
        float zoomed = Turn(world);
        Assert.True(plain > 0.01f, $"The stick should turn the view. It turned {plain}.");
        Assert.Equal(plain / 2, zoomed, 3);
    }

    [Theory]
    [InlineData(false, -20, 0, true, true)]
    [InlineData(false, -20, 2.4f, true, false)]
    [InlineData(false, -60, 0, false, true)]
    [InlineData(true, -20, 0, false, true)]
    public void Zoomed_AimAssistReachesFurther_InsideANarrowerAngle(bool onlyZoomed, float ahead, float degreesOff, bool isChosen, bool isChosenZoomed)
    {
        // The rifle bends shots inside 3 degrees and out to 40 m. At twice as near, that is 1.5 degrees and 80 m.
        _level.Place("bipeds", "target.biped", new Vector3(0, 0.97f, ahead), "ahead");
        World world = StartWith(
            """ "error_angle": [0, 0], "zoom_levels": 1, "zoom_magnification_range": [2, 2], "autoaim_angle": 3, "autoaim_range": 40 """
            + (onlyZoomed ? """, "aim_assists_only_when_zoomed": true """ : ""));
        float pitch = MathF.Atan2(0.5f, -ahead);
        Run(world, 2, yaw: degreesOff * Degree, pitch: pitch);
        Assert.Equal(isChosen, !world.Player.AimTarget.IsNone);
        Run(world, 1, PlayerButtons.Zoom, yaw: degreesOff * Degree, pitch: pitch);
        Run(world, 2, yaw: degreesOff * Degree, pitch: pitch);
        Assert.Equal(1, Zoom(world));
        Assert.Equal(isChosenZoomed, !world.Player.AimTarget.IsNone);
    }

    [Theory]
    [InlineData("when_zoomed", 1f, 0.5f)]
    [InlineData("always", 0.5f, 0.5f)]
    public void AWeapon_CanSlowWhoeverHoldsIt_AlwaysOrOnlyZoomed(string when, float share, float shareZoomed)
    {
        static float Walk(World world)
        {
            Run(world, 90, move: new Vector2(0, 1));
            Vector3 velocity = world.Bipeds.Get(world.State.Player.Biped).Velocity;
            return new Vector2(velocity.X, velocity.Z).Length();
        }

        World world = StartWith(Scoped + $$""", "movement_penalized": "{{when}}", "forward_movement_penalty": 0.5, "sideways_movement_penalty": 0.5 """);
        float full = ((BipedTag)world.Objects.GetDefinition(world.State.Player.Biped)).RunSpeed;
        Assert.Equal(full * share, Walk(world), 2);
        Tap(world, PlayerButtons.Zoom);
        Assert.Equal(full * shareZoomed, Walk(world), 2);
    }

    // ---- The rest of what a trigger can do ----

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ATriggerWithErrorOnlyWhenUnzoomed_IsExactWhenZoomed(bool hasFlag)
    {
        World world = StartWith(
            """ "error_angle": [8, 8], "minimum_error": 8, "is_automatic": false, "zoom_levels": 1 """
            + (hasFlag ? """, "trigger_flags": ["use_error_when_unzoomed"] """ : ""));
        Tap(world, PlayerButtons.Zoom);
        bool strayed = false;
        for (int shot = 0; shot < 6; shot++)
        {
            Run(world, 1, PlayerButtons.Fire);
            Vector3 at = FindShot(world);
            strayed |= MathF.Abs(at.X) > 0.001f;
            Run(world, 200);
        }

        Assert.Equal(!hasFlag, strayed);
    }

    [Fact]
    public void ATriggerThatIsASwitch_FiresFromOnePullToTheNext()
    {
        World world = StartWith(""" "error_angle": [0, 0], "magazine": 0, "shots_per_second": 10, "trigger_flags": ["locks_in_on_off_state"] """);
        Tap(world, PlayerButtons.Fire);
        Assert.InRange(CountShots(world, 60, PlayerButtons.None), 9, 11);
        Tap(world, PlayerButtons.Fire);
        Assert.Equal(0, CountShots(world, 60, PlayerButtons.None));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ATrigger_CanFireFromTheBarrel_NotTheEyes(bool fromBarrel)
    {
        World world = StartWith(
            """ "error_angle": [0, 0], "is_automatic": false """ + (fromBarrel ? """, "trigger_flags": ["projectiles_use_weapon_origin"] """ : ""));
        Run(world, 1, PlayerButtons.Fire);
        BipedData biped = world.Bipeds.Get(world.State.Player.Biped);
        Vector3 eye = world.Bipeds.FindEye(biped, (BipedTag)world.Objects.GetDefinition(world.State.Player.Biped));
        Vector3 at = FindShot(world);
        float aside = new Vector2(at.X - eye.X, at.Y - eye.Y).Length();
        Assert.Equal(fromBarrel, aside > 0.02f);
    }

    [Fact]
    public void ARateOfFire_SpinsUpWhileTheTriggerIsHeld_AndDownWhenItIsLetGo()
    {
        World world = StartWith(
            """ "error_angle": [0, 0], "magazine": 0, "shots_per_second": 2, "final_shots_per_second": 20, "acceleration_time": 2, "deceleration_time": 1 """);
        int first = CountShots(world, 60);
        Run(world, 60, PlayerButtons.Fire);
        int last = CountShots(world, 60);
        Assert.InRange(first, 2, 8);
        Assert.InRange(last, 19, 21);
        Assert.Equal(1f, Weapon(world).Spin);

        // Let go for half a second, it is half way back down.
        Run(world, 30);
        Assert.Equal(0.5f, Weapon(world).Spin, 2);
        Run(world, 40);
        Assert.Equal(0f, Weapon(world).Spin);
    }

    [Fact]
    public void ASecondTrigger_CanSpinUpToo()
    {
        World world = StartWith("""
            "error_angle": [0, 0], "magazine": 0, "shots_per_second": 10, "secondary_trigger_overrides_grenades": true,
            "secondary_trigger": [ {
              "projectile": "big.projectile", "is_automatic": true, "shots_per_second": 2, "final_shots_per_second": 20, "acceleration_time": 2
            } ]
            """);
        int first = CountShots(world, 60, PlayerButtons.Grenade);
        Run(world, 60, PlayerButtons.Grenade);
        int last = CountShots(world, 60, PlayerButtons.Grenade);
        Assert.InRange(first, 2, 8);
        Assert.InRange(last, 19, 21);
        Assert.Equal((0f, 1f), (Weapon(world).Spin, Weapon(world).Spin2));
        Assert.True(Count(world, "big.projectile") > 20);
        Assert.Equal(0, Count(world, "bolt.projectile"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AWeaponWhoseTriggerSticks_GoesOnFiringWhereItIsDropped_UntilItIsEmpty(bool sticks)
    {
        World world = StartWith(
            """ "error_angle": [0, 0], "magazine": 12, "spare_ammo": 0, "shots_per_second": 10 """
            + (sticks ? """, "trigger_flags": ["sticks_when_dropped"] """ : ""));
        DatumHandle weapon = world.Bipeds.Get(world.State.Player.Biped).Weapon;

        // Whoever held it dies, and it falls. Nobody was holding the trigger.
        world.Bipeds.Hurt(world.State.Player.Biped, 100000, Vector3.Zero, DatumHandle.None);
        Run(world, 30);
        WeaponData dropped = world.State.Weapons.Get(world.Objects.Get(weapon).Details);
        Assert.True(dropped.Owner.IsNone);
        Assert.Equal(sticks, Count(world, "bolt.projectile") > 0);
        Assert.Equal(sticks, dropped.Rounds < 12);
        Run(world, 120);
        Assert.Equal(sticks ? 0 : 12, world.State.Weapons.Get(world.Objects.Get(weapon).Details).Rounds);
    }

    [Fact]
    public void ASecondTriggerThatLoadsAlternateAmmunition_GivesTheFirstItsShots()
    {
        // The grenade button loads one of the second trigger's shots, which take four rounds each, and at most two.
        World world = StartWith("""
            "error_angle": [0, 0], "magazine": 20, "spare_ammo": 0, "shots_per_second": 10, "is_automatic": false,
            "secondary_trigger_overrides_grenades": true, "secondary_trigger_mode": "loads_alternate_ammunition", "maximum_alternate_shots_loaded": 2,
            "secondary_trigger": [ { "projectile": "big.projectile", "shots_per_second": 10, "rounds_per_shot": 4 } ]
            """);
        Run(world, 1, PlayerButtons.Grenade);
        Assert.Equal((1, 0, 20), (Weapon(world).Loaded, Count(world, "big.projectile"), Weapon(world).Rounds));

        // Loading takes the second trigger's time between pulls.
        Run(world, 1);
        Run(world, 1, PlayerButtons.Grenade);
        Assert.Equal(1, Weapon(world).Loaded);
        Run(world, 10);
        Tap(world, PlayerButtons.Grenade);
        Run(world, 10);
        Tap(world, PlayerButtons.Grenade);
        Assert.Equal(2, Weapon(world).Loaded);

        // The first trigger fires those before its own, and each costs what the second trigger's shots cost.
        Run(world, 10);
        Tap(world, PlayerButtons.Fire);
        Assert.Equal((1, 1, 0, 16), (Weapon(world).Loaded, Count(world, "big.projectile"), Count(world, "bolt.projectile"), Weapon(world).Rounds));
        Run(world, 10);
        Tap(world, PlayerButtons.Fire);
        Run(world, 10);
        Tap(world, PlayerButtons.Fire);
        Assert.Equal((0, 2, 1, 11), (Weapon(world).Loaded, Count(world, "big.projectile"), Count(world, "bolt.projectile"), Weapon(world).Rounds));

        // No grenade was thrown by any of that.
        Assert.Equal(2, world.Bipeds.Get(world.State.Player.Biped).Grenades);
    }

    [Fact]
    public void ASecondTriggerThatLoadsMultiplePrimaryAmmunition_FiresThemAllAtOnce()
    {
        // It holds up to three more, but there are only the rounds for the shot and two more.
        World world = StartWith("""
            "error_angle": [0, 0], "magazine": 3, "spare_ammo": 0, "shots_per_second": 10, "is_automatic": false,
            "secondary_trigger_overrides_grenades": true, "secondary_trigger_mode": "loads_multiple_primary_ammunition", "maximum_alternate_shots_loaded": 3,
            "secondary_trigger": [ { "shots_per_second": 30 } ]
            """);
        for (int i = 0; i < 4; i++)
        {
            Tap(world, PlayerButtons.Grenade);
            Run(world, 3);
        }

        Assert.Equal((2, 3), (Weapon(world).Loaded, Weapon(world).Rounds));
        Run(world, 1, PlayerButtons.Fire);
        Assert.Equal((0, 3, 0), (Weapon(world).Loaded, Count(world, "bolt.projectile"), Weapon(world).Rounds));
    }
}

using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Xunit.Abstractions;

namespace Tests;

/// <summary>
/// Playing with a controller: the stick turns the view inside the level, a controller's
/// shots bend towards whoever is aimed at, and the view is held by a target, as in
/// Halo: Combat Evolved. A mouse gets none of that help, which was decided.
/// </summary>
public sealed class ControllerTests : IDisposable
{
    private const float Degree = MathF.PI / 180;

    private readonly TestLevel _level = new();
    private readonly ITestOutputHelper _report;

    public ControllerTests(ITestOutputHelper report)
    {
        _report = report;
        _level.Write("slug.damage_effect", """{ "tag": "damage_effect", "version": 2, "damage_lower_bound": 10, "damage_upper_bound": [10, 10] }""");
        _level.Write("slug.projectile", """{ "tag": "projectile", "version": 1, "speed": 200, "impact_damage": "slug.damage_effect" }""");
        _level.Write("rifle.weapon", """
            {
              "tag": "weapon", "version": 1, "projectile": "slug.projectile", "spread": 0, "error_angle": [0, 0], "minimum_error": 0,
              "autoaim_angle": 3, "autoaim_range": 40, "magnetism_angle": 6, "magnetism_range": 40
            }
            """);
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "weapon": "rifle.weapon", "health": 100000 }""");
        _level.Write("target.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "health": 1000, "shield": 0 }""");
        _level.Write("friend.biped", """{ "tag": "biped", "version": 1, "default_team": "ally", "health": 1000, "shield": 0 }""");
        _level.Write("game.globals", """
            {
              "tag": "globals", "version": 1, "look_yaw_rate": 120, "look_pitch_rate": 60, "look_acceleration_scale": 3,
              "look_acceleration_time": 1, "look_pitch_acceleration_scale": 2, "look_pitch_acceleration_time": 1,
              "look_peg_threshold": 0.95, "magnetism_friction": 0.5, "magnetism_adhesion": 0.5
            }
            """);
        _level.Set("globals", _level.Field("globals").MakeReference(_level.FindTag("game.globals")));
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    /// <summary>Starts with the player at the middle, looking along negative Z, and someone twenty meters ahead of them.</summary>
    private World Start(string ahead = "target.biped", float aheadAt = -20)
    {
        if (ahead.Length > 0)
        {
            _level.Place("bipeds", ahead, new Vector3(0, 0.97f, aheadAt), "ahead");
        }

        _level.SetPlayer("player.biped", Vector3.Zero);
        World world = _level.Start();
        Mouse(world, 5, 0);
        return world;
    }

    private static void Mouse(World world, int ticks, float yaw, float pitch = 0, PlayerButtons buttons = PlayerButtons.None)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(PlayerInput.From(Vector2.Zero, yaw, pitch, buttons));
        }
    }

    private static void Pad(World world, int ticks, Vector2 look, PlayerButtons buttons = PlayerButtons.None, Vector2 move = default)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(PlayerInput.FromController(move, look, buttons));
        }
    }

    private static BipedData Me(World world) => world.Bipeds.Get(world.Player.Biped);

    private float Lost(World world) => 1000 - world.Bipeds.Get(_level.FindHandle(world, "ahead")).Health;

    // ---- Looking ----

    [Fact]
    public void TheStick_TurnsTheView_AtTheRatesInTheGlobals()
    {
        World world = Start("");

        // Half over to the right for half a second, at 120 degrees a second: 30 degrees to the right.
        Pad(world, 30, new Vector2(0.5f, 0));
        Assert.Equal(-30 * Degree, Me(world).Yaw, 0.01f);

        // Half up for a second, at 60 a second.
        Pad(world, 60, new Vector2(0, 0.5f));
        Assert.Equal(30 * Degree, Me(world).Pitch, 0.01f);

        // Let go, it stays where it is. How far a stick must be pushed to count is the player's own setting, taken
        // out before the input is made. And it never goes past straight up.
        (float yaw, float pitch) = (Me(world).Yaw, Me(world).Pitch);
        Pad(world, 30, Vector2.Zero);
        Assert.Equal((yaw, pitch), (Me(world).Yaw, Me(world).Pitch));
        // And it stops 85.5° up, as in Halo.
        Pad(world, 300, new Vector2(0, 1));
        Assert.Equal(85.5f * Degree, Me(world).Pitch, 0.001f);
        Pad(world, 400, new Vector2(0, -1));
        Assert.Equal(-85.5f * Degree, Me(world).Pitch, 0.001f);
    }

    [Fact]
    public void PushingTheStickAllTheWayOver_StandsACrouchedPlayerUp_ButKeysDoNot()
    {
        _level.Write("crouching.biped", """{ "tag": "biped", "version": 1, "weapon": "rifle.weapon", "health": 100000, "crouching_height": 1, "crouch_transition_time": 0.1 }""");
        _level.SetPlayer("crouching.biped", Vector3.Zero);
        World world = _level.Start();
        world.Update(default);

        // Crouched and creeping, with the stick part way over.
        Pad(world, 30, Vector2.Zero, PlayerButtons.Crouch, new Vector2(0, 0.6f));
        Assert.Equal(1, Me(world).Crouch);

        // All the way over, as in Halo: Combat Evolved, they stand up and run, though the button is still held.
        Pad(world, 30, Vector2.Zero, PlayerButtons.Crouch, new Vector2(0, 1));
        Assert.Equal(0, Me(world).Crouch);
        Pad(world, 30, Vector2.Zero, PlayerButtons.Crouch, new Vector2(0, 0.9f));
        Assert.Equal(1, Me(world).Crouch);

        // A key is either down or not, so with keys a crouched walk stays crouched.
        for (int i = 0; i < 30; i++)
        {
            world.Update(PlayerInput.From(new Vector2(0, 1), 0, 0, PlayerButtons.Crouch));
        }

        Assert.Equal(1, Me(world).Crouch);
    }

    [Fact]
    public void ATrigger_CountsAsPulledByHowFarItHasMoved_NotByWhereItIs()
    {
        // As Halo's analog buttons do: pulled after a rise of 64 of 255 from the lowest it has been, let go after a fall of 32 from the highest.
        var trigger = default(Engine.Core.Rendering.PlayerView.TriggerLatch);
        Assert.False(trigger.Update(0));
        Assert.False(trigger.Update(0.2f));
        Assert.True(trigger.Update(0.26f));

        // Held part way and wavering a little, it stays pulled. Pulled further, it must fall back from there.
        Assert.True(trigger.Update(0.2f));
        Assert.True(trigger.Update(0.9f));
        Assert.True(trigger.Update(0.8f));
        Assert.False(trigger.Update(0.77f));

        // It need not spring all the way back to be pulled again: only rise from where it got to.
        Assert.False(trigger.Update(0.7f));
        Assert.False(trigger.Update(0.9f));
        Assert.True(trigger.Update(0.96f));
        Assert.Equal((64 / 255f, 32 / 255f), (Engine.Core.Rendering.PlayerView.TriggerLatch.Rise, Engine.Core.Rendering.PlayerView.TriggerLatch.Fall));
    }

    [Fact]
    public void EachWayOfTheStick_SpeedsUpByItself_AsInHalo2()
    {
        // These globals take a second to reach three times as fast to either side, and twice as fast up and down.
        World world = Start("");

        // Held all the way up for half a second: from 60 a second to 90, which is 37.5 degrees.
        Pad(world, 30, new Vector2(0, 1));
        Assert.Equal(37.5f * Degree, Me(world).Pitch, 0.02f);

        // Holding the stick up does not start the timer for turning: a half push to the side still turns at 60 a second.
        float before = Me(world).Yaw;
        Pad(world, 30, new Vector2(-0.5f, 1));
        Assert.Equal(30 * Degree, Me(world).Yaw - before, 0.01f);

        // A push into the corner speeds up both, each by its own timer and to its own top speed.
        World other = Start("");
        Pad(other, 60, new Vector2(-1, 0.5f));
        Assert.Equal(240 * Degree, Me(other).Yaw, 0.08f);
        Assert.Equal(30 * Degree, Me(other).Pitch, 0.01f);
    }

    [Fact]
    public void TheLookFunction_GivesMostOfTheSticksTravelToFineAim()
    {
        // Evenly spaced samples, joined by straight lines: a third of full speed half way over.
        _level.Write("curved.globals", """
            {
              "tag": "globals", "version": 1, "look_yaw_rate": 120, "look_pitch_rate": 60, "look_acceleration_scale": 1,
              "look_function": [{ "value": 0 }, { "value": 0.1 }, { "value": 0.3 }, { "value": 0.6 }, { "value": 1 }]
            }
            """);
        _level.Set("globals", _level.Field("globals").MakeReference(_level.FindTag("curved.globals")));
        var globals = (GlobalsTag)_level.FindTag("curved.globals").Tag;
        Assert.Equal(0, globals.FindLook(0));
        Assert.Equal(0.1f, globals.FindLook(0.25f), 4);
        Assert.Equal(0.3f, globals.FindLook(0.5f), 4);
        Assert.Equal(0.45f, globals.FindLook(0.625f), 4);
        Assert.Equal(1, globals.FindLook(1), 4);
        Assert.Equal(-0.3f, globals.FindLook(-0.5f), 4);
        Assert.Equal(1, globals.FindLook(7), 4);

        // Half over for a second turns 36 degrees, not 60.
        World world = Start("");
        Pad(world, 60, new Vector2(-0.5f, 0));
        Assert.Equal(0.3f * 120 * Degree, Me(world).Yaw, 0.01f);

        // With no samples, a stick gives as much as it is over.
        _level.Write("plain.globals", """{ "tag": "globals", "version": 1 }""");
        Assert.Equal(0.5f, ((GlobalsTag)_level.FindTag("plain.globals").Tag).FindLook(0.5f));
    }


    [Fact]
    public void HeldAtFullTilt_ItTurnsFasterAndFaster_AndStartsAgainWhenLetGo()
    {
        World world = Start("");

        // A second at full tilt goes from 120 a second to three times that: 240 degrees on average.
        Pad(world, 60, new Vector2(-1, 0));
        Assert.Equal(240 * Degree, Me(world).Yaw, 0.08f);

        // Let go and pushed over again, it starts from the slow end: about 12 degrees in the first tenth of a second.
        Pad(world, 2, Vector2.Zero);
        float before = Me(world).Yaw;
        Pad(world, 6, new Vector2(-1, 0));
        Assert.InRange((Me(world).Yaw - before) / Degree, 12, 15);
    }

    [Fact]
    public void AMouse_SaysWhereToLook_AndAControllerCarriesOnFromThere()
    {
        World world = Start("");
        Mouse(world, 3, 1.25f, 0.2f);
        Assert.Equal((1.25f, 0.2f), (Me(world).Yaw, Me(world).Pitch), (a, b) => MathF.Abs(a.Item1 - b.Item1) < 0.001f && MathF.Abs(a.Item2 - b.Item2) < 0.001f);
        Pad(world, 30, new Vector2(-0.5f, 0));
        Assert.Equal(1.25f + 30 * Degree, Me(world).Yaw, 0.01f);
        Assert.Equal(PlayerDevice.Controller, world.Player.Device);

        // And a mouse takes it straight back.
        Mouse(world, 1, 0.5f);
        Assert.Equal(0.5f, Me(world).Yaw, 0.001f);
        Assert.Equal(PlayerDevice.Mouse, world.Player.Device);
    }

    [Fact]
    public void ThePlayersSensitivity_ComesWithTheInput_AndScalesTheSticksTurning()
    {
        World world = Start("");

        // Half over for half a second at 120 degrees a second is 30 degrees. At twice the speed across, 60.
        for (int i = 0; i < 30; i++)
        {
            world.Update(PlayerInput.FromController(Vector2.Zero, new Vector2(0.5f, 0.5f), PlayerButtons.None, 0, yawSpeed: 2, pitchSpeed: 0.5f));
        }

        Assert.Equal(-60 * Degree, Me(world).Yaw, 0.01f);

        // And up at half the speed: half of 60 a second, for half a second at half stick, is 7.5.
        Assert.Equal(7.5f * Degree, Me(world).Pitch, 0.01f);
    }

    // ---- Who is aimed at ----

    [Theory]
    [InlineData(0, true, true)]
    [InlineData(1.2f, true, true)]
    [InlineData(2.4f, true, false)]
    [InlineData(3.5f, true, false)]
    [InlineData(7, false, false)]
    public void AnEnemyNearTheAim_IsChosen_AndTheCrosshairIsRedOutToHalfTheAngle(float degreesOff, bool isChosen, bool isRed)
    {
        // The rifle bends shots inside 3 degrees, and at full strength inside half of that. It holds the view inside 6,
        // so someone between 3 and 6 is still chosen, for that. The enemy is 20 m off, inside half its 40.
        World world = Start();
        Mouse(world, 2, degreesOff * Degree, 1.2f * Degree);
        Assert.Equal(isChosen, world.Player.AimTarget == _level.FindHandle(world, "ahead"));
        Assert.Equal(isRed, world.Player.IsAimFull);

        // It is the same with a controller: who is chosen does not depend on the device.
        Pad(world, 2, Vector2.Zero);
        Assert.Equal(isChosen, !world.Player.AimTarget.IsNone);
    }

    [Fact]
    public void AFriend_OrSomeoneBehindAWall_OrOutOfRange_IsNotChosen()
    {
        _level.Place("scenery", "wall.scenery", new Vector3(8, 15, -10), "", new Vector3(90, 0, 0));
        _level.Place("bipeds", "target.biped", new Vector3(8, 0.97f, -20), "hidden");
        _level.Place("bipeds", "target.biped", new Vector3(-60, 0.97f, 0), "far");
        World world = Start("friend.biped");
        Mouse(world, 2, 0, 1.2f * Degree);
        Assert.True(world.Player.AimTarget.IsNone, "A friend should not be chosen.");
        Mouse(world, 2, MathF.Atan2(-8, 20), 1.2f * Degree);
        Assert.True(world.Player.AimTarget.IsNone, "Someone behind a wall should not be chosen.");
        Mouse(world, 2, MathF.PI / 2, 0);
        Assert.True(world.Player.AimTarget.IsNone, "Someone 60 m off is beyond the rifle's 40.");
    }

    // ---- Shots ----

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void AShotAimedALittleWide_IsBentOntoItsTarget_ForAControllerOnly(bool usesController, bool hits)
    {
        // 1.3 degrees to one side at 20 m is 45 cm wide of the middle of someone 35 cm across each way: a miss.
        World world = Start();
        Mouse(world, 3, 1.3f * Degree, 1.2f * Degree);
        Assert.Equal(0, Lost(world));
        if (usesController)
        {
            Pad(world, 1, Vector2.Zero, PlayerButtons.Fire);
            Pad(world, 30, Vector2.Zero);
        }
        else
        {
            Mouse(world, 1, 1.3f * Degree, 1.2f * Degree, PlayerButtons.Fire);
            Mouse(world, 30, 1.3f * Degree, 1.2f * Degree);
        }

        Assert.Equal(hits ? 10 : 0, Lost(world));
    }

    [Fact]
    public void AShot_IsNeverBentFurtherThanTheWeaponAllows()
    {
        // 2.8 degrees wide, where the help is weak: the shot turns a little towards them, and still misses.
        World world = Start();
        Mouse(world, 3, 2.8f * Degree, 1.2f * Degree);
        Assert.False(world.Player.AimTarget.IsNone);
        Pad(world, 1, Vector2.Zero, PlayerButtons.Fire);
        Pad(world, 30, Vector2.Zero);
        Assert.Equal(0, Lost(world));
    }

    // ---- Magnetism ----

    [Fact]
    public void NearATarget_TheStickTurnsTheViewLess_ForAControllerWithTheTargetInItsSights()
    {
        // Straight at them, magnetism is at full strength, and the friction in the globals is a half.
        World world = Start();
        Pad(world, 1, Vector2.Zero);
        float before = Me(world).Yaw;
        Pad(world, 1, new Vector2(0.5f, 0));
        float held = (before - Me(world).Yaw) / Degree;

        // In the open, half stick at 120 degrees a second is one degree a tick.
        float free = 120 * 0.5f / 60;
        _report.WriteLine($"One tick of half stick turned {held:F3} degrees near a target, and would turn {free:F3} in the open.");
        Assert.Equal(free * 0.5f, held, 0.01f);
    }

    [Fact]
    public void WalkingPastATarget_TheViewIsDrawnAlongWithThem_WithoutTheStick()
    {
        World world = Start();
        Pad(world, 2, Vector2.Zero);
        float before = Me(world).Yaw;

        // Walking to the right with the stick let go. The target slides to the left of the view, and the view follows by half.
        Pad(world, 30, Vector2.Zero, move: new Vector2(1, 0));
        float turned = (Me(world).Yaw - before) / Degree;
        Vector3 place = world.Objects.Get(world.Player.Biped).Position;
        float bearing = MathF.Atan2(place.X, 20) / Degree;
        _report.WriteLine($"It walked {place.X:F2} m to the right. The target is now {bearing:F2} degrees to the left, and the view turned {turned:F2}.");
        Assert.InRange(turned, bearing * 0.3f, bearing * 0.7f);
    }

    // ---- Recordings ----

    [Fact]
    public void ARecording_KeepsTheStickAndTheDevice_AndOneMadeBeforeControllersReadsAsItDid()
    {
        PlayerInput[] ticks =
        [
            PlayerInput.From(new Vector2(0.5f, 1), 1, 0.25f, PlayerButtons.Fire),
            PlayerInput.FromController(new Vector2(1, 0), new Vector2(-0.5f, 0.25f), PlayerButtons.Jump),
            PlayerInput.FromController(new Vector2(1, 0), new Vector2(-0.5f, 0.25f), PlayerButtons.Jump),
            PlayerInput.FromController(new Vector2(1, 0), new Vector2(-0.5f, 0.25f), PlayerButtons.Jump, 0, yawSpeed: 2.75f, pitchSpeed: 0.5f),
            PlayerInput.From(Vector2.Zero, 2, 0, PlayerButtons.None),
        ];
        byte[] stream = RecordingStream.Write(ticks);
        var read = new List<PlayerInput>();
        (int offset, int wait) = (0, 0);
        PlayerInput input = default;
        while (RecordingStream.Read(stream, ref offset, ref wait, ref input))
        {
            read.Add(input);
        }

        Assert.Equal(ticks, read);

        // Mouse ticks alone take no more room than they did: nothing is written for the stick.
        PlayerInput[] old = [ticks[0], ticks[4]];
        Assert.Equal(1 + 1 + 1 + 2 + 2 + 2 + 1 + 1 + 1 + 2 + 2 + 2, RecordingStream.Write(old).Length);
    }

    [Fact]
    public void ATickMadeWithAController_IsRecordedAsAMouseWouldHaveMadeIt()
    {
        World world = Start("");
        PlayerInput tick = PlayerInput.FromController(new Vector2(0, 1), new Vector2(0.5f, 0), PlayerButtons.Jump);
        for (int i = 0; i < 30; i++)
        {
            world.Update(tick);
        }

        PlayerInput kept = world.Player.AsRecorded(tick);
        Assert.Equal((PlayerDevice.Mouse, (sbyte)0, tick.MoveForward, tick.Buttons), (kept.Device, kept.LookRight, kept.MoveForward, kept.Buttons));
        Assert.Equal(Me(world).Yaw, kept.YawRadians - MathF.Tau, 0.001f);

        // One made with a mouse is kept as it is.
        PlayerInput mouse = PlayerInput.From(Vector2.Zero, 1, 0, PlayerButtons.None);
        Assert.Equal(mouse, world.Player.AsRecorded(mouse));
    }

    // ---- Rumble ----

    [Fact]
    public void AHitWhoseResponseRumbles_ShakesTheControllerLessAndLess_UntilItsTimeIsUp()
    {
        _level.Write("thump.damage_response", """
            {
              "tag": "damage_response", "version": 1,
              "responses": [ {
                "response_type": "all", "low_frequency_vibrate_frequency": 0.8, "low_frequency_vibrate_duration": 0.5,
                "high_frequency_vibrate_frequency": 0.4, "high_frequency_vibrate_duration": 0.25
              } ]
            }
            """);
        _level.Write("game.globals", """{ "tag": "globals", "version": 1, "default_damage_response": "thump.damage_response" }""");
        _level.ReloadTags();
        World world = Start("");
        Assert.Equal((0, 0), world.Hud.FindRumble(0));
        world.Bipeds.Hurt(world.Player.Biped, new DamageHit { Amount = 5 });
        Assert.Equal((0.8f, 0.4f), world.Hud.FindRumble(0));
        Pad(world, 15, Vector2.Zero);
        (float low, float high) = world.Hud.FindRumble(0);
        // A quarter of a second on, the heavy motor is at half and the light one has just stopped: each has its own time.
        Assert.Equal((0.4f, 0f), (low, high), (a, b) => MathF.Abs(a.Item1 - b.Item1) < 0.01f && MathF.Abs(a.Item2 - b.Item2) < 0.01f);
        Pad(world, 20, Vector2.Zero);
        Assert.Equal((0, 0), world.Hud.FindRumble(0));
    }

    [Fact]
    public void FiringAWeaponThatNamesAResponse_ShakesTheController_AndLeavesTheFlashOfAHitAlone()
    {
        _level.Write("kick.damage_response", """
            {
              "tag": "damage_response", "version": 1,
              "responses": [ { "response_type": "all", "high_frequency_vibrate_frequency": 0.6, "high_frequency_vibrate_duration": 0.2 } ]
            }
            """);
        _level.Write("ouch.damage_response", """
            {
              "tag": "damage_response", "version": 1,
              "responses": [ { "response_type": "all", "screen_flash_maximum_intensity": 0.5, "screen_flash_duration": 2, "screen_flash_priority": "low" } ]
            }
            """);
        _level.Write("rifle.weapon", """
            { "tag": "weapon", "version": 1, "projectile": "slug.projectile", "player_firing_response": "kick.damage_response" }
            """);
        _level.Write("game.globals", """{ "tag": "globals", "version": 1, "default_damage_response": "ouch.damage_response" }""");
        _level.ReloadTags();
        World world = Start("");
        world.Bipeds.Hurt(world.Player.Biped, new DamageHit { Amount = 5 });
        int hit = world.Tick;
        Pad(world, 1, Vector2.Zero, PlayerButtons.Fire);
        Assert.Equal((0f, 0.6f), world.Hud.FindRumble(0), (a, b) => MathF.Abs(a.Item1 - b.Item1) < 0.06f && MathF.Abs(a.Item2 - b.Item2) < 0.06f);
        Assert.Equal((0.5f, hit), (world.Hud.FindResponse()!.Value.Response.ScreenFlashMaximumIntensity, world.Hud.FindResponse()!.Value.Tick));
        Pad(world, 15, Vector2.Zero);
        Assert.Equal((0, 0), world.Hud.FindRumble(0));
    }

    // ---- Saving ----

    [Fact]
    public void PlayingWithAController_GoesTheSameWayFromASnapshot_AndCostsNoMemory()
    {
        World world = Start();
        void Play(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                world.Update(PlayerInput.FromController(
                    new Vector2(MathF.Sin(world.Tick * 0.05f), 0.5f), new Vector2(MathF.Sin(world.Tick * 0.03f) * 0.4f, 0),
                    world.Tick % 20 == 0 ? PlayerButtons.Fire : PlayerButtons.None));
            }
        }

        Play(40);
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        Play(200);
        ulong after = world.Checksum();
        Assert.True(world.TryRestore(snapshot));
        Play(200);
        Assert.Equal(after, world.Checksum());
        Assert.True(world.TryRestore(snapshot));
        SteadyState.AssertNoAllocation(() => Play(120));
    }
}

using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>The yard, the repository's level for driving and fighting from vehicles, played through from the keys.</summary>
public sealed class YardTests
{
    private static World Start() =>
        new(Level.Load(new TagLibrary(Path.Combine(Repository.Root, "tags"), TagTypes.Engine).Load("levels/yard.scenario")!), new ScriptLog());

    private static int Count(World world, string script)
    {
        ScriptEvaluation result = world.Evaluate(script);
        Assert.Null(result.Error);
        return result.Value.AsInteger;
    }

    private static bool IsTrue(World world, string script)
    {
        ScriptEvaluation result = world.Evaluate(script);
        Assert.Null(result.Error);
        return result.Value.AsBoolean;
    }

    /// <summary>
    /// Phase 10's exit: a vehicle is driven, and playing the recorded inputs again gives
    /// exactly the same drive, tick for tick. The player gets into the buggy, the crew
    /// climbs in, the raiders come out, and it is driven about the yard for half a minute.
    /// </summary>
    [Fact]
    public void ADrivingSession_PlayedAgainFromItsInputs_IsIdenticalTickForTick()
    {
        const int Ticks = 2400;
        var inputs = new PlayerInput[Ticks];
        for (int tick = 0; tick < Ticks; tick++)
        {
            // In at the first second, then forward with the wheel worked back and forth, braking now and then.
            PlayerButtons buttons = tick == 60 ? PlayerButtons.PickUp : tick > 200 && tick % 240 < 20 ? PlayerButtons.Jump : PlayerButtons.None;
            inputs[tick] = PlayerInput.From(new Vector2(0, tick < 120 ? 0 : tick % 600 < 500 ? 1 : -0.6f), MathF.Sin(tick * 0.008f) * 1.4f, 0, buttons);
        }

        Level level = Level.Load(new TagLibrary(Path.Combine(Repository.Root, "tags"), TagTypes.Engine).Load("levels/yard.scenario")!);
        ulong[] first = Replay.Run(level, 1, Ticks, [], inputs, new TextScriptOutput(TextWriter.Null));
        ulong[] second = Replay.Run(level, 1, Ticks, [], inputs, new TextScriptOutput(TextWriter.Null));
        Assert.Equal(first, second);

        // It really was a drive: ten seconds in, the player is at the wheel and the buggy is a long way from where it
        // was parked. What happens to them after that, with raiders about, is part of the same recording.
        using World world = Start();
        Vector3 parked = default;
        DatumHandle buggy = DatumHandle.None;
        for (int tick = 0; tick <= 600; tick++)
        {
            world.Update(inputs[tick]);
            if (tick == 100)
            {
                buggy = world.Bipeds.Get(world.Player.Biped).Vehicle;
                parked = world.Objects.Get(buggy).Position;
            }
        }

        Assert.False(buggy.IsNone);
        Assert.Equal(world.Player.Biped, world.Vehicles.FindDriver(buggy));
        Assert.True(Vector3.Distance(parked, world.Objects.Get(buggy).Position) > 8, $"The buggy only went {Vector3.Distance(parked, world.Objects.Get(buggy).Position)} m.");

        // A different drive ends differently, so the checksum is watching the drive.
        for (int tick = 300; tick < 360; tick++)
        {
            inputs[tick] = inputs[tick] with { MoveForward = -127 };
        }

        Assert.NotEqual(first[^1], Replay.Run(level, 1, Ticks, [], inputs, new TextScriptOutput(TextWriter.Null))[^1]);
    }

    [Fact]
    public void OneOfTheRaiders_CarriesTheSeeker_WhoseBoltsHome()
    {
        using World world = Start();
        Assert.Null(world.Evaluate("(ai_place raiders)").Error);
        world.Update();
        var carried = new List<string>();
        foreach (DatumHandle details in world.State.Bipeds)
        {
            BipedData biped = world.State.Bipeds.Get(details);
            if (biped.Team == Team.Enemy && !biped.Weapon.IsNone)
            {
                var weapon = (WeaponTag)world.Objects.GetDefinition(biped.Weapon);
                carried.Add(weapon.Projectile.Tag!.GuidedAngularVelocity > 0 ? "seeker" : "other");
            }
        }

        Assert.Equal(3, Count(world, "(ai_living_count raiders)"));
        Assert.Single(carried, name => name == "seeker");
    }

    [Fact]
    public void TheTroopersInTheBuggy_SitByTheirSeatsClips_AndClimbOutByOne()
    {
        using World world = Start();
        for (int i = 0; i < 60; i++)
        {
            world.Update();
        }

        world.Update(PlayerInput.From(Vector2.Zero, 0, 0, PlayerButtons.PickUp));
        DatumHandle buggy = world.Bipeds.Get(world.Player.Biped).Vehicle;
        for (int i = 0; i < 600 && Count(world, "(list_count (vehicle_riders buggy))") < 3; i++)
        {
            world.Update();
        }

        // Each is playing the clip named for its seat, and what Builder says about them matches.
        DatumHandle gunner = world.Vehicles.FindRider(buggy, VehicleSeatType.Gunner);
        Assert.StartsWith("driver rifle idle", Engine.Core.Editor.LevelEditor.DescribeClips(world, world.Player.Biped), StringComparison.Ordinal);
        Assert.StartsWith("gunner rifle idle", Engine.Core.Editor.LevelEditor.DescribeClips(world, gunner), StringComparison.Ordinal);
        Assert.Equal("in the gunner's seat", Engine.Core.Editor.LevelEditor.DescribeRide(world, gunner));
        string described = Engine.Core.Editor.LevelEditor.DescribeVehicle(world, buggy);
        Assert.Contains("open to actors within 20 m", described, StringComparison.Ordinal);
        Assert.Contains("driver: the player", described, StringComparison.Ordinal);
        Assert.Contains("gunner: an actor", described, StringComparison.Ordinal);
        Assert.Contains("health 100%", described, StringComparison.Ordinal);

        // The driver leans with the buggy and faces the way it does, wherever the player looks.
        world.Update(PlayerInput.From(Vector2.Zero, 1.2f, 0, PlayerButtons.None));
        Assert.True(Quaternion.Dot(world.Objects.Get(world.Player.Biped).Rotation, world.Objects.Get(buggy).Rotation) > 0.999f);

        // Getting out takes as long as the clip for it: the player is still in the seat until it ends.
        world.Update(PlayerInput.From(Vector2.Zero, 0, 0, PlayerButtons.PickUp));
        Assert.True(world.Bipeds.Get(world.Player.Biped).IsSeated);
        Assert.Contains("driver rifle exit", Engine.Core.Editor.LevelEditor.DescribeClips(world, world.Player.Biped), StringComparison.Ordinal);
        for (int i = 0; i < 20; i++)
        {
            world.Update();
        }

        Assert.True(world.Bipeds.Get(world.Player.Biped).IsSeated);
        for (int i = 0; i < 10; i++)
        {
            world.Update();
        }

        Assert.False(world.Bipeds.Get(world.Player.Biped).IsSeated);
    }

    [Fact]
    public void TheCrew_GetsIn_AndItsGunnerFightsTheRaiders()
    {
        using World world = Start();
        Assert.Empty(world.Level.ScriptErrors);
        for (int i = 0; i < 60; i++)
        {
            world.Update();
        }

        // The other buggy has its two already, one of them at the gun. Nobody else is about.
        Assert.Equal(0, Count(world, "(ai_living_count raiders)"));

        // The player starts beside the driver's seat. Getting in brings the crew over and the raiders out.
        world.Update(PlayerInput.From(Vector2.Zero, 0, 0, PlayerButtons.PickUp));
        DatumHandle buggy = world.Bipeds.Get(world.Player.Biped).Vehicle;
        Assert.Equal(world.Player.Biped, world.Vehicles.FindDriver(buggy));
        for (int i = 0; i < 600 && Count(world, "(list_count (vehicle_riders buggy))") < 3; i++)
        {
            world.Update();
        }

        Assert.Equal(3, Count(world, "(ai_living_count raiders)"));
        Assert.True(IsTrue(world, "(vehicle_test_seat_list buggy \"gunner\" (ai_actors crew))"));
        Assert.True(IsTrue(world, "(vehicle_test_seat_list buggy \"passenger\" (ai_actors crew))"));
        Assert.True(IsTrue(world, "(vehicle_test_seat_list patrol_buggy \"gunner\" (ai_actors patrol))"));

        // Across the yard towards them, a little to the left of the ramps, and stop.
        for (int i = 0; i < 140; i++)
        {
            world.Update(PlayerInput.From(new Vector2(0, 1), 0.3f, 0, PlayerButtons.None));
        }

        WeaponData Gun() => world.State.Weapons.Get(world.Objects.Get(world.Vehicles.Get(buggy).Weapon).Details);
        for (int i = 0; i < 1500 && Count(world, "(ai_living_count raiders)") == 3; i++)
        {
            world.Update(PlayerInput.From(Vector2.Zero, 0.3f, 0, i < 60 ? PlayerButtons.Jump : PlayerButtons.None));
        }

        // The friend at the gun has been firing it, and somebody has got one of them.
        Assert.True(Gun().NextShot > 0, "The crew's gunner never fired.");
        Assert.True(Count(world, "(ai_living_count raiders)") < 3);
    }

    [Fact]
    public void AFriendSentIntoThePen_GoesToTheSwitch_OpensTheGate_AndGoesIn()
    {
        using World world = Start();
        for (int i = 0; i < 60; i++)
        {
            world.Update();
        }

        // The pen is walled in and its gate is shut, so the only way in is by the switch in front of it.
        Assert.Equal(0f, world.Evaluate("(device_get_position gate)").Value.AsReal);
        Assert.Null(world.Evaluate("(pen)").Error);
        DatumHandle friend = world.Evaluate("(list_get (ai_actors crew) 1)").Value.AsHandle;
        for (int i = 0; i < 1500 && world.Objects.Get(friend).Position.Z < 25.5f; i++)
        {
            world.Update();
        }

        Assert.Equal(1f, world.Evaluate("(device_get_position gate)").Value.AsReal);
        Vector3 place = world.Objects.Get(friend).Position;
        Assert.True(place.Z > 25.5f && place.X is > -9 and < 1, $"The friend is at {place}.");
    }

    [Fact]
    public void AFriendSentUpToTheLookout_TakesTheLift()
    {
        using World world = Start();
        for (int i = 0; i < 60; i++)
        {
            world.Update();
        }

        Assert.Null(world.Evaluate("(up)").Error);
        DatumHandle friend = world.Evaluate("(list_get (ai_actors crew) 0)").Value.AsHandle;
        for (int i = 0; i < 1800 && (world.Objects.Get(friend).Position.Y < 5 || world.Objects.Get(friend).Position.X > -16.5f); i++)
        {
            world.Update();
        }

        // On the lookout, having ridden: it is four meters up and has not been hurt.
        Vector3 place = world.Objects.Get(friend).Position;
        Assert.True(place.Y > 5 && place.X < -16.5f, $"The friend is at {place}.");
        Assert.True(world.Bipeds.IsAlive(friend));
    }

    [Fact]
    public void TheDrop_FliesIn_LandsItsTroopers_AndGoesHome()
    {
        using World world = Start();
        for (int i = 0; i < 60; i++)
        {
            world.Update();
        }

        DatumHandle ship = DatumHandle.None;
        foreach (DatumHandle handle in world.Objects)
        {
            ship = world.Objects.GetDefinition(handle) is VehicleTag { VehicleType: VehicleType.HumanPlane } ? handle : ship;
        }

        Vector3 home = world.Objects.Get(ship).Position;
        Assert.Null(world.Evaluate("(wake drop)").Error);

        // It lands in the open and lets four troopers out behind it, onto the ground.
        // Its pilot and its gunner stay aboard.
        for (int i = 0; i < 1500 && Count(world, "(list_count (vehicle_riders transport))") != 2; i++)
        {
            world.Update();
        }

        Vector3 landed = world.Objects.Get(ship).Position;
        Assert.True(Vector3.Distance(landed, new Vector3(14, 1.25f, 4)) < 1.2f, $"The ship is at {landed}.");
        Assert.Equal(1, world.Vehicles.Get(ship).Hatch);
        for (int i = 0; i < 4; i++)
        {
            Vector3 trooper = world.Objects.Get(world.Evaluate($"(list_get (ai_actors reinforcements) {i})").Value.AsHandle).Position;
            Assert.True(trooper.Z > landed.Z + 6 && trooper.Y < 1.2f, $"A trooper is at {trooper}.");
        }

        // Then it shuts, goes back to where it started, and its pilot gets out.
        for (int i = 0; i < 1500 && Count(world, "(list_count (vehicle_riders transport))") != 0; i++)
        {
            world.Update();
        }

        Assert.True(Vector3.Distance(world.Objects.Get(ship).Position, home) < 1.5f, $"The ship is at {world.Objects.Get(ship).Position}.");
        Assert.Equal(0, world.Vehicles.Get(ship).Hatch);
        Assert.Equal(4, Count(world, "(ai_living_count reinforcements)"));
    }

    [Fact]
    public void TheYardsRecording_FliesTheDropshipInWithNobodyInIt_AndLeavesItHanging()
    {
        using World world = Start();
        for (int i = 0; i < 60; i++)
        {
            world.Update();
        }

        Recording recording = Assert.Single(world.Level.Scenario.Recordings);
        Assert.Equal(("fly_in", "transport"), (recording.Name, recording.UnitName));
        Assert.Null(world.Evaluate("(wake replay)").Error);
        world.Update();
        DatumHandle ship = world.Evaluate("(list_get (ai_actors crew) 0)").Value.AsHandle;
        foreach (DatumHandle handle in world.Objects)
        {
            ship = world.Objects.GetDefinition(handle) is VehicleTag { VehicleType: VehicleType.HumanPlane } ? handle : ship;
        }

        Assert.True(world.Recordings.IsPlaying(ship));
        float highest = 0;
        for (int i = 0; i < 1200 && Count(world, "(recording_time transport)") > 0; i++)
        {
            world.Update();
            highest = Math.Max(highest, world.Objects.Get(ship).Position.Y);
        }

        // It went up and across the yard, and came down where the recording ends, with nobody aboard.
        Assert.True(highest > 6, $"It only got {highest} m up.");
        Assert.True(Vector3.Distance(world.Objects.Get(ship).Position, recording.EndPosition) < 0.5f,
            $"The ship is at {world.Objects.Get(ship).Position}, and the recording ends at {recording.EndPosition}.");
        Assert.Equal(0, Count(world, "(list_count (vehicle_riders transport))"));

        // It hangs there, and its ramp comes down, until the recording is killed.
        for (int i = 0; i < 300; i++)
        {
            world.Update();
        }

        Assert.True(world.Recordings.IsPlaying(ship));
        Assert.Equal(1, world.Vehicles.Get(ship).Hatch);
        Assert.True(Vector3.Distance(world.Objects.Get(ship).Position, recording.EndPosition) < 0.6f);
        Assert.Null(world.Evaluate("(recording_kill transport)").Error);
        Assert.False(world.Recordings.IsPlaying(ship));
    }

    /// <summary>
    /// What Tool's check-recordings says about the yard. A recording holds controls and
    /// not places, so if this fails, something the dropship meets on its way has changed,
    /// or its own tag has. Record the fly-in again in Builder, or undo the change. Like the
    /// replay baseline, it is only held to in Release: Debug builds may round differently.
    /// </summary>
    [Fact]
    public void TheYardsRecordings_StillEndWhereTheyDid()
    {
        using World world = Start();
        foreach (Engine.Core.Editor.RecordingResult result in Engine.Core.Editor.RecordingCheck.CheckAll(world.Level))
        {
            Assert.Null(result.Problem);
#if DEBUG
            Assert.True(result.Distance < 1, $"'{result.Name}' ends {result.Distance} m from where it did.");
#else
            Assert.True(result.IsGood, $"'{result.Name}' ends {result.Distance} m and {result.Angle} degrees from where it did.");
#endif
        }
    }

    [Fact]
    public void TheDropsGunner_ShootsAtTheDronesOnTheWayIn()
    {
        using World world = Start();
        for (int i = 0; i < 60; i++)
        {
            world.Update();
        }

        Assert.Null(world.Evaluate("(drones)").Error);
        Assert.Null(world.Evaluate("(wake drop)").Error);
        world.Update();
        DatumHandle ship = world.Bipeds.Get(world.Evaluate("(list_get (ai_actors gunners) 0)").Value.AsHandle).Vehicle;
        Assert.Equal(ship, world.Bipeds.Get(world.Evaluate("(list_get (ai_actors pilots) 0)").Value.AsHandle).Vehicle);
        DatumHandle gun = world.Vehicles.Get(ship).Weapon;
        Assert.False(gun.IsNone);
        bool hasFired = false;
        for (int i = 0; i < 1500 && !hasFired; i++)
        {
            world.Update();
            hasFired = world.State.Weapons.Get(world.Objects.Get(gun).Details).NextShot > 0;
        }

        Assert.True(hasFired, "The gunner never fired.");
    }

    [Fact]
    public void TheDrones_ComeOverTheWall_AndFightFromTheAir()
    {
        using World world = Start();
        Assert.Empty(world.Level.Scenario.FindWarnings());
        for (int i = 0; i < 60; i++)
        {
            world.Update();
        }

        Assert.Null(world.Evaluate("(drones)").Error);
        Assert.Equal(3, Count(world, "(ai_living_count drones)"));
        var drones = new DatumHandle[3];
        for (int i = 0; i < 3; i++)
        {
            drones[i] = world.Evaluate($"(list_get (ai_actors drones) {i})").Value.AsHandle;

            // They start low behind the wall, where it is between them and every firing position.
            Assert.True(world.Objects.Get(drones[i]).Position is { Y: < 2.5f, Z: < -28 }, $"A drone starts at {world.Objects.Get(drones[i]).Position}.");
        }

        // Each one that lives comes over the wall, by the flight hint, and takes a firing position in the air.
        int over = 0;
        bool someoneWasHurt = false;
        var isOver = new bool[3];
        for (int tick = 0; tick < 1200; tick++)
        {
            world.Update();
            for (int i = 0; i < 3; i++)
            {
                if (!isOver[i] && world.Bipeds.IsAlive(drones[i]) && world.Objects.Get(drones[i]).Position is { Y: > 3.5f, Z: > -24 }
                    && world.State.Actors.Items[world.Objects.Get(drones[i]).Details.Index].Position != 0)
                {
                    isOver[i] = true;
                    over++;
                }
            }

            foreach (DatumHandle details in world.State.Bipeds)
            {
                BipedData biped = world.State.Bipeds.Get(details);
                someoneWasHurt |= biped.Team == Team.Ally && biped.LastHurt > 0;
            }
        }

        Assert.True(over >= 2, $"{over} of the drones got over the wall.");
        Assert.True(someoneWasHurt, "The drones hit nobody.");
    }
}

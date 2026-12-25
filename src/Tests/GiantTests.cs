using System.Numerics;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Xunit.Abstractions;

namespace Tests;

/// <summary>
/// A giant: a machine big enough to fight on, which walks a path through a level, as
/// Halo 2's Scarab does. It is a platform that goes where its clip takes it and turns
/// as the clip turns it, carries whoever stands on it, and is a deck that actors
/// fight from. These use the walker level from the repository.
/// </summary>
public sealed class GiantTests(ITestOutputHelper report)
{
    private const float Degree = MathF.PI / 180;

    private static World Start() =>
        new(Level.Load(new TagLibrary(Path.Combine(Repository.Root, "tags"), TagTypes.Engine).Load("levels/walker.scenario")!), new ScriptLog());

    private static DatumHandle Find(World world, string name)
    {
        ScriptEvaluation found = world.Evaluate($"(list_get (ai_actors {name}) 0)");
        Assert.Null(found.Error);
        return found.Value.AsHandle;
    }

    private static DatumHandle Walker(World world)
    {
        foreach (DatumHandle details in world.State.Devices)
        {
            return world.State.Devices.Get(details).Object;
        }

        return DatumHandle.None;
    }

    [Fact]
    public void TheWalker_WalksItsPath_TurnsAsItGoes_AndCarriesEveryoneAboard()
    {
        using World world = Start();
        DatumHandle walker = Walker(world);
        var tag = (DeviceMachineTag)world.Objects.GetDefinition(walker);
        Vector3 home = world.Objects.Get(walker).Position;
        Assert.True(Frames.IsDeck(tag));
        Assert.Equal(walker, Frames.FindShip(world, world.Objects.Get(world.Player.Biped).Position));

        // With nobody on the ground to shoot them off it, this is only about the ride.
        Assert.Null(world.Evaluate("(ai_erase near)").Error);
        Assert.Null(world.Evaluate("(ai_erase far)").Error);

        // It sets off after two seconds and takes 75 more. Nobody touches the controls.
        int aboardAtTheTurn = 0;
        for (int i = 0; i < 80 * 60; i++)
        {
            world.Update(PlayerInput.From(Vector2.Zero, 0, 0, PlayerButtons.None));
            if (i == 45 * 60)
            {
                aboardAtTheTurn = CountAboard(world, walker);
            }
        }

        ObjectData body = world.Objects.Get(walker);
        Assert.Equal(1, world.Devices.Get(walker).Position);
        Assert.True(Vector3.Distance(home + new Vector3(26, 0, -36), body.Position) < 0.01f, $"It is at {body.Position}.");

        // It was facing north and now faces east: a quarter turn to its right.
        Vector3 ahead = Vector3.Transform(-Vector3.UnitZ, body.Rotation);
        Assert.True(Vector3.Distance(ahead, Vector3.UnitX) < 0.001f, $"It faces {ahead}.");

        // The player stood still the whole way, and is still on the deck, 36 meters on and round the corner.
        Vector3 player = world.Objects.Get(world.Player.Biped).Position;
        report.WriteLine($"The player ended at {player}, the walker at {body.Position}. {aboardAtTheTurn} were aboard at the turn and {CountAboard(world, walker)} at the end.");
        Assert.Equal(walker, Frames.FindShip(world, player));
        Assert.True(aboardAtTheTurn >= 2, $"{aboardAtTheTurn} were aboard half way.");
    }

    [Fact]
    public void SomeoneStandingStillOnItsDeck_IsStandingStill_HoweverFastItCarriesThem()
    {
        using World world = Start();
        DatumHandle walker = Walker(world);
        Assert.Null(world.Evaluate("(ai_erase near)").Error);
        Assert.Null(world.Evaluate("(ai_erase far)").Error);

        // Twenty seconds in, it is well under way.
        for (int i = 0; i < 20 * 60; i++)
        {
            world.Update(PlayerInput.From(Vector2.Zero, 0, 0, PlayerButtons.None));
        }

        Assert.InRange(world.Devices.Get(walker).Speed, 0.005f, 1);
        int checkedCount = 0;
        foreach (DatumHandle details in world.State.Bipeds)
        {
            BipedData biped = world.State.Bipeds.Get(details);
            if (biped.IsDead)
            {
                continue;
            }

            // Carried along at the walker's pace, and going nowhere over its deck. So it plays its idle clip, not
            // its run, and makes no sound of steps.
            checkedCount++;
            float carried = new Vector2(biped.Velocity.X, biped.Velocity.Z).Length();
            float walking = new Vector2(biped.Walking.X, biped.Walking.Z).Length();
            report.WriteLine($"Carried at {carried:F2} m a second, walking at {walking:F2}: {Engine.Core.Editor.LevelEditor.DescribeClips(world, biped.Object)}");
            Assert.True(carried > 0.5f, $"It should be carried along: {carried}.");
            Assert.True(walking < 0.2f, $"It should not be walking: {walking}.");
            Assert.Contains("idle", Engine.Core.Editor.LevelEditor.DescribeClips(world, biped.Object), StringComparison.Ordinal);
        }

        Assert.Equal(3, checkedCount);

        // Nobody's feet came down in the last second, so no footstep was made.
        int steps = 0;
        for (int i = 0; i < 60; i++)
        {
            world.Update(PlayerInput.From(Vector2.Zero, 0, 0, PlayerButtons.None));
            foreach (DatumHandle handle in world.Objects)
            {
                ObjectData made = world.Objects.Get(handle);
                steps += made.Type == ObjectType.EffectInstance && world.State.Effects.Get(made.Details).Start == world.Tick - 1 ? 1 : 0;
            }
        }

        Assert.Equal(0, steps);
    }

    private static int CountAboard(World world, DatumHandle walker)
    {
        int count = 0;
        foreach (DatumHandle details in world.State.Bipeds)
        {
            BipedData biped = world.State.Bipeds.Get(details);
            count += !biped.IsDead && Frames.FindShip(world, world.Objects.Get(biped.Object).Position) == walker ? 1 : 0;
        }

        return count;
    }

    [Fact]
    public void ThoseAboard_FightFromThePositionsOnItsDeck_WhichGoWhereItGoes()
    {
        using World world = Start();
        DatumHandle walker = Walker(world);
        Encounter crew = world.Level.Scenario.Encounters[0];
        int placement = world.Level.FindShip(crew.FiringPositions[0]);
        Assert.True(placement >= 0, "The crew's firing positions should ride on the walker.");
        Assert.Equal(-1, world.Level.FindShip(world.Level.Scenario.Encounters[1].FiringPositions[0]));
        Vector3 before = world.At(crew.FiringPositions[0]);
        Vector3 local = Vector3.Transform(before - world.Objects.Get(walker).Position, Quaternion.Conjugate(world.Objects.Get(walker).Rotation));

        bool tookAPosition = false;
        bool hurtSomeone = false;
        float least = float.MaxValue;
        for (int i = 0; i < 60 * 60; i++)
        {
            world.Update(PlayerInput.From(Vector2.Zero, 0, 0, PlayerButtons.None));
            foreach (ref readonly Engine.Core.Actors.ActorData actor in world.State.Actors.Items)
            {
                if (actor.IsActive && actor.Encounter == 1 && actor.Position != 0)
                {
                    tookAPosition = true;
                }
            }

            foreach (DatumHandle details in world.State.Bipeds)
            {
                BipedData biped = world.State.Bipeds.Get(details);
                if (biped.Team == Team.Enemy)
                {
                    least = Math.Min(least, biped.Health + biped.Shield);
                    hurtSomeone |= biped.IsDead || biped.Shield < 0.99f * ((BipedTag)world.Objects.GetDefinition(biped.Object)).Shield;
                }
            }
        }

        // A position on the deck is where it was on the deck, wherever the deck has got to and however it has turned.
        ObjectData body = world.Objects.Get(walker);
        Assert.True(Vector3.Distance(body.Position + Vector3.Transform(local, body.Rotation), world.At(crew.FiringPositions[0])) < 0.001f);
        Assert.True(Vector3.Distance(before, world.At(crew.FiringPositions[0])) > 10);
        report.WriteLine($"Took a position: {tookAPosition}. Hurt someone: {hurtSomeone}. The weakest enemy has {least}.");
        Assert.True(tookAPosition, "The crew should fight from positions on the deck.");
        Assert.True(hurtSomeone, "Someone on the ground should have been shot at from the deck, or the other way about.");
    }

    [Fact]
    public void TheWalkerLevel_GoesTheSameWayFromASnapshot()
    {
        using World world = Start();
        using World other = Start();
        for (int i = 0; i < 1500; i++)
        {
            world.Update();
        }

        var save = new byte[world.SnapshotSize];
        world.Save(save);
        for (int i = 0; i < 900; i++)
        {
            world.Update();
        }

        Assert.True(other.TryRestore(save));
        for (int i = 0; i < 900; i++)
        {
            other.Update();
        }

        Assert.Equal(world.Checksum(), other.Checksum());
        _ = Degree;
    }
}

/// <summary>
/// The parts a giant is made of, each by itself: a platform that turns along its
/// path, a script that sets its pace, and a deck. The level is a floor and a platform
/// three meters square.
/// </summary>
public sealed class GiantPartsTests : IDisposable
{
    private readonly TestLevel _level = new();

    public GiantPartsTests()
    {
        // Six meters north, turning a quarter turn to its right as it goes.
        _level.Write("turns.animation_graph", """
            {
              "tag": "animation_graph", "version": 1,
              "animations": [ { "name": "device position" }, { "name": "on" } ], "device_position": 0,
              "device_path": [ { "offset": [0, 0, 0] }, { "offset": [0, 0, -3], "rotation": [-45, 0, 0] }, { "offset": [0, 0, -6], "rotation": [-90, 0, 0] } ],
              "device_tracks": [ { "name": "on", "animation": 1, "points": [ { "offset": [0, 0, 0] }, { "offset": [0, 0, -4] } ] } ]
            }
            """);
        Write("turner", "\"early_mover\"", ", \"animation_graph\": \"turns.animation_graph\"");
        Write("lift", "\"early_mover\"", ", \"travel\": [0, 0, -6]");
        Write("deck", "\"early_mover\", \"deck\"", ", \"travel\": [0, 0, -6]");

        // A deck three meters up on one leg, which reaches down to the floor under its middle.
        _level.Write("squeeze.damage_effect", """{ "tag": "damage_effect", "version": 2, "damage_lower_bound": 0.5, "damage_upper_bound": [0.5, 0.5] }""");
        Write("legged", "\"early_mover\"", """
            , "travel": [0, 0, -6], "crush_damage": "squeeze.damage_effect",
            "collision_boxes": [ { "name": "leg", "position": [0, -1.5, 0], "size": [0.6, 2.6, 0.6] } ]
            """);
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "health": 100, "shield": 0 }""");
        _level.Write("soldier.biped", """{ "tag": "biped", "version": 1, "default_team": "ally" }""");
        _level.Write("mind.actor", """{ "tag": "actor", "version": 1, "max_vision_distance": 0, "hearing_distance": 0, "idle_facing_range": 0 }""");
        _level.Write("soldier.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "mind.actor", "unit": "soldier.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    private void Write(string name, string flags, string extra) => _level.Write(name + ".device_machine", $$"""
        {
          "tag": "device_machine", "version": 1, "machine_type": "platform", "size": [3, 0.4, 3],
          "machine_flags": [{{flags}}], "position_transition_time": 2, "position_acceleration_time": 0.4{{extra}}
        }
        """);

    private (World World, DatumHandle Machine) Start(string kind, Vector3 player, float top = 0.4f)
    {
        int index = _level.Place("machines", kind + ".device_machine", new Vector3(0, top - 0.2f, 0), "lift");
        _level.SetElement("machines", index, "flags", MachinePlacementFlags.DoesNotOperateAutomatically);
        _level.SetPlayer("player.biped", player);
        World world = _level.Start();
        Run(world, 30);
        return (world, _level.FindHandle(world, "lift"));
    }

    private static void Run(World world, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update();
        }
    }

    private static void Tell(World world, string script) => Assert.Null(world.Evaluate(script).Error);

    private static Vector3 Ahead(World world, DatumHandle handle) => Vector3.Transform(-Vector3.UnitZ, world.Objects.Get(handle).Rotation);

    // ---- Turning ----

    [Fact]
    public void APlatformWhosePathTurns_TurnsAsItGoes_AndCarriesItsRiderRound()
    {
        // The player stands a meter ahead of its middle.
        (World world, DatumHandle machine) = Start("turner", new Vector3(0, 0.5f, -1));
        Assert.True(Vector3.Distance(Ahead(world, machine), -Vector3.UnitZ) < 0.001f);
        Tell(world, "(device_set_position lift 1)");
        Run(world, 60);
        Assert.Equal(0.5f, world.Devices.Get(machine).Position, 0.05f);
        Assert.True(Vector3.Dot(Ahead(world, machine), Vector3.Normalize(new Vector3(1, 0, -1))) > 0.99f, $"Half way, it faces {Ahead(world, machine)}.");
        Run(world, 90);

        // Six meters on and facing east. Whoever stood ahead of its middle is now to the east of it, since ahead is east.
        Vector3 place = world.Objects.Get(machine).Position;
        Assert.True(Vector3.Distance(place, new Vector3(0, 0.2f, -6)) < 0.001f, $"It is at {place}.");
        Assert.True(Vector3.Distance(Ahead(world, machine), Vector3.UnitX) < 0.001f, $"It faces {Ahead(world, machine)}.");
        Vector3 rider = world.Objects.Get(world.Player.Biped).Position - place;
        Assert.True(Vector3.Distance(new Vector3(rider.X, 0, rider.Z), new Vector3(1, 0, 0)) < 0.35f, $"The rider is {rider} from its middle.");

        // And back again, turning the other way.
        Tell(world, "(device_set_position lift 0)");
        Run(world, 150);
        Assert.True(Vector3.Distance(Ahead(world, machine), -Vector3.UnitZ) < 0.001f);
        Assert.True(Vector3.Distance(world.Objects.Get(machine).Position, new Vector3(0, 0.2f, 0)) < 0.001f);
    }

    [Fact]
    public void OneThatIsMovedPartWayAlong_TakesItsHomeWithIt_TurnAndAll()
    {
        (World world, DatumHandle machine) = Start("turner", new Vector3(8, 0, 8));
        Tell(world, "(device_set_position_immediate lift 1)");
        Run(world, 2);

        // Picked up at the end of its path and put down somewhere else, facing south.
        Quaternion south = Quaternion.CreateFromYawPitchRoll(MathF.PI, 0, 0);
        world.Objects.SetTransform(machine, new Vector3(20, 0.2f, 20), south);
        Run(world, 2);
        Assert.True(Vector3.Distance(world.Objects.Get(machine).Position, new Vector3(20, 0.2f, 20)) < 0.001f);
        Assert.True(Vector3.Distance(Ahead(world, machine), Vector3.UnitZ) < 0.001f);

        // Its start is then six meters back the way it came, and a quarter turn back: it came from the west, facing west... which is north turned as it was.
        Tell(world, "(device_set_position_immediate lift 0)");
        Run(world, 2);
        Vector3 back = world.Objects.Get(machine).Position;
        Assert.Equal(6, Vector3.Distance(back, new Vector3(20, 0.2f, 20)), 0.001f);
        Assert.True(MathF.Abs(Vector3.Dot(Ahead(world, machine), Vector3.UnitZ)) < 0.001f, $"At its start it faces {Ahead(world, machine)}.");
        Assert.True(Vector3.Dot(Vector3.Normalize(new Vector3(20, 0.2f, 20) - back), Ahead(world, machine)) > 0.999f, "It should set off the way it faces.");
    }

    // ---- A pace set by a script ----

    [Fact]
    public void AScript_CanSendAMachineSomewhereOverATimeOfItsOwn()
    {
        // The tag says two seconds for the whole way. The script says six, with one to get going and one to stop.
        (World world, DatumHandle machine) = Start("lift", new Vector3(8, 0, 8));
        Tell(world, "(device_animate_position lift 1 6 1 1 false)");
        Run(world, 180);
        Assert.Equal(0.5f, world.Devices.Get(machine).Position, 0.02f);
        Run(world, 150);
        Assert.True(world.Devices.Get(machine).Position < 1, "It should not be there before its time.");
        Run(world, 40);
        Assert.Equal(1, world.Devices.Get(machine).Position);

        // The pace was for that move alone. Sent back in the ordinary way, it takes its tag's two seconds.
        Tell(world, "(device_set_position lift 0)");
        Run(world, 125);
        Assert.Equal(0, world.Devices.Get(machine).Position);

        // Part of the way, in the time given for that part.
        Tell(world, "(device_animate_position lift 0.25 3 0 0 false)");
        Run(world, 90);
        Assert.True(world.Devices.Get(machine).Position < 0.25f);
        Run(world, 95);
        Assert.Equal(0.25f, world.Devices.Get(machine).Position);

        // Something that is not a machine is said so, and nothing breaks.
        _ = world.Evaluate("(device_animate_position nothing 1 1 0 0 false)");
    }

    // ---- Tracks ----

    [Fact]
    public void AScript_CanHaveItGoByAnotherOfItsClips_FromWhereItStands()
    {
        (World world, DatumHandle machine) = Start("turner", new Vector3(8, 0, 8));
        Tell(world, "(device_set_position_immediate lift 1)");
        Run(world, 2);
        Assert.True(Vector3.Distance(world.Objects.Get(machine).Position, new Vector3(0, 0.2f, -6)) < 0.001f);

        // Its second clip is four meters straight ahead. It faces east by now, so ahead is east. Choosing the clip moves nothing.
        Assert.True(world.Evaluate("""(device_set_position_track lift "on" 0)""").Value.AsBoolean);
        Run(world, 2);
        Assert.Equal(0, world.Devices.Get(machine).Position);
        Assert.True(Vector3.Distance(world.Objects.Get(machine).Position, new Vector3(0, 0.2f, -6)) < 0.001f);
        Assert.True(Vector3.Distance(Ahead(world, machine), Vector3.UnitX) < 0.001f);
        Tell(world, "(device_set_position lift 1)");
        Run(world, 150);
        Vector3 place = world.Objects.Get(machine).Position;
        Assert.True(Vector3.Distance(place, new Vector3(4, 0.2f, -6)) < 0.001f, $"It is at {place}.");
        Assert.True(Vector3.Distance(Ahead(world, machine), Vector3.UnitX) < 0.001f);

        // Its first clip again, from here: six meters on, turning another quarter turn, so it ends facing south.
        Assert.True(world.Evaluate("""(device_set_position_track lift "device position" 0)""").Value.AsBoolean);
        Tell(world, "(device_set_position lift 1)");
        Run(world, 150);
        place = world.Objects.Get(machine).Position;
        Assert.True(Vector3.Distance(place, new Vector3(10, 0.2f, -6)) < 0.001f, $"It is at {place}.");
        Assert.True(Vector3.Distance(Ahead(world, machine), Vector3.UnitZ) < 0.001f, $"It faces {Ahead(world, machine)}.");

        // A clip it does not have is refused, and so is anything that is not a platform.
        Assert.False(world.Evaluate("""(device_set_position_track lift "sideways" 0)""").Value.AsBoolean);
        Assert.True(Vector3.Distance(world.Objects.Get(machine).Position, place) < 0.001f);

        // What is drawn is the clip it is going by.
        var graph = (AnimationGraphTag)_level.FindTag("turns.animation_graph").Tag;
        Assert.Equal(1, Engine.Core.Rendering.Poser.FindDevicePlaying(graph, 0.5f, 1).Animation);
        Assert.Equal(0, Engine.Core.Rendering.Poser.FindDevicePlaying(graph, 0.5f).Animation);
    }

    // ---- Legs ----

    [Fact]
    public void ALeg_IsSolid_ToShotsAndToPeople_AndShovesWhoeverIsInItsWay()
    {
        // The deck is overhead, and its leg stands on the floor at the middle. The player is three meters north of it.
        (World world, DatumHandle machine) = Start("legged", new Vector3(0, 0, -3), top: 3);
        RayHit? shot = RayCaster.Cast(world, new Vector3(-5, 1, 0), Vector3.UnitX, 20, RayTarget.Solid);
        Assert.Equal(machine, shot!.Value.Handle);
        Assert.Equal(4.7f, shot.Value.Distance, 0.01f);
        Assert.Null(RayCaster.Cast(world, new Vector3(-5, 1, 1), Vector3.UnitX, 20, RayTarget.Solid));
        Assert.Equal(MaterialType.ThickMetal, MaterialFinder.Find(world, shot.Value));

        // It sets off north. The leg comes up behind the player and pushes them along in front of it, unhurt.
        Tell(world, "(device_set_position lift 1)");
        Run(world, 150);
        float leg = world.Objects.Get(machine).Position.Z;
        float player = world.Objects.Get(world.Player.Biped).Position.Z;
        Assert.Equal(-6, leg, 0.001f);
        Assert.True(player < leg - 0.5f, $"The player is at {player} and the leg at {leg}.");
        Assert.Equal(100, world.Bipeds.Get(world.Player.Biped).Health);
    }

    [Fact]
    public void SomeoneALegPinsAgainstAWall_IsCaught_AsByAnyPlatform()
    {
        // A wall across the way, a meter and a half beyond the player.
        _level.Place("scenery", "wall.scenery", new Vector3(0, 15, -5), "wall", new Vector3(90, 0, 0));
        (World world, DatumHandle machine) = Start("legged", new Vector3(0, 0, -3), top: 3);
        Tell(world, "(device_set_position lift 1)");
        Run(world, 240);
        BipedData caught = world.Bipeds.Get(world.Player.Biped);
        Assert.True(caught.Health < 100, "It should have hurt whoever it pinned.");
        Assert.True(world.Devices.Get(machine).Position < 1 || caught.IsDead, "It should hold still while someone is caught.");
    }

    [Fact]
    public void SomeoneOnFoot_WalksRoundALeg_ThatIsInTheirWay()
    {
        // The leg stands at the middle. Someone is sent from one side of it straight to the other.
        _level.Place("actors", "soldier.actor_variant", new Vector3(-5, 0.97f, 0), "walker");
        int index = _level.Place("machines", "legged.device_machine", new Vector3(0, 2.8f, 0), "lift");
        _level.SetElement("machines", index, "flags", MachinePlacementFlags.DoesNotOperateAutomatically);
        _level.GeneratePathfinding();
        _level.SetPlayer("player.biped", new Vector3(8, 0, 8));
        World world = _level.Start();
        Run(world, 30);
        DatumHandle soldier = _level.FindHandle(world, "walker");
        Assert.True(world.Navigation.WalkTo(soldier, new Vector3(5, 0, 0)));
        (float aside, float nearest) = (0, float.MaxValue);
        for (int i = 0; i < 600 && world.Navigation.Get(soldier).State == WalkState.Walking; i++)
        {
            Run(world, 1);
            Vector3 place = world.Objects.Get(soldier).Position;
            aside = Math.Max(aside, MathF.Abs(place.Z));
            nearest = Math.Min(nearest, new Vector2(place.X, place.Z).Length());
        }

        // It got there, went well to one side to do it, and never squeezed against the leg.
        Assert.Equal(WalkState.Arrived, world.Navigation.Get(soldier).State);
        Assert.True(aside > 0.6f, $"It strayed only {aside} m to the side, came within {nearest} m, and ended at {world.Objects.Get(soldier).Position} after {world.Tick} ticks.");
        // Sliding along the leg would bring it to 0.65 m from the middle: its own half width and the leg's. It keeps further off.
        Assert.True(nearest > 0.75f, $"It came within {nearest} m of the middle of the leg.");
    }

    // ---- A deck ----

    [Theory]
    [InlineData("deck", true)]
    [InlineData("lift", false)]
    public void ADeck_IsSomewhereToFightFrom_AndNotALift(string kind, bool isDeck)
    {
        // Three meters up, with nowhere to step on or off: no use as a lift, which the bake says of one that is meant as a lift.
        int index = _level.Place("machines", kind + ".device_machine", new Vector3(0, 2.8f, 0), "lift");
        _level.SetElement("machines", index, "flags", MachinePlacementFlags.DoesNotOperateAutomatically);
        Assert.Equal(isDeck, _level.GeneratePathfinding().Count == 0);
        _level.SetPlayer("player.biped", new Vector3(0, 3.1f, 0));
        World world = _level.Start();
        Run(world, 30);
        DatumHandle machine = _level.FindHandle(world, "lift");
        Vector3 player = world.Objects.Get(world.Player.Biped).Position;
        Assert.Equal(isDeck ? machine : DatumHandle.None, Frames.FindShip(world, player));
        Assert.Equal(isDeck, world.Level.HasShips);

        // Either way, a place on it is kept as a place on it.
        Assert.Equal(machine, world.Keep(player).Frame);
    }
}

using System.Numerics;
using Engine.Core.Actors;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// Crouching, and actors that melee. A crouched biped is slower, its eyes are
/// lower and it is a smaller thing to hit. Actors crouch when their tag says to,
/// and run at an enemy that comes within their rank's melee range and strike.
/// </summary>
public sealed class CrouchAndMeleeTests : IDisposable
{
    private const float HalfHeight = 0.95f;

    private readonly TestLevel _level = new();

    public CrouchAndMeleeTests()
    {
        _level.Write("slug.damage_effect", """{ "tag": "damage_effect", "version": 1, "damage": 5 }""");
        _level.Write("slug.projectile", """{ "tag": "projectile", "version": 1, "speed": 120, "impact_damage": "slug.damage_effect" }""");
        _level.Write("rifle.weapon", """{ "tag": "weapon", "version": 1, "projectile": "slug.projectile", "error_angle": [0, 0] }""");
        _level.Write("bash.damage_effect", """
            { "tag": "damage_effect", "version": 2, "damage_lower_bound": 20, "damage_upper_bound": [30, 30] }
            """);
        _level.Write("player.biped", """
            {
              "tag": "biped", "version": 1, "health": 1000, "shield": 0, "weapon": "rifle.weapon",
              "crouching_height": 1.2, "crouching_eye_height": 1.0, "crouch_speed": 2, "crouch_transition_time": 0.2
            }
            """);
        _level.Write("stiff.biped", """{ "tag": "biped", "version": 1, "crouching_height": 0 }""");
        _level.Write("soldier.biped", """
            { "tag": "biped", "version": 1, "default_team": "enemy", "health": 100, "shield": 100, "melee_damage": "bash.damage_effect" }
            """);
        _level.Write("friend.biped", """{ "tag": "biped", "version": 1, "default_team": "ally", "health": 100000, "shield": 0 }""");
        foreach ((string name, string extra) in new[]
        {
            ("plain", ""), ("wary", ", \"defensive_crouch_type\": \"any_target\""), ("hurt", ", \"defensive_crouch_type\": \"danger\""),
            ("guard", ", \"flags\": [\"crouch_when_guarding\"]"), ("polite", ", \"flags\": [\"crouch_when_in_line_of_fire\"]"),
            ("leaper", ", \"melee_leap_range\": [3, 7], \"melee_leap_velocity\": 7, \"melee_leap_chance\": 1, \"melee_leap_ballistic\": 1"),
            ("runner", ", \"melee_leap_range\": [3, 7], \"melee_leap_velocity\": 7, \"melee_leap_chance\": 0, \"melee_leap_ballistic\": 1"),
            ("closer", ", \"melee_fudge_factor\": 0.5"),
        })
        {
            _level.Write(name + ".actor", $$"""
                {
                  "tag": "actor", "version": 1, "max_vision_distance": 40, "central_vision_angle": 360, "max_vision_angle": 360,
                  "peripheral_vision_angle": 360, "hearing_distance": 0, "combat_perception_time": 0.1, "guard_perception_time": 0.1,
                  "non_combat_perception_time": 0.1, "idle_facing_range": 0, "melee_attack_delay": 1, "melee_charge_time": 3{{extra}}
                }
                """);
        }

        Variant("plain", "plain", "soldier", "");
        Variant("wary", "wary", "soldier", "");
        Variant("hurt", "hurt", "soldier", "");
        Variant("brawler", "plain", "soldier", ", \"melee_range\": 6, \"melee_abort_range\": 10");
        Variant("leaper", "leaper", "soldier", ", \"melee_range\": 8, \"melee_abort_range\": 12");
        Variant("runner", "runner", "soldier", ", \"melee_range\": 8, \"melee_abort_range\": 12");
        Variant("closer", "closer", "soldier", ", \"melee_range\": 6, \"melee_abort_range\": 10");
        Variant("guard", "guard", "friend", "");
        Variant("polite", "polite", "friend", "");
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    private void Variant(string name, string actor, string biped, string extra) => _level.Write(name + ".actor_variant", $$"""
        {
          "tag": "actor_variant", "version": 1, "actor_definition": "{{actor}}.actor", "unit": "{{biped}}.biped",
          "flags": ["cannot_use_ranged_weapons"]{{extra}}
        }
        """);

    private World Start(Vector3? player = null, string biped = "player")
    {
        _level.SetPlayer(biped + ".biped", player ?? Vector3.Zero);
        _level.GeneratePathfinding();
        World world = _level.Start();
        Run(world, 30);
        return world;
    }

    private static void Run(World world, int ticks, PlayerInput input = default)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(input);
        }
    }

    private static PlayerInput Input(PlayerButtons buttons, float forward = 0) => PlayerInput.From(new Vector2(0, forward), 0, 0, buttons);

    private static BipedData Player(World world) => world.Bipeds.Get(world.Player.Biped);

    private static DatumHandle First(World world, string ai) => world.Evaluate($"(list_get (ai_actors {ai}) 0)").Value.AsHandle;

    // ---- The player ----

    [Fact]
    public void HoldingCrouch_TakesABipedDown_AndLettingGoBringsItUp()
    {
        World world = Start();
        var tag = (BipedTag)world.Objects.GetDefinition(world.Player.Biped);
        float standing = BipedSystem.FindEyeOffset(Player(world), tag);
        Assert.Equal(BipedSystem.EyeOffset(tag), standing);

        // Down over a fifth of a second.
        Run(world, 6, Input(PlayerButtons.Crouch));
        Assert.InRange(Player(world).Crouch, 0.4f, 0.6f);
        Assert.False(BipedSystem.IsCrouching(Player(world)) && Player(world).Crouch < 0.5f);
        Run(world, 10, Input(PlayerButtons.Crouch));
        Assert.Equal(1, Player(world).Crouch);
        Assert.True(BipedSystem.IsCrouching(Player(world)));

        // Its eyes are where its tag says, and it is the height its tag says.
        Assert.Equal(standing - 0.7f, BipedSystem.FindEyeOffset(Player(world), tag), 3);
        Assert.Equal(1.2f / 1.9f, BipedSystem.FindHeightShare(Player(world), tag), 3);

        // And up again.
        Run(world, 12);
        Assert.Equal(0, Player(world).Crouch, 3);
    }

    [Fact]
    public void Crouched_ItIsSlower()
    {
        World world = Start();
        Run(world, 60, Input(PlayerButtons.None, 1));
        float running = Player(world).Velocity.Length();
        Run(world, 60, Input(PlayerButtons.Crouch, 1));
        float creeping = Player(world).Velocity.Length();
        Assert.Equal(5.5f, running, 1);
        Assert.Equal(2, creeping, 1);
    }

    [Fact]
    public void Crouched_ItIsASmallerThingToHit()
    {
        World world = Start();
        var over = new Vector3(-6, 1.6f, 0);
        var low = new Vector3(-6, 0.6f, 0);
        Assert.NotNull(RayCaster.Cast(world, over, Vector3.UnitX, 12, RayTarget.Solid));
        Run(world, 20, Input(PlayerButtons.Crouch));

        // What would have hit its head goes over it. Its legs are where they were.
        Assert.Null(RayCaster.Cast(world, over, Vector3.UnitX, 12, RayTarget.Solid));
        Assert.NotNull(RayCaster.Cast(world, low, Vector3.UnitX, 12, RayTarget.Solid));
    }

    /// <summary>A beam across the way ahead, 3 m deep, with 1.55 m under it: less than the player stands and more than it crouches.</summary>
    private World StartAtABeam()
    {
        _level.Write("beam.scenery", """{ "tag": "scenery", "version": 1, "size": [8, 1, 3] }""");
        _level.Place("scenery", "beam.scenery", new Vector3(0, 2.05f, -4));
        return Start();
    }

    private static float Along(World world) => world.Objects.Get(world.Player.Biped).Position.Z;

    [Fact]
    public void Crouched_ItGetsUnderWhatItCouldNotWalkUnder()
    {
        World world = StartAtABeam();

        // Standing, it is stopped at the beam's near edge.
        Run(world, 180, Input(PlayerButtons.None, 1));
        Assert.InRange(Along(world), -2.5f, -1.5f);

        // Crouched, it goes under and out the far side.
        Run(world, 240, Input(PlayerButtons.Crouch, 1));
        Assert.True(Along(world) < -6, $"It got to {Along(world)}.");
    }

    [Fact]
    public void UnderSomethingLow_ItStaysDownUntilThereIsRoomToStand()
    {
        World world = StartAtABeam();
        Run(world, 100, Input(PlayerButtons.Crouch, 1));
        Assert.InRange(Along(world), -5, -3);

        // The button is let go, and it stays as it is.
        Run(world, 30);
        Assert.Equal(1, Player(world).Crouch);
        Assert.True(BipedSystem.IsCrouching(Player(world)));

        // It creeps out from under, and stands by itself.
        Run(world, 150, Input(PlayerButtons.None, 1));
        Assert.True(Along(world) < -6, $"It got to {Along(world)}.");
        Assert.Equal(0, Player(world).Crouch);
    }

    [Fact]
    public void ItsShapeGoesByHowFarDownItIs_SoARestoreCarriesOnTheSame()
    {
        World world = StartAtABeam();
        var standing = new byte[world.SnapshotSize];
        world.Save(standing);
        Run(world, 100, Input(PlayerButtons.Crouch, 1));
        ulong under = world.Checksum();
        var crouched = new byte[world.SnapshotSize];
        world.Save(crouched);
        Run(world, 150, Input(PlayerButtons.None, 1));
        ulong beyond = world.Checksum();

        // From standing in the open, back to crouched under the beam.
        Assert.True(world.TryRestore(crouched));
        Run(world, 150, Input(PlayerButtons.None, 1));
        Assert.Equal(beyond, world.Checksum());

        // And from crouched under the beam, back to standing in the open.
        Assert.True(world.TryRestore(crouched));
        Assert.True(world.TryRestore(standing));
        Run(world, 100, Input(PlayerButtons.Crouch, 1));
        Assert.Equal(under, world.Checksum());
    }

    [Fact]
    public void ABipedWhoseTagSaysItCannot_DoesNotCrouch()
    {
        World world = Start(biped: "stiff");
        Run(world, 30, Input(PlayerButtons.Crouch));
        Assert.Equal(0, Player(world).Crouch);
    }

    // ---- Actors ----

    [Theory]
    [InlineData("wary", true)]
    [InlineData("plain", false)]
    public void AnActorThatCrouchesAtAnyTarget_DoesSoWhenItSeesAnEnemy(string kind, bool crouches)
    {
        _level.AddSquad("foes", "one", kind + ".actor_variant", [(new Vector3(0, HalfHeight, -12), 0f)]);
        World world = Start();
        Run(world, 240);
        Assert.Equal(crouches, BipedSystem.IsCrouching(world.Bipeds.Get(First(world, "foes"))));
    }

    [Fact]
    public void AnActorThatCrouchesFromDanger_StaysDownForAWhileAfterItIsHurt()
    {
        _level.AddSquad("foes", "one", "hurt.actor_variant", [(new Vector3(0, HalfHeight, -30), 0f)]);
        World world = Start(player: new Vector3(40, 0, 40));
        DatumHandle soldier = First(world, "foes");
        Run(world, 60);
        Assert.False(BipedSystem.IsCrouching(world.Bipeds.Get(soldier)));
        world.Bipeds.Hurt(soldier, new DamageHit { Amount = 5 });
        Run(world, 30);
        Assert.True(BipedSystem.IsCrouching(world.Bipeds.Get(soldier)));
        Run(world, 240);
        Assert.False(BipedSystem.IsCrouching(world.Bipeds.Get(soldier)));
    }

    [Fact]
    public void AnActorThatCrouchesOnGuard_StandsToWalk()
    {
        _level.AddSquad("friends", "one", "guard.actor_variant", [(new Vector3(6, HalfHeight, 0), 0f)],
            ("initial_state", SquadState.Alert), ("return_state", SquadState.Alert));
        World world = Start();
        DatumHandle friend = First(world, "friends");
        Run(world, 60);
        Assert.True(BipedSystem.IsCrouching(world.Bipeds.Get(friend)));

        // Sent somewhere, it gets up and goes.
        Assert.True(world.Navigation.WalkTo(friend, new Vector3(6, 0, -10)));
        Run(world, 40);
        Assert.False(BipedSystem.IsCrouching(world.Bipeds.Get(friend)));
    }

    [Fact]
    public void AFriendInThePlayersLineOfFire_CrouchesWhileThePlayerShoots()
    {
        _level.AddSquad("friends", "one", "polite.actor_variant", [(new Vector3(0, HalfHeight, -6), 0f)]);
        World world = Start();
        DatumHandle friend = First(world, "friends");
        Run(world, 60);
        Assert.False(BipedSystem.IsCrouching(world.Bipeds.Get(friend)));

        // The player looks straight at it and fires. It gets down, and the shots that follow go over it.
        Run(world, 60, Input(PlayerButtons.Fire));
        Assert.True(BipedSystem.IsCrouching(world.Bipeds.Get(friend)));
        float health = world.Bipeds.Get(friend).Health;
        Run(world, 60, PlayerInput.From(Vector2.Zero, 0, 0.12f, PlayerButtons.Fire));
        Assert.Equal(health, world.Bipeds.Get(friend).Health);

        // A while after the shooting stops, it stands.
        Run(world, 120);
        Assert.False(BipedSystem.IsCrouching(world.Bipeds.Get(friend)));
    }

    [Theory]
    [InlineData("brawler", true)]
    [InlineData("plain", false)]
    public void AnActorWithAMeleeRange_RunsAtAnEnemyThatComesWithinIt_AndStrikes(string kind, bool strikes)
    {
        _level.AddSquad("foes", "one", kind + ".actor_variant", [(new Vector3(0, HalfHeight, -5), 0f)]);
        World world = Start();
        float before = Player(world).Health;
        Run(world, 300);
        if (strikes)
        {
            // Twenty to thirty a blow, with a second between them, and it is right on top of the player.
            Assert.True(Player(world).Health <= before - 40, $"The player has {Player(world).Health} of {before}.");
            Assert.True(Vector3.Distance(world.Objects.Get(First(world, "foes")).Position, world.Objects.Get(world.Player.Biped).Position) < 2.5f);
        }
        else
        {
            Assert.Equal(before, Player(world).Health);
        }
    }

    [Fact]
    public void AnEnemyStandingOnACrate_IsComeUpAfter()
    {
        // The player is on a crate too heavy to shove, and the brawler starts on the ground.
        _level.Write("box.crate", """{ "tag": "crate", "version": 1, "size": [3, 1, 3], "mass": 90000 }""");
        _level.Place("crates", "box.crate", new Vector3(0, 0.5f, 0));
        _level.AddSquad("foes", "one", "brawler.actor_variant", [(new Vector3(0, HalfHeight, -5.5f), 0f)]);
        World world = Start(new Vector3(0, 1, 0));
        float before = Player(world).Health;
        DatumHandle foe = First(world, "foes");
        int up = -1;
        for (int i = 0; i < 300 && up < 0; i++)
        {
            world.Update();
            up = world.Objects.Get(foe).Position.Y - HalfHeight > 0.9f && world.Bipeds.Get(foe).IsOnGround != 0 ? i : -1;
        }

        // It makes for the side of the crate and jumps, with no time spent pushing at it first.
        Assert.True(up is >= 0 and < 150, $"It was up there after {up} ticks.");
        Run(world, 200);
        Assert.True(Player(world).Health <= before - 20, $"The player has {Player(world).Health} of {before}.");
    }

    [Theory]
    [InlineData("leaper", true)]
    [InlineData("runner", false)]
    public void AnActorThatLeaps_LeavesTheGroundForItsEnemy_AndOneWhoseChanceIsNoughtRuns(string kind, bool leaps)
    {
        _level.AddSquad("foes", "one", kind + ".actor_variant", [(new Vector3(0, HalfHeight, -6), 0f)]);
        World world = Start();
        DatumHandle soldier = First(world, "foes");
        float before = Player(world).Health;
        (float highest, bool wasInAir, float nearestInAir) = (0, false, float.MaxValue);
        for (int i = 0; i < 300; i++)
        {
            world.Update();
            if (!world.Objects.Exists(soldier))
            {
                break;
            }

            Vector3 place = world.Objects.Get(soldier).Position;
            highest = Math.Max(highest, place.Y);
            if (world.Actors.Get(soldier).MeleeLeap == MeleeLeap.InAir)
            {
                wasInAir = true;
                nearestInAir = Math.Min(nearestInAir, Vector3.Distance(place, world.Objects.Get(world.Player.Biped).Position));
            }
        }

        // Either way it gets its blows in.
        Assert.True(Player(world).Health <= before - 20, $"The player has {Player(world).Health} of {before}.");
        Assert.Equal(leaps, wasInAir);
        if (leaps)
        {
            // Well clear of the ground, and it came down on the player and not short of them.
            Assert.InRange(highest, HalfHeight + 0.3f, HalfHeight + 3);
            Assert.InRange(nearestInAir, 0, 2.5f);
        }
        else
        {
            Assert.InRange(highest, HalfHeight - 0.1f, HalfHeight + 0.1f);
        }
    }

    [Theory]
    [InlineData("brawler", 1.35f, 1.7f)]
    [InlineData("closer", 0.95f, 1.25f)]
    public void AnActorStartsItsSwing_AsFarOffAsItsTagSays(string kind, float nearest, float furthest)
    {
        _level.AddSquad("foes", "one", kind + ".actor_variant", [(new Vector3(0, HalfHeight, -5), 0f)]);
        World world = Start();
        DatumHandle soldier = First(world, "foes");
        for (int i = 0; i < 300 && (world.Bipeds.Get(soldier).Buttons & PlayerButtons.Melee) == 0; i++)
        {
            world.Update();
        }

        Assert.NotEqual(PlayerButtons.None, world.Bipeds.Get(soldier).Buttons & PlayerButtons.Melee);
        float distance = Vector3.Distance(world.Objects.Get(soldier).Position, world.Objects.Get(world.Player.Biped).Position);
        Assert.InRange(distance, nearest, furthest);
    }

    [Fact]
    public void OnAHarderDifficulty_AnEnemyWaitsLessBetweenMelees_IfTheGlobalsSaySo()
    {
        _level.Write("game.globals", """
            {
              "tag": "globals", "version": 1,
              "easy_melee_delay_base": 2, "easy_melee_delay_scale": 1,
              "impossible_melee_delay_base": 0, "impossible_melee_delay_scale": 0.5
            }
            """);
        _level.Set("globals", _level.Field("globals").MakeReference(_level.FindTag("game.globals")));
        var globals = (GlobalsTag)_level.FindTag("game.globals").Tag;
        Assert.Equal((3, 1, 0.5f), (
            globals.FindMeleeDelay(Difficulty.Easy, 1), globals.FindMeleeDelay(Difficulty.Normal, 1), globals.FindMeleeDelay(Difficulty.Impossible, 1)));

        // The brawler's own tag has it wait one second. Its first run ends when the player gets away.
        _level.AddSquad("foes", "one", "brawler.actor_variant", [(new Vector3(0, HalfHeight, -5.5f), 0f)]);
        _level.SetPlayer("player.biped", Vector3.Zero);
        _level.GeneratePathfinding();
        Level level = _level.Load();
        foreach ((Difficulty difficulty, int ticks) in new[] { (Difficulty.Easy, 180), (Difficulty.Normal, 60), (Difficulty.Impossible, 30) })
        {
            World world = _level.Start(level, difficulty: difficulty);
            DatumHandle soldier = First(world, "foes");
            for (int i = 0; i < 60 && world.Actors.Get(soldier).MeleeEnd == 0; i++)
            {
                world.Update();
            }

            world.Objects.SetTransform(world.Player.Biped, new Vector3(0, 1, 30), Quaternion.Identity);
            int ended = world.Tick;
            for (; world.Actors.Get(soldier).MeleeEnd != 0 && world.Tick < ended + 30; ended = world.Tick)
            {
                world.Update();
            }

            Assert.Equal(ended - 1 + ticks, world.Actors.Get(soldier).NextMelee);
        }
    }

    [Fact]
    public void AnActorGivesUpItsMelee_WhenItsEnemyGetsAway()
    {
        _level.AddSquad("foes", "one", "brawler.actor_variant", [(new Vector3(0, HalfHeight, -5.5f), 0f)]);
        _level.SetPlayer("player.biped", Vector3.Zero);
        _level.GeneratePathfinding();
        World world = _level.Start();
        DatumHandle soldier = First(world, "foes");
        for (int i = 0; i < 60 && world.Actors.Get(soldier).MeleeEnd == 0; i++)
        {
            world.Update();
        }

        Assert.NotEqual(0, world.Actors.Get(soldier).MeleeEnd);

        // Out of its abort range, it stops chasing, and may not try again at once.
        world.Objects.SetTransform(world.Player.Biped, new Vector3(0, 1, 30), Quaternion.Identity);
        Run(world, 30);
        Assert.Equal(0, world.Actors.Get(soldier).MeleeEnd);
        Assert.True(world.Actors.Get(soldier).NextMelee > world.Tick);
    }
}

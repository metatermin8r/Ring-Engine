using System.Numerics;
using Engine.Core.Actors;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// What difficulty changes besides damage: how many of a squad are placed, and how
/// the player's enemies shoot and throw. A guard stands at the middle facing a
/// player it can see.
/// </summary>
public sealed class DifficultyTests : IDisposable
{
    private readonly TestLevel _level = new();

    public DifficultyTests()
    {
        _level.Write("slug.projectile", """{ "tag": "projectile", "version": 1, "speed": 120 }""");
        _level.Write("rifle.weapon", """{ "tag": "weapon", "version": 3, "projectile": "slug.projectile" }""");
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "health": 100000 }""");
        _level.Write("guard.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "weapon": "rifle.weapon" }""");
        _level.Write("friend.biped", """{ "tag": "biped", "version": 1, "default_team": "ally", "weapon": "rifle.weapon" }""");
        _level.Write("guard.actor", """
            {
              "tag": "actor", "version": 1, "non_combat_perception_time": 0.1, "surprise_distance": 0,
              "central_vision_angle": 180, "max_vision_angle": 180, "idle_facing_range": 0
            }
            """);
        _level.Write("guard.actor_variant", """
            {
              "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "guard.biped",
              "first_burst_delay_time": [0.5, 0.5], "projectile_error": 2, "grenade_stimulus": "never"
            }
            """);
        _level.Write("friend.actor_variant", """
            {
              "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "friend.biped",
              "first_burst_delay_time": [0.5, 0.5], "projectile_error": 2, "grenade_stimulus": "never"
            }
            """);
        _level.Write("game.globals", """
            {
              "tag": "globals", "version": 1,
              "easy_rate_of_fire": 0.5, "hard_rate_of_fire": 2, "impossible_rate_of_fire": 3,
              "impossible_projectile_error": 0.5, "impossible_new_target_delay": 2, "impossible_burst_separation": 4,
              "easy_target_tracking": -0.25, "impossible_target_tracking": 0.25, "impossible_target_leading": 0.5,
              "impossible_grenade_chance_scale": 5, "impossible_grenade_timer_scale": 6
            }
            """);
        _level.Set("globals", _level.Field("globals").MakeReference(_level.FindTag("game.globals")));
        _level.AddFloor();
        _level.SetPlayer("player.biped", new Vector3(0, 0, 10));
    }

    public void Dispose() => _level.Dispose();

    private static int Count(World world, string source)
    {
        Engine.Core.Scripting.ScriptEvaluation result = world.Evaluate(source);
        Assert.Null(result.Error);
        return result.Value.AsInteger;
    }

    // ---- How many ----

    [Fact]
    public void ASquad_CanPlaceMoreOnHarderDifficulties()
    {
        (Vector3, float)[] starts = [(new Vector3(-3, 0.97f, 0), 180), (new Vector3(3, 0.97f, 0), 180)];
        _level.AddSquad("yard", "few", "guard.actor_variant", starts, ("insane_count", 5));
        _level.AddSquad("yard", "same", "guard.actor_variant", [(new Vector3(0, 0.97f, -6), 180)]);
        _level.GeneratePathfinding();

        // Easy is the same as normal, hard is halfway and up to the next whole one, as in Halo.
        (Difficulty Difficulty, int Few)[] expected =
            [(Difficulty.Easy, 2), (Difficulty.Normal, 2), (Difficulty.Hard, 4), (Difficulty.Impossible, 5)];
        foreach ((Difficulty difficulty, int few) in expected)
        {
            World world = _level.Start(difficulty: difficulty);
            Assert.Equal(few, Count(world, "(ai_living_count yard/few)"));
            Assert.Equal(1, Count(world, "(ai_living_count yard/same)"));

            // Placing them again gives as many as the difficulty asks for, and no more.
            Assert.Null(world.Evaluate("(ai_erase yard)").Error);
            Assert.Null(world.Evaluate("(ai_place yard)").Error);
            Assert.Equal(few + 1, Count(world, "(ai_living_count yard)"));
        }

        // The level has room for the most that any difficulty places.
        Assert.Equal(6, _level.Load().Placements.Count(placement => placement.Actor >= 0));
    }

    // ---- How they shoot ----

    /// <summary>Runs until an actor first means to shoot at someone. Gives how long it then waits, in ticks, and how far its shots stray.</summary>
    private (int Delay, float Error) FindFirstAttack(World world, string squad)
    {
        DatumHandle handle = _level.FindHandle(world, squad);
        for (int i = 0; i < 300; i++)
        {
            world.Update(PlayerInput.From(Vector2.Zero, 0, 0, PlayerButtons.None));
            AttackData attack = world.Actors.Get(handle).Attack;
            if (!attack.Target.IsNone)
            {
                return (attack.NextBurst - (world.Tick - 1), attack.Error);
            }
        }

        Assert.Fail($"{squad} never attacked.");
        return default;
    }

    [Fact]
    public void ThePlayersEnemies_ShootByTheDifficulty()
    {
        _level.Place("actors", "guard.actor_variant", new Vector3(0, 0.97f, 0), "guard", new Vector3(180, 0, 0));
        _level.GeneratePathfinding();
        Assert.Equal((30, 2), FindFirstAttack(_level.Start(), "guard"));
        Assert.Equal((60, 1), FindFirstAttack(_level.Start(difficulty: Difficulty.Impossible), "guard"));
    }

    [Fact]
    public void AFriendOfThePlayer_ShootsTheSameAtEveryDifficulty()
    {
        // An enemy for the friend to shoot at, who is too far from the player to matter.
        _level.Place("actors", "friend.actor_variant", new Vector3(0, 0.97f, 0), "friend");
        _level.Place("actors", "guard.actor_variant", new Vector3(0, 0.97f, -8), "guard", new Vector3(180, 0, 0));
        _level.GeneratePathfinding();
        Assert.Equal((30, 2), FindFirstAttack(_level.Start(difficulty: Difficulty.Impossible), "friend"));
    }

    [Fact]
    public void EveryRow_HasAValueForEachDifficulty()
    {
        var globals = (GlobalsTag)_level.FindTag("game.globals").Tag;
        Assert.Equal(
            [0.5f, 1, 2, 3],
            Enum.GetValues<Difficulty>().Select(difficulty => globals.FindRateOfFire(difficulty)));
        Assert.Equal((1, 0.5f), (globals.FindProjectileError(Difficulty.Hard), globals.FindProjectileError(Difficulty.Impossible)));
        Assert.Equal((1, 2), (globals.FindNewTargetDelay(Difficulty.Easy), globals.FindNewTargetDelay(Difficulty.Impossible)));
        Assert.Equal(4, globals.FindBurstSeparation(Difficulty.Impossible));

        // The two that are added change nothing at 0, which is what they are unless someone says.
        Assert.Equal((-0.25f, 0, 0.25f), (
            globals.FindTargetTracking(Difficulty.Easy), globals.FindTargetTracking(Difficulty.Normal),
            globals.FindTargetTracking(Difficulty.Impossible)));
        Assert.Equal((0, 0.5f), (globals.FindTargetLeading(Difficulty.Hard), globals.FindTargetLeading(Difficulty.Impossible)));
        Assert.Equal((5, 6), (globals.FindGrenadeChanceScale(Difficulty.Impossible), globals.FindGrenadeTimerScale(Difficulty.Impossible)));
        var plain = new GlobalsTag();
        Assert.Equal((1, 0, 1), (
            plain.FindRateOfFire(Difficulty.Impossible), plain.FindTargetLeading(Difficulty.Impossible),
            plain.FindGrenadeTimerScale(Difficulty.Easy)));
    }

    // ---- Choosing it ----

    [Fact]
    public void TheNextDifficulty_TakesEffectWhenTheLevelStartsAgain()
    {
        World world = _level.Start();
        world.NextDifficulty = Difficulty.Hard;
        Assert.Equal(Difficulty.Normal, world.Difficulty);
        world.Reset(0);
        Assert.Equal((Difficulty.Hard, Difficulty.Hard), (world.Difficulty, world.NextDifficulty));
    }

    [Fact]
    public void AFightOnImpossible_PlaysOutTheSameTwice_AndDoesNotAllocate()
    {
        _level.AddSquad("yard", "few", "guard.actor_variant",
            [(new Vector3(-3, 0.97f, 0), 180), (new Vector3(3, 0.97f, 0), 180)], ("insane_count", 4));
        _level.GeneratePathfinding();
        World world = _level.Start(difficulty: Difficulty.Impossible);
        for (int i = 0; i < 200; i++)
        {
            world.Update();
        }

        ulong checksum = world.Checksum();
        world.Reset(0);
        for (int i = 0; i < 200; i++)
        {
            world.Update();
        }

        Assert.Equal(checksum, world.Checksum());
        SteadyState.AssertNoAllocation(() =>
        {
            for (int i = 0; i < 60; i++)
            {
                world.Update();
            }
        });
    }
}

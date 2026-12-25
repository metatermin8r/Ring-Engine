using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// Shots that home, as Halo: Combat Evolved's needles do. A projectile's tag says how
/// fast it can turn. A player's shot follows whoever their aim was on when it was
/// fired, an actor's follows its target, and against a player the turn is scaled by
/// difficulty.
/// </summary>
public sealed class HomingTests : IDisposable
{
    private const float Degree = MathF.PI / 180;

    private readonly TestLevel _level = new();

    public HomingTests()
    {
        _level.Write("hit.damage_effect", """{ "tag": "damage_effect", "version": 2, "damage_lower_bound": 10, "damage_upper_bound": [10, 10] }""");
        _level.Write("needle.projectile", """
            { "tag": "projectile", "version": 1, "speed": 30, "lifetime": 4, "guided_angular_velocity": 60, "impact_damage": "hit.damage_effect" }
            """);
        _level.Write("slug.projectile", """{ "tag": "projectile", "version": 1, "speed": 30, "lifetime": 4, "impact_damage": "hit.damage_effect" }""");
        foreach (string kind in (string[])["needle", "slug"])
        {
            _level.Write($"{kind}.weapon", $$"""
                {
                  "tag": "weapon", "version": 3, "projectile": "{{kind}}.projectile", "error_angle": [0, 0], "minimum_error": 0,
                  "shots_per_second": 1, "autoaim_angle": 6, "autoaim_range": 60
                }
                """);
            _level.Write($"{kind}.biped", $$"""{ "tag": "biped", "version": 1, "weapon": "{{kind}}.weapon", "health": 100000 }""");
        }

        _level.Write("target.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "health": 1000, "shield": 0 }""");
        _level.Write("friend.biped", """{ "tag": "biped", "version": 1, "default_team": "ally", "health": 1000, "shield": 0 }""");
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    private World Start(string player = "needle.biped", Difficulty difficulty = Difficulty.Normal)
    {
        _level.SetPlayer(player, Vector3.Zero);
        World world = _level.Start(difficulty: difficulty);
        Run(world, 5);
        return world;
    }

    private static void Run(World world, int ticks, PlayerButtons buttons = PlayerButtons.None)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(PlayerInput.From(Vector2.Zero, 0, 0, buttons));
        }
    }

    private float Lost(World world, string name) => 1000 - world.Bipeds.Get(_level.FindHandle(world, name)).Health;

    /// <summary>The one projectile in flight.</summary>
    private static ProjectileData Shot(World world)
    {
        (int count, ProjectileData shot) = (0, default(ProjectileData));
        foreach (DatumHandle details in world.State.Projectiles)
        {
            (count, shot) = (count + 1, world.State.Projectiles.Get(details));
        }

        Assert.Equal(1, count);
        return shot;
    }

    /// <summary>Fires a needle from high up, where there is nothing to hit, and returns how far it has turned from the way it was fired after some ticks.</summary>
    private float Turn(World world, Vector3 direction, DatumHandle target, int ticks)
    {
        world.Projectiles.Fire(_level.FindTag("needle.projectile"), DatumHandle.None, new Vector3(0, 30, 0), direction, target: target);
        Run(world, ticks);
        Vector3 heading = Vector3.Normalize(Shot(world).Velocity);
        return MathF.Acos(Math.Clamp(Vector3.Dot(heading, direction), -1, 1)) / Degree;
    }

    // ---- The player's shots ----

    [Theory]
    [InlineData("needle.biped", true)]
    [InlineData("slug.biped", false)]
    public void AShotAimedALittleWide_CurvesOntoWhoeverTheAimWasOn_IfItsTagLetsItTurn(string player, bool hits)
    {
        // Four degrees to one side at 20 m is 1.4 m wide: a clean miss for a shot that flies straight.
        _level.Place("bipeds", "target.biped", new Vector3(1.4f, 0.97f, -20), "target");
        World world = Start(player);
        Assert.Equal(_level.FindHandle(world, "target"), world.Player.AimTarget);
        Run(world, 1, PlayerButtons.Fire);
        Assert.Equal(hits ? _level.FindHandle(world, "target") : DatumHandle.None, Shot(world).Target);
        Run(world, 80);
        Assert.Equal(hits ? 10 : 0, Lost(world, "target"));
    }

    [Fact]
    public void AimedAtNobody_OrAtAFriend_ItFliesStraight()
    {
        // Twelve degrees off is outside the weapon's six. A friend is never aimed at.
        _level.Place("bipeds", "target.biped", new Vector3(4.2f, 0.97f, -20), "target");
        _level.Place("bipeds", "friend.biped", new Vector3(-1.4f, 0.97f, -20), "friend");
        World world = Start();
        Run(world, 1, PlayerButtons.Fire);
        Assert.True(Shot(world).Target.IsNone);
        Vector3 fired = Shot(world).Velocity;
        Run(world, 20);
        Assert.Equal(fired, Shot(world).Velocity);
        Run(world, 100);
        Assert.Equal((0, 0), (Lost(world, "target"), Lost(world, "friend")));
    }

    // ---- How it turns ----

    [Fact]
    public void ItTurnsAtItsTagsRate_NoFaster_AndKeepsItsSpeed()
    {
        _level.Place("bipeds", "target.biped", new Vector3(200, 0.97f, -200), "target");
        World world = Start();

        // Fired north with its target far off to the north-east: 60 degrees a second for half a second.
        Assert.Equal(30, Turn(world, -Vector3.UnitZ, _level.FindHandle(world, "target"), 30), 0.5f);
        Assert.Equal(30, Shot(world).Velocity.Length(), 0.01f);

        // Given long enough it faces its target and turns no further.
        Run(world, 90);
        ProjectileData shot = Shot(world);
        Vector3 to = Vector3.Normalize(world.Objects.Get(_level.FindHandle(world, "target")).Position - world.Objects.Get(shot.Object).Position);
        Assert.Equal(1, Vector3.Dot(Vector3.Normalize(shot.Velocity), to), 0.001f);
    }

    [Fact]
    public void ATargetBehindIt_IsNotChased()
    {
        _level.Place("bipeds", "target.biped", new Vector3(0, 0.97f, 40), "target");
        World world = Start();
        Assert.Equal(0, Turn(world, -Vector3.UnitZ, _level.FindHandle(world, "target"), 30), 0.001f);
    }

    [Fact]
    public void ATargetThatIsGone_IsForgotten_AndTheShotFliesOn()
    {
        _level.Place("bipeds", "target.biped", new Vector3(200, 0.97f, -200), "target");
        World world = Start();
        DatumHandle target = _level.FindHandle(world, "target");
        float turned = Turn(world, -Vector3.UnitZ, target, 10);
        Assert.InRange(turned, 9, 11);
        world.Objects.Destroy(target);
        Run(world, 20);
        Assert.True(Shot(world).Target.IsNone);
        Vector3 heading = Vector3.Normalize(Shot(world).Velocity);
        Assert.Equal(turned, MathF.Acos(Vector3.Dot(heading, -Vector3.UnitZ)) / Degree, 0.01f);
    }

    [Fact]
    public void AShotWhoseTagCannotTurn_TakesNoNoticeOfATarget()
    {
        _level.Place("bipeds", "target.biped", new Vector3(200, 0.97f, -200), "target");
        World world = Start("slug.biped");
        world.Projectiles.Fire(
            _level.FindTag("slug.projectile"), DatumHandle.None, new Vector3(0, 30, 0), -Vector3.UnitZ, target: _level.FindHandle(world, "target"));
        Assert.True(Shot(world).Target.IsNone);
    }

    // ---- Against a player ----

    [Theory]
    [InlineData(Difficulty.Easy, 0.4f)]
    [InlineData(Difficulty.Normal, 0.6f)]
    [InlineData(Difficulty.Hard, 0.8f)]
    [InlineData(Difficulty.Impossible, 1)]
    public void AgainstAPlayer_TheTurnIsScaledByDifficulty(Difficulty difficulty, float scale)
    {
        // The player is at the middle. The shot starts far off to the south-west, heading north.
        World world = Start(difficulty: difficulty);
        world.Projectiles.Fire(_level.FindTag("needle.projectile"), DatumHandle.None, new Vector3(-200, 1, 200), -Vector3.UnitZ, target: world.Player.Biped);
        Run(world, 30);
        float turned = MathF.Acos(Vector3.Dot(Vector3.Normalize(Shot(world).Velocity), -Vector3.UnitZ)) / Degree;
        Assert.Equal(30 * scale, turned, 0.5f);
        Assert.Equal(scale, new GlobalsTag().FindGuidanceVsPlayer(difficulty));
    }

    // ---- An actor's shots ----

    /// <summary>A guard with a needle gun, fifteen meters north of the player and facing them.</summary>
    private World StartWithGuard()
    {
        _level.Write("guard.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "health": 100000, "weapon": "needle.weapon" }""");
        _level.Write("guard.actor", """
            {
              "tag": "actor", "version": 1, "non_combat_perception_time": 0.1, "surprise_distance": 0, "idle_facing_range": 0,
              "central_vision_angle": 180, "max_vision_angle": 180
            }
            """);
        _level.Write("guard.actor_variant", """{ "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "guard.biped" }""");
        _level.Place("actors", "guard.actor_variant", new Vector3(0, 0.97f, -15), "guard", new Vector3(180, 0, 0));
        _level.Place("scenery", "wall.scenery", new Vector3(30, 10, -15), "wall", new Vector3(90, 0, 0));
        _level.GeneratePathfinding();
        return Start("slug.biped");
    }

    [Fact]
    public void AnActorsShot_FollowsItsTarget()
    {
        World world = StartWithGuard();
        bool followed = false;
        for (int i = 0; i < 600 && !followed; i++)
        {
            Run(world, 1);
            foreach (DatumHandle details in world.State.Projectiles)
            {
                followed |= world.State.Projectiles.Get(details).Target == world.Player.Biped;
            }
        }

        Assert.True(followed, "The guard should have fired a needle that follows the player.");
    }

    [Fact]
    public void AnActorsShot_FollowsOnlySomeoneItCanSee_AndIsFiringAt()
    {
        World world = StartWithGuard();
        DatumHandle guard = _level.FindHandle(world, "guard");
        for (int i = 0; i < 300 && world.Actors.Get(guard).Attack.Target != world.Player.Biped; i++)
        {
            Run(world, 1);
        }

        Vector3 eye = world.Objects.Get(guard).Position;
        Vector3 toPlayer = Vector3.Normalize(world.Objects.Get(world.Player.Biped).Position - eye);
        Assert.Equal(world.Player.Biped, world.Actors.FindHomingTarget(guard, eye, toPlayer));

        // A shot fired well away from them, as at a crate that is in the way, follows nobody.
        Assert.True(world.Actors.FindHomingTarget(guard, eye, Vector3.UnitX).IsNone);
        Assert.True(world.Actors.FindHomingTarget(guard, eye, -toPlayer).IsNone);

        // Put the player behind a wall. The guard still means to kill them, and may fire at where they were, but those shots follow nobody.
        world.Objects.SetTransform(world.Player.Biped, new Vector3(30, 0.97f, -25), Quaternion.Identity);
        Run(world, 20);
        Assert.Equal(world.Player.Biped, world.Actors.Get(guard).Attack.Target);
        eye = world.Objects.Get(guard).Position;
        toPlayer = Vector3.Normalize(world.Objects.Get(world.Player.Biped).Position - eye);
        Assert.True(world.Actors.FindHomingTarget(guard, eye, toPlayer).IsNone);
        for (int i = 0; i < 240; i++)
        {
            Run(world, 1);
            foreach (DatumHandle details in world.State.Projectiles)
            {
                ProjectileData shot = world.State.Projectiles.Get(details);
                Assert.True(shot.End - world.Tick < 4 * 60 - 20 || shot.Target.IsNone, "A needle fired after the player was lost should follow nobody.");
            }
        }
    }

    // ---- Cost ----

    [Fact]
    public void HomingShots_CostNoMemory_AndGoTheSameWayFromASnapshot()
    {
        _level.Place("bipeds", "target.biped", new Vector3(1.4f, 0.97f, -20), "target");
        World world = Start();
        void Play(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                world.Update(PlayerInput.From(Vector2.Zero, MathF.Sin(world.Tick * 0.02f) * 0.05f, 0, PlayerButtons.Fire));
            }
        }

        Play(30);
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        Play(240);
        ulong after = world.Checksum();
        Assert.True(Lost(world, "target") > 0);
        Assert.True(world.TryRestore(snapshot));
        Play(240);
        Assert.Equal(after, world.Checksum());
        Assert.True(world.TryRestore(snapshot));
        SteadyState.AssertNoAllocation(() => Play(180));
    }
}

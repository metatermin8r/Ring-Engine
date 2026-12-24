using System.Diagnostics;
using System.Numerics;
using Engine.Core;
using Engine.Core.Actors;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Xunit.Abstractions;

namespace Tests;

/// <summary>What actors see, hear and remember, and what they do about it.</summary>
public sealed class ActorTests : IDisposable
{
    private readonly TestLevel _level = new();
    private readonly ITestOutputHelper _report;

    public ActorTests(ITestOutputHelper report)
    {
        _report = report;
        _level.Write("slug.damage_effect", """{ "tag": "damage_effect", "version": 1, "damage": 5 }""");
        _level.Write("slug.projectile", """{ "tag": "projectile", "version": 1, "speed": 120, "impact_damage": "slug.damage_effect" }""");
        _level.Write("bang.damage_effect", """{ "tag": "damage_effect", "version": 1, "damage": 1, "radius": 1 }""");
        _level.Write("bang.projectile", """
            {
              "tag": "projectile", "version": 1, "speed": 14, "gravity": 1, "fuse": "timer", "lifetime": 1, "radius": 0.1,
              "detonation_damage": "bang.damage_effect", "impact_noise": "silent"
            }
            """);
        _level.Write("rifle.weapon", """{ "tag": "weapon", "version": 1, "projectile": "slug.projectile", "spread": 0 }""");
        _level.Write("silenced.weapon", """{ "tag": "weapon", "version": 1, "projectile": "slug.projectile", "spread": 0, "firing_noise": "silent" }""");
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "weapon": "rifle.weapon", "second_weapon": "silenced.weapon", "grenade": "bang.projectile" }""");
        _level.Write("guard.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "weapon": "rifle.weapon", "health": 100000 }""");

        // Stands still and looks straight ahead, so that tests know exactly what it can see.
        _level.Write("guard.actor", """
            {
              "tag": "actor", "version": 1, "max_vision_distance": 30, "central_vision_angle": 80, "max_vision_angle": 120,
              "peripheral_vision_angle": 200, "peripheral_distance": 5, "hearing_distance": 40, "notice_projectile_chance": 1,
              "combat_perception_time": 0.1, "guard_perception_time": 0.4, "non_combat_perception_time": 1, "surprise_distance": 4,
              "uncover_delay_time": [1, 1], "target_search_time": [8, 8], "pursuit_position_time": [1, 1], "idle_facing_range": 0
            }
            """);
        _level.Write("guard.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "guard.biped", "surprise_delay_time": 0.5, "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.Write("screen.scenery", """{ "tag": "scenery", "version": 1, "size": [6, 4, 0.5] }""");
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    /// <summary>Places a guard with its feet at a point, facing along negative Z unless told otherwise.</summary>
    private void AddGuard(Vector3 feet, string name = "guard", float yaw = 0) =>
        _level.Place("actors", "guard.actor_variant", feet + new Vector3(0, 0.97f, 0), name, new Vector3(yaw, 0, 0));

    /// <summary>Starts a level with a guard at the middle and a player somewhere else, who looks at the guard.</summary>
    private World Start(Vector3 player, bool pathfinding = true)
    {
        _level.SetPlayer("player.biped", player);
        if (pathfinding)
        {
            _level.GeneratePathfinding();
        }

        return _level.Start();
    }

    private ActorData Guard(World world, string name = "guard") => world.Actors.Get(_level.FindHandle(world, name));

    private Vector3 Where(World world, string name = "guard") => _level.Find(world, name).Position;

    private static PlayerInput Hold(Vector2 move = default, float yaw = 0, PlayerButtons buttons = PlayerButtons.None, float pitch = 0) =>
        PlayerInput.From(move, yaw * (MathF.PI / 180), pitch * (MathF.PI / 180), buttons);

    /// <summary>Runs until something is true. Returns how many ticks that took, or fails.</summary>
    private static int RunUntil(World world, Func<bool> isDone, int limit, PlayerInput input = default)
    {
        for (int i = 1; i <= limit; i++)
        {
            world.Update(input);
            if (isDone())
            {
                return i;
            }
        }

        Assert.Fail($"It had not happened after {limit} ticks.");
        return 0;
    }

    private static void Run(World world, int ticks, PlayerInput input = default)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(input);
        }
    }

    private static void Teleport(World world, Vector3 feet)
    {
        DatumHandle player = world.Player.Biped;
        world.Objects.SetTransform(player, feet + new Vector3(0, 0.96f, 0), Quaternion.Identity);
    }

    // ---- Seeing ----

    [Theory]
    [InlineData(0, 29, 1)]
    [InlineData(0, 31, 0)]
    [InlineData(39, 29, 1)]
    [InlineData(50, 10, 0.5f)]
    [InlineData(50, 25, 0)]
    [InlineData(59, 6, 0.5f)]
    [InlineData(59, 12, 0)]
    [InlineData(-95, 4, 0.5f)]
    [InlineData(95, 6, 0)]
    [InlineData(105, 4, 0)]
    [InlineData(180, 1, 0)]
    public void Clarity_FollowsTheTag(float degreesAside, float distance, float expected)
    {
        var tag = (ActorTag)_level.FindTag("guard.actor").Tag;
        float angle = degreesAside * (MathF.PI / 180);
        foreach (float yaw in (ReadOnlySpan<float>)[0, 2, -3])
        {
            var place = new Vector3(-MathF.Sin(angle + yaw), 0, -MathF.Cos(angle + yaw)) * distance;
            Assert.Equal(expected, Senses.FindClarity(tag, 30, Vector3.Zero, yaw, place));
        }
    }

    [Fact]
    public void Guard_TakesTimeToNotice_ThenFacesWhoeverItSaw()
    {
        AddGuard(Vector3.Zero);
        World world = Start(new Vector3(6, 0, -12));
        int ticks = RunUntil(world, () => Guard(world).Action == ActorAction.Fight, 120);

        // One second, checked ten times a second.
        Assert.InRange(ticks, 55, 70);
        Assert.Equal(Alertness.Combat, Guard(world).Alertness);
        Run(world, 60);
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, _level.Find(world, "guard").Rotation);
        Vector3 to = Vector3.Normalize(world.Objects.Get(world.Player.Biped).Position - Where(world));
        Assert.True(Vector3.Dot(forward, to) > 0.999f, "It should be facing the player.");
    }

    [Fact]
    public void Guard_DoesNotSeeBehindIt_OrTooFarAway()
    {
        AddGuard(Vector3.Zero);
        World world = Start(new Vector3(0, 0, 10));
        Run(world, 300);
        Assert.Equal((Alertness.NonCombat, ActorAction.Wait), (Guard(world).Alertness, Guard(world).Action));
        Teleport(world, new Vector3(0, 0, -34));
        Run(world, 300);
        Assert.Equal(Alertness.NonCombat, Guard(world).Alertness);
    }

    [Fact]
    public void Guard_DoesNotSeeThroughWallsOrCrates_ButSeesOverLowThings()
    {
        _level.Write("big.crate", """{ "tag": "crate", "version": 1, "size": [6, 3, 1], "mass": 5000 }""");
        _level.Write("low.scenery", """{ "tag": "scenery", "version": 1, "size": [8, 1.2, 0.5] }""");
        AddGuard(Vector3.Zero, "behind_wall");
        _level.Place("scenery", "screen.scenery", new Vector3(0, 2, -5));
        AddGuard(new Vector3(20, 0, 0), "behind_crate");
        _level.Place("crates", "big.crate", new Vector3(20, 1.5f, -5));
        AddGuard(new Vector3(-20, 0, 0), "behind_low");
        _level.Place("scenery", "low.scenery", new Vector3(-20, 0.6f, -5));
        World world = Start(new Vector3(0, 0, -10));
        Run(world, 200);
        Assert.Equal(Alertness.NonCombat, Guard(world, "behind_wall").Alertness);
        Teleport(world, new Vector3(20, 0, -10));
        Run(world, 200);
        Assert.Equal(Alertness.NonCombat, Guard(world, "behind_crate").Alertness);
        Teleport(world, new Vector3(-20, 0, -10));
        Run(world, 200);
        Assert.Equal(ActorAction.Fight, Guard(world, "behind_low").Action);
    }

    [Fact]
    public void AGlimpse_IsForgotten()
    {
        AddGuard(Vector3.Zero);
        World world = Start(new Vector3(0, 0, -12));
        Run(world, 30);
        Assert.InRange(Guard(world).Props[0].Notice, 0.3f, 0.7f);
        Teleport(world, new Vector3(0, 0, 12));
        Run(world, 60);
        Assert.Equal(Alertness.NonCombat, Guard(world).Alertness);
        Assert.True(Guard(world).Props[0].Unit.IsNone);
    }

    [Fact]
    public void AlertGuards_NoticeSooner()
    {
        AddGuard(Vector3.Zero);
        World world = Start(new Vector3(0, 0, 12));
        world.Bipeds.Hurt(_level.FindHandle(world, "guard"), 1, Vector3.Zero, DatumHandle.None);
        Assert.Equal(Alertness.Guard, Guard(world).Alertness);
        Teleport(world, new Vector3(0, 0, -12));
        Assert.InRange(RunUntil(world, () => Guard(world).Action == ActorAction.Fight, 100), 18, 32);
    }

    [Fact]
    public void AnEnemyTooClose_StartlesIt()
    {
        AddGuard(Vector3.Zero);
        World world = Start(new Vector3(0, 0, 12));
        Teleport(world, new Vector3(2, 0, -2));
        RunUntil(world, () => Guard(world).Action == ActorAction.Fight, 200);
        float yaw = world.Bipeds.Get(_level.FindHandle(world, "guard")).Yaw;
        Run(world, 25);
        Assert.Equal(yaw, world.Bipeds.Get(_level.FindHandle(world, "guard")).Yaw);
        Run(world, 20);
        Assert.NotEqual(yaw, world.Bipeds.Get(_level.FindHandle(world, "guard")).Yaw);
    }

    [Fact]
    public void ModifiedVisionRange_ReplacesTheActorsOwn()
    {
        _level.Write("scout.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "guard.biped", "modified_vision_range": 45, "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.Place("actors", "scout.actor_variant", new Vector3(0, 0.97f, 0), "scout");
        AddGuard(new Vector3(2, 0, 0));
        World world = Start(new Vector3(0, 0, -40));
        Run(world, 120);
        Assert.Equal((ActorAction.Fight, ActorAction.Wait), (Guard(world, "scout").Action, Guard(world).Action));
    }

    [Theory]
    [InlineData(Team.Player, Team.Enemy, true)]
    [InlineData(Team.Player, Team.Ally, false)]
    [InlineData(Team.Ally, Team.Player, false)]
    [InlineData(Team.Ally, Team.Enemy, true)]
    [InlineData(Team.Enemy, Team.Enemy, false)]
    [InlineData(Team.Enemy, Team.Outsider, true)]
    [InlineData(Team.None, Team.Enemy, false)]
    [InlineData(Team.Player, Team.None, false)]
    public void Teams_DecideWhoIsAnEnemy(Team a, Team b, bool expected)
    {
        // With no script, the one allegiance is between players and allies.
        World world = Start(new Vector3(0, 0, -40), pathfinding: false);
        Assert.Equal(expected, world.Actors.Allegiances.AreEnemies(a, b));
        Assert.Equal(expected, world.Actors.Allegiances.AreEnemies(b, a));
    }

    // ---- Hearing ----

    [Fact]
    public void Guard_HearsRunning_ButNotStanding()
    {
        AddGuard(Vector3.Zero);
        World world = Start(new Vector3(-4, 0, 8));
        Run(world, 120);
        Assert.Equal(Alertness.NonCombat, Guard(world).Alertness);
        Run(world, 40, Hold(new Vector2(0, 1), -90));
        ActorData guard = Guard(world);
        Assert.Equal((Alertness.Guard, ActorAction.Alert), (guard.Alertness, guard.Action));
        Assert.Equal(Knowledge.Suspected, guard.Props[0].Knowledge);
    }

    [Theory]
    [InlineData(38, true)]
    [InlineData(44, false)]
    public void Guard_HearsShots_AsFarAsItsHearing(float distance, bool hears)
    {
        AddGuard(Vector3.Zero);
        World world = Start(new Vector3(0, 0, distance));

        // Away from the guard, so that only the sound reaches it.
        Run(world, 5, Hold(yaw: 180, buttons: PlayerButtons.Fire, pitch: 45));
        Assert.Equal(hears ? Alertness.Guard : Alertness.NonCombat, Guard(world).Alertness);
    }

    [Fact]
    public void ASilencedShot_IsOnlyNoticedIfItFliesPast()
    {
        AddGuard(Vector3.Zero, yaw: 180);
        World world = Start(new Vector3(1, 0, 38));
        Teleport(world, new Vector3(1, 0, -38));
        Run(world, 5, Hold(yaw: 180, buttons: PlayerButtons.SwapWeapon));
        Run(world, 5, Hold(yaw: 90, buttons: PlayerButtons.Fire));
        Run(world, 60, Hold(yaw: 180));
        Assert.Equal(Alertness.NonCombat, Guard(world).Alertness);
        Run(world, 3, Hold(yaw: 180, buttons: PlayerButtons.Fire));
        Run(world, 30, Hold(yaw: 180));
        ActorData guard = Guard(world);
        Assert.Equal(Alertness.Guard, guard.Alertness);

        // It knows which way the shot came from, but not how far.
        Vector3 believed = world.At(guard.Props[0].Position) - Where(world);
        Assert.InRange(believed.Length(), 10, 16);
        Assert.True(Vector3.Dot(Vector3.Normalize(believed), -Vector3.UnitZ) > 0.99f);
    }

    [Fact]
    public void BeingHit_GivesTheShooterAway()
    {
        AddGuard(Vector3.Zero, yaw: 180);
        World world = Start(new Vector3(0, 0, 45));
        Teleport(world, new Vector3(0, 0, -45));
        Run(world, 5, Hold(yaw: 180, buttons: PlayerButtons.SwapWeapon));
        Run(world, 3, Hold(yaw: 180, buttons: PlayerButtons.Fire));
        RunUntil(world, () => Guard(world).Alertness == Alertness.Guard, 60, Hold(yaw: 180));
        Assert.Equal(world.Player.Biped, Guard(world).Props[0].Unit);
    }

    [Fact]
    public void AnExplosion_LuresGuardsAway()
    {
        AddGuard(Vector3.Zero);
        World world = Start(new Vector3(-44, 0, 10));
        Run(world, 1, Hold(yaw: 180, buttons: PlayerButtons.Grenade));
        RunUntil(world, () => Guard(world).Action == ActorAction.Search, 300, Hold(yaw: 180));

        // It goes to where the bang was, and not to where the player is.
        Vector3 believed = world.At(Guard(world).Props[0].Position);
        Assert.True(Vector3.Distance(believed, world.Objects.Get(world.Player.Biped).Position) > 7);
        Vector3 goal = world.At(world.Navigation.Get(_level.FindHandle(world, "guard")).Goal);
        Assert.True(Vector3.Distance(goal, believed) < 1);
    }

    [Fact]
    public void AFriendShooting_MakesItLook_ButNotFootstepsOfFriends()
    {
        AddGuard(Vector3.Zero);
        AddGuard(new Vector3(8, 0, 0), "friend");
        World world = Start(new Vector3(0, 0, 45));
        world.Navigation.WalkTo(_level.FindHandle(world, "friend"), new Vector3(3, 0, 5));
        Run(world, 120);
        Assert.Equal(Alertness.NonCombat, Guard(world).Alertness);
        world.Actors.MakeNoise(NoiseVolume.Loud, Where(world, "friend"), _level.FindHandle(world, "friend"), isAtSource: true);
        world.Update();
        Assert.Equal((Alertness.Guard, ActorAction.Alert), (Guard(world).Alertness, Guard(world).Action));
        Assert.True(Guard(world).Props[0].Unit.IsNone, "It is not looking for anyone in particular.");
        Run(world, 400);
        Assert.Equal(ActorAction.Wait, Guard(world).Action);
    }

    // ---- Remembering, searching and giving up ----

    [Fact]
    public void Guard_SearchesWhereItLastSawThem_ThenGoesBack()
    {
        _level.Place("scenery", "screen.scenery", new Vector3(0, 2, -15));
        AddGuard(Vector3.Zero);

        // Where it goes afterwards is up to its squad. This one always returns to the same place.
        _level.AddMovePosition("test", "guard", Vector3.Zero);
        _level.SetSquad("test", "guard", "return_state", SquadState.MovingRepeatSamePosition);
        World world = Start(new Vector3(0, 0, -12));
        RunUntil(world, () => Guard(world).Action == ActorAction.Fight, 120);
        Vector3 seen = world.Objects.Get(world.Player.Biped).Position;

        // Vanishing is as good as having slipped away unseen.
        Teleport(world, new Vector3(45, 0, 45));
        RunUntil(world, () => Guard(world).Action == ActorAction.Alert, 12);
        Assert.Equal(seen.X, world.At(Guard(world).Props[0].Position).X, 0.1f);
        Assert.Equal(seen.Z, world.At(Guard(world).Props[0].Position).Z, 0.1f);
        Assert.InRange(RunUntil(world, () => Guard(world).Action == ActorAction.Search, 120), 50, 65);
        RunUntil(world, () => Vector3.Distance(Where(world), seen) < 1, 300);

        // Looks around for a while, gives up, and walks back to where it belongs.
        RunUntil(world, () => Guard(world).Action == ActorAction.Return, 600);
        Assert.Equal(Alertness.Guard, Guard(world).Alertness);
        Assert.True(Guard(world).Props[0].Unit.IsNone);
        RunUntil(world, () => Guard(world).Action == ActorAction.Wait, 900);
        Assert.True(Vector3.Distance(Where(world), new Vector3(0, 0.95f, 0)) < 1);
        Run(world, 60);
        Assert.Equal(0, world.Bipeds.Get(_level.FindHandle(world, "guard")).Yaw, 0.05f);
    }

    [Fact]
    public void ANewClue_ChangesTheSearch()
    {
        AddGuard(Vector3.Zero);
        World world = Start(new Vector3(0, 0, -12));
        RunUntil(world, () => Guard(world).Action == ActorAction.Fight, 120);
        Teleport(world, new Vector3(0, 0, 35));
        RunUntil(world, () => Guard(world).Action == ActorAction.Search, 200);
        Run(world, 3, Hold(yaw: 180, buttons: PlayerButtons.Fire, pitch: 45));
        Assert.Equal(35, world.At(Guard(world).Props[0].Position).Z, 1f);
        float before = Where(world).Z;
        Run(world, 60);
        Assert.True(Where(world).Z > before + 2, "It should have turned round.");
    }

    [Fact]
    public void Guard_LooksForTheDead_UnlessItSawThemDie()
    {
        AddGuard(Vector3.Zero);
        World world = Start(new Vector3(0, 0, -12));
        RunUntil(world, () => Guard(world).Action == ActorAction.Fight, 120);
        DatumHandle player = world.Player.Biped;
        Teleport(world, new Vector3(0, 0, 45));
        RunUntil(world, () => Guard(world).Action == ActorAction.Alert, 12);
        world.Objects.Destroy(player);
        RunUntil(world, () => Guard(world).Action == ActorAction.Search, 120);
        Assert.Equal(player, Guard(world).Props[0].Unit);

        World other = _level.Start();
        RunUntil(other, () => Guard(other).Action == ActorAction.Fight, 120);
        other.Objects.Destroy(other.Player.Biped);
        Run(other, 2);
        Assert.Equal(ActorAction.Wait, Guard(other).Action);
    }

    [Fact]
    public void WithoutPathfinding_ItStillLooksAround()
    {
        AddGuard(Vector3.Zero);
        World world = Start(new Vector3(0, 0, -12), pathfinding: false);
        RunUntil(world, () => Guard(world).Action == ActorAction.Fight, 120);
        Teleport(world, new Vector3(45, 0, 45));
        RunUntil(world, () => Guard(world).Action == ActorAction.Search, 200);
        RunUntil(world, () => Guard(world).Action == ActorAction.Wait, 900);
    }

    // ---- Being told what to do ----

    [Fact]
    public void Orders_MoveWhereItBelongs_ButAnEnemyComesFirst()
    {
        AddGuard(Vector3.Zero);
        World world = Start(new Vector3(0, 0, 45));
        Assert.True(world.Navigation.WalkTo(_level.FindHandle(world, "guard"), new Vector3(10, 0, 8)));
        RunUntil(world, () => Guard(world).Action == ActorAction.Wait && world.Tick > 60, 400);
        Assert.True(Vector3.Distance(Where(world), new Vector3(10, 0.95f, 8)) < 0.6f);

        // Busy with an enemy, it goes on the errand afterwards.
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, _level.Find(world, "guard").Rotation);
        Teleport(world, Where(world) with { Y = 0 } + forward * 8);
        RunUntil(world, () => Guard(world).Action == ActorAction.Fight, 120);
        Assert.True(world.Navigation.WalkTo(_level.FindHandle(world, "guard"), new Vector3(-10, 0, 8)));
        Run(world, 30);
        Assert.Equal(ActorAction.Fight, Guard(world).Action);
        Teleport(world, new Vector3(45, 0, -45));
        RunUntil(world, () => Guard(world).Action == ActorAction.Wait, 2500);
        Assert.True(Vector3.Distance(Where(world), new Vector3(-10, 0.95f, 8)) < 1.1f);
    }

    [Fact]
    public void APlayer_ThinksForWhoeverTheyPossess()
    {
        AddGuard(Vector3.Zero);
        World world = Start(new Vector3(0, 0, -12));
        DatumHandle guard = _level.FindHandle(world, "guard");
        world.Player.Possess(guard);
        Run(world, 120, Hold(yaw: 0));
        Assert.Equal(ActorAction.Wait, Guard(world).Action);
        Run(world, 60, Hold(new Vector2(0, 1), 90));
        Assert.True(Where(world).X < -2);

        // Left to itself, it goes back to what it was doing.
        for (int i = 0; i < 600 && Guard(world).Action != ActorAction.Fight; i++)
        {
            world.Update();
        }

        Assert.Equal(ActorAction.Fight, Guard(world).Action);
    }

    // ---- Keeping it repeatable (Laws 2 and 3) ----

    [Fact]
    public void ABusyLevel_RestoresExactly_FromAnyMoment()
    {
        const int Ticks = 1500;
        World whole = StartBusy(5);
        World other = _level.Start(whole.Level, 77);
        var checksums = new ulong[Ticks + 1];
        var saves = new List<(int Tick, byte[] Data)>();
        var seen = new HashSet<ActorAction>();
        for (int tick = 0; tick < Ticks; tick++)
        {
            checksums[tick] = whole.Checksum();
            if (tick % 53 == 0)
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

            whole.Update(MakeInput(tick));
        }

        // Nobody throws grenades here, there are no firing positions to hide at, and nobody panics or charges.
        Assert.Equal(
            [ActorAction.Wait, ActorAction.Return, ActorAction.Alert, ActorAction.Search, ActorAction.Fight], seen.Order());
        foreach ((int start, byte[] save) in saves)
        {
            Assert.True(other.TryRestore(save));
            for (int tick = start; tick < Math.Min(start + 120, Ticks); tick++)
            {
                Assert.True(checksums[tick] == other.Checksum(), $"From {start}, tick {tick} is different.");
                other.Update(MakeInput(tick));
            }
        }
    }

    [Fact]
    public void ABusyLevel_DoesNotAllocate_AndIsQuick()
    {
        World world = StartBusy(6);
        int tick = 0;
        var watch = new Stopwatch();
        SteadyState.AssertNoAllocation(() =>
        {
            watch.Start();
            for (int i = 0; i < 400; i++)
            {
                world.Update(MakeInput(tick++));
            }

            watch.Stop();
        });
        _report.WriteLine($"{watch.Elapsed.TotalMilliseconds / tick:F3} ms a tick");
    }

    /// <summary>Two sides of 20 and a player, all looking for each other among walls.</summary>
    private World StartBusy(int seed)
    {
        _level.Write("ally.biped", """{ "tag": "biped", "version": 1, "default_team": "ally", "weapon": "rifle.weapon", "health": 100000 }""");
        _level.Write("ally.actor_variant", """{ "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "ally.biped" }""");
        var random = new SimulationRandom((ulong)seed);
        for (int i = 0; i < 30; i++)
        {
            _level.Place("scenery", "screen.scenery", Pick() + new Vector3(0, 2, 0), "", new Vector3(random.NextUnit() * 180, 0, 0));
        }

        for (int i = 0; i < 40; i++)
        {
            _level.Place("actors", i % 2 == 0 ? "guard.actor_variant" : "ally.actor_variant", Pick() + new Vector3(0, 5, 0), $"a{i}",
                new Vector3(random.NextUnit() * 360, 0, 0));
        }

        for (int i = 0; i < 30; i++)
        {
            _level.Place("crates", "box.crate", Pick() + new Vector3(0, 5, 0));
        }

        return Start(new Vector3(0, 0, 46));

        Vector3 Pick() => new(random.NextUnit() * 80 - 40, 0, random.NextUnit() * 80 - 40);
    }

    private static PlayerInput MakeInput(int tick)
    {
        var random = new SimulationRandom((ulong)(tick / 25));
        var move = new Vector2((int)random.Below(3) - 1, (int)random.Below(3) - 1);
        PlayerButtons buttons = random.Below(4) == 0 ? PlayerButtons.Fire : tick % 200 == 0 ? PlayerButtons.Grenade : PlayerButtons.None;
        return PlayerInput.From(move, tick * 0.02f, 0, buttons);
    }
}

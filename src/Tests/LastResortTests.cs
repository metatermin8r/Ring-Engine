using System.Numerics;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Xunit.Abstractions;

namespace Tests;

/// <summary>
/// Halo 2's last two ways past something in the way, for when there is no going
/// round it or over it: knocking it over, and destroying it. And crates that can be
/// destroyed, which the second needs.
/// </summary>
public sealed class LastResortTests : IDisposable
{
    private readonly TestLevel _level = new();
    private readonly ITestOutputHelper _report;

    public LastResortTests(ITestOutputHelper report)
    {
        _report = report;
        _level.Write("punch.damage_effect", """{ "tag": "damage_effect", "version": 1, "damage_lower_bound": 25, "damage": 25 }""");
        _level.Write("trooper.biped", """{ "tag": "biped", "version": 1, "melee_damage": "punch.damage_effect" }""");
        _level.Write("slug.damage_effect", """{ "tag": "damage_effect", "version": 1, "damage_lower_bound": 5, "damage": 5 }""");
        _level.Write("slug.projectile", """{ "tag": "projectile", "version": 1, "speed": 120, "impact_damage": "slug.damage_effect" }""");
        _level.Write("rifle.weapon", """{ "tag": "weapon", "version": 1, "projectile": "slug.projectile", "spread": 0 }""");
        _level.Write("gunner.biped", """{ "tag": "biped", "version": 1, "weapon": "rifle.weapon", "melee_damage": "punch.damage_effect" }""");
        _level.Write("wide.scenery", """{ "tag": "scenery", "version": 1, "size": [60, 4, 1] }""");
    }

    public void Dispose() => _level.Dispose();

    /// <summary>
    /// A wall with one gap 2 m wide and a crate standing in it, too tall to jump onto.
    /// Someone is sent from one side to the other, and the only way is through the gap.
    /// </summary>
    /// <param name="flags">The actor's flags, as they are written in its file.</param>
    /// <param name="crate">The crate's fields, after its tag and version.</param>
    /// <param name="shoots">True for someone with a rifle whose rank may fire it.</param>
    private (World World, DatumHandle Walker, DatumHandle Crate) StartAtThePluggedGap(string flags, string crate, bool shoots = false)
    {
        _level.Write("pusher.actor", $$"""
            {
              "tag": "actor", "version": 1, "max_vision_distance": 0, "hearing_distance": 0, "idle_facing_range": 0,
              "obstacle_leap_max_size": "tiny", "flags": [{{flags}}]
            }
            """);
        _level.Write("pusher.actor_variant", shoots
            ? """{ "tag": "actor_variant", "version": 1, "actor_definition": "pusher.actor", "unit": "gunner.biped" }"""
            : """{ "tag": "actor_variant", "version": 1, "actor_definition": "pusher.actor", "unit": "trooper.biped", "flags": ["cannot_use_ranged_weapons"] }""");
        _level.Write("plug.crate", $$"""{ "tag": "crate", "version": 1, {{crate}} }""");
        _level.AddFloor();
        _level.Place("scenery", "wide.scenery", new Vector3(-31, 2, 0));
        _level.Place("scenery", "wide.scenery", new Vector3(31, 2, 0));
        _level.Place("crates", "plug.crate", new Vector3(0, 0.8f, 0), "plug");
        _level.Place("actors", "pusher.actor_variant", new Vector3(0, 0.97f, 6), "walker");
        Assert.Empty(_level.GeneratePathfinding());
        World world = _level.Start();
        for (int i = 0; i < 20; i++)
        {
            world.Update();
        }

        DatumHandle walker = _level.FindHandle(world, "walker");
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(0, 0, -6)));
        return (world, walker, _level.FindHandle(world, "plug"));
    }

    private WalkState Walk(World world, DatumHandle walker, int limit = 2400)
    {
        int start = world.Tick;
        while (world.Navigation.Get(walker).State == WalkState.Walking && world.Tick < start + limit)
        {
            world.Update();
        }

        _report.WriteLine($"{world.Navigation.Get(walker).State} at {world.Objects.Get(walker).Position} after {world.Tick - start} ticks");
        return world.Navigation.Get(walker).State;
    }

    // ---- Knocking it over ----

    private const string LightCrate = "\"size\": [1.9, 1.6, 0.4], \"mass\": 40";

    [Fact]
    public void StuckAtACrateItCanShove_AnActorThatKnocks_ShovesItOver_AndGoesOn()
    {
        (World world, DatumHandle walker, DatumHandle crate) = StartAtThePluggedGap("\"knock_obstacle\"", LightCrate);
        Vector3 before = world.Objects.Get(crate).Position;
        Assert.Equal(WalkState.Arrived, Walk(world, walker));
        ObjectData after = world.Objects.Get(crate);
        _report.WriteLine($"The crate went from {before} to {after.Position}.");

        // It went away from whoever shoved it, which is towards negative Z.
        Assert.True(after.Position.Z < before.Z - 0.4f, $"The crate is at {after.Position}.");
    }

    [Fact]
    public void WithoutTheFlag_NobodyShoves()
    {
        (World world, DatumHandle walker, DatumHandle crate) = StartAtThePluggedGap("", LightCrate);
        Vector3 before = world.Objects.Get(crate).Position;
        Assert.Equal(WalkState.GaveUp, Walk(world, walker));
        Assert.True(Vector3.Distance(before, world.Objects.Get(crate).Position) < 0.3f);
    }

    [Theory]
    [InlineData("\"size\": [2, 1.6, 2], \"mass\": 90000")]
    [InlineData("\"size\": [1.9, 1.6, 0.4], \"mass\": 40, \"ai_size\": \"immobile\"")]
    public void ACrateTooHeavyToShove_OrMarkedImmobile_StaysWhereItIs(string crate)
    {
        (World world, DatumHandle walker, DatumHandle plug) = StartAtThePluggedGap("\"knock_obstacle\"", crate);
        Vector3 before = world.Objects.Get(plug).Position;
        Assert.Equal(WalkState.GaveUp, Walk(world, walker));
        Assert.True(Vector3.Distance(before, world.Objects.Get(plug).Position) < 0.3f, $"It went to {world.Objects.Get(plug).Position}.");
    }

    // ---- Destroying it ----

    private const string HeavyCrate = "\"size\": [2, 1.6, 2], \"mass\": 90000";

    [Fact]
    public void StuckAtACrateThatCanBeDestroyed_AnActorThatDestroys_StrikesItUntilItIsGone_AndGoesOn()
    {
        (World world, DatumHandle walker, DatumHandle crate) = StartAtThePluggedGap("\"destroy_obstacle\"", HeavyCrate + ", \"health\": 60");
        int gone = -1;
        int start = world.Tick;
        while (world.Navigation.Get(walker).State == WalkState.Walking && world.Tick < start + 2400)
        {
            world.Update();
            gone = gone < 0 && !world.Objects.Exists(crate) ? world.Tick - start : gone;
        }

        _report.WriteLine($"The crate was gone after {gone} ticks, and it {world.Navigation.Get(walker).State} after {world.Tick - start}.");
        Assert.True(gone > 0, "The crate should have been destroyed.");
        Assert.Equal(WalkState.Arrived, world.Navigation.Get(walker).State);
    }

    [Theory]
    [InlineData("", ", \"health\": 60")]
    [InlineData("\"destroy_obstacle\"", "")]
    public void WithoutTheFlag_OrAtACrateThatCannotBeDestroyed_NobodyStrikes(string flags, string health)
    {
        (World world, DatumHandle walker, DatumHandle crate) = StartAtThePluggedGap(flags, HeavyCrate + health);
        Assert.Equal(WalkState.GaveUp, Walk(world, walker));
        Assert.True(world.Objects.Exists(crate));
        Assert.Equal(0, world.Bipeds.Get(walker).MeleeEnd);
    }

    [Fact]
    public void WithAWeaponItsRankMayFire_ItShootsTheCrate_AndDoesNotStrikeIt()
    {
        (World world, DatumHandle walker, DatumHandle crate) = StartAtThePluggedGap("\"destroy_obstacle\"", HeavyCrate + ", \"health\": 60", shoots: true);
        (int gone, int blows) = (-1, 0);
        int start = world.Tick;
        while (world.Navigation.Get(walker).State == WalkState.Walking && world.Tick < start + 2400)
        {
            world.Update();
            gone = gone < 0 && !world.Objects.Exists(crate) ? world.Tick - start : gone;
            blows += world.Bipeds.Get(walker).MeleeEnd != 0 ? 1 : 0;
        }

        _report.WriteLine($"The crate was gone after {gone} ticks, and it {world.Navigation.Get(walker).State} after {world.Tick - start}.");
        Assert.True(gone > 0, "The crate should have been destroyed.");
        Assert.Equal(0, blows);
        Assert.Equal(WalkState.Arrived, world.Navigation.Get(walker).State);
    }

    // ---- Destroying cover ----

    /// <summary>
    /// A guard with a rifle, and a tall crate twelve meters in front of it. The player
    /// starts in plain view in front of the crate, and then goes behind it.
    /// </summary>
    /// <returns>The world, with the player just gone behind the crate, and the crate.</returns>
    private (World World, DatumHandle Crate) StartWithThePlayerBehindACrate(string flags, string health)
    {
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "health": 100000 }""");
        _level.Write("guard.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "weapon": "rifle.weapon" }""");
        _level.Write("guard.actor", $$"""
            {
              "tag": "actor", "version": 1, "non_combat_perception_time": 0.1, "surprise_distance": 0, "idle_facing_range": 0,
              "uncover_delay_time": [1, 1], "flags": [{{flags}}]
            }
            """);
        _level.Write("guard.actor_variant", """{ "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "guard.biped" }""");
        _level.Write("screen.crate", $$"""{ "tag": "crate", "version": 1, "size": [3, 2.2, 0.6], "mass": 90000{{health}} }""");
        _level.AddFloor();
        _level.Place("crates", "screen.crate", new Vector3(0, 1.1f, -12), "screen");
        _level.Place("actors", "guard.actor_variant", new Vector3(0, 0.97f, 0), "guard");
        _level.SetPlayer("player.biped", new Vector3(0, 0, -9));
        World world = _level.Start();
        for (int i = 0; i < 90; i++)
        {
            world.Update();
        }

        world.Objects.SetTransform(world.Player.Biped, new Vector3(0, 0.97f, -13.5f), Quaternion.Identity);
        return (world, _level.FindHandle(world, "screen"));
    }

    [Fact]
    public void WhenItsEnemyGoesBehindACrateThatCanBeDestroyed_AnActorThatDestroysCover_ShootsItAway()
    {
        (World world, DatumHandle crate) = StartWithThePlayerBehindACrate("\"destroy_cover\"", ", \"health\": 40");
        int gone = -1;
        for (int i = 0; i < 900 && gone < 0; i++)
        {
            world.Update();
            gone = world.Objects.Exists(crate) ? -1 : i;
        }

        _report.WriteLine($"The crate was gone after {gone} ticks.");
        Assert.True(gone > 0, "The crate should have been shot away.");

        // And then it can see them again.
        for (int i = 0; i < 60; i++)
        {
            world.Update();
        }

        Assert.Equal(1, world.State.Actors.Items[world.Objects.Get(_level.FindHandle(world, "guard")).Details.Index].Props[0].IsVisible);
    }

    [Theory]
    [InlineData("", ", \"health\": 40")]
    [InlineData("\"destroy_cover\"", "")]
    public void WithoutTheFlag_OrBehindACrateThatCannotBeDestroyed_TheCrateIsLeftAlone(string flags, string health)
    {
        (World world, DatumHandle crate) = StartWithThePlayerBehindACrate(flags, health);
        for (int i = 0; i < 600; i++)
        {
            world.Update();
        }

        // It may have caught the end of the burst that was already on its way. Nothing was aimed at it after that.
        Assert.True(world.Objects.Exists(crate));
        float taken = world.State.CrateDamage.Items[crate.Index];
        for (int i = 0; i < 300; i++)
        {
            world.Update();
        }

        Assert.Equal(taken, world.State.CrateDamage.Items[crate.Index]);
    }

    // ---- Crates that can be destroyed ----

    private (World World, DatumHandle Crate) StartWithACrate(string fields)
    {
        _level.Write("spark.effect", """{ "tag": "effect", "version": 1 }""");
        _level.Write("pot.crate", $$"""{ "tag": "crate", "version": 1{{fields}} }""");
        _level.AddFloor();
        _level.Place("crates", "pot.crate", new Vector3(0, 0.5f, 0), "pot");
        _level.SetPlayer("trooper.biped", new Vector3(8, 0, 8));
        World world = _level.Start();
        world.Update();
        return (world, _level.FindHandle(world, "pot"));
    }

    private static void Hit(World world, DatumHandle crate, float amount) =>
        Damage.Apply(world, crate, new DamageHit { Amount = amount, Point = world.Objects.Get(crate).Position });

    [Fact]
    public void ACrateWithHealth_IsGoneOnceItHasTakenThatMuch_AndLeavesItsEffect()
    {
        (World world, DatumHandle crate) = StartWithACrate(""", "health": 50, "destroyed_effect": "spark.effect" """);
        Hit(world, crate, 30);
        world.Update();
        Assert.True(world.Objects.Exists(crate));
        Assert.Equal(0, world.State.Effects.Count);

        // It goes at the end of the tick in which it has had enough, and something is made where it was.
        Hit(world, crate, 30);
        Assert.True(world.Objects.Exists(crate));
        world.Update();
        Assert.False(world.Objects.Exists(crate));
        Assert.Equal(1, world.State.Effects.Count);
    }

    [Fact]
    public void ADestroyedCrate_LeavesItsPieces_ThrownOutwards()
    {
        _level.Write("chip.crate", """{ "tag": "crate", "version": 1, "size": [0.3, 0.3, 0.3], "mass": 5 }""");
        (World world, DatumHandle crate) = StartWithACrate(""", "health": 50, "debris": "chip.crate", "debris_count": 4 """);
        Hit(world, crate, 60);
        world.Update();
        Assert.False(world.Objects.Exists(crate));
        Tag chip = _level.FindTag("chip.crate").Tag;
        List<DatumHandle> pieces = [];
        foreach (DatumHandle handle in world.Objects)
        {
            if (world.Objects.GetDefinition(handle) == chip)
            {
                pieces.Add(handle);
            }
        }
        Assert.Equal(4, pieces.Count);

        // Each sets off away from where the crate was, and a second later they are scattered round it.
        Assert.All(pieces, piece => Assert.True(world.Physics.GetVelocity(piece).Velocity.Length() > 2));
        for (int i = 0; i < 60; i++)
        {
            world.Update();
        }

        Assert.All(pieces, piece => Assert.InRange(new Vector2(world.Objects.Get(piece).Position.X, world.Objects.Get(piece).Position.Z).Length(), 0.8f, 6));
    }

    [Fact]
    public void ACrateWithNone_TakesAnyAmount_AsItAlwaysDid()
    {
        (World world, DatumHandle crate) = StartWithACrate("");
        Hit(world, crate, 100000);
        world.Update();
        Assert.True(world.Objects.Exists(crate));
    }

    [Fact]
    public void HowMuchACrateHasTaken_GoesWithASnapshot_AndANewCrateStartsFresh()
    {
        (World world, DatumHandle crate) = StartWithACrate(""", "health": 50 """);
        Hit(world, crate, 30);
        world.Update();
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        Hit(world, crate, 30);
        world.Update();
        Assert.False(world.Objects.Exists(crate));

        // Back before the second hit, it has still taken the first.
        Assert.True(world.TryRestore(snapshot));
        Assert.True(world.Objects.Exists(crate));
        Hit(world, crate, 15);
        world.Update();
        Assert.True(world.Objects.Exists(crate));
        Hit(world, crate, 10);
        world.Update();
        Assert.False(world.Objects.Exists(crate));

        // One made in its place has taken nothing.
        DatumHandle next = world.Objects.Create(world.Level.FindDefinition(_level.FindTag("pot.crate")), new Vector3(0, 0.5f, 0), Quaternion.Identity);
        Hit(world, next, 40);
        world.Update();
        Assert.True(world.Objects.Exists(next));
    }
}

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
        _level.Write("wide.scenery", """{ "tag": "scenery", "version": 1, "size": [60, 4, 1] }""");
    }

    public void Dispose() => _level.Dispose();

    /// <summary>
    /// A wall with one gap 2 m wide and a crate standing in it, too tall to jump onto.
    /// Someone is sent from one side to the other, and the only way is through the gap.
    /// </summary>
    /// <param name="flags">The actor's flags, as they are written in its file.</param>
    /// <param name="crate">The crate's fields, after its tag and version.</param>
    private (World World, DatumHandle Walker, DatumHandle Crate) StartAtThePluggedGap(string flags, string crate)
    {
        _level.Write("pusher.actor", $$"""
            {
              "tag": "actor", "version": 1, "max_vision_distance": 0, "hearing_distance": 0, "idle_facing_range": 0,
              "obstacle_leap_max_size": "tiny", "flags": [{{flags}}]
            }
            """);
        _level.Write("pusher.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "pusher.actor", "unit": "trooper.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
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

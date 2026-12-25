using System.Numerics;
using Engine.Core.Actors;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Xunit.Abstractions;

namespace Tests;

/// <summary>
/// Hiding behind crates, as in Halo 2: a crate's model says where with bunker and
/// corner markers, and an actor in trouble takes the nearest place its enemy cannot
/// see, whether that is behind a crate or at a firing position.
/// </summary>
public sealed class CrateCoverTests : IDisposable
{
    private const float HalfHeight = 0.97f;

    private readonly TestLevel _level = new();
    private readonly ITestOutputHelper _report;

    public CrateCoverTests(ITestOutputHelper report)
    {
        _report = report;
        _level.Write("slug.damage_effect", """{ "tag": "damage_effect", "version": 1, "damage": 5 }""");
        _level.Write("slug.projectile", """{ "tag": "projectile", "version": 1, "speed": 120, "impact_damage": "slug.damage_effect" }""");
        _level.Write("rifle.weapon", """{ "tag": "weapon", "version": 1, "projectile": "slug.projectile", "spread": 0 }""");
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "weapon": "rifle.weapon", "health": 100000 }""");
        _level.Write("guard.biped", """
            { "tag": "biped", "version": 1, "default_team": "enemy", "weapon": "rifle.weapon", "health": 100, "shield": 100, "shield_delay": 2, "shield_recharge": 100 }
            """);
        _level.Write("guard.actor", """
            {
              "tag": "actor", "version": 1, "non_combat_perception_time": 0.1, "surprise_distance": 0, "idle_facing_range": 0,
              "dive_from_grenade_chance": 0, "combat_position_time": [100, 100], "guard_position_time": [1, 1],
              "hide_behind_cover_time": [4, 4], "dive_into_cover_chance": 1, "emerge_from_cover_chance": 1
            }
            """);
        _level.Write("guard.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "guard.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.Write("screen.scenery", """{ "tag": "scenery", "version": 1, "size": [6, 4, 0.5] }""");
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    /// <summary>
    /// A heavy crate 3 m long and 1.4 m tall, lying across the line between the guards
    /// and the player, who is far down negative Z. Its side towards the guards is at
    /// z = -5.7, so someone hiding behind it stands at about z = -5.2.
    /// </summary>
    /// <param name="hasMarkers">False for one whose model has none.</param>
    private void AddBarrier(float height = 1.4f, bool hasMarkers = true)
    {
        _level.Write("barrier.model", """{ "tag": "model", "version": 1 }""");
        _level.Write("barrier.crate", $$"""{ "tag": "crate", "version": 1, "model": "barrier.model", "size": [3, {{height}}, 0.6], "mass": 90000 }""");
        _level.Place("crates", "barrier.crate", new Vector3(-5, height / 2, -6), "barrier");
        if (hasMarkers)
        {
            Assert.Equal(["barrier.model"], _level.GenerateCrateMarkers().Tags);
        }
    }

    private World Start(params Vector3[] guards)
    {
        _level.AddSquad("yard", "gate", "guard.actor_variant", guards.Select(feet => (feet + new Vector3(0, HalfHeight, 0), 0f)), ("attacking", PositionGroups.A));
        _level.SetPlayer("player.biped", new Vector3(0, 0, -25));
        _level.GeneratePathfinding();
        World world = _level.Start();

        // Long enough to notice the player and settle at the firing position in the open.
        Run(world, 240);
        return world;
    }

    private static void Run(World world, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update();
        }
    }

    private static List<DatumHandle> Guards(World world)
    {
        List<DatumHandle> guards = [];
        foreach (DatumHandle details in world.State.Bipeds)
        {
            if (world.State.Actors.Items[details.Index].IsActive)
            {
                guards.Add(world.State.Bipeds.Get(details).Object);
            }
        }

        return guards;
    }

    private static ActorData Mind(World world, DatumHandle guard) => world.State.Actors.Items[world.Objects.Get(guard).Details.Index];

    private static Vector3 Feet(World world, DatumHandle guard) => world.Objects.Get(guard).Position - new Vector3(0, 0.95f, 0);

    private static void Hurt(World world, DatumHandle guard) => world.Bipeds.Hurt(guard, 85, Vector3.Zero, world.Player.Biped);

    private static bool IsBehindTheBarrier(World world, DatumHandle guard) =>
        MathF.Abs(Feet(world, guard).Z + 5.2f) < 0.5f && Feet(world, guard).X is > -7 and < -3;

    [Fact]
    public void BadlyHurt_ItCrouchesBehindACrateMarkedForIt_AndStandsUpWhenTheCrateIsGone()
    {
        AddBarrier();
        _level.AddFiringPosition("yard", new Vector3(-5, 0, -2));
        World world = Start(new Vector3(-5, 0, -2));
        DatumHandle guard = Guards(world)[0];
        Hurt(world, guard);
        Run(world, 10);
        Assert.Equal(ActorAction.Cover, Mind(world, guard).Action);
        Run(world, 150);
        _report.WriteLine($"It is at {Feet(world, guard)}, crouched {world.Bipeds.Get(guard).Crouch}.");

        // Behind the crate, down, out of sight, and at no firing position.
        Assert.True(IsBehindTheBarrier(world, guard), $"It is at {Feet(world, guard)}.");
        Assert.Equal((ActorAction.Cover, 0, 0), (Mind(world, guard).Action, Mind(world, guard).Props[0].IsVisible, Mind(world, guard).Position));
        Assert.True(world.Bipeds.Get(guard).Crouch > 0.9f, $"It is crouched {world.Bipeds.Get(guard).Crouch}.");

        // The crate is taken away, and with it the place to hide. Nothing remembers that it was one.
        world.Objects.SetTransform(_level.FindHandle(world, "barrier"), new Vector3(30, 0.7f, 30), Quaternion.Identity);
        Run(world, 40);
        Assert.True(world.Bipeds.Get(guard).Crouch < 0.1f, $"It is still crouched {world.Bipeds.Get(guard).Crouch}.");
    }

    [Fact]
    public void WhenItsTimeInCoverIsUp_ItStandsUp_AndGoesBackToTheFight()
    {
        AddBarrier();
        _level.AddFiringPosition("yard", new Vector3(-5, 0, -2));
        World world = Start(new Vector3(-5, 0, -2));
        DatumHandle guard = Guards(world)[0];
        Hurt(world, guard);
        Run(world, 160);
        Assert.True(IsBehindTheBarrier(world, guard));
        for (int i = 0; i < 900 && Mind(world, guard).Action == ActorAction.Cover; i++)
        {
            world.Update();
        }

        Assert.NotEqual(ActorAction.Cover, Mind(world, guard).Action);
        Run(world, 300);
        Assert.Equal(1, Mind(world, guard).Position);
        Assert.True(world.Bipeds.Get(guard).Crouch < 0.1f);
    }

    [Fact]
    public void ACrateWithNoMarkers_IsNowhereToHide()
    {
        AddBarrier(hasMarkers: false);
        _level.AddFiringPosition("yard", new Vector3(-5, 0, -2));
        World world = Start(new Vector3(-5, 0, -2));
        DatumHandle guard = Guards(world)[0];
        Hurt(world, guard);
        Run(world, 160);
        Assert.NotEqual(ActorAction.Cover, Mind(world, guard).Action);
        Assert.False(IsBehindTheBarrier(world, guard));
    }

    [Fact]
    public void ACrateTooLowToHideIt_IsNotChosen_ThoughItIsMarked()
    {
        // A crouched guard's eyes are 1.15 m up, and see over a crate 0.9 m tall.
        AddBarrier(height: 0.9f);
        _level.AddFiringPosition("yard", new Vector3(-5, 0, -2));
        World world = Start(new Vector3(-5, 0, -2));
        DatumHandle guard = Guards(world)[0];
        Hurt(world, guard);
        Run(world, 160);
        Assert.False(IsBehindTheBarrier(world, guard), $"It is at {Feet(world, guard)}.");
    }

    [Theory]
    [InlineData(-3.5f, true)]
    [InlineData(4f, false)]
    public void TheNearerOfACrateAndAHiddenFiringPosition_IsTheOneItTakes(float screenX, bool takesThePosition)
    {
        // A screen with a firing position behind it: right beside the guard, or twice as far off as the crate.
        AddBarrier();
        _level.AddFiringPosition("yard", new Vector3(-5, 0, -2));
        int hidden = _level.AddFiringPosition("yard", new Vector3(screenX, 0, 0.5f));
        _level.Place("scenery", "screen.scenery", new Vector3(screenX, 2, -1));
        World world = Start(new Vector3(-5, 0, -2));
        DatumHandle guard = Guards(world)[0];
        Hurt(world, guard);
        Run(world, 200);
        _report.WriteLine($"It is at {Feet(world, guard)}, at position {Mind(world, guard).Position}.");
        Assert.Equal(ActorAction.Cover, Mind(world, guard).Action);
        Assert.Equal(takesThePosition ? hidden + 1 : 0, Mind(world, guard).Position);
        Assert.Equal(!takesThePosition, IsBehindTheBarrier(world, guard));
    }

    [Fact]
    public void TwoThatHideAtOnce_DoNotTakeTheSamePlace()
    {
        AddBarrier();
        _level.AddFiringPosition("yard", new Vector3(-6.5f, 0, -2));
        _level.AddFiringPosition("yard", new Vector3(-3.5f, 0, -2));
        World world = Start(new Vector3(-6.5f, 0, -2), new Vector3(-3.5f, 0, -2));
        List<DatumHandle> guards = Guards(world);
        Assert.Equal(2, guards.Count);
        Hurt(world, guards[0]);
        Hurt(world, guards[1]);
        Run(world, 200);
        float apart = Vector3.Distance(Feet(world, guards[0]), Feet(world, guards[1]));
        _report.WriteLine($"They are at {Feet(world, guards[0])} and {Feet(world, guards[1])}, {apart:F2} m apart.");
        Assert.True(apart > 1.5f, $"They are {apart} m apart.");
        Assert.Contains(guards, guard => IsBehindTheBarrier(world, guard));
    }

    // ---- Fighting from behind it ----

    /// <summary>Gives the guards Halo 3's "cover peek" habit. Call before starting.</summary>
    private void MakeThemPeek() => _level.Write("guard.actor", """
        {
          "tag": "actor", "version": 1, "non_combat_perception_time": 0.1, "surprise_distance": 0, "idle_facing_range": 0,
          "dive_from_grenade_chance": 0, "combat_position_time": [100, 100], "guard_position_time": [1, 1],
          "hide_behind_cover_time": [4, 4], "dive_into_cover_chance": 1, "emerge_from_cover_chance": 1, "flags": ["cover_peek"]
        }
        """);

    /// <summary>Hurts the one guard, and runs until it has hidden behind the barrier and come out of hiding.</summary>
    /// <param name="post">Where the guard starts, at a firing position in plain view of the player.</param>
    private (World World, DatumHandle Guard) StartPeeking(float height, float post = -5)
    {
        MakeThemPeek();
        AddBarrier(height);
        _level.AddFiringPosition("yard", new Vector3(post, 0, -2));
        World world = Start(new Vector3(post, 0, -2));
        DatumHandle guard = Guards(world)[0];
        Hurt(world, guard);
        Run(world, 160);
        Assert.True(IsBehindTheBarrier(world, guard), $"It is at {Feet(world, guard)}.");
        for (int i = 0; i < 900 && Mind(world, guard).Action == ActorAction.Cover; i++)
        {
            world.Update();
        }

        Assert.Equal(ActorAction.Fight, Mind(world, guard).Action);
        return (world, guard);
    }

    [Fact]
    public void WithCoverPeek_ItFightsFromTheBunkerItHidAt_UpToFireAndDownAgain()
    {
        (World world, DatumHandle guard) = StartPeeking(1.4f);
        (int up, int down, int seen, int unseen) = (0, 0, 0, 0);
        (float nearest, float furthest) = (float.MaxValue, float.MinValue);
        for (int i = 0; i < 900; i++)
        {
            world.Update();
            (nearest, furthest) = (Math.Min(nearest, Feet(world, guard).Z), Math.Max(furthest, Feet(world, guard).Z));
            float crouch = world.Bipeds.Get(guard).Crouch;
            (up, down) = (up + (crouch < 0.1f ? 1 : 0), down + (crouch > 0.9f ? 1 : 0));
            bool isVisible = Mind(world, guard).Props[0].IsVisible != 0;
            (seen, unseen) = (seen + (isVisible ? 1 : 0), unseen + (isVisible ? 0 : 1));
        }

        _report.WriteLine($"Up for {up} ticks and down for {down}. It saw its enemy for {seen} and not for {unseen}. Its z went from {nearest:F2} to {furthest:F2}.");

        // It stays put behind the crate, whose near side is at z = -5.7.
        Assert.True(nearest > -5.6f && furthest < -4.4f, $"Its z went from {nearest} to {furthest}.");
        Assert.Equal((ActorAction.Fight, 0), (Mind(world, guard).Action, Mind(world, guard).Position));
        Assert.True(up > 150 && down > 150, $"It was up for {up} ticks and down for {down}.");
        Assert.True(seen > 100 && unseen > 100, $"It saw its enemy for {seen} ticks and not for {unseen}.");
    }

    [Fact]
    public void WithCoverPeek_AtACorner_ItStepsOutPastTheEndOfTheCrate_AndBack()
    {
        // The crate is taller than the guard here, so it starts off to one side, where the player can see it.
        (World world, DatumHandle guard) = StartPeeking(2.2f, post: -9);
        (float least, float most, int seen, int unseen) = (float.MaxValue, float.MinValue, 0, 0);
        for (int i = 0; i < 900; i++)
        {
            world.Update();
            Vector3 feet = Feet(world, guard);
            Assert.True(MathF.Abs(feet.Z + 5.2f) < 0.6f, $"It went to {feet}.");
            (least, most) = (Math.Min(least, feet.X), Math.Max(most, feet.X));
            bool isVisible = Mind(world, guard).Props[0].IsVisible != 0;
            (seen, unseen) = (seen + (isVisible ? 1 : 0), unseen + (isVisible ? 0 : 1));
            Assert.True(world.Bipeds.Get(guard).Crouch < 0.1f, "Nobody crouches at a corner.");
        }

        _report.WriteLine($"It went from x = {least:F2} to {most:F2}. It saw its enemy for {seen} ticks and not for {unseen}.");
        Assert.Equal((ActorAction.Fight, 0), (Mind(world, guard).Action, Mind(world, guard).Position));
        Assert.True(most - least > 0.7f, $"It only moved {most - least} m.");

        // One end of its walk is behind the crate, which runs from x = -6.5 to -3.5, and the other is past its end.
        Assert.True(least < -6.6f || most > -3.4f, $"It never got past the end of the crate: {least} to {most}.");
        Assert.True(seen > 100 && unseen > 100, $"It saw its enemy for {seen} ticks and not for {unseen}.");
    }

    [Fact]
    public void OnceItHasBeenUpAndNotSeenItsEnemy_ItStopsFightingFromCover_AndGoesToLook()
    {
        _level.Place("scenery", "screen.scenery", new Vector3(40, 2, 38));
        (World world, DatumHandle guard) = StartPeeking(1.4f);
        Run(world, 300);
        Assert.Equal(ActorAction.Fight, Mind(world, guard).Action);

        // The player is gone behind a screen a long way off.
        world.Objects.SetTransform(world.Player.Biped, new Vector3(40, 0.97f, 40), Quaternion.Identity);
        Run(world, 600);
        Assert.Contains(Mind(world, guard).Action, (ActorAction[])[ActorAction.Alert, ActorAction.Search, ActorAction.Wait, ActorAction.Return]);
        Assert.True(world.Bipeds.Get(guard).Crouch < 0.1f);
    }

    // ---- Making somewhere to hide ----

    /// <summary>
    /// A guard in the open with nothing to hide behind but a slab lying flat nearby,
    /// 2 m by 1.3 m and 0.4 m thick, between it and the player. Then it is hurt.
    /// </summary>
    /// <returns>The world three seconds later, the guard and the slab.</returns>
    private (World World, DatumHandle Guard, DatumHandle Slab) HurtBesideASlab(string flags, float mass = 60)
    {
        _level.Write("guard.actor", $$"""
            {
              "tag": "actor", "version": 1, "non_combat_perception_time": 0.1, "surprise_distance": 0, "idle_facing_range": 0,
              "dive_from_grenade_chance": 0, "combat_position_time": [100, 100], "guard_position_time": [1, 1],
              "hide_behind_cover_time": [4, 4], "dive_into_cover_chance": 1, "emerge_from_cover_chance": 1, "flags": [{{flags}}]
            }
            """);
        _level.Write("slab.model", """{ "tag": "model", "version": 1 }""");
        _level.Write("slab.crate", $$"""{ "tag": "crate", "version": 1, "model": "slab.model", "size": [2, 0.4, 1.3], "mass": {{mass}} }""");
        _level.Place("crates", "slab.crate", new Vector3(-5, 0.2f, -6), "slab");
        Assert.Equal(["slab.model"], _level.GenerateCrateMarkers().Tags);
        _level.AddFiringPosition("yard", new Vector3(-5, 0, -2));
        World world = Start(new Vector3(-5, 0, -2));
        DatumHandle guard = Guards(world)[0];
        Hurt(world, guard);
        Run(world, 180);
        _report.WriteLine($"It is {Mind(world, guard).Action} at {Feet(world, guard)}, crouched {world.Bipeds.Get(guard).Crouch:F2}. The slab is at {_level.Find(world, "slab").Position}.");
        return (world, guard, _level.FindHandle(world, "slab"));
    }

    [Fact]
    public void WithNowhereToHide_AnActorThatMakesCover_StandsAFlatCrateOnItsEdge_AndHidesBehindIt()
    {
        (World world, DatumHandle guard, DatumHandle slab) = HurtBesideASlab("\"knock_to_make_cover\"");
        ObjectData stood = world.Objects.Get(slab);

        // It is on its long edge where it lay: its middle 0.65 m up, and what was its top now faces sideways.
        Assert.Equal(0.65f, stood.Position.Y, 0.05f);
        Assert.True(MathF.Abs(Vector3.Transform(Vector3.UnitY, stood.Rotation).Y) < 0.1f, "It should be on its edge.");
        Assert.True(new Vector2(stood.Position.X + 5, stood.Position.Z + 6).Length() < 0.2f, $"It is at {stood.Position}.");

        // The guard is behind it, down, and out of sight.
        Assert.InRange(Feet(world, guard).Z, -5.4f, -4.5f);
        Assert.Equal((ActorAction.Cover, 0), (Mind(world, guard).Action, Mind(world, guard).Props[0].IsVisible));
        Assert.True(world.Bipeds.Get(guard).Crouch > 0.9f);

        // And there it stays standing.
        Run(world, 120);
        Assert.Equal(0.65f, world.Objects.Get(slab).Position.Y, 0.05f);
    }

    [Theory]
    [InlineData("", 60)]
    [InlineData("\"knock_to_make_cover\"", 900)]
    public void WithoutTheFlag_OrBesideACrateTooHeavyForIt_TheCrateStaysFlat(string flags, float mass)
    {
        (World world, DatumHandle guard, DatumHandle slab) = HurtBesideASlab(flags, mass);
        Assert.Equal(0.2f, world.Objects.Get(slab).Position.Y, 0.05f);
        Assert.NotEqual(ActorAction.Cover, Mind(world, guard).Action);
    }

    [Fact]
    public void HidingBehindACrate_GoesTheSameWayFromASnapshot_AndCostsNoMemory()
    {
        AddBarrier();
        _level.AddFiringPosition("yard", new Vector3(-5, 0, -2));
        World world = Start(new Vector3(-5, 0, -2));
        DatumHandle guard = Guards(world)[0];
        Hurt(world, guard);
        Run(world, 30);
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        Run(world, 300);
        ulong after = world.Checksum();
        Assert.True(world.TryRestore(snapshot));
        Run(world, 300);
        Assert.Equal(after, world.Checksum());
        Assert.True(world.TryRestore(snapshot));
        SteadyState.AssertNoAllocation(() => Run(world, 120));
    }
}

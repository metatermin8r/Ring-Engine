using System.Numerics;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Xunit.Abstractions;

namespace Tests;

/// <summary>
/// Characters too big for the level's navmesh, on foot and in the air. There is one
/// walkable area, made for those of the usual size, as in Halo 2. A big one finds
/// its way on it, keeps out of gaps it would wedge in, and walks into small things
/// that others go round.
/// </summary>
public sealed class BigCharacterTests : IDisposable
{
    /// <summary>Half as wide as the brute is, and half as tall.</summary>
    private const float BruteRadius = 0.9f;
    private const float BruteHalfHeight = 1.3f;

    private readonly TestLevel _level = new();
    private readonly ITestOutputHelper _report;

    public BigCharacterTests(ITestOutputHelper report)
    {
        _report = report;
        _level.Write("trooper.biped", """{ "tag": "biped", "version": 1 }""");
        _level.Write("brute.biped", """
            { "tag": "biped", "version": 1, "default_team": "enemy", "height": 2.6, "radius": 0.9, "eye_height": 2.3, "ai_size": "large", "run_speed": 4, "mass": 400, "push_force": 4000 }
            """);
        _level.Write("blind.actor", """{ "tag": "actor", "version": 1, "max_vision_distance": 0, "hearing_distance": 0, "idle_facing_range": 0 }""");
        _level.Write("smasher.actor", """
            { "tag": "actor", "version": 1, "max_vision_distance": 0, "hearing_distance": 0, "idle_facing_range": 0, "obstacle_smashable_size": "medium" }
            """);
        _level.Write("barger.actor", """
            { "tag": "actor", "version": 1, "max_vision_distance": 0, "hearing_distance": 0, "idle_facing_range": 0, "obstacle_ignore_size": "medium" }
            """);
        foreach (string mind in (string[])["blind", "smasher", "barger"])
        {
            _level.Write($"{mind}.actor_variant", $$"""
                { "tag": "actor_variant", "version": 1, "actor_definition": "{{mind}}.actor", "unit": "brute.biped", "flags": ["cannot_use_ranged_weapons"] }
                """);
        }

        _level.Write("long.scenery", """{ "tag": "scenery", "version": 1, "size": [1, 4, 12] }""");
    }

    public void Dispose() => _level.Dispose();

    private void AddTrooper(Vector3 feet, string name) =>
        _level.Place("bipeds", "trooper.biped", feet + new Vector3(0, 0.97f, 0), name);

    private void AddBrute(Vector3 feet, string name = "brute") =>
        _level.Place("bipeds", "brute.biped", feet + new Vector3(0, BruteHalfHeight + 0.02f, 0), name);

    private Vector3 Feet(World world, string name)
    {
        DatumHandle handle = _level.FindHandle(world, name);
        return world.Objects.Get(handle).Position - new Vector3(0, ((BipedTag)world.Objects.GetDefinition(handle)).Size.Y / 2, 0);
    }

    private WalkState State(World world, string name) => world.Navigation.Get(_level.FindHandle(world, name)).State;

    private World Start()
    {
        World world = _level.Start();
        for (int i = 0; i < 20; i++)
        {
            world.Update();
        }

        return world;
    }

    /// <summary>Sends someone somewhere and runs until they stop. Returns how long that took.</summary>
    private int Walk(World world, string name, Vector3 goal, int limit, Action? eachTick = null)
    {
        Assert.True(world.Navigation.WalkTo(_level.FindHandle(world, name), goal));
        int start = world.Tick;
        do
        {
            world.Update();
            eachTick?.Invoke();
        }
        while (State(world, name) == WalkState.Walking && world.Tick < start + limit);

        _report.WriteLine($"{name}: {State(world, name)} at {Feet(world, name)} after {world.Tick - start} ticks");
        return world.Tick - start;
    }

    /// <summary>
    /// A wall along Z through the middle, with a doorway 1.2 m wide at z = 0 and one 3 m
    /// wide at z = 14. A trooper, 0.7 m wide, fits both. A brute, 1.8 m wide, fits only
    /// the wide one.
    /// </summary>
    private void AddWallWithTwoDoorways()
    {
        _level.AddFloor();
        _level.Place("scenery", "long.scenery", new Vector3(0, 2, -18.6f));
        _level.Place("scenery", "long.scenery", new Vector3(0, 2, -6.6f));
        _level.Place("scenery", "long.scenery", new Vector3(0, 2, 6.6f));
        _level.Place("scenery", "long.scenery", new Vector3(0, 2, 21.6f));
    }

    // ---- The walkable area ----

    [Fact]
    public void TheWalkableArea_IsSizedByThoseOfTheUsualSize_AndABigOneIsLeftOut()
    {
        _level.AddFloor();
        AddTrooper(new Vector3(-4, 0, 0), "small");
        AddBrute(new Vector3(-8, 0, 0));
        NavmeshWalker walker = NavmeshSource.FindWalker((ScenarioTag)_level.Document.Slot.Tag);
        Assert.Equal((0.35f, 1.9f), (walker.Radius, walker.Height));

        // What everyone must be able to do still counts the big one, so wherever the way leads, it can follow.
        Assert.Equal(4, walker.RunSpeed);
    }

    [Fact]
    public void ABipedThatDoesNotSayItIsBig_StillSizesTheWalkableArea_AsItAlwaysDid()
    {
        _level.Write("brute.biped", """{ "tag": "biped", "version": 1, "height": 2.6, "radius": 0.9 }""");
        _level.AddFloor();
        AddTrooper(new Vector3(-4, 0, 0), "small");
        AddBrute(new Vector3(-8, 0, 0));
        NavmeshWalker walker = NavmeshSource.FindWalker((ScenarioTag)_level.Document.Slot.Tag);
        Assert.Equal((0.9f, 2.6f), (walker.Radius, walker.Height));
    }

    [Fact]
    public void ALevelOfNothingButBigOnes_IsMadeToFitThem()
    {
        _level.AddFloor();
        AddBrute(new Vector3(-8, 0, 0));
        _level.SetPlayer("brute.biped", new Vector3(8, 0, 0));
        Assert.Equal(0.9f, NavmeshSource.FindWalker((ScenarioTag)_level.Document.Slot.Tag).Radius);
    }

    // ---- Finding a way ----

    [Fact]
    public void ABigOne_GoesByTheDoorwayItFits_WhileATrooperTakesTheNarrowOne()
    {
        AddWallWithTwoDoorways();
        AddTrooper(new Vector3(-4, 0, -1), "small");
        AddBrute(new Vector3(-4, 0, 2));
        Assert.Empty(_level.GeneratePathfinding());
        World world = Start();

        // Where each crosses the line of the wall.
        float smallCrossing = float.NaN;
        float bigCrossing = float.NaN;
        int small = Walk(world, "small", new Vector3(4, 0, 0), 900, () =>
            smallCrossing = MathF.Abs(Feet(world, "small").X) < 0.3f ? Feet(world, "small").Z : smallCrossing);
        Assert.Equal(WalkState.Arrived, State(world, "small"));
        Assert.InRange(smallCrossing, -0.6f, 0.6f);
        Assert.True(small < 200, $"The trooper took {small} ticks.");

        int big = Walk(world, "brute", new Vector3(4, 0, 4), 1500, () =>
            bigCrossing = MathF.Abs(Feet(world, "brute").X) < 0.3f ? Feet(world, "brute").Z : bigCrossing);
        Assert.Equal(WalkState.Arrived, State(world, "brute"));
        Assert.True(Vector3.Distance(Feet(world, "brute"), new Vector3(4, 0, 4)) < 0.5f, $"It is at {Feet(world, "brute")}.");

        // Through the middle of the wide doorway, with room either side, and without stopping to struggle.
        Assert.InRange(bigCrossing, 12.6f + BruteRadius, 15.6f - BruteRadius);
        Assert.True(big < 600, $"The brute took {big} ticks.");
    }

    [Fact]
    public void WithOnlyADoorwayTooNarrowForIt_ABigOneGoesAsNearAsItCan_AndDoesNotWedgeInIt()
    {
        // A floor 30 m by 20 m with a wall right across it, so the doorway is the only way.
        _level.Write("pad.scenery", """{ "tag": "scenery", "version": 1, "size": [30, 1, 20] }""");
        _level.Write("half.scenery", """{ "tag": "scenery", "version": 1, "size": [1, 4, 9.4] }""");
        _level.Place("scenery", "pad.scenery", new Vector3(0, -0.5f, 0));
        _level.Place("scenery", "half.scenery", new Vector3(0, 2, -5.3f));
        _level.Place("scenery", "half.scenery", new Vector3(0, 2, 5.3f));
        AddTrooper(new Vector3(-6, 0, -4), "small");
        AddBrute(new Vector3(-8, 0, 5));
        Assert.Empty(_level.GeneratePathfinding());
        World world = Start();
        Walk(world, "small", new Vector3(6, 0, 0), 900);
        Assert.Equal(WalkState.Arrived, State(world, "small"));

        float furthest = float.MinValue;
        int ticks = Walk(world, "brute", new Vector3(6, 0, 3), 1500, () => furthest = Math.Max(furthest, Feet(world, "brute").X));
        Assert.Equal(WalkState.GaveUp, State(world, "brute"));

        // It never put so much as a shoulder into the doorway, and it knew at once: no eight seconds of pushing.
        Assert.True(furthest < -0.5f - BruteRadius + 0.3f, $"It got to x = {furthest}.");
        Assert.True(ticks < 400, $"It took {ticks} ticks to give up.");
    }

    [Fact]
    public void ABigOne_TurnsTheEndOfAWall_WithoutStoppingAtIt()
    {
        _level.AddFloor();
        _level.Place("scenery", "long.scenery", new Vector3(0, 2, 0));
        AddTrooper(new Vector3(-20, 0, -20), "small");
        AddBrute(new Vector3(-4, 0, 0));
        Assert.Empty(_level.GeneratePathfinding());
        World world = Start();

        // The wall's ends are at z = 6 and -6, so the way is about 16 m, which is four seconds at its speed.
        float slowest = float.MaxValue;
        int ticks = Walk(world, "brute", new Vector3(4, 0, 0), 1500, () =>
        {
            if (world.Tick > 60 && Vector3.Distance(Feet(world, "brute"), new Vector3(4, 0, 0)) > 2)
            {
                Vector3 velocity = world.Bipeds.Get(_level.FindHandle(world, "brute")).Velocity;
                slowest = Math.Min(slowest, new Vector2(velocity.X, velocity.Z).Length());
            }
        });
        Assert.Equal(WalkState.Arrived, State(world, "brute"));
        Assert.True(ticks < 360, $"It took {ticks} ticks.");
        Assert.True(slowest > 2, $"It slowed to {slowest} m/s on the way.");
    }

    [Fact]
    public void AnActorsPathfindingRadius_IsUsedInsteadOfItsBodys()
    {
        // Told to leave only as much room as a trooper needs, the brute tries the narrow doorway, which it does not fit.
        _level.Write("squeezer.actor", """
            { "tag": "actor", "version": 1, "max_vision_distance": 0, "hearing_distance": 0, "idle_facing_range": 0, "pathfinding_radius": 0.35 }
            """);
        _level.Write("squeezer.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "squeezer.actor", "unit": "brute.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        AddWallWithTwoDoorways();
        AddTrooper(new Vector3(-20, 0, -20), "small");
        _level.Place("actors", "squeezer.actor_variant", new Vector3(-4, BruteHalfHeight + 0.02f, 2), "tight");
        _level.Place("actors", "blind.actor_variant", new Vector3(-8, BruteHalfHeight + 0.02f, 4), "wide");
        Assert.Empty(_level.GeneratePathfinding());
        World world = Start();
        Assert.True(world.Navigation.WalkTo(_level.FindHandle(world, "tight"), new Vector3(4, 0, 0)));
        Assert.True(world.Navigation.WalkTo(_level.FindHandle(world, "wide"), new Vector3(8, 0, 4)));
        for (int i = 0; i < 90; i++)
        {
            world.Update();
        }

        // One heads for the narrow doorway at z = 0, and the other away from it, for the wide one at z = 14.
        Assert.True(Feet(world, "tight").Z < 1.5f, $"The one with the small radius is at {Feet(world, "tight")}.");
        Assert.True(Feet(world, "wide").Z > 6, $"The one with its body's radius is at {Feet(world, "wide")}.");
    }

    // ---- Room overhead ----

    /// <summary>
    /// A wall along Z with two doorways 3 m wide. The one at z = 0 has a beam across it
    /// 2.2 m up, which a trooper walks under and a brute, 2.6 m tall, does not fit
    /// under. The one at z = 14 is open to the sky, unless there is to be only the one.
    /// </summary>
    private void AddWallWithALowDoorway(bool onlyTheLowOne = false)
    {
        _level.Write("beam.scenery", """{ "tag": "scenery", "version": 1, "size": [1, 1.8, 3] }""");
        _level.Write("pad.scenery", """{ "tag": "scenery", "version": 1, "size": [30, 1, 40] }""");
        _level.Write("side.scenery", """{ "tag": "scenery", "version": 1, "size": [1, 4, 18.5] }""");
        _level.Write("short.scenery", """{ "tag": "scenery", "version": 1, "size": [1, 4, 11] }""");
        _level.Place("scenery", "pad.scenery", new Vector3(0, -0.5f, 0));
        _level.Place("scenery", "beam.scenery", new Vector3(0, 3.1f, 0));
        _level.Place("scenery", "side.scenery", new Vector3(0, 2, -10.75f));
        if (onlyTheLowOne)
        {
            _level.Place("scenery", "side.scenery", new Vector3(0, 2, 10.75f));
        }
        else
        {
            // From the low doorway to z = 12.5, then the open doorway, then on to the edge of the floor.
            _level.Place("scenery", "short.scenery", new Vector3(0, 2, 7));
            _level.Place("scenery", "long.scenery", new Vector3(0, 2, 21.5f));
        }
    }

    [Fact]
    public void ATallOne_GoesRoundADoorwayTooLowForIt_WhileATrooperWalksUnder()
    {
        AddWallWithALowDoorway();
        AddTrooper(new Vector3(-4, 0, -1), "small");
        AddBrute(new Vector3(-5, 0, 3));
        Assert.Empty(_level.GeneratePathfinding());
        World world = Start();

        float smallCrossing = float.NaN;
        float bigCrossing = float.NaN;
        Walk(world, "small", new Vector3(4, 0, -1), 900, () =>
            smallCrossing = MathF.Abs(Feet(world, "small").X) < 0.3f ? Feet(world, "small").Z : smallCrossing);
        Assert.Equal(WalkState.Arrived, State(world, "small"));
        Assert.InRange(smallCrossing, -1.5f, 1.5f);

        int big = Walk(world, "brute", new Vector3(5, 0, 3), 1500, () =>
            bigCrossing = MathF.Abs(Feet(world, "brute").X) < 0.3f ? Feet(world, "brute").Z : bigCrossing);
        Assert.Equal(WalkState.Arrived, State(world, "brute"));
        Assert.InRange(bigCrossing, 12.5f + BruteRadius, 15.5f - BruteRadius);
        Assert.True(big < 600, $"The brute took {big} ticks.");
    }

    [Fact]
    public void WithOnlyADoorwayTooLowForIt_ATallOneStopsShortOfIt_AndDoesNotPushAtIt()
    {
        AddWallWithALowDoorway(onlyTheLowOne: true);
        AddTrooper(new Vector3(-10, 0, -10), "small");
        AddBrute(new Vector3(-8, 0, 5));
        Assert.Empty(_level.GeneratePathfinding());
        World world = Start();
        float furthest = float.MinValue;
        int ticks = Walk(world, "brute", new Vector3(6, 0, 3), 1500, () => furthest = Math.Max(furthest, Feet(world, "brute").X));
        Assert.Equal(WalkState.GaveUp, State(world, "brute"));
        Assert.True(furthest < -0.5f - BruteRadius, $"It got to x = {furthest}.");
        Assert.True(ticks < 400, $"It took {ticks} ticks to give up.");
    }

    // ---- Choosing where to fight from ----

    /// <summary>
    /// A wall right across the floor with one doorway, too narrow for a brute, and two
    /// firing positions: a near one through the doorway and a far one on this side.
    /// Someone on guard goes to the nearest it can use.
    /// </summary>
    /// <returns>Which firing position the one on guard chose, counted from 1, and where it ended up.</returns>
    private (int Position, Vector3 Feet) GuardBesideANarrowDoorway(string variant, float halfHeight)
    {
        _level.Write("pad.scenery", """{ "tag": "scenery", "version": 1, "size": [30, 1, 20] }""");
        _level.Write("half.scenery", """{ "tag": "scenery", "version": 1, "size": [1, 4, 9.4] }""");
        _level.Place("scenery", "pad.scenery", new Vector3(0, -0.5f, 0));
        _level.Place("scenery", "half.scenery", new Vector3(0, 2, -5.3f));
        _level.Place("scenery", "half.scenery", new Vector3(0, 2, 5.3f));
        AddTrooper(new Vector3(-13, 0, 8), "small");
        _level.AddSquad("guards", "one", variant, [(new Vector3(-3, halfHeight + 0.02f, 3), 0f)],
            ("initial_state", SquadState.Guarding), ("attacking_guard", PositionGroups.A));
        _level.AddFiringPosition("guards", new Vector3(3, 0, 3));
        _level.AddFiringPosition("guards", new Vector3(-12, 0, -6));
        Assert.Empty(_level.GeneratePathfinding());
        World world = Start();
        for (int i = 0; i < 600; i++)
        {
            world.Update();
        }

        DatumHandle guard = _level.FindHandle(world, "one");
        Vector3 feet = world.Objects.Get(guard).Position - new Vector3(0, halfHeight, 0);
        int position = world.State.Actors.Items[world.Objects.Get(guard).Details.Index].Position;
        _report.WriteLine($"{variant}: chose {position}, and is at {feet}");
        return (position, feet);
    }

    [Fact]
    public void ABigOne_ChoosesAFiringPositionItCanGetTo_NotANearerOneItCannot()
    {
        (int position, Vector3 feet) = GuardBesideANarrowDoorway("blind.actor_variant", BruteHalfHeight);
        Assert.Equal(2, position);
        Assert.True(Vector3.Distance(feet, new Vector3(-12, 0, -6)) < 1, $"It is at {feet}.");
    }

    [Fact]
    public void ATrooper_ChoosesTheNearerOne_ThroughTheDoorway()
    {
        _level.Write("small.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "blind.actor", "unit": "trooper.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        (int position, Vector3 feet) = GuardBesideANarrowDoorway("small.actor_variant", 0.95f);
        Assert.Equal(1, position);
        Assert.True(Vector3.Distance(feet, new Vector3(3, 0, 3)) < 1, $"It is at {feet}.");
    }

    // ---- What is in the way ----

    /// <summary>A brute with a crate between it and where it is sent, and a trooper far away so the level is made for troopers.</summary>
    /// <returns>How far the crate went, how far the brute strayed from the straight line, and how far to one side the crate went.</returns>
    private (float CrateMoved, float Strayed, float CrateAside) WalkThroughACrate(string mind, string crate = "box.crate")
    {
        _level.AddFloor();
        AddTrooper(new Vector3(-20, 0, -20), "small");
        _level.Place("crates", crate, new Vector3(0, 0.5f, 0.2f), "box");
        _level.Place("actors", $"{mind}.actor_variant", new Vector3(-6, BruteHalfHeight + 0.02f, 0), "brute");
        Assert.Empty(_level.GeneratePathfinding());
        World world = Start();
        Vector3 before = _level.Find(world, "box").Position;
        float strayed = 0;
        float aside = 0;
        Walk(world, "brute", new Vector3(6, 0, 0), 900, () =>
        {
            strayed = Math.Max(strayed, MathF.Abs(Feet(world, "brute").Z));

            // While the brute is still coming, so that a crate shoved all the way to where it stops does not count.
            aside = Feet(world, "brute").X < 3 ? MathF.Abs(_level.Find(world, "box").Position.Z - before.Z) : aside;
        });
        Assert.Equal(WalkState.Arrived, State(world, "brute"));
        float moved = Vector3.Distance(before, _level.Find(world, "box").Position);
        _report.WriteLine($"{mind}: the crate went {moved:F2} m, {aside:F2} m of it to one side, and the brute strayed {strayed:F2} m");
        return (moved, strayed, aside);
    }

    [Fact]
    public void WithNoRuleForIt_ABigOneGoesRoundACrate_AsAnyoneDoes()
    {
        (float moved, float strayed, _) = WalkThroughACrate("blind");
        Assert.True(moved < 0.3f, $"The crate went {moved} m.");
        Assert.True(strayed > 0.6f, $"It strayed only {strayed} m.");
    }

    [Fact]
    public void ACrateItSmashes_IsWalkedStraightInto_AndKnockedAside()
    {
        (float moved, float strayed, float aside) = WalkThroughACrate("smasher");
        Assert.True(strayed < 0.4f, $"It strayed {strayed} m.");
        Assert.True(moved > 1.5f, $"The crate went only {moved} m.");
        Assert.True(aside > 1.5f, $"The crate went only {aside} m to one side.");
    }

    [Fact]
    public void ACrateItIgnores_IsWalkedStraightInto_AndOnlyShovedAlong()
    {
        (float moved, float strayed, float aside) = WalkThroughACrate("barger");
        Assert.True(strayed < 0.4f, $"It strayed {strayed} m.");
        Assert.True(moved > 0.3f, $"The crate went only {moved} m.");
        Assert.True(aside < 1, $"The crate went {aside} m to one side, which is a knock and not a shove.");
    }

    [Theory]
    [InlineData("large", true)]
    [InlineData("immobile", true)]
    [InlineData("small", false)]
    public void ACrateBiggerThanItSmashes_IsGoneRound(string size, bool goesRound)
    {
        _level.Write("sized.crate", $$"""{ "tag": "crate", "version": 1, "ai_size": "{{size}}" }""");
        (float moved, float strayed, _) = WalkThroughACrate("smasher", "sized.crate");
        Assert.Equal(goesRound, strayed > 0.6f);
        Assert.Equal(goesRound, moved < 0.3f);
    }

    /// <summary>A brute sent straight through where a trooper stands.</summary>
    /// <returns>How far the trooper ended up from where it stood, how high it was thrown, and how far the brute strayed.</returns>
    private (float Moved, float Thrown, float Strayed) WalkThroughATrooper(string mind)
    {
        _level.AddFloor();
        AddTrooper(new Vector3(0, 0, 0.2f), "small");
        _level.Place("actors", $"{mind}.actor_variant", new Vector3(-6, BruteHalfHeight + 0.02f, 0), "brute");
        Assert.Empty(_level.GeneratePathfinding());
        World world = Start();
        Vector3 before = Feet(world, "small");
        (float thrown, float strayed) = (0, 0);
        Walk(world, "brute", new Vector3(6, 0, 0), 900, () =>
        {
            thrown = Math.Max(thrown, Feet(world, "small").Y);
            strayed = Math.Max(strayed, MathF.Abs(Feet(world, "brute").Z));
        });
        Assert.Equal(WalkState.Arrived, State(world, "brute"));
        float moved = Vector3.Distance(before, Feet(world, "small"));
        _report.WriteLine($"{mind}: the trooper went {moved:F2} m and {thrown:F2} m up, and the brute strayed {strayed:F2} m");
        Assert.False(world.Bipeds.Get(_level.FindHandle(world, "small")).IsDead);
        return (moved, thrown, strayed);
    }

    [Fact]
    public void SomeoneOfASizeItSmashes_IsKnockedOffTheirFeet_AndAside()
    {
        (float moved, float thrown, float strayed) = WalkThroughATrooper("smasher");
        Assert.True(strayed < 0.4f, $"It strayed {strayed} m.");
        Assert.True(moved > 1, $"The trooper went only {moved} m.");
        Assert.True(thrown > 0.05f, $"The trooper only got {thrown} m off the ground.");
    }

    [Theory]
    [InlineData("smasher", 0)]
    [InlineData("trampler", 30)]
    public void SomeoneKnockedAside_IsHurt_IfTheActorTramples(string mind, float hurt)
    {
        _level.Write("stamp.damage_effect", """{ "tag": "damage_effect", "version": 2, "damage_lower_bound": 30, "damage_upper_bound": [30, 30] }""");
        _level.Write("trampler.actor", """
            {
              "tag": "actor", "version": 1, "max_vision_distance": 0, "hearing_distance": 0, "idle_facing_range": 0,
              "obstacle_smashable_size": "medium", "trample_damage": "stamp.damage_effect"
            }
            """);
        _level.Write("trampler.actor_variant", """{ "tag": "actor_variant", "version": 1, "actor_definition": "trampler.actor", "unit": "brute.biped" }""");
        _level.AddFloor();
        AddTrooper(new Vector3(0, 0, 0.2f), "small");
        _level.Place("actors", $"{mind}.actor_variant", new Vector3(-6, BruteHalfHeight + 0.02f, 0), "brute");
        Assert.Empty(_level.GeneratePathfinding());
        World world = Start();
        BipedData before = world.Bipeds.Get(_level.FindHandle(world, "small"));
        Walk(world, "brute", new Vector3(6, 0, 0), 900, () => { });
        BipedData after = world.Bipeds.Get(_level.FindHandle(world, "small"));

        // Thrown once and hurt once: whoever is on the way up is not thrown again.
        Assert.Equal(hurt, before.Shield + before.Health - (after.Shield + after.Health), 0.01f);
    }

    [Fact]
    public void WithNoRuleForIt_ABigOneGoesRoundSomeoneInItsWay()
    {
        (float moved, float thrown, float strayed) = WalkThroughATrooper("blind");
        Assert.True(moved < 0.3f && thrown < 0.05f, $"The trooper went {moved} m and {thrown} m up.");
        Assert.True(strayed > 0.6f, $"It strayed only {strayed} m.");
    }

    /// <summary>
    /// A wall with one gap 2 m wide, and a crate too heavy to shove sitting in it, a
    /// meter tall. The only way through is over the crate.
    /// </summary>
    /// <returns>How the walk ended.</returns>
    private WalkState CrossByThePluggedGap(string leaps)
    {
        _level.Write("leaper.actor", $$"""
            { "tag": "actor", "version": 1, "max_vision_distance": 0, "hearing_distance": 0, "idle_facing_range": 0{{leaps}} }
            """);
        _level.Write("leaper.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "leaper.actor", "unit": "trooper.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.Write("plug.crate", """{ "tag": "crate", "version": 1, "size": [2, 1, 2], "mass": 90000 }""");
        _level.Write("wide.scenery", """{ "tag": "scenery", "version": 1, "size": [60, 3, 1] }""");
        _level.AddFloor();
        _level.Place("scenery", "wide.scenery", new Vector3(-31, 1.5f, 0));
        _level.Place("scenery", "wide.scenery", new Vector3(31, 1.5f, 0));
        _level.Place("crates", "plug.crate", new Vector3(0, 0.5f, 0));
        _level.Place("actors", "leaper.actor_variant", new Vector3(0, 0.97f, 6), "walker");
        Assert.Empty(_level.GeneratePathfinding());
        World world = Start();
        Walk(world, "walker", new Vector3(0, 0, -6), 2000);
        return State(world, "walker");
    }

    [Theory]
    [InlineData("", WalkState.Arrived)]
    [InlineData(""", "obstacle_leap_min_size": "small", "obstacle_leap_max_size": "large" """, WalkState.Arrived)]
    [InlineData(""", "obstacle_leap_max_size": "small" """, WalkState.GaveUp)]
    [InlineData(""", "obstacle_leap_min_size": "large" """, WalkState.GaveUp)]
    public void ACrateInTheWay_IsJumpedOnto_OnlyIfItsSizeIsOneTheActorLeaps(string leaps, WalkState expected) =>
        Assert.Equal(expected, CrossByThePluggedGap(leaps));

    // ---- In the air ----

    private const float HulkRadius = 2.5f;

    /// <summary>
    /// Two tall walls in a line across the way, with a gap between them, and one flyer
    /// 5 m across and one 0.8 m across, both on the near side.
    /// </summary>
    private World StartAtAGapInTheAir(float gap)
    {
        _level.Write("hulk.biped", """
            {
              "tag": "biped", "version": 1, "default_team": "enemy", "flags": ["flying"], "height": 4, "radius": 2.5, "eye_height": 2,
              "ai_size": "huge", "flying_max_velocity": 6, "flying_max_sidestep_velocity": 3, "flying_acceleration": 8, "flying_deceleration": 8
            }
            """);
        _level.Write("drone.biped", """
            { "tag": "biped", "version": 1, "default_team": "enemy", "flags": ["flying"], "height": 1, "radius": 0.4, "eye_height": 0.6 }
            """);
        _level.Write("hulk.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "blind.actor", "unit": "hulk.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.Write("drone.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "blind.actor", "unit": "drone.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.AddFloor();
        _level.Place("scenery", "wall.scenery", new Vector3(0, 15, -(5 + gap / 2)));
        _level.Place("scenery", "wall.scenery", new Vector3(0, 15, 5 + gap / 2));
        _level.Place("actors", "hulk.actor_variant", new Vector3(-10, 6 + HulkRadius, 0), "hulk");
        _level.Place("actors", "drone.actor_variant", new Vector3(-10, 14, 0), "drone");
        _level.SetEncounter("test", "flags", EncounterFlags.ThreeDFiringPositions);
        _level.SetPlayer("trooper.biped", new Vector3(-30, 0, -30));
        return Start();
    }

    [Fact]
    public void ABigFlyer_WillNotSetOffThroughAGapNarrowerThanItIs_ThoughASmallOneWill()
    {
        World world = StartAtAGapInTheAir(gap: 4);
        Assert.False(world.Navigation.WalkTo(_level.FindHandle(world, "hulk"), new Vector3(10, 6, 0)));
        Assert.True(world.Navigation.WalkTo(_level.FindHandle(world, "drone"), new Vector3(10, 14, 0)));
    }

    [Fact]
    public void ABigFlyer_FliesThroughAGapItFits_AndStopsWhereItWasSent()
    {
        World world = StartAtAGapInTheAir(gap: 7);
        var goal = new Vector3(10, 6, 0);
        float nearestWall = float.MaxValue;
        int ticks = Walk(world, "hulk", goal, 1200, () =>
        {
            // How near its middle comes to either wall's edge of the gap, as it passes between them.
            Vector3 middle = _level.Find(world, "hulk").Position;
            if (MathF.Abs(middle.X) < 0.5f)
            {
                nearestWall = Math.Min(nearestWall, 3.5f - MathF.Abs(middle.Z));
            }
        });
        Assert.Equal(WalkState.Arrived, State(world, "hulk"));
        Assert.True(Vector3.Distance(Feet(world, "hulk"), goal) < 0.5f, $"It is at {Feet(world, "hulk")}.");
        Assert.True(nearestWall >= HulkRadius - 0.05f, $"Its middle came within {nearestWall} m of a wall.");
        Assert.True(ticks < 400, $"It took {ticks} ticks.");
    }

    [Fact]
    public void ABigFlyer_GoesRoundSomethingLoose_AndASmallFlyerGoesRoundIt()
    {
        World world = StartAtAGapInTheAir(gap: 20);
        Assert.True(world.Navigation.WalkTo(_level.FindHandle(world, "hulk"), new Vector3(10, 6, 0)));
        Assert.True(world.Navigation.WalkTo(_level.FindHandle(world, "drone"), new Vector3(-10, 3, 0)));
        float nearest = float.MaxValue;
        for (int i = 0; i < 600; i++)
        {
            world.Update();
            nearest = Math.Min(nearest, Vector3.Distance(_level.Find(world, "hulk").Position, _level.Find(world, "drone").Position));
        }

        _report.WriteLine($"They came within {nearest:F2} m of each other, middle to middle.");
        Assert.Equal((WalkState.Arrived, WalkState.Arrived), (State(world, "hulk"), State(world, "drone")));
    }

    // ---- Saving ----

    [Fact]
    public void ABigOnesWalk_GoesTheSameWayFromASnapshot_AndCostsNoMemory()
    {
        AddWallWithTwoDoorways();
        AddTrooper(new Vector3(-20, 0, -20), "small");
        _level.Place("crates", "box.crate", new Vector3(-3, 0.5f, 8), "box");
        _level.Place("actors", "smasher.actor_variant", new Vector3(-4, BruteHalfHeight + 0.02f, 2), "brute");
        Assert.Empty(_level.GeneratePathfinding());
        World world = Start();
        Assert.True(world.Navigation.WalkTo(_level.FindHandle(world, "brute"), new Vector3(4, 0, 0)));
        for (int i = 0; i < 45; i++)
        {
            world.Update();
        }

        Assert.Equal(WalkState.Walking, State(world, "brute"));
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        for (int i = 0; i < 600; i++)
        {
            world.Update();
        }

        ulong after = world.Checksum();
        Assert.Equal(WalkState.Arrived, State(world, "brute"));
        Assert.True(world.TryRestore(snapshot));
        for (int i = 0; i < 600; i++)
        {
            world.Update();
        }

        Assert.Equal(after, world.Checksum());
        Assert.True(world.TryRestore(snapshot));
        SteadyState.AssertNoAllocation(() =>
        {
            for (int i = 0; i < 120; i++)
            {
                world.Update();
            }
        });
    }
}

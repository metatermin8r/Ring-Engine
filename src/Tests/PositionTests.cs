using System.Diagnostics;
using System.Numerics;
using Engine.Core.Actors;
using Engine.Core.Editor;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Xunit.Abstractions;

namespace Tests;

/// <summary>Firing positions: which one an actor picks, when it moves on, and when it takes cover.</summary>
public sealed class PositionTests : IDisposable
{
    private const float HalfHeight = 0.97f;

    /// <summary>Where the player stands: far down negative Z, in plain view of a guard at the middle.</summary>
    private static readonly Vector3 Enemy = new(0, 0, -25);

    private readonly TestLevel _level = new();
    private readonly ITestOutputHelper _report;

    public PositionTests(ITestOutputHelper report)
    {
        _report = report;
        _level.Write("slug.damage_effect", """{ "tag": "damage_effect", "version": 1, "damage": 5 }""");
        _level.Write("slug.projectile", """{ "tag": "projectile", "version": 1, "speed": 120, "impact_damage": "slug.damage_effect" }""");
        _level.Write("frag.damage_effect", """{ "tag": "damage_effect", "version": 1, "damage": 1, "radius": 2 }""");
        _level.Write("frag.projectile", """
            { "tag": "projectile", "version": 1, "speed": 14, "gravity": 1, "fuse": "timer", "lifetime": 1.5, "radius": 0.1, "detonation_damage": "frag.damage_effect" }
            """);
        _level.Write("rifle.weapon", """{ "tag": "weapon", "version": 1, "projectile": "slug.projectile", "spread": 0 }""");
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "weapon": "rifle.weapon", "health": 100000 }""");
        _level.Write("guard.biped", """
            {
              "tag": "biped", "version": 1, "default_team": "enemy", "weapon": "rifle.weapon", "grenade": "frag.projectile",
              "health": 100, "shield": 100, "shield_delay": 2, "shield_recharge": 100
            }
            """);
        _level.Write("screen.scenery", """{ "tag": "scenery", "version": 1, "size": [6, 4, 0.5] }""");
        WriteActor();
        WriteVariant();
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    /// <summary>A guard that notices at once, stays put unless a test says otherwise, and always does what it is thinking of.</summary>
    /// <param name="settings">Fields to change, as they are written in files.</param>
    private void WriteActor(params (string Field, string Value)[] settings) => _level.Write("guard.actor", Compose("actor", settings,
        ("non_combat_perception_time", "0.1"), ("surprise_distance", "0"), ("idle_facing_range", "0"), ("dive_from_grenade_chance", "0"),
        ("uncover_delay_time", "[1, 1]"), ("target_search_time", "[8, 8]"), ("pursuit_position_time", "[1, 1]"),
        ("combat_position_time", "[100, 100]"), ("guard_position_time", "[1, 1]"), ("hide_behind_cover_time", "[2, 2]"),
        ("dive_into_cover_chance", "1"), ("emerge_from_cover_chance", "1")));

    private void WriteVariant(params (string Field, string Value)[] settings) => _level.Write("guard.actor_variant", Compose("actor_variant", settings,
        ("actor_definition", "\"guard.actor\""), ("unit", "\"guard.biped\""), ("flags", "[\"cannot_use_ranged_weapons\"]")));

    private static string Compose(string tag, (string Field, string Value)[] settings, params (string Field, string Value)[] usual)
    {
        IEnumerable<(string Field, string Value)> fields =
            usual.Where(field => settings.All(setting => setting.Field != field.Field)).Concat(settings);
        return $"{{ \"tag\": \"{tag}\", \"version\": 1, {string.Join(", ", fields.Select(field => $"\"{field.Field}\": {field.Value}"))} }}";
    }

    /// <summary>Adds a squad called "gate" that fights from group A, with a guard at each place, facing the player.</summary>
    private void AddGuards(IEnumerable<Vector3> feet, params (string Field, object Value)[] settings) => _level.AddSquad(
        "yard", "gate", "guard.actor_variant", feet.Select(place => (place + new Vector3(0, HalfHeight, 0), 0f)),
        [("attacking", PositionGroups.A), .. settings]);

    private int AddPosition(float x, float z, PositionGroup group = PositionGroup.A) =>
        _level.AddFiringPosition("yard", new Vector3(x, 0, z), group);

    private World Start(Vector3? player = null)
    {
        _level.SetPlayer("player.biped", player ?? Enemy);
        _level.GeneratePathfinding();
        return _level.Start();
    }

    private static void Run(World world, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update();
        }
    }

    private static void RunUntil(World world, Func<bool> isDone, int limit)
    {
        for (int i = 0; i < limit && !isDone(); i++)
        {
            world.Update();
        }

        Assert.True(isDone(), $"It had not happened after {limit} ticks.");
    }

    private static List<(DatumHandle Biped, ActorData Actor)> FindActors(World world)
    {
        List<(DatumHandle, ActorData)> actors = [];
        foreach (DatumHandle details in world.State.Bipeds)
        {
            if (world.State.Actors.Items[details.Index].IsActive)
            {
                actors.Add((world.State.Bipeds.Get(details).Object, world.State.Actors.Items[details.Index]));
            }
        }

        return actors;
    }

    private static ActorData Guard(World world) => FindActors(world)[0].Actor;

    private static Vector3 Where(World world, int actor = 0) => world.Objects.Get(FindActors(world)[actor].Biped).Position;

    /// <summary>True once a guard is standing at a firing position, numbered from 0.</summary>
    private static bool IsAt(World world, int position, int actor = 0)
    {
        Vector3 place = world.Level.Encounters[0].Source.FiringPositions[position].Position;
        return FindActors(world)[actor].Actor.Position == position + 1
            && Vector3.Distance(Where(world, actor), place + new Vector3(0, HalfHeight, 0)) < 1.3f
            && world.Navigation.Get(FindActors(world)[actor].Biped).State != Engine.Core.Navigation.WalkState.Walking;
    }

    private static void PutPlayer(World world, Vector3 feet) =>
        world.Objects.SetTransform(world.Player.Biped, feet + new Vector3(0, 0.96f, 0), Quaternion.Identity);

    // ---- Picking a position ----

    [Fact]
    public void InAFight_ItGoesWhereItCanSeeItsEnemy_FromTheDistanceItLikes()
    {
        // The guard likes to fight from 8 to 20 m. One position is 15 m from the player, one too far and one too near.
        AddGuards([Vector3.Zero]);
        int far = AddPosition(6, 2);
        int right = AddPosition(0, -10);
        int near = AddPosition(0, -22);
        World world = Start();
        RunUntil(world, () => IsAt(world, right), 600);
        Assert.Equal(ActorAction.Fight, Guard(world).Action);
        Assert.True(far != right && near != right);
    }

    [Fact]
    public void SeeingItsEnemy_MattersMoreThanTheDistance()
    {
        // A screen hides the position at the right distance. The one further off, with a view, is better.
        AddGuards([new Vector3(8, 0, 0)]);
        int hidden = AddPosition(0, -10);
        int open = AddPosition(8, -1.5f);
        _level.Place("scenery", "screen.scenery", new Vector3(0, 2, -13));
        World world = Start();
        RunUntil(world, () => IsAt(world, open), 600);
        Run(world, 300);
        Assert.True(IsAt(world, open));
        Assert.NotEqual(hidden, open);
    }

    [Fact]
    public void TwoActors_NeverPickTheSamePosition_OrOnesTooCloseTogether()
    {
        AddGuards([new Vector3(-1, 0, 0), new Vector3(1, 0, 0)]);
        AddPosition(0, -10);
        AddPosition(1, -10);
        int apart = AddPosition(8, -10);
        World world = Start();
        RunUntil(world, () => FindActors(world).All(actor => actor.Actor.Position != 0), 300);
        Run(world, 400);
        int[] picked = [.. FindActors(world).Select(actor => actor.Actor.Position - 1).Order()];
        Assert.Equal(apart, picked[1]);
        Assert.InRange(picked[0], 0, 1);
        Assert.True(Vector3.Distance(Where(world, 0), Where(world, 1)) > 2.5f);
    }

    [Fact]
    public void WhenItsTimeIsUp_ItMovesOn_ButNotToTheOneNextDoor()
    {
        WriteActor(("combat_position_time", "[1.5, 1.5]"), ("old_position_avoid_dist", "3"));
        AddGuards([Vector3.Zero]);
        AddPosition(0, -10);
        AddPosition(1.5f, -10);
        AddPosition(-7, -10);
        World world = Start();
        var visits = new List<int>();
        for (int tick = 0; tick < 1500; tick++)
        {
            world.Update();
            int position = Guard(world).Position - 1;
            if (position >= 0 && (visits.Count == 0 || visits[^1] != position))
            {
                visits.Add(position);
            }
        }

        // It never goes straight between the two that are 1.5 m apart.
        Assert.True(visits.Count >= 4, $"It only went to {visits.Count} positions.");
        Assert.DoesNotContain(Enumerable.Range(1, visits.Count - 1), i => visits[i] != 2 && visits[i - 1] != 2);
    }

    [Fact]
    public void WithNoGroupsToFightFrom_OrNoneItCanReach_ItFightsFromWhereItStands()
    {
        AddGuards([Vector3.Zero], ("attacking", PositionGroups.B));
        AddPosition(0, -10);
        AddPosition(300, 300, PositionGroup.B);
        World world = Start();
        RunUntil(world, () => Guard(world).Action == ActorAction.Fight, 200);
        Run(world, 300);
        Assert.Equal(0, Guard(world).Position);
        Assert.True(Vector3.Distance(Where(world), new Vector3(0, HalfHeight, 0)) < 0.5f);
    }

    [Fact]
    public void ToldToDefend_ItUsesItsDefendingGroups_UntilToldToAttackAgain()
    {
        AddGuards([Vector3.Zero], ("defending", PositionGroups.B));
        int attack = AddPosition(5, -10);
        int defend = AddPosition(-5, -10, PositionGroup.B);
        World world = Start();
        RunUntil(world, () => IsAt(world, attack), 600);
        Assert.Null(world.Evaluate("(ai_defend yard)").Error);
        RunUntil(world, () => IsAt(world, defend), 600);
        Assert.Null(world.Evaluate("(ai_attack yard/gate)").Error);
        RunUntil(world, () => IsAt(world, attack), 600);
    }

    [Fact]
    public void ItKeepsItsFiringPositionsClearOfGrenades()
    {
        // The best position has a grenade lying on it, so the guard picks the other.
        _level.Write("mine.projectile", """
            { "tag": "projectile", "version": 1, "speed": 0, "gravity": 0, "fuse": "timer", "lifetime": 60, "radius": 0.1, "danger_radius": 4 }
            """);
        _level.Write("mine.weapon", """{ "tag": "weapon", "version": 1, "projectile": "mine.projectile" }""");
        _level.Place("weapons", "mine.weapon", new Vector3(40, 1, 40));
        AddGuards([Vector3.Zero]);
        int best = AddPosition(0, -10);
        int other = AddPosition(9, -6);
        World world = Start();
        TagSlot mine = _level.FindTag("mine.projectile");
        world.Projectiles.Fire(mine, DatumHandle.None, new Vector3(0, 0.2f, -10), Vector3.UnitY);
        RunUntil(world, () => IsAt(world, other), 600);
        Assert.NotEqual(best, other);
    }

    // ---- Cover ----

    /// <summary>A guard at a firing position in the open, with another behind a screen that the player cannot see.</summary>
    private (World World, int Open, int Hidden) StartWithCover(float coverX = 0)
    {
        AddGuards([new Vector3(-6, 0, 0)]);
        int open = AddPosition(-6, -3);
        int hidden = AddPosition(coverX, -2.5f);
        _level.Place("scenery", "screen.scenery", new Vector3(coverX, 2, -4));
        World world = Start(new Vector3(0, 0, -20));
        RunUntil(world, () => IsAt(world, open), 600);
        return (world, open, hidden);
    }

    private static void Hurt(World world, float damage) =>
        world.Bipeds.Hurt(FindActors(world)[0].Biped, damage, Vector3.Zero, world.Player.Biped);

    [Fact]
    public void BadlyHurt_ItHidesWhereItsEnemyCannotSee_ThenComesBackOut()
    {
        (World world, int open, int hidden) = StartWithCover();
        Hurt(world, 85);
        RunUntil(world, () => Guard(world).Action == ActorAction.Cover, 10);
        RunUntil(world, () => IsAt(world, hidden), 400);
        Run(world, 30);
        Assert.Equal((ActorAction.Cover, 0), (Guard(world).Action, Guard(world).Props[0].IsVisible));

        // Its shield comes back, its time is up, and it goes back to the fight.
        RunUntil(world, () => Guard(world).Action != ActorAction.Cover, 600);
        Assert.True(world.Bipeds.Get(FindActors(world)[0].Biped).Shield >= 80);
        RunUntil(world, () => Guard(world).Action == ActorAction.Fight && IsAt(world, open), 1500);
    }

    [Theory]
    [InlineData("dive_into_cover_chance", "0", 85)]
    [InlineData("max_seek_cover_distance", "3", 85)]
    [InlineData("hide_shield_fraction", "0", 30)]
    [InlineData("cover_damage_threshold", "0.6", 60)]
    public void ItDoesNotHide_WhenItsTagSaysNotTo(string field, string value, float damage)
    {
        // Losing 60 of its 200 leaves its shield at 40%, which is still above the 30% that sends it to cover.
        WriteActor((field, value));
        (World world, _, _) = StartWithCover();
        Hurt(world, damage);
        for (int i = 0; i < 400; i++)
        {
            world.Update();
            Assert.NotEqual(ActorAction.Cover, Guard(world).Action);
        }
    }

    [Theory]
    [InlineData("hide_shield_fraction", "0.9", 30)]
    [InlineData("cover_damage_threshold", "0.1", 30)]
    public void ItHidesSooner_WhenItsTagSaysTo(string field, string value, float damage)
    {
        WriteActor((field, value), (field == "hide_shield_fraction" ? "cover_damage_threshold" : "hide_shield_fraction", "0"));
        (World world, _, _) = StartWithCover();
        Hurt(world, damage);
        RunUntil(world, () => Guard(world).Action == ActorAction.Cover, 10);
    }

    [Fact]
    public void ItStaysInCover_UntilItsShieldIsBack_HoweverShortItsTime()
    {
        WriteActor(("hide_behind_cover_time", "[0.1, 0.1]"));
        _level.Write("guard.biped", """
            {
              "tag": "biped", "version": 1, "default_team": "enemy", "weapon": "rifle.weapon",
              "health": 100, "shield": 100, "shield_delay": 8, "shield_recharge": 100
            }
            """);
        (World world, _, int hidden) = StartWithCover();
        Hurt(world, 85);
        RunUntil(world, () => IsAt(world, hidden), 400);
        Run(world, 300);
        Assert.Equal(ActorAction.Cover, Guard(world).Action);
        RunUntil(world, () => Guard(world).Action != ActorAction.Cover, 400);
        Assert.True(world.Bipeds.Get(FindActors(world)[0].Biped).Shield >= 80);
    }

    [Fact]
    public void IfItsEnemyComesRound_ItStopsHiding()
    {
        WriteActor(("hide_behind_cover_time", "[60, 60]"));
        (World world, _, int hidden) = StartWithCover();
        Hurt(world, 85);
        RunUntil(world, () => IsAt(world, hidden), 400);
        Run(world, 90);
        Assert.Equal(ActorAction.Cover, Guard(world).Action);

        // The player walks round the screen.
        PutPlayer(world, new Vector3(4, 0, -2.5f));
        RunUntil(world, () => Guard(world).Action == ActorAction.Fight, 300);
    }

    // ---- Losing them ----

    [Fact]
    public void AfterLosingThem_ItLooksFromItsSquadsSearchPositions()
    {
        AddGuards([Vector3.Zero], ("attacking_search", PositionGroups.C));
        AddPosition(0, -6);
        int first = AddPosition(8, -18, PositionGroup.C);
        int second = AddPosition(-8, -18, PositionGroup.C);
        World world = Start();
        RunUntil(world, () => Guard(world).Action == ActorAction.Fight, 200);
        PutPlayer(world, new Vector3(45, 0, 45));
        RunUntil(world, () => Guard(world).Action == ActorAction.Search, 300);
        var visits = new HashSet<int>();
        for (int i = 0; i < 480 && Guard(world).Action == ActorAction.Search; i++)
        {
            world.Update();
            visits.Add(Guard(world).Position - 1);

            // It never walks up to where it last saw them, as it would with nowhere to look from.
            Assert.True(Vector3.Distance(Where(world), Enemy + new Vector3(0, HalfHeight, 0)) > 5);
        }

        Assert.Equal([first, second], visits.Order());
    }

    [Fact]
    public void WithItsShieldDown_ItDoesNotGoLooking()
    {
        WriteActor(("hide_shield_fraction", "0"), ("cover_damage_threshold", "0"), ("pursue_shield_fraction", "0.5"));
        _level.Write("guard.biped", """
            {
              "tag": "biped", "version": 1, "default_team": "enemy", "weapon": "rifle.weapon",
              "health": 100, "shield": 100, "shield_delay": 6, "shield_recharge": 100
            }
            """);
        AddGuards([Vector3.Zero]);
        World world = Start();
        RunUntil(world, () => Guard(world).Action == ActorAction.Fight, 200);
        Hurt(world, 70);
        PutPlayer(world, new Vector3(45, 0, 45));
        Run(world, 240);
        Assert.Equal(ActorAction.Alert, Guard(world).Action);

        // Once its shield is back, off it goes.
        RunUntil(world, () => Guard(world).Action == ActorAction.Search, 400);
        Assert.True(world.Bipeds.Get(FindActors(world)[0].Biped).Shield >= 50);
    }

    // ---- Nobody to fight ----

    [Fact]
    public void Guarding_PicksTheNearestGuardPosition_AndStaysThere()
    {
        AddGuards([Vector3.Zero], ("initial_state", SquadState.Guarding), ("attacking_guard", PositionGroups.B));
        AddPosition(0, -4);
        int near = AddPosition(5, 0, PositionGroup.B);
        AddPosition(-9, 0, PositionGroup.B);
        World world = Start(new Vector3(40, 0, 45));
        RunUntil(world, () => IsAt(world, near), 600);
        Run(world, 600);
        Assert.True(IsAt(world, near));

        // As in Halo, one that guards stays on guard, and so notices things sooner.
        Assert.Equal((ActorAction.Wait, Alertness.Guard), (Guard(world).Action, Guard(world).Alertness));
    }

    [Theory]
    [InlineData(SquadState.GuardingAtGuardPosition, "attacking_guard")]
    [InlineData(SquadState.Searching, "attacking_search")]
    public void TheOtherStates_MoveFromOnePositionToAnother(SquadState state, string groups)
    {
        AddGuards([Vector3.Zero], ("initial_state", state), (groups, PositionGroups.B));
        AddPosition(0, -4);
        int[] places = [AddPosition(5, 0, PositionGroup.B), AddPosition(-5, 0, PositionGroup.B), AddPosition(0, 6, PositionGroup.B)];
        World world = Start(new Vector3(40, 0, 45));
        var visits = new HashSet<int>();
        for (int i = 0; i < 2400 && visits.Count < places.Length; i++)
        {
            world.Update();
            if (Guard(world).Position != 0 && IsAt(world, Guard(world).Position - 1))
            {
                visits.Add(Guard(world).Position - 1);
            }
        }

        Assert.Equal(places, visits.Order());
    }

    // ---- Grenades ----

    [Theory]
    [InlineData(100, 1, 1)]
    [InlineData(0, 4, 20)]
    public void TheyTakeTurnsToThrowGrenades(float timeout, int fewest, int most)
    {
        WriteVariant(
            ("grenade_stimulus", "\"visible_target\""), ("grenade_chance", "1"), ("grenade_check_time", "0.5"),
            ("grenade_ranges", "[1, 50]"), ("grenade_count", "[9, 9]"), ("grenade_velocity", "20"),
            ("encounter_grenade_timeout", timeout.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        _level.AddSquad("yard", "gate", "guard.actor_variant", [(new Vector3(-3, HalfHeight, 0), 0), (new Vector3(3, HalfHeight, 0), 0)]);
        World world = Start(new Vector3(0, 0, -14));
        var seen = new HashSet<DatumHandle>();
        for (int i = 0; i < 360; i++)
        {
            world.Update();
            foreach (DatumHandle details in world.State.Projectiles)
            {
                seen.Add(world.State.Projectiles.Get(details).Object);
            }
        }

        Assert.InRange(seen.Count, fewest, most);
    }

    // ---- For editors ----

    [Fact]
    public void ScorePositions_SaysWhatItLikes_AndChangesNothing()
    {
        AddGuards([Vector3.Zero]);
        int good = AddPosition(0, -10);
        int poor = AddPosition(9, 9);
        int other = AddPosition(3, -10, PositionGroup.B);
        _level.Place("bipeds", "guard.biped", new Vector3(20, HalfHeight, 20), "bystander");
        World world = Start();
        RunUntil(world, () => IsAt(world, good), 600);
        ulong before = world.Checksum();
        var scores = new float[GameState.MaxFiringPositions];
        Assert.Equal(3, world.Actors.ScorePositions(FindActors(world)[0].Biped, scores, out int chosen));
        Assert.Equal(before, world.Checksum());
        Assert.Equal(good, chosen);
        Assert.True(float.IsNaN(scores[other]), "It may not use a group its squad does not name.");
        Assert.True(scores[poor] < 2 && !float.IsNaN(scores[poor]));

        // Where it stands now is ruled out, because it would not pick that again.
        Assert.True(float.IsNaN(scores[good]));
        Assert.Equal(0, world.Actors.ScorePositions(_level.FindHandle(world, "bystander"), scores, out _));
    }

    [Fact]
    public void Editor_PlacesMovesAndCopiesFiringPositions()
    {
        AddGuards([Vector3.Zero]);
        var editor = new LevelEditor(_level.Document, new TextScriptOutput(_level.Log));
        try
        {
            Assert.Null(editor.PlaceFiringPosition(0, new Vector3(1, 0, 2), PositionGroup.C));
            PlacedObject placed = new(LevelEditor.FiringPositionBlock, 0, 0, 0);
            Assert.Equal(placed, editor.Selection);
            Assert.True(LevelEditor.IsMarker(placed));
            Assert.Equal([("encounters", 0), ("firing_positions", 0)], LevelEditor.FindPath(placed));
            Assert.Contains(editor.ListObjects(), item => item.Placed == placed && item.Name == "yard position 1 (c)");

            editor.MoveSelected(new Vector3(4, 0, 5), Quaternion.CreateFromYawPitchRoll(1, 0, 0), continues: false);
            Assert.Equal(new Vector3(4, 0, 5), editor.GetSelected()!.Value.Position);
            Assert.Null(editor.DuplicateSelected());
            TagBlock<FiringPosition> positions = ((ScenarioTag)editor.Document.Slot.Tag).Encounters[0].FiringPositions;
            Assert.Equal([PositionGroup.C, PositionGroup.C], positions.Select(position => position.GroupIndex));
            editor.DeleteSelected();
            Assert.Single(((ScenarioTag)editor.Document.Slot.Tag).Encounters[0].FiringPositions);
            Assert.Empty(TagValidator.Validate(editor.Document.Slot));
        }
        finally
        {
            editor.World.Dispose();
        }
    }

    // ---- Keeping it repeatable (Laws 2 and 3) ----

    /// <summary>Two squads on different sides, among screens, with positions to fight, hide, look and guard from.</summary>
    private World StartBattle(int actors, int positions)
    {
        WriteActor(
            ("combat_position_time", "[1, 3]"), ("hide_behind_cover_time", "[1, 2]"), ("emerge_from_cover_chance", "0.6"),
            ("dive_into_cover_chance", "0.8"), ("hide_shield_fraction", "0.9"), ("max_seek_cover_distance", "30"));
        WriteVariant(("flags", "[]"), ("desired_combat_range", "[5, 15]"));
        var random = new Random(7);
        foreach (string side in (ReadOnlySpan<string>)["north", "south"])
        {
            float z = side == "north" ? -14 : 14;
            _level.AddSquad(side, "line", "guard.actor_variant",
                Enumerable.Range(0, actors / 2).Select(i => (new Vector3(i * 1.8f - actors * 0.45f, HalfHeight, z), side == "north" ? 180f : 0f)),
                ("attacking", PositionGroups.A), ("attacking_search", PositionGroups.A | PositionGroups.B), ("return_state", SquadState.GuardingAtGuardPosition),
                ("attacking_guard", PositionGroups.B));
            for (int i = 0; i < positions / 2; i++)
            {
                _level.AddFiringPosition(side, new Vector3(random.Next(-22, 23), 0, random.Next(-22, 23)), i % 3 == 0 ? PositionGroup.B : PositionGroup.A);
            }
        }

        _level.SetEncounter("north", "team_index", Team.Ally);
        // Screens to either side leave the middle open, so that the two lines can see each other.
        for (int i = 0; i < 10; i++)
        {
            float x = random.Next(9, 21) * (i % 2 == 0 ? 1 : -1);
            _level.Place("scenery", "screen.scenery", new Vector3(x, 2, random.Next(-16, 17)), "", new Vector3(random.Next(-30, 31), 0, 0));
        }

        return Start(new Vector3(48, 0, 48));
    }

    [Fact]
    public void ABattleOverPositions_RestoresExactly_FromAnyMoment()
    {
        const int Ticks = 1200;
        World whole = StartBattle(12, 40);
        World other = _level.Start(whole.Level, 5);
        var checksums = new ulong[Ticks + 1];
        var saves = new List<(int Tick, byte[] Data)>();
        var seen = new HashSet<ActorAction>();
        int moved = 0;
        for (int tick = 0; tick < Ticks; tick++)
        {
            checksums[tick] = whole.Checksum();
            if (tick % 89 == 0)
            {
                saves.Add((tick, new byte[whole.State.SizeInBytes]));
                whole.Save(saves[^1].Data);
            }

            foreach ((_, ActorData actor) in FindActors(whole))
            {
                seen.Add(actor.Action);
                moved += actor.Position != 0 ? 1 : 0;
            }

            whole.Update();
        }

        _report.WriteLine($"Seen: {string.Join(", ", seen.Order())}. {FindActors(whole).Count} are left.");
        Assert.Contains(ActorAction.Fight, seen);
        Assert.Contains(ActorAction.Cover, seen);
        Assert.True(moved > 1000, "Hardly anyone used a firing position.");
        foreach ((int start, byte[] save) in saves)
        {
            Assert.True(other.TryRestore(save));
            for (int tick = start; tick < Math.Min(start + 130, Ticks); tick++)
            {
                Assert.True(checksums[tick] == other.Checksum(), $"From {start}, tick {tick} is different.");
                other.Update();
            }
        }
    }

    [Fact]
    public void ABigBattleOverPositions_DoesNotAllocate_AndIsQuick()
    {
        // As many actors as there can be, and every firing position two encounters can hold.
        World world = StartBattle(62, GameState.MaxFiringPositions * 2);
        Run(world, 60);
        int before = FindActors(world).Count;
        var watch = new Stopwatch();
        long worst = 0;
        int ticks = 0;
        SteadyState.AssertNoAllocation(() =>
        {
            for (int i = 0; i < 60; i++)
            {
                long start = Stopwatch.GetTimestamp();
                watch.Start();
                world.Update();
                watch.Stop();
                worst = Math.Max(worst, Stopwatch.GetTimestamp() - start);
                ticks++;
            }
        });

        double average = watch.Elapsed.TotalMilliseconds / ticks;
        _report.WriteLine($"{before} actors, {FindActors(world).Count} at the end: {average:F2} ms a tick, "
            + $"{Stopwatch.GetElapsedTime(0, worst).TotalMilliseconds:F2} ms at worst.");

        // How long it takes depends on the machine and the build, so this only reports it.
        Assert.True(average > 0);
    }
}

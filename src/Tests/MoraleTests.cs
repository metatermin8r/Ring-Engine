using System.Numerics;
using Engine.Core.Actors;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;
using Xunit.Abstractions;

namespace Tests;

/// <summary>Actors that lose their nerve and run, and actors that lose their temper and charge.</summary>
public sealed class MoraleTests : IDisposable
{
    private const float HalfHeight = 0.97f;

    private readonly TestLevel _level = new();
    private readonly ITestOutputHelper _report;

    public MoraleTests(ITestOutputHelper report)
    {
        _report = report;
        _level.Write("slug.damage_effect", """{ "tag": "damage_effect", "version": 1, "damage": 8 }""");
        _level.Write("slug.projectile", """{ "tag": "projectile", "version": 1, "speed": 120, "impact_damage": "slug.damage_effect" }""");
        _level.Write("rifle.weapon", """{ "tag": "weapon", "version": 1, "projectile": "slug.projectile", "spread": 0 }""");
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "weapon": "rifle.weapon", "health": 100000 }""");
        _level.Write("guard.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "weapon": "rifle.weapon", "health": 100, "shield": 0 }""");
        _level.Write("screen.scenery", """{ "tag": "scenery", "version": 1, "size": [6, 4, 0.5] }""");
        _level.Write("boss.actor", """{ "tag": "actor", "version": 1, "idle_facing_range": 0 }""");
        _level.Write("boss.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "boss.actor", "unit": "guard.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        WriteActor();
        _level.Write("guard.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "guard.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    /// <summary>A guard that notices at once, never hides, and runs and cowers for a known time.</summary>
    /// <param name="settings">Fields to add or change, as they are written in files.</param>
    private void WriteActor(params (string Field, string Value)[] settings)
    {
        var fields = new Dictionary<string, string>
        {
            ["non_combat_perception_time"] = "0.1",
            ["surprise_distance"] = "0",
            ["idle_facing_range"] = "0",
            ["dive_from_grenade_chance"] = "0",
            ["hide_shield_fraction"] = "0",
            ["cover_damage_threshold"] = "0",
            ["leader_type"] = "\"boss.actor\"",
            ["retreat_time"] = "[2, 2]",
            ["cowering_time"] = "[1, 1]",
            ["uncover_delay_time"] = "[1, 1]",
            ["target_search_time"] = "[3, 3]",
        };

        // Whatever the test sets replaces the usual value.
        foreach ((string field, string value) in settings)
        {
            fields[field] = value;
        }

        string body = string.Join(", ", fields.Select(field => $"\"{field.Key}\": {field.Value}"));
        _level.Write("guard.actor", $"{{ \"tag\": \"actor\", \"version\": 1, {body} }}");
    }

    /// <summary>Adds a squad of guards to the encounter "yard", facing along negative Z, where the player usually is.</summary>
    private void AddGuards(string name, IEnumerable<Vector3> feet, params (string Field, object Value)[] settings) => _level.AddSquad(
        "yard", name, "guard.actor_variant", feet.Select(place => (place + new Vector3(0, HalfHeight, 0), 0f)), settings);

    private void AddBoss(Vector3 feet, string encounter = "yard") =>
        _level.AddSquad(encounter, "boss", "boss.actor_variant", [(feet + new Vector3(0, HalfHeight, 0), 0f)]);

    /// <summary>Starts the level with the player out of everyone's sight, unless told otherwise.</summary>
    private World Start(Vector3? player = null)
    {
        _level.SetPlayer("player.biped", player ?? new Vector3(45, 0, 45));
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

    private List<(DatumHandle Biped, ActorData Actor)> FindGuards(World world)
    {
        List<(DatumHandle, ActorData)> actors = [];
        foreach (DatumHandle details in world.State.Bipeds)
        {
            ActorData actor = world.State.Actors.Items[details.Index];
            if (actor.IsActive && world.Actors.GetTags(actor).Actor == _level.FindTag("guard.actor").Tag)
            {
                actors.Add((world.State.Bipeds.Get(details).Object, actor));
            }
        }

        return actors;
    }

    private ActorData Guard(World world, int index = 0) => FindGuards(world)[index].Actor;

    private Vector3 Where(World world, int index = 0) => world.Objects.Get(FindGuards(world)[index].Biped).Position;

    private void Hurt(World world, float damage, int index = 0) =>
        world.Bipeds.Hurt(FindGuards(world)[index].Biped, damage, Vector3.Zero, DatumHandle.None);

    private void Kill(World world, string squad) =>
        world.Bipeds.Hurt(_level.FindHandle(world, squad), 100000, Vector3.Zero, DatumHandle.None);

    private static void PutPlayer(World world, Vector3 feet) =>
        world.Objects.SetTransform(world.Player.Biped, feet + new Vector3(0, 0.96f, 0), Quaternion.Identity);

    // ---- Losing their nerve ----

    [Fact]
    public void SeeingTheirLeaderDie_TheyRun_ThenCower_ThenAreThemselvesAgain()
    {
        WriteActor(("leader_killed_panic_chance", "1"));
        AddGuards("gate", [new Vector3(-2, 0, 0), new Vector3(2, 0, 0)]);
        AddBoss(new Vector3(0, 0, -4));
        World world = Start();
        Run(world, 30);
        Kill(world, "boss");
        world.Update();
        Assert.Equal([ActorAction.Flee, ActorAction.Flee], FindGuards(world).Select(guard => guard.Actor.Action));
        Assert.Equal(1, Guard(world).FriendsKilled);

        // Two seconds of running takes them well away from where it happened.
        Run(world, 110);
        Assert.Equal(ActorAction.Flee, Guard(world).Action);
        Assert.True(Vector3.Distance(Where(world), new Vector3(0, HalfHeight, -4)) > 8);
        Run(world, 30);
        Assert.Equal(ActorAction.Cower, Guard(world).Action);
        Vector3 cowering = Where(world);
        Run(world, 40);
        Assert.True(Vector3.Distance(Where(world), cowering) < 0.3f);
        Run(world, 30);

        // It stays where it ended up. It does not march back to where it ran from.
        Assert.Equal(ActorAction.Wait, Guard(world).Action);
        Assert.True(Vector3.Distance(Where(world), cowering) < 0.3f);
    }

    [Theory]
    [InlineData("leader_killed_panic_chance", "0", 0, 0)]
    [InlineData("leader_type", "null", 0, 0)]
    [InlineData("leader_killed_panic_chance", "1", 60, 0)]
    [InlineData("leader_killed_panic_chance", "1", 0, 1)]
    public void TheyDoNotRun_IfTheyAreNotThatKind_OrCouldNotSeeIt(string field, string value, float distance, int screens)
    {
        // Too far away to see, or with something in the way, a guard never knows that its leader died.
        WriteActor(("leader_killed_panic_chance", "1"), (field, value));
        AddGuards("gate", [Vector3.Zero]);
        AddBoss(new Vector3(0, 0, -6 - distance));
        if (screens > 0)
        {
            _level.Place("scenery", "screen.scenery", new Vector3(0, 2, -3));
        }

        World world = Start();
        Run(world, 30);
        Kill(world, "boss");
        Run(world, 30);
        Assert.Equal((ActorAction.Wait, distance > 0 || screens > 0 ? 0 : 1), (Guard(world).Action, Guard(world).FriendsKilled));
    }

    [Fact]
    public void ALeaderInAnotherEncounter_IsNobodysLeader()
    {
        WriteActor(("leader_killed_panic_chance", "1"));
        AddGuards("gate", [Vector3.Zero]);
        AddBoss(new Vector3(0, 0, -6), "elsewhere");
        World world = Start();
        Run(world, 30);
        Kill(world, "boss");
        Run(world, 30);
        Assert.Equal((ActorAction.Wait, 0), (Guard(world).Action, Guard(world).FriendsKilled));
    }

    [Fact]
    public void AnActorCanLookUpToItsOwnKind()
    {
        WriteActor(("leader_type", "\"guard.actor\""), ("leader_killed_panic_chance", "1"));
        AddGuards("gate", [Vector3.Zero, new Vector3(3, 0, 0)]);
        World world = Start();
        Hurt(world, 100000, 1);
        world.Update();
        Assert.Equal(ActorAction.Flee, Guard(world).Action);
    }

    [Fact]
    public void EnoughFriendsDying_MakesTheRestRun()
    {
        WriteActor(("friends_killed_trigger", "2"), ("friend_killed_panic_chance", "1"));
        AddGuards("gate", [new Vector3(-3, 0, 0), new Vector3(0, 0, 0), new Vector3(3, 0, 0), new Vector3(6, 0, 0)]);
        World world = Start();
        Hurt(world, 100000, 3);
        Run(world, 5);
        Assert.All(FindGuards(world), guard => Assert.Equal((ActorAction.Wait, 1), (guard.Actor.Action, guard.Actor.FriendsKilled)));
        Hurt(world, 100000, 2);
        Run(world, 5);
        Assert.Equal(2, FindGuards(world).Count);
        Assert.All(FindGuards(world), guard => Assert.Equal(ActorAction.Flee, guard.Actor.Action));
    }

    [Theory]
    [InlineData("0.5", 60, true)]
    [InlineData("0.5", 40, false)]
    [InlineData("0", 90, false)]
    public void ABigHit_MakesItRun(string threshold, float damage, bool runs)
    {
        WriteActor(("panic_damage_threshold", threshold));
        AddGuards("gate", [Vector3.Zero]);
        World world = Start();
        Hurt(world, damage);
        Run(world, 3);
        Assert.Equal(runs ? ActorAction.Flee : ActorAction.Wait, Guard(world).Action);

        // One beating, one panic: it does not start again while it still remembers the hit.
        Run(world, 200);
        Assert.Equal(ActorAction.Wait, Guard(world).Action);
    }

    [Fact]
    public void WithPanicWhenSurprised_AnEnemyTurningUpCloseSendsItRunning()
    {
        WriteActor(("surprise_distance", "8"), ("flags", "[\"panic_when_surprised\"]"));
        AddGuards("gate", [Vector3.Zero]);
        World world = Start();
        PutPlayer(world, new Vector3(0, 0, -5));
        RunUntil(world, () => Guard(world).Action == ActorAction.Flee, 60);
        RunUntil(world, () => Vector3.Distance(Where(world), new Vector3(0, HalfHeight, -5)) > 12, 200);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void PanicSpreads_ToThoseWhoRunWhenTheirFriendsDo(int trigger, bool spreads)
    {
        WriteActor(("panic_damage_threshold", "0.5"), ("flags", "[\"panic_in_groups\"]"),
            ("friends_retreating_trigger", trigger.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        AddGuards("gate", [new Vector3(0, 0, 0), new Vector3(3, 0, 0), new Vector3(6, 0, 0)]);
        World world = Start();
        Hurt(world, 60);
        Run(world, 2);

        // The others were not touched. They run because they see the first one running, and each other.
        ActorAction other = spreads ? ActorAction.Flee : ActorAction.Wait;
        Assert.Equal([ActorAction.Flee, other, other], FindGuards(world).Select(guard => guard.Actor.Action));
    }

    [Fact]
    public void WithFiringPositions_ItRunsToOnesFurtherFromItsEnemy()
    {
        WriteActor(("panic_damage_threshold", "0.5"), ("retreat_time", "[4, 4]"));
        AddGuards("gate", [Vector3.Zero], ("attacking", PositionGroups.A), ("defending", PositionGroups.B));
        int near = _level.AddFiringPosition("yard", new Vector3(0, 0, -8));
        int[] far = [_level.AddFiringPosition("yard", new Vector3(-6, 0, 14), PositionGroup.B), _level.AddFiringPosition("yard", new Vector3(6, 0, 14), PositionGroup.B)];
        World world = Start(new Vector3(0, 0, -20));
        RunUntil(world, () => Guard(world).Position == near + 1 && Guard(world).Action == ActorAction.Fight, 600);
        Hurt(world, 60);
        var visits = new HashSet<int>();
        for (int i = 0; i < 200; i++)
        {
            world.Update();
            if (Guard(world).Action == ActorAction.Flee && Guard(world).Position != 0)
            {
                visits.Add(Guard(world).Position - 1);
            }
        }

        // Any group will do to run to, and it never runs towards them.
        Assert.NotEmpty(visits);
        Assert.Subset(far.ToHashSet(), visits);
    }

    [Fact]
    public void AFleeingSquad_NeverStopsMoving()
    {
        AddGuards("gate", [Vector3.Zero], ("initial_state", SquadState.Fleeing), ("attacking", PositionGroups.A));
        int[] places =
        [
            _level.AddFiringPosition("yard", new Vector3(8, 0, 0)), _level.AddFiringPosition("yard", new Vector3(-8, 0, 0)),
            _level.AddFiringPosition("yard", new Vector3(0, 0, 9)),
        ];
        World world = Start();
        var visits = new HashSet<int>();
        float still = 0;
        Vector3 last = Where(world);
        for (int i = 0; i < 1500; i++)
        {
            world.Update();
            visits.Add(Guard(world).Position - 1);
            still = Vector3.Distance(Where(world), last) < 0.01f ? still + 1 : 0;
            last = Where(world);
            Assert.True(still < 90, "It stood still for a second and a half.");
        }

        Assert.Subset(visits, places.ToHashSet());
    }

    // ---- Losing their temper ----

    [Fact]
    public void LowAndHitHard_ItGoesBerserk_AndRunsStraightAtItsEnemy()
    {
        // Left alone, it would hide and then panic. Berserk, it does neither.
        WriteActor(
            ("berserk_damage_threshold", "0.5"), ("berserk_damage_amount", "0.2"), ("panic_damage_threshold", "0.3"),
            ("hide_shield_fraction", "0.9"), ("cover_damage_threshold", "0.1"), ("dive_into_cover_chance", "1"));
        AddGuards("gate", [Vector3.Zero], ("attacking", PositionGroups.A));
        int place = _level.AddFiringPosition("yard", new Vector3(4, 0, -4));
        _level.AddFiringPosition("yard", new Vector3(4, 0, 4));
        _level.Place("scenery", "screen.scenery", new Vector3(4, 2, 2));
        World world = Start(new Vector3(0, 0, -22));
        RunUntil(world, () => Guard(world).Position == place + 1 && Guard(world).Action == ActorAction.Fight, 600);
        Hurt(world, 60);
        world.Update();
        Assert.True(Guard(world).IsEnraged);
        for (int i = 0; i < 600 && Vector3.Distance(Where(world), new Vector3(0, HalfHeight, -22)) > 3; i++)
        {
            world.Update();
            Assert.Equal(ActorAction.Charge, Guard(world).Action);
        }

        Assert.True(Vector3.Distance(Where(world), new Vector3(0, HalfHeight, -22)) <= 3);
        Assert.Equal(0, Guard(world).Position);

        // With nobody left to be angry at, it calms down.
        PutPlayer(world, new Vector3(45, 0, 45));
        RunUntil(world, () => !Guard(world).IsEnraged, 900);
    }

    [Theory]
    [InlineData("berserk_damage_threshold", "0.3")]
    [InlineData("berserk_damage_amount", "0.7")]
    public void AHitThatIsTooSmall_OrLeavesTooMuch_DoesNotMakeItBerserk(string field, string value)
    {
        WriteActor(("berserk_damage_threshold", "0.5"), ("berserk_damage_amount", "0.2"), (field, value));
        AddGuards("gate", [Vector3.Zero]);
        World world = Start(new Vector3(0, 0, -22));
        RunUntil(world, () => Guard(world).Action == ActorAction.Fight, 200);
        Hurt(world, 60);
        Run(world, 5);
        Assert.False(Guard(world).IsEnraged);
    }

    [Fact]
    public void AnEnemyTooClose_MakesItBerserk()
    {
        WriteActor(("berserk_proximity", "6"));
        AddGuards("gate", [Vector3.Zero]);
        World world = Start(new Vector3(0, 0, -12));
        RunUntil(world, () => Guard(world).Action == ActorAction.Fight, 200);
        Run(world, 60);
        Assert.False(Guard(world).IsEnraged);
        PutPlayer(world, new Vector3(0, 0, -5));
        RunUntil(world, () => Guard(world).IsEnraged && Guard(world).Action == ActorAction.Charge, 60);
    }

    [Theory]
    [InlineData("always_berserk_in_attacking_mode", true)]
    [InlineData("always_charge_in_attacking_mode", false)]
    [InlineData("always_charge_at_enemies", false)]
    public void SomeAlwaysChargeOrGoBerserk_AndScriptsCanStopOrStartIt(string flag, bool isBerserk)
    {
        WriteActor(("flags", $"[\"{flag}\"]"));
        AddGuards("gate", [Vector3.Zero]);
        World world = Start(new Vector3(0, 0, -20));
        RunUntil(world, () => Guard(world).Action == ActorAction.Charge, 200);
        Assert.Equal(isBerserk, Guard(world).IsEnraged);
        RunUntil(world, () => Where(world).Z < -15, 400);

        // Defending squads hold back, unless the tag says "always" with no ifs.
        Assert.Null(world.Evaluate("(ai_berserk yard false)").Error);
        Assert.Null(world.Evaluate("(ai_defend yard)").Error);
        Run(world, 10);
        Assert.Equal(flag == "always_charge_at_enemies" ? ActorAction.Charge : ActorAction.Fight, Guard(world).Action);

        // Charging can be forbidden. Being berserk cannot, and a script can make anyone so.
        Assert.Null(world.Evaluate("(ai_allow_charge yard false)").Error);
        Run(world, 10);
        Assert.Equal(ActorAction.Fight, Guard(world).Action);
        Assert.Null(world.Evaluate("(ai_berserk yard/gate true)").Error);
        Run(world, 10);
        Assert.Equal((ActorAction.Charge, true), (Guard(world).Action, Guard(world).IsEnraged));

        // One that a script made berserk stays so with nobody to fight.
        PutPlayer(world, new Vector3(45, 0, 45));
        Run(world, 600);
        Assert.True(Guard(world).IsEnraged);
    }

    // ---- Keeping it repeatable (Laws 2 and 3) ----

    /// <summary>Two sides with bosses, nerves and tempers, in platoons that fall back, with one side topped up.</summary>
    private World StartBattle()
    {
        WriteActor(
            ("leader_killed_panic_chance", "1"), ("friends_killed_trigger", "1"), ("friend_killed_panic_chance", "0.5"),
            ("flags", "[\"panic_in_groups\"]"), ("friends_retreating_trigger", "2"), ("panic_damage_threshold", "0.3"),
            ("berserk_damage_threshold", "0.6"), ("berserk_damage_amount", "0.05"), ("retreat_time", "[1, 2]"), ("cowering_time", "[0.5, 1]"));
        _level.Write("guard.actor_variant", """{ "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "guard.biped" }""");
        foreach ((string side, float z, float facing) in ((string, float, float)[])[("north", -12, 180), ("south", 12, 0)])
        {
            _level.AddSquad(side, "line", "guard.actor_variant",
                Enumerable.Range(0, 6).Select(i => (new Vector3(i * 2 - 5, HalfHeight, z), facing)),
                ("platoon", 0), ("maneuver_to_squad", 2), ("attacking", PositionGroups.A),
                ("respawn_min_actors", 3), ("respawn_max_actors", 5), ("respawn_delay", new TagBounds(1, 2)));
            _level.AddSquad(side, "boss", "boss.actor_variant", [(new Vector3(0, HalfHeight, z * 1.2f), facing)], ("platoon", 0));
            _level.AddSquad(side, "back", "guard.actor_variant", [(new Vector3(-4, HalfHeight, z * 1.8f), facing), (new Vector3(4, HalfHeight, z * 1.8f), facing)],
                ("count", 0), ("attacking", PositionGroups.A));
            for (int i = 0; i < 12; i++)
            {
                _level.AddFiringPosition(side, new Vector3(i * 3 - 16, 0, z * (0.3f + i % 4 * 0.4f)));
            }

            TagField platoons = _level.Field("encounters").Element!.Fields.First(field => field.Name == "platoons");
            TagStruct platoon = platoons.Element!.Create();
            foreach ((string field, object value) in ((string, object)[])
                [
                    ("name", "front"), ("flags", PlatoonFlags.FleeWhenManeuvering),
                    ("change_attacking_defending_state_when", PlatoonCondition.AnybodyDead), ("maneuver_when", PlatoonCondition.Dead50),
                ])
            {
                platoon = TagEdits.Set(platoons.Element, platoon, field, value);
            }

            var none = (ITagBlock)platoons.Get(_level.Field("encounters").Element!.Create());
            _level.SetEncounter(side, "platoons", TagEdits.Insert(platoons, none, 0, platoon));
        }

        _level.SetEncounter("north", "team_index", Team.Ally);
        _level.SetEncounter("south", "flags", EncounterFlags.RespawnEnabled);
        return Start(new Vector3(48, 0, 48));
    }

    [Fact]
    public void ABattleWithNervesAndTempers_RestoresExactly_FromAnyMoment()
    {
        const int Ticks = 1500;
        World whole = StartBattle();
        World other = _level.Start(whole.Level, 4);
        var checksums = new ulong[Ticks + 1];
        var saves = new List<(int Tick, byte[] Data)>();
        var seen = new HashSet<ActorAction>();
        bool wasBerserk = false;
        for (int tick = 0; tick < Ticks; tick++)
        {
            checksums[tick] = whole.Checksum();
            if (tick % 83 == 0)
            {
                saves.Add((tick, new byte[whole.State.SizeInBytes]));
                whole.Save(saves[^1].Data);
            }

            foreach (ActorData actor in whole.State.Actors.Items)
            {
                if (actor.IsActive)
                {
                    seen.Add(actor.Action);
                    wasBerserk |= actor.IsEnraged;
                }
            }

            whole.Update();
        }

        _report.WriteLine($"Seen: {string.Join(", ", seen.Order())}. Berserk: {wasBerserk}.");
        Assert.Contains(ActorAction.Flee, seen);
        Assert.Contains(ActorAction.Cower, seen);
        Assert.Contains(ActorAction.Charge, seen);
        Assert.True(whole.State.Platoons.Items[0].HasManeuvered + whole.State.Platoons.Items[GameState.MaxPlatoons].HasManeuvered > 0);
        Assert.True(whole.State.Squads.Items[GameState.MaxSquads].Respawned > 0, "Nobody was brought back.");
        foreach ((int start, byte[] save) in saves)
        {
            Assert.True(other.TryRestore(save));
            for (int tick = start; tick < Math.Min(start + 120, Ticks); tick++)
            {
                Assert.True(checksums[tick] == other.Checksum(), $"From {start}, tick {tick} is different.");
                other.Update();
            }
        }
    }

    [Fact]
    public void ABattleWithNervesAndTempers_DoesNotAllocate()
    {
        World world = StartBattle();
        Run(world, 120);
        SteadyState.AssertNoAllocation(() => Run(world, 90));
    }
}

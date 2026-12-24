using System.Numerics;
using Engine.Core.Actors;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// Sides that agree not to fight, what a player does to break that, actors that
/// keep up with someone, squads that are held back, and whom actors go for. The
/// level is a floor, a player, friends on the ally side and guards on the enemy side.
/// </summary>
public sealed class AllyTests : IDisposable
{
    private const float HalfHeight = 0.97f;
    private const string Player = "(list_get (players) 0)";

    private readonly TestLevel _level = new();

    public AllyTests()
    {
        _level.Write("slug.damage_effect", """{ "tag": "damage_effect", "version": 1, "damage": 5 }""");
        _level.Write("accident.damage_effect", """{ "tag": "damage_effect", "version": 1, "damage": 5, "flags": ["cannot_cause_betrayals"] }""");
        _level.Write("slug.projectile", """{ "tag": "projectile", "version": 1, "speed": 120, "impact_damage": "slug.damage_effect" }""");
        _level.Write("rifle.weapon", """{ "tag": "weapon", "version": 1, "projectile": "slug.projectile", "spread": 0 }""");
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "weapon": "rifle.weapon", "health": 100000 }""");
        _level.Write("friend.biped", """{ "tag": "biped", "version": 1, "default_team": "ally", "weapon": "rifle.weapon", "health": 100, "shield": 0 }""");
        _level.Write("guard.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "weapon": "rifle.weapon", "health": 100, "shield": 0 }""");

        // Looks straight ahead, and makes up its mind quickly.
        _level.Write("guard.actor", """
            {
              "tag": "actor", "version": 1, "max_vision_distance": 30, "hearing_distance": 40, "non_combat_perception_time": 0.2,
              "surprise_distance": 0, "uncover_delay_time": [1, 1], "target_search_time": [8, 8], "pursuit_position_time": [1, 1],
              "idle_facing_range": 0
            }
            """);
        _level.Write("friend.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "friend.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.Write("guard.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "guard.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);

        // Friends forgive in two seconds for each of them killed, so that a test need not wait minutes.
        _level.Write("game.globals", """{ "tag": "globals", "version": 1, "normal_forgiveness_time": 2, "hard_forgiveness_time": 5 }""");
        _level.Set("globals", _level.Field("globals").MakeReference(_level.FindTag("game.globals")));
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    /// <summary>Adds a squad with an actor at each place, facing along negative Z.</summary>
    private void AddSquad(string encounter, string name, string kind, IEnumerable<Vector3> feet, params (string Field, object Value)[] settings) =>
        _level.AddSquad(encounter, name, kind + ".actor_variant", feet.Select(place => (place + new Vector3(0, HalfHeight, 0), 0f)), settings);

    /// <summary>Starts the level with the player far away behind everyone, unless told otherwise.</summary>
    private World Start(Vector3? player = null, Difficulty difficulty = Difficulty.Normal)
    {
        _level.SetPlayer("player.biped", player ?? new Vector3(40, 0, 45));
        _level.GeneratePathfinding();
        return _level.Start(difficulty: difficulty);
    }

    private static bool IsTrue(World world, string script)
    {
        ScriptEvaluation result = world.Evaluate(script);
        Assert.Null(result.Error);
        return result.Value.AsBoolean;
    }

    private static void Tell(World world, string script) => Assert.Null(world.Evaluate(script).Error);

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

    /// <summary>Every living actor, in the order of their slots.</summary>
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

    private static void PutPlayer(World world, Vector3 feet) =>
        world.Objects.SetTransform(world.Player.Biped, feet + new Vector3(0, 0.96f, 0), Quaternion.Identity);

    /// <summary>Hurts someone as if another biped had done it.</summary>
    private static void Hurt(World world, DatumHandle victim, DatumHandle attacker, float amount, DamageEffectTag? effect = null) =>
        world.Bipeds.Hurt(victim, new DamageHit { Amount = amount, Attacker = attacker, Team = world.Bipeds.Get(attacker).Team, Effect = effect });

    private static AllegianceData FindAllegiance(World world) => world.Actors.Allegiances.All[0];

    /// <summary>Runs some ticks and returns every line that was said in them, in order.</summary>
    private static List<(DialogueSlot Slot, DatumHandle Speaker)> Listen(World world, int ticks)
    {
        // What a script or a test set off between ticks is waiting to be heard before the next tick clears it.
        List<(DialogueSlot, DatumHandle)> heard = [];
        Collect();
        for (int i = 0; i < ticks; i++)
        {
            world.Update();
            Collect();
        }

        return heard;

        void Collect()
        {
            foreach (SpeechData line in world.Actors.Spoken)
            {
                heard.Add((line.Slot, line.Speaker));
            }
        }
    }

    // ---- What is said about it ----

    [Fact]
    public void FriendsSayWhenAPlayerHurtsThem_KillsOneOfThem_TurnsThemAndIsForgiven()
    {
        AddSquad("friends", "three", "friend", [new Vector3(0, 0, 0), new Vector3(2, 0, 0), new Vector3(4, 0, 0)]);
        World world = Start(player: new Vector3(2, 0, 8), difficulty: Difficulty.Hard);
        Listen(world, 30);
        DatumHandle First(int index) => world.Evaluate($"(list_get (ai_actors friends) {index})").Value.AsHandle;
        DatumHandle player = world.Player.Biped;

        // Hurt, the one who was hurt says so.
        DatumHandle hurt = First(0);
        Hurt(world, hurt, player, 5);
        Assert.Contains((DialogueSlot.HurtFriendPlayer, hurt), Listen(world, 2));

        // One killed, a friend who saw it says so.
        Listen(world, 200);
        Hurt(world, hurt, player, 10_000);
        List<(DialogueSlot Slot, DatumHandle Speaker)> heard = Listen(world, 2);
        Assert.Contains(heard, line => line.Slot == DialogueSlot.FriendKilledByFriendlyPlayer && line.Speaker != hurt);
        Assert.False(IsTrue(world, "(ai_allegiance_broken player ally)"));

        // One more is one too many, and that is said in place of it.
        Listen(world, 200);
        Hurt(world, First(0), player, 10_000);
        Assert.Contains(Listen(world, 2), line => line.Slot == DialogueSlot.FriendBetrayed);
        Assert.True(IsTrue(world, "(ai_allegiance_broken player ally)"));

        // Forgiven after ten seconds for two of them, the one who is left says so on seeing the player.
        Assert.DoesNotContain(Listen(world, 560), line => line.Slot == DialogueSlot.Forgiven);
        Assert.Contains(Listen(world, 120), line => line.Slot == DialogueSlot.Forgiven);
        Assert.False(IsTrue(world, "(ai_allegiance_broken player ally)"));
        Assert.DoesNotContain(Listen(world, 300), line => line.Slot == DialogueSlot.Forgiven);
    }

    [Fact]
    public void ForgivenessIsNotSaid_UntilOneOfThemCanSeeThePlayer()
    {
        AddSquad("friends", "two", "friend", [new Vector3(0, 0, 0), new Vector3(2, 0, 0)]);
        World world = Start(player: new Vector3(1, 0, 6));
        Listen(world, 30);
        Tell(world, "(ai_allegiance_break player ally)");
        PutPlayer(world, new Vector3(40, 0, 45));

        // Far away when they are forgiven, nobody says anything, however long it has been.
        Assert.DoesNotContain(Listen(world, 600), line => line.Slot == DialogueSlot.Forgiven);
        Assert.False(IsTrue(world, "(ai_allegiance_broken player ally)"));
        PutPlayer(world, new Vector3(1, 0, 6));
        Assert.Contains(Listen(world, 60), line => line.Slot == DialogueSlot.Forgiven);
    }

    // ---- What scripts can do to actors ----

    [Fact]
    public void ASilentKill_LeavesNoBodyAndNoWord()
    {
        AddSquad("yard", "loud", "guard", [new Vector3(0, 0, 0), new Vector3(2, 0, 0)]);
        AddSquad("yard", "quiet", "guard", [new Vector3(10, 0, 0), new Vector3(12, 0, 0)]);
        World world = Start();
        Listen(world, 30);
        int objects = world.Objects.Count;
        Tell(world, "(ai_kill_silent yard/quiet)");
        Assert.Empty(Listen(world, 30));
        Assert.Equal(2, world.Evaluate("(ai_living_count yard)").Value.AsInteger);
        Assert.Equal(objects - 2, world.Objects.Count);

        // The usual kill has them say their last.
        Tell(world, "(ai_kill yard/loud)");
        Assert.Contains(Listen(world, 2), line => line.Slot == DialogueSlot.DeathViolent);
    }

    [Fact]
    public void NothingAPlayfightingEncounterDoes_HurtsAnyone()
    {
        AddSquad("yard", "gate", "guard", [new Vector3(0, 0, 0)]);
        World world = Start(player: new Vector3(0, 0, 4));
        Listen(world, 10);
        DatumHandle guard = world.Evaluate("(list_get (ai_actors yard) 0)").Value.AsHandle;
        float before = world.Bipeds.Get(world.Player.Biped).Shield + world.Bipeds.Get(world.Player.Biped).Health;
        Tell(world, "(ai_playfight yard/gate true)");
        Hurt(world, world.Player.Biped, guard, 30);
        Assert.Equal(before, world.Bipeds.Get(world.Player.Biped).Shield + world.Bipeds.Get(world.Player.Biped).Health);

        // In earnest again, it does.
        Tell(world, "(ai_playfight yard false)");
        Hurt(world, world.Player.Biped, guard, 30);
        Assert.True(world.Bipeds.Get(world.Player.Biped).Shield + world.Bipeds.Get(world.Player.Biped).Health < before);
    }

    [Fact]
    public void AnActorToldToLookAtSomething_KeepsLookingAtIt_UntilToldToStop()
    {
        AddSquad("friends", "one", "friend", [new Vector3(0, 0, 0)]);
        World world = Start(player: new Vector3(12, 0, 0));
        Listen(world, 30);
        DatumHandle friend = world.Evaluate("(list_get (ai_actors friends) 0)").Value.AsHandle;
        Vector3 Facing() => Vector3.Transform(-Vector3.UnitZ, Quaternion.CreateFromYawPitchRoll(world.Bipeds.Get(friend).Yaw, 0, 0));
        Assert.True(Facing().X < 0.5f);
        Tell(world, "(ai_look_at_object (list_get (ai_actors friends) 0) (list_get (players) 0))");
        Listen(world, 120);
        Assert.True(Facing().X > 0.98f, $"It faces {Facing()}.");

        // It follows them round.
        PutPlayer(world, new Vector3(0, 0, 12));
        Listen(world, 120);
        Assert.True(Facing().Z > 0.98f, $"It faces {Facing()}.");

        // Told to stop, it no longer does.
        Tell(world, "(ai_stop_looking (list_get (ai_actors friends) 0))");
        PutPlayer(world, new Vector3(-12, 0, 0));
        Listen(world, 120);
        Assert.True(Facing().X > -0.9f, $"It faces {Facing()}.");
    }

    // ---- Sides ----

    [Fact]
    public void Allegiances_JoinSides_AndPartThem()
    {
        World world = Start();
        Allegiances sides = world.Actors.Allegiances;
        Assert.False(sides.AreEnemies(Team.Player, Team.Ally));
        Assert.True(sides.AreEnemies(Team.Ally, Team.Outsider));

        Tell(world, "(ai_allegiance outsider ally)");
        Assert.False(sides.AreEnemies(Team.Ally, Team.Outsider));

        // Joining is not passed on: the player has made no peace with the outsiders.
        Assert.True(sides.AreEnemies(Team.Player, Team.Outsider));
        Tell(world, "(ai_allegiance_remove ally outsider)");
        Tell(world, "(ai_allegiance_remove player ally)");
        Assert.True(sides.AreEnemies(Team.Ally, Team.Outsider) && sides.AreEnemies(Team.Player, Team.Ally));
        Assert.False(IsTrue(world, "(ai_allegiance_broken player ally)"));

        // Eight at once, as in Halo.
        string[] pairs =
        [
            "player ally", "player enemy", "player outsider", "player guardian", "ally enemy", "ally outsider", "ally guardian", "enemy outsider",
        ];
        foreach (string pair in pairs)
        {
            Tell(world, $"(ai_allegiance {pair})");
        }

        Assert.Equal("", _level.Log.ToString());
        Tell(world, "(ai_allegiance enemy guardian)");
        Assert.Contains("8 pairs of sides are joined already", _level.Log.ToString());
        Assert.True(sides.AreEnemies(Team.Enemy, Team.Guardian));
        Tell(world, "(ai_allegiance enemy enemy)");
        Assert.Contains("that is one side", _level.Log.ToString());
        Assert.Contains("Expected a side", world.Evaluate("(ai_allegiance player nobody)").Error);
    }

    [Fact]
    public void KillingFriends_TurnsTheRestOnThePlayer_UntilTheyForgive()
    {
        AddSquad("friends", "team", "friend", [new Vector3(0, 0, 0), new Vector3(3, 0, 0), new Vector3(6, 0, 0), new Vector3(9, 0, 0)]);
        World world = Start();
        Run(world, 10);
        List<(DatumHandle Biped, ActorData Actor)> friends = FindActors(world);
        DatumHandle player = world.Player.Biped;

        // Hurting one is not held against them, and one kill is not enough.
        Hurt(world, friends[0].Biped, player, 10);
        Assert.Equal(0, FindAllegiance(world).Kills);
        Hurt(world, friends[0].Biped, player, 1000);
        Assert.Equal((1, 0, 10 + 120), (FindAllegiance(world).Kills, FindAllegiance(world).IsBroken, FindAllegiance(world).ForgivenAt));
        Assert.False(world.Actors.Allegiances.AreEnemies(Team.Player, Team.Ally));

        // The second turns everyone, for two seconds a kill.
        Run(world, 20);
        Hurt(world, friends[1].Biped, player, 1000);
        Assert.True(IsTrue(world, "(ai_allegiance_broken player ally)"));
        Assert.True(world.Actors.Allegiances.AreEnemies(Team.Ally, Team.Player));
        Assert.Equal((2, 30 + 240), (FindAllegiance(world).Kills, FindAllegiance(world).ForgivenAt));

        // Hurting them while they are after the player starts the wait again.
        Run(world, 100);
        Hurt(world, friends[2].Biped, player, 10);
        Assert.Equal(130 + 240, FindAllegiance(world).ForgivenAt);
        Run(world, 239);
        Assert.True(IsTrue(world, "(ai_allegiance_broken player ally)"));
        Run(world, 2);
        Assert.False(IsTrue(world, "(ai_allegiance_broken player ally)"));
        Assert.False(world.Actors.Allegiances.AreEnemies(Team.Ally, Team.Player));
        Assert.Equal(0, FindAllegiance(world).Kills);

        // Forgiven, the count starts again from nothing.
        Hurt(world, friends[2].Biped, player, 1000);
        Assert.False(IsTrue(world, "(ai_allegiance_broken player ally)"));
    }

    [Fact]
    public void OnlyAPlayerIsBlamed_AndNotForAnAccident()
    {
        AddSquad("friends", "team", "friend", [new Vector3(0, 0, 0), new Vector3(3, 0, 0), new Vector3(6, 0, 0), new Vector3(9, 0, 0)]);
        AddSquad("yard", "gate", "guard", [new Vector3(0, 0, -60)]);
        World world = Start();
        Run(world, 10);
        List<(DatumHandle Biped, ActorData Actor)> actors = FindActors(world);
        var accident = (DamageEffectTag)_level.FindTag("accident.damage_effect").Tag;
        Hurt(world, actors[0].Biped, world.Player.Biped, 1000, accident);
        Hurt(world, actors[1].Biped, actors[2].Biped, 1000);
        Hurt(world, actors[2].Biped, actors[4].Biped, 1000);
        Assert.Equal(0, FindAllegiance(world).Kills);

        // Killing an enemy is what a player is for.
        Hurt(world, actors[4].Biped, world.Player.Biped, 1000);
        Assert.Equal(0, FindAllegiance(world).Kills);
    }

    [Fact]
    public void ALoneKill_IsForgotten_AndHarderLevelsForgiveMoreSlowly()
    {
        AddSquad("friends", "team", "friend", [new Vector3(0, 0, 0), new Vector3(3, 0, 0), new Vector3(6, 0, 0)]);
        World world = Start(difficulty: Difficulty.Hard);
        List<(DatumHandle Biped, ActorData Actor)> friends = FindActors(world);
        Hurt(world, friends[0].Biped, world.Player.Biped, 1000);
        Assert.Equal(300, FindAllegiance(world).ForgivenAt);
        Run(world, 301);
        Assert.Equal(0, FindAllegiance(world).Kills);
        Hurt(world, friends[1].Biped, world.Player.Biped, 1000);
        Assert.False(IsTrue(world, "(ai_allegiance_broken player ally)"));
    }

    [Fact]
    public void WhileItIsBroken_FriendsFightThePlayer_AndStopWhenTheyForgive()
    {
        // The friend faces the player, eight meters off.
        AddSquad("friends", "team", "friend", [new Vector3(0, 0, 0)]);
        World world = Start(new Vector3(0, 0, -8));
        Run(world, 60);
        DatumHandle friend = FindActors(world)[0].Biped;
        Assert.Equal(ActorAction.Wait, world.Actors.Get(friend).Action);

        Tell(world, "(ai_allegiance_break player ally)");
        Assert.True(IsTrue(world, "(ai_allegiance_broken player ally)"));
        RunUntil(world, () => world.Actors.Get(friend).Action is ActorAction.Fight or ActorAction.Charge, 120);

        // Broken by a script, it lasts as long as the kills that would have broken it: two, at two seconds each.
        RunUntil(world, () => !IsTrue(world, "(ai_allegiance_broken player ally)"), 250);
        Run(world, 5);
        ActorData after = world.Actors.Get(friend);
        Assert.True(after.Action is not (ActorAction.Fight or ActorAction.Charge));
        foreach (Prop prop in (ReadOnlySpan<Prop>)after.Props)
        {
            Assert.True(prop.Unit.IsNone);
        }
    }

    [Fact]
    public void AnEncounter_CanChangeSides()
    {
        AddSquad("yard", "gate", "guard", [new Vector3(0, 0, 0)]);
        World world = Start(new Vector3(0, 0, -8));
        Tell(world, "(ai_set_team yard ally)");
        Run(world, 120);
        (DatumHandle biped, ActorData actor) = FindActors(world)[0];
        Assert.Equal((Team.Ally, ActorAction.Wait), (world.Bipeds.Get(biped).Team, actor.Action));

        // Whoever is placed in it later is on the new side too.
        Tell(world, "(ai_place yard)");
        Assert.All(FindActors(world), placed => Assert.Equal(Team.Ally, world.Bipeds.Get(placed.Biped).Team));
        world.Reset(0);
        Assert.Equal(Team.Enemy, world.Bipeds.Get(FindActors(world)[0].Biped).Team);
    }

    // ---- Keeping up ----

    /// <summary>Two friends in a squad that uses group A, around the origin, and a second squad that uses group B, 30 m along negative Z.</summary>
    private void AddFollowers(bool takesMigrants = true)
    {
        AddSquad("friends", "near", "friend", [new Vector3(-1, 0, 0), new Vector3(1, 0, 0)], ("attacking", PositionGroups.A));
        _level.AddSquad("friends", "far", "friend.actor_variant", [], ("attacking", PositionGroups.B),
            ("flags", takesMigrants ? SquadFlags.AutomaticMigration : SquadFlags.None));
        foreach (float x in (float[])[-4, 0, 4])
        {
            _level.AddFiringPosition("friends", new Vector3(x, 0, -2), PositionGroup.A);
            _level.AddFiringPosition("friends", new Vector3(x, 0, -12), PositionGroup.A);
            _level.AddFiringPosition("friends", new Vector3(x, 0, -30), PositionGroup.B);
        }
    }

    private static float FindFarthest(World world, Vector3 from) =>
        FindActors(world).Max(actor => Vector3.Distance(world.Objects.Get(actor.Biped).Position with { Y = 0 }, from));

    [Fact]
    public void Followers_MoveUpToThePositionsNearWhoeverTheyFollow()
    {
        AddFollowers();
        World world = Start(new Vector3(0, 0, 3));
        Run(world, 60);

        // Nobody has told them to follow, so they stay.
        PutPlayer(world, new Vector3(0, 0, -14));
        Run(world, 120);
        Assert.True(FindFarthest(world, Vector3.Zero) < 1.5f);

        // Told to, each takes a different one of the positions nearest the player.
        Tell(world, "(ai_follow_target_players friends)");
        RunUntil(
            world, () => FindFarthest(world, new Vector3(0, 0, -12)) < 4.6f && FindActors(world).All(friend => friend.Actor.Action == ActorAction.Wait), 600);
        List<(DatumHandle Biped, ActorData Actor)> friends = FindActors(world);
        Assert.NotEqual(friends[0].Actor.FollowPosition, friends[1].Actor.FollowPosition);
        Assert.All(friends, friend => Assert.Equal((0, ActorAction.Wait), (friend.Actor.Squad, friend.Actor.Action)));

        // Within the follow distance of where they stand, the player can wander without dragging them along.
        Vector3 before = world.Objects.Get(friends[0].Biped).Position;
        PutPlayer(world, new Vector3(2, 0, -16));
        Run(world, 120);
        Assert.True(Vector3.Distance(before, world.Objects.Get(friends[0].Biped).Position) < 0.5f);
    }

    [Fact]
    public void Followers_MoveIntoTheSquadWhosePositionsAreNearTheirTarget()
    {
        AddFollowers();
        World world = Start(new Vector3(0, 0, 3));
        Tell(world, "(ai_follow_target_players friends)");
        PutPlayer(world, new Vector3(0, 0, -32));
        RunUntil(world, () => FindFarthest(world, new Vector3(0, 0, -30)) < 4.6f, 900);
        Assert.All(FindActors(world), friend => Assert.Equal(1, friend.Actor.Squad));
        Assert.Equal((0, 2), (world.Evaluate("(ai_living_count friends/near)").Value.AsInteger, world.Evaluate("(ai_living_count friends/far)").Value.AsInteger));
    }

    [Fact]
    public void WithNoSquadToMoveInto_FollowersGoAsFarAsTheirOwnPositionsReach()
    {
        AddFollowers(takesMigrants: false);
        World world = Start(new Vector3(0, 0, 3));
        Tell(world, "(ai_follow_target_players friends)");
        PutPlayer(world, new Vector3(0, 0, -32));
        RunUntil(world, () => FindFarthest(world, new Vector3(0, 0, -12)) < 4.6f, 900);
        Assert.All(FindActors(world), friend => Assert.Equal(0, friend.Actor.Squad));

        // A script can open the far squad to them, and they go on.
        Tell(world, "(ai_automatic_migration_target friends/far true)");
        RunUntil(world, () => FindFarthest(world, new Vector3(0, 0, -30)) < 4.6f, 900);
        Assert.All(FindActors(world), friend => Assert.Equal(1, friend.Actor.Squad));
    }

    [Fact]
    public void TheFollowDistance_AndWhomToFollow_AreSetByScript()
    {
        AddFollowers();
        AddSquad("yard", "scout", "friend", [new Vector3(20, 0, -12)]);
        World world = Start(new Vector3(0, 0, 3));
        Tell(world, "(ai_follow_target_players friends)");

        // Five meters is inside the usual distance. With a shorter one, it is too far.
        PutPlayer(world, new Vector3(0, 0, -5));
        Run(world, 120);
        Assert.All(FindActors(world), friend => Assert.Equal(0, friend.Actor.FollowPosition));
        // Only one goes: for the other, the nearest position left is no nearer than where it stands.
        Tell(world, "(ai_follow_distance friends 2)");
        RunUntil(world, () => FindActors(world).Count(friend => friend.Actor.FollowPosition != 0) == 1, 60);

        // Stopped, they stay where following left them.
        Tell(world, "(ai_follow_target_disable friends)");
        Assert.All(FindActors(world), friend => Assert.Equal(0, friend.Actor.FollowPosition));

        // A unit, or other actors, can be followed in the same way.
        Tell(world, "(ai_follow_distance friends 0)");
        Tell(world, "(ai_follow_target_ai friends yard/scout)");
        RunUntil(world, () => FindActors(world).Count(friend => friend.Actor.FollowPosition != 0) == 2, 60);
        List<int> positions = [.. FindActors(world).Where(friend => friend.Actor.Encounter == 1).Select(friend => friend.Actor.FollowPosition)];
        Tell(world, $"(ai_follow_target_unit friends {Player})");
        PutPlayer(world, new Vector3(-4, 0, -2));
        RunUntil(world, () => !FindActors(world).Where(friend => friend.Actor.Encounter == 1).Select(friend => friend.Actor.FollowPosition).SequenceEqual(positions), 60);
    }

    // ---- Held back ----

    [Fact]
    public void AHeldSquad_SeesNothing_UntilItsDelayRunsOut()
    {
        AddSquad("yard", "gate", "guard", [new Vector3(0, 0, 0)], ("squad_delay_time", 2f));
        World world = Start(new Vector3(0, 0, -8));
        Run(world, 200);
        DatumHandle guard = FindActors(world)[0].Biped;
        Assert.Equal(ActorAction.Wait, world.Actors.Get(guard).Action);

        // The delay only starts when a script says so.
        Tell(world, "(ai_timer_start yard/gate)");
        Run(world, 110);
        Assert.Equal(ActorAction.Wait, world.Actors.Get(guard).Action);
        RunUntil(world, () => world.Actors.Get(guard).Action is ActorAction.Fight or ActorAction.Charge, 60);
    }

    [Fact]
    public void AHeldSquad_IsLetGoByAScript_ByItsFlags_OrByBeingHurt()
    {
        AddSquad("yard", "forever", "guard", [new Vector3(0, 0, 0)], ("flags", SquadFlags.NoTimerDelayForever));
        AddSquad("yard", "soon", "guard", [new Vector3(20, 0, 0)], ("squad_delay_time", 1f), ("flags", SquadFlags.StartTimerImmediately));
        AddSquad("yard", "hurt", "guard", [new Vector3(40, 0, 0)], ("squad_delay_time", 60f));
        World world = Start(new Vector3(20, 0, -8));
        List<(DatumHandle Biped, ActorData Actor)> guards = FindActors(world);
        bool IsRoused(int guard) => world.Actors.Get(guards[guard].Biped).Action != ActorAction.Wait;

        // One whose timer starts by itself is let go a second after it is placed.
        Run(world, 55);
        Assert.False(IsRoused(1));
        RunUntil(world, () => IsRoused(1), 60);

        // One that waits for ever takes no notice of its timer being started, only of being let go.
        PutPlayer(world, new Vector3(0, 0, -8));
        Tell(world, "(ai_timer_start yard/forever)");
        Run(world, 200);
        Assert.False(IsRoused(0));
        Tell(world, "(ai_timer_expire yard/forever)");
        RunUntil(world, () => IsRoused(0), 60);

        // Being hurt lets a squad go, whatever its timer says.
        Assert.False(IsRoused(2));
        Hurt(world, guards[2].Biped, world.Player.Biped, 10);
        Assert.False(world.Actors.Squads.IsHeld(world.Actors.Get(guards[2].Biped)));
    }

    [Fact]
    public void ASquadWithMagicSight_KnowsWhereThePlayerIs_WhenItIsLetGo()
    {
        // Looking the other way, from much too far to hear.
        _level.AddSquad("yard", "gate", "guard.actor_variant", [(new Vector3(0, HalfHeight, 0), 180)],
            ("squad_delay_time", 1f), ("flags", SquadFlags.MagicSightAfterTimer));
        World world = Start(new Vector3(0, 0, -25));
        Tell(world, "(ai_timer_start yard)");
        Run(world, 50);
        DatumHandle guard = FindActors(world)[0].Biped;
        Assert.True(world.Actors.Get(guard).Props[0].Unit.IsNone);
        RunUntil(world, () => world.Actors.Get(guard).Props[0].Unit == world.Player.Biped, 30);
    }

    // ---- Whom to go for ----

    [Fact]
    public void Actors_GoForWhomAScriptSays_OfThoseTheyCanSee()
    {
        // A guard with a friend four meters in front of it, and the player twelve.
        AddSquad("yard", "gate", "guard", [new Vector3(0, 0, 0)]);
        AddSquad("friends", "team", "friend", [new Vector3(1, 0, -4)]);
        World world = Start(new Vector3(-1, 0, -12));
        Tell(world, "(ai_braindead friends true)");
        List<(DatumHandle Biped, ActorData Actor)> actors = FindActors(world);
        (DatumHandle guard, DatumHandle friend) = (actors[0].Biped, actors[1].Biped);
        DatumHandle FindTarget() => world.Actors.Get(guard).Attack.Target;

        // Left to itself, it goes for the nearest.
        RunUntil(world, () => FindTarget() == friend, 120);

        Tell(world, "(ai_try_to_fight_player yard)");
        RunUntil(world, () => FindTarget() == world.Player.Biped, 120);
        Tell(world, "(ai_try_to_fight_nothing yard)");
        RunUntil(world, () => FindTarget() == friend, 120);
        Tell(world, "(ai_prefer_target (players) true)");
        RunUntil(world, () => FindTarget() == world.Player.Biped, 120);
        Tell(world, "(ai_prefer_target (players) false)");
        RunUntil(world, () => FindTarget() == friend, 120);

        // Another group of actors can be named in the same way.
        PutPlayer(world, new Vector3(-1, 0, -2));
        RunUntil(world, () => FindTarget() == world.Player.Biped, 120);
        Tell(world, "(ai_try_to_fight yard friends/team)");
        RunUntil(world, () => FindTarget() == friend, 120);
    }

    [Fact]
    public void ADisregardedUnit_IsLeftAlone()
    {
        AddSquad("yard", "gate", "guard", [new Vector3(0, 0, 0)]);
        World world = Start(new Vector3(0, 0, -8));
        Tell(world, "(ai_disregard (players) true)");
        Run(world, 200);
        DatumHandle guard = FindActors(world)[0].Biped;
        Assert.Equal(ActorAction.Wait, world.Actors.Get(guard).Action);

        // Even told where the player is, it takes no notice.
        Tell(world, $"(ai_magically_see_unit yard {Player})");
        Assert.True(world.Actors.Get(guard).Props[0].Unit.IsNone);

        Tell(world, "(ai_disregard (players) false)");
        RunUntil(world, () => world.Actors.Get(guard).Action is ActorAction.Fight or ActorAction.Charge, 120);

        // Disregarded again in the middle of the fight, it is forgotten at once.
        Tell(world, "(ai_disregard (players) true)");
        Run(world, 2);
        Assert.True(world.Actors.Get(guard).Props[0].Unit.IsNone);
    }

    [Fact]
    public void MagicallySeeingAUnit_AndAskingWhoIsAttacking()
    {
        _level.AddSquad("yard", "gate", "guard.actor_variant", [(new Vector3(0, HalfHeight, 0), 180)]);
        World world = Start(new Vector3(0, 0, -25));
        Run(world, 60);
        DatumHandle guard = FindActors(world)[0].Biped;
        Assert.True(world.Actors.Get(guard).Props[0].Unit.IsNone);
        Tell(world, $"(ai_magically_see_unit yard {Player})");
        Assert.Equal(world.Player.Biped, world.Actors.Get(guard).Props[0].Unit);

        Assert.True(IsTrue(world, "(ai_is_attacking yard)"));
        Tell(world, "(ai_defend yard/gate)");
        Assert.False(IsTrue(world, "(ai_is_attacking yard)"));
    }

    // ---- Who can be hurt ----

    [Fact]
    public void ABiped_CanBeMadeUnableToBeHurt_OrUnableToDie()
    {
        AddSquad("friends", "team", "friend", [new Vector3(0, 0, 0), new Vector3(3, 0, 0)]);
        AddSquad("yard", "gate", "guard", [new Vector3(0, 0, -60)]);
        World world = Start();
        List<(DatumHandle Biped, ActorData Actor)> actors = FindActors(world);
        DatumHandle attacker = actors[2].Biped;

        Tell(world, "(object_cannot_take_damage (ai_actors friends))");
        Hurt(world, actors[0].Biped, attacker, 1000);
        Assert.Equal(100, world.Bipeds.Get(actors[0].Biped).Health);
        Tell(world, "(object_can_take_damage (ai_actors friends))");
        Hurt(world, actors[0].Biped, attacker, 30);
        Assert.Equal(70, world.Bipeds.Get(actors[0].Biped).Health);

        // One that cannot die is brought as low as it can go, however often.
        Tell(world, "(ai_cannot_die friends true)");
        Hurt(world, actors[0].Biped, attacker, 1000);
        Hurt(world, actors[0].Biped, attacker, 1000);
        Assert.Equal(1, world.Bipeds.Get(actors[0].Biped).Health);
        Tell(world, "(object_cannot_die (list_get (ai_actors friends) 1) false)");
        Hurt(world, actors[1].Biped, attacker, 1000);
        Assert.False(world.Objects.Exists(actors[1].Biped));

        // A script can still kill it.
        Tell(world, "(ai_kill friends)");
        Assert.False(world.Objects.Exists(actors[0].Biped));
    }

    // ---- Running ----

    [Fact]
    public void ItIsAllSavedAndRestored_AndGoesWithAReset()
    {
        AddFollowers();
        AddSquad("yard", "gate", "guard", [new Vector3(30, 0, 30)], ("squad_delay_time", 5f));
        World world = Start(new Vector3(0, 0, 3));
        Tell(world, "(ai_follow_target_players friends)");
        Tell(world, "(ai_allegiance enemy outsider)");
        Tell(world, "(ai_timer_start yard)");
        Tell(world, "(ai_try_to_fight_player yard)");
        Tell(world, "(ai_disregard (players) true)");
        PutPlayer(world, new Vector3(0, 0, -32));
        Run(world, 100);
        byte[] snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        Run(world, 400);
        ulong end = world.Checksum();

        Assert.True(world.TryRestore(snapshot));
        Assert.False(world.Actors.Allegiances.AreEnemies(Team.Enemy, Team.Outsider));
        Run(world, 400);
        Assert.Equal(end, world.Checksum());

        world.Reset(0);
        Assert.True(world.Actors.Allegiances.AreEnemies(Team.Enemy, Team.Outsider));
        Assert.Equal(BipedOrders.None, world.Bipeds.Get(world.Player.Biped).Orders);
        Assert.All(FindActors(world), actor => Assert.Equal((0, 0), (actor.Actor.FollowPosition, actor.Actor.Prefers)));
    }

    [Fact]
    public void FollowingAndForgiving_DoNotAllocate()
    {
        AddFollowers();
        World world = Start(new Vector3(0, 0, 3));
        Tell(world, "(ai_follow_target_players friends)");
        Tell(world, "(ai_allegiance_break player ally)");
        Run(world, 30);
        int tick = 0;
        SteadyState.AssertNoAllocation(() =>
        {
            for (int i = 0; i < 60; i++)
            {
                tick++;
                PutPlayer(world, new Vector3(0, 0, tick % 40 < 20 ? -32 : 3));
                world.Update();
            }
        });
    }
}

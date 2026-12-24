using System.Numerics;
using Engine.Core.Actors;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Tests;

/// <summary>Encounters and squads: who is placed, what they do with nobody to fight, and what scripts can ask of them.</summary>
public sealed class EncounterTests : IDisposable
{
    private const float HalfHeight = 0.97f;

    private readonly TestLevel _level = new();

    public EncounterTests()
    {
        _level.Write("slug.damage_effect", """{ "tag": "damage_effect", "version": 1, "damage": 5 }""");
        _level.Write("slug.projectile", """{ "tag": "projectile", "version": 1, "speed": 120, "impact_damage": "slug.damage_effect" }""");
        _level.Write("rifle.weapon", """{ "tag": "weapon", "version": 1, "projectile": "slug.projectile", "spread": 0 }""");
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "weapon": "rifle.weapon", "health": 100000 }""");
        _level.Write("guard.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "weapon": "rifle.weapon", "health": 100, "shield": 0 }""");

        // Looks straight ahead, and makes up its mind quickly.
        _level.Write("guard.actor", """
            {
              "tag": "actor", "version": 1, "max_vision_distance": 30, "hearing_distance": 40, "non_combat_perception_time": 0.2,
              "surprise_distance": 0, "uncover_delay_time": [1, 1], "target_search_time": [8, 8], "pursuit_position_time": [1, 1],
              "idle_facing_range": 0
            }
            """);
        _level.Write("guard.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "guard.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.Write("screen.scenery", """{ "tag": "scenery", "version": 1, "size": [6, 4, 0.5] }""");
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    /// <summary>Adds a squad to the encounter "yard", with an actor at each place, facing along negative Z.</summary>
    private void AddSquad(string name, IEnumerable<Vector3> feet, params (string Field, object Value)[] settings) =>
        _level.AddSquad("yard", name, "guard.actor_variant", feet.Select(place => (place + new Vector3(0, HalfHeight, 0), 0f)), settings);

    /// <summary>Starts the level with the player far away behind everyone, unless told otherwise.</summary>
    private World Start(Vector3? player = null)
    {
        _level.SetPlayer("player.biped", player ?? new Vector3(40, 0, 45));
        _level.GeneratePathfinding();
        return _level.Start();
    }

    private static int Ask(World world, string script)
    {
        ScriptEvaluation result = world.Evaluate(script);
        Assert.Null(result.Error);
        return result.Value.AsInteger;
    }

    private static float AskReal(World world, string script)
    {
        ScriptEvaluation result = world.Evaluate(script);
        Assert.Null(result.Error);
        return result.Value.AsReal;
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

    // ---- Placing ----

    [Fact]
    public void Squads_ArePlacedWhereTheyStart_AndOnlyAsManyAsTheirCount()
    {
        AddSquad("gate", [new Vector3(0, 0, 0), new Vector3(4, 0, 0), new Vector3(8, 0, 0)], ("count", 2));
        _level.AddSquad("yard", "tower", "guard.actor_variant", [(new Vector3(0, HalfHeight, 10), 90)]);
        World world = Start();
        Assert.Equal((3, 2, 1), (Ask(world, "(ai_living_count yard)"), Ask(world, "(ai_living_count yard/gate)"), Ask(world, "(ai_living_count yard/tower)")));

        // They take the starting locations in order, and face the way those say.
        List<(DatumHandle Biped, ActorData Actor)> actors = FindActors(world);
        Assert.Equal([0f, 4f, 0f], actors.Select(actor => world.Objects.Get(actor.Biped).Position.X));
        Assert.Equal(90 * (MathF.PI / 180), world.Bipeds.Get(actors[2].Biped).Yaw, 0.001f);
        Assert.Equal([(1, 0), (1, 0), (1, 1)], actors.Select(actor => (actor.Actor.Encounter, actor.Actor.Squad)));
    }

    [Fact]
    public void WithMoreActorsThanStartingLocations_TheyShareThem_AStepApart()
    {
        AddSquad("gate", [new Vector3(0, 0, 0), new Vector3(10, 0, 0)], ("count", 5));
        Assert.Empty(TagValidator.Validate(_level.Document.Slot));
        World world = Start();
        Assert.Equal(5, Ask(world, "(ai_living_count yard)"));
        Assert.Equal(
            [0, 10, Level.StepAside, 10 + Level.StepAside, Level.StepAside * 2],
            FindActors(world).Select(actor => world.Objects.Get(actor.Biped).Position.X));
    }

    [Fact]
    public void ASquadWithNowhereToStart_PlacesNobody_AndSaysSo()
    {
        AddSquad("gate", [], ("count", 3));
        TagIssue issue = Assert.Single(TagValidator.Validate(_level.Document.Slot));
        Assert.Equal((false, "encounters[0].squads[0].count"), (issue.IsError, issue.Field));
        Assert.Empty(Level.Load(_level.Document.Slot).Encounters[0].Squads[0].Members);
    }

    [Fact]
    public void WithNoStateToReturnTo_TheyCarryOnAsBefore()
    {
        // As in Halo: a return state of "none" keeps whatever the squad was doing, which here is a patrol.
        AddSquad("gate", [Vector3.Zero], ("initial_state", SquadState.MovingLoop));
        _level.AddMovePosition("yard", "gate", new Vector3(0, 0, 0), seconds: 0.2f);
        _level.AddMovePosition("yard", "gate", new Vector3(8, 0, 0), seconds: 0.2f);
        World world = Start();
        DatumHandle guard = FindActors(world)[0].Biped;
        PutPlayer(world, new Vector3(0, 0, -10));
        RunUntil(world, () => Ask(world, "(ai_status yard)") == 6, 300);
        PutPlayer(world, new Vector3(40, 0, 45));
        RunUntil(world, () => FindActors(world)[0].Actor.Props[0].Unit.IsNone, 1500);
        Run(world, 2);
        Assert.Equal(SquadState.MovingLoop, FindActors(world)[0].Actor.State);
        RunUntil(world, () => Vector3.Distance(world.Objects.Get(guard).Position, new Vector3(8, HalfHeight, 0)) < 1, 900);
        RunUntil(world, () => Vector3.Distance(world.Objects.Get(guard).Position, new Vector3(0, HalfHeight, 0)) < 1, 900);
    }

    [Fact]
    public void AnEncounterThatWaits_IsPlacedByAScript_AndAgainForAnotherWave()
    {
        AddSquad("left", [new Vector3(0, 0, 0)]);
        AddSquad("right", [new Vector3(6, 0, 0)]);
        _level.SetEncounter("yard", "flags", EncounterFlags.NotInitiallyCreated);
        World world = Start();
        Assert.Equal(0, Ask(world, "(ai_living_count yard)"));
        Assert.Equal(0, AskReal(world, "(ai_living_fraction yard)"));
        Assert.Equal(0, Ask(world, "(ai_status yard)"));

        Tell(world, "(ai_place yard)");
        Assert.Equal(2, Ask(world, "(ai_living_count yard)"));
        Tell(world, "(ai_place yard/left)");
        Assert.Equal((3, 2), (Ask(world, "(ai_living_count yard)"), Ask(world, "(ai_living_count yard/left)")));
        Assert.Equal(1, AskReal(world, "(ai_living_fraction yard)"));
        Assert.Equal(1, Ask(world, "(ai_status yard)"));

        // The fraction is of everyone placed so far, so it remembers the dead.
        Tell(world, "(ai_kill yard/left)");
        Assert.Equal((1, 0), (Ask(world, "(ai_living_count yard)"), Ask(world, "(ai_living_count yard/left)")));
        Assert.Equal(1f / 3, AskReal(world, "(ai_living_fraction yard)"), 0.001f);
        Assert.Equal((0, 1), (AskReal(world, "(ai_living_fraction yard/left)"), AskReal(world, "(ai_living_fraction yard/right)")));
        Tell(world, "(ai_erase yard)");
        Assert.Equal(0, Ask(world, "(ai_living_count yard)"));
        Assert.Empty(FindActors(world));

        // Starting again forgets all of it.
        world.Reset(0);
        Assert.Equal(0, AskReal(world, "(ai_living_fraction yard)"));
    }

    [Fact]
    public void EraseAll_RemovesEveryActor_ButNobodyElse()
    {
        AddSquad("gate", [Vector3.Zero]);
        _level.AddSquad("far", "hill", "guard.actor_variant", [(new Vector3(20, HalfHeight, 0), 0)]);
        World world = Start();
        Tell(world, "(ai_erase_all)");
        Assert.Equal((0, 0), (Ask(world, "(ai_living_count yard)"), Ask(world, "(ai_living_count far)")));
        Assert.True(world.Objects.Exists(world.Player.Biped));
    }

    [Fact]
    public void AnEncountersTeam_ReplacesTheBipedsOwn()
    {
        AddSquad("gate", [Vector3.Zero]);
        _level.AddSquad("friends", "", "guard.actor_variant", [(new Vector3(0, HalfHeight, -8), 180)]);
        _level.SetEncounter("friends", "team_index", Team.Player);
        World world = Start();
        List<(DatumHandle Biped, ActorData Actor)> actors = FindActors(world);
        Assert.Equal([Team.Enemy, Team.Player], actors.Select(actor => world.Bipeds.Get(actor.Biped).Team));

        // Facing each other on different sides, they notice. Without the encounter's say, they would be friends.
        RunUntil(world, () => Ask(world, "(ai_status friends)") >= 5 && Ask(world, "(ai_status yard)") >= 5, 300);
    }

    // ---- Asking how it is going ----

    [Fact]
    public void Strength_IsTheHealthLeft_AndStatusFollowsTheFight()
    {
        AddSquad("gate", [new Vector3(0, 0, 0), new Vector3(4, 0, 0)]);
        World world = Start();
        Assert.Equal((1f, 1), (AskReal(world, "(ai_strength yard)"), Ask(world, "(ai_status yard)")));
        DatumHandle first = FindActors(world)[0].Biped;
        world.Bipeds.Hurt(first, 50, Vector3.Zero, DatumHandle.None);
        Assert.Equal(0.75f, AskReal(world, "(ai_strength yard)"), 0.001f);
        Assert.Equal(2, Ask(world, "(ai_status yard)"));
        Assert.Equal(1, Ask(world, "(ai_living_count yard/gate)") - 1);

        // The dead count as having no health at all.
        world.Bipeds.Hurt(first, 1000, Vector3.Zero, DatumHandle.None);
        Assert.Equal(0.5f, AskReal(world, "(ai_strength yard)"), 0.001f);

        // Told where the player is, it is sure of them without seeing them, and turns that way. Then they come into view.
        Tell(world, "(ai_magically_see_players yard)");
        Assert.Equal(4, Ask(world, "(ai_status yard)"));
        Run(world, 30);
        PutPlayer(world, new Vector3(4, 0, 0) + Vector3.Normalize(new Vector3(36, 0, 45)) * 8);
        RunUntil(world, () => Ask(world, "(ai_status yard)") == 6, 200);
        Tell(world, "(ai_renew yard)");
        Assert.Equal(0.5f, AskReal(world, "(ai_strength yard)"), 0.001f);
    }

    [Fact]
    public void Renew_GivesBackHealth_AndTeleportPutsThemBack()
    {
        AddSquad("gate", [new Vector3(0, 0, 0), new Vector3(4, 0, 0)]);
        World world = Start();
        List<(DatumHandle Biped, ActorData Actor)> actors = FindActors(world);
        world.Bipeds.Hurt(actors[1].Biped, 60, Vector3.Zero, DatumHandle.None);
        Tell(world, "(ai_renew yard/gate)");
        Assert.Equal(100, world.Bipeds.Get(actors[1].Biped).Health);

        world.Objects.SetTransform(actors[0].Biped, new Vector3(20, HalfHeight, 20), Quaternion.Identity);
        world.Objects.SetTransform(actors[1].Biped, new Vector3(-20, HalfHeight, 20), Quaternion.Identity);
        Tell(world, "(ai_teleport_to_starting_location yard)");
        Assert.Equal([new Vector3(0, HalfHeight, 0), new Vector3(4, HalfHeight, 0)], actors.Select(actor => world.Objects.Get(actor.Biped).Position));
    }

    // ---- Senses and thinking, on and off ----

    [Theory]
    [InlineData(EncounterFlags.InitiallyBlind, "(ai_set_blind yard false)", 1)]
    [InlineData(EncounterFlags.InitiallyBraindead, "(ai_braindead yard false)", 0)]
    public void BlindOrBraindead_TheyNoticeNobody_UntilAScriptSaysOtherwise(EncounterFlags flags, string wake, int status)
    {
        AddSquad("gate", [Vector3.Zero]);
        _level.SetEncounter("yard", "flags", flags);
        World world = Start(new Vector3(0, 0, -10));
        Run(world, 200);
        Assert.Equal(status, Ask(world, "(ai_status yard)"));
        Assert.Equal(1, Ask(world, "(ai_living_count yard)"));
        Tell(world, wake);
        RunUntil(world, () => Ask(world, "(ai_status yard)") == 6, 200);

        // And off again.
        Tell(world, wake.Replace("false", "true"));
        Run(world, 30);
        Assert.Equal(0, FindActors(world)[0].Actor.Props[0].IsVisible);
    }

    [Fact]
    public void Deaf_TheyHearNothing_UntilAScriptSaysOtherwise()
    {
        AddSquad("gate", [Vector3.Zero]);
        _level.SetEncounter("yard", "flags", EncounterFlags.InitiallyDeaf);
        World world = Start(new Vector3(0, 0, 20));
        // The player shoots away from it, so that it has only the noise to go by.
        PlayerInput shoot = PlayerInput.From(Vector2.Zero, MathF.PI, 0, PlayerButtons.Fire);
        for (int i = 0; i < 30; i++)
        {
            world.Update(shoot);
        }

        Assert.Equal(Alertness.NonCombat, FindActors(world)[0].Actor.Alertness);
        Tell(world, "(ai_set_deaf yard/gate false)");
        for (int i = 0; i < 30; i++)
        {
            world.Update(shoot);
        }

        Assert.Equal(Alertness.Guard, FindActors(world)[0].Actor.Alertness);
    }

    [Fact]
    public void Braindead_StopsThemWhereTheyAre()
    {
        AddSquad("gate", [Vector3.Zero], ("initial_state", SquadState.MovingLoop));
        _level.AddMovePosition("yard", "gate", new Vector3(0, 0, 20));
        World world = Start();
        DatumHandle guard = FindActors(world)[0].Biped;
        RunUntil(world, () => world.Objects.Get(guard).Position.Z > 5, 400);
        Tell(world, "(ai_braindead yard true)");
        Run(world, 60);
        float stopped = world.Objects.Get(guard).Position.Z;
        Run(world, 120);
        Assert.Equal(stopped, world.Objects.Get(guard).Position.Z, 0.01f);
        Assert.InRange(stopped, 5, 15);

        // Woken, it starts again as its squad first did.
        Tell(world, "(ai_braindead yard false)");
        RunUntil(world, () => world.Objects.Get(guard).Position.Z > 19, 600);
    }

    [Fact]
    public void MagicallySeeEncounter_TellsThemAboutEachOther_IfTheyAreEnemies()
    {
        AddSquad("gate", [Vector3.Zero]);
        _level.AddSquad("far", "", "guard.actor_variant", [(new Vector3(0, HalfHeight, 40), 0)]);
        _level.AddSquad("friends", "", "guard.actor_variant", [(new Vector3(20, HalfHeight, 40), 0)]);
        _level.SetEncounter("far", "team_index", Team.Player);
        World world = Start();
        Tell(world, "(ai_magically_see_encounter yard friends)");
        Assert.Equal(1, Ask(world, "(ai_status yard)"));
        Tell(world, "(ai_magically_see_encounter yard far)");
        Assert.Equal(4, Ask(world, "(ai_status yard)"));
        Prop prop = FindActors(world)[0].Actor.Props[0];
        Assert.Equal((FindActors(world)[1].Biped, 40f), (prop.Unit, world.At(prop.Position).Z));
        Assert.Equal(1, Ask(world, "(ai_status far)"));
    }

    // ---- Nobody to fight ----

    [Theory]
    [InlineData(SquadState.MovingLoop, "1231231")]
    [InlineData(SquadState.MovingLoopBackAndForth, "1232123")]
    public void MovingStates_WalkTheMovePositionsInOrder(SquadState state, string expected)
    {
        Assert.Equal(expected, string.Concat(Patrol(state, expected.Length)));
    }

    [Fact]
    public void MovingAtRandom_GoesEverywhere_AndTheLoopNeverPicksWhereItIs()
    {
        List<int> loop = Patrol(SquadState.MovingLoopRandomly, 14);
        Assert.Equal([1, 2, 3], loop.Distinct().Order());
        Assert.DoesNotContain(Enumerable.Range(1, loop.Count - 1), i => loop[i] == loop[i - 1]);
    }

    [Fact]
    public void MovingAtRandom_FollowsTheWeights()
    {
        // The second position has no weight, so nobody ever goes there.
        List<int> visits = Patrol(SquadState.MovingRandomly, 12, weights: [1, 0, 3]);
        Assert.Equal([1, 3], visits.Distinct().Order());
    }

    [Fact]
    public void RepeatSamePosition_PicksOne_AndGoesBackWheneverItIsMoved()
    {
        AddSquad("gate", [Vector3.Zero], ("initial_state", SquadState.MovingRepeatSamePosition));
        _level.AddMovePosition("yard", "gate", new Vector3(8, 0, 0), facing: 90);
        World world = Start();
        DatumHandle guard = FindActors(world)[0].Biped;
        RunUntil(world, () => Vector3.Distance(world.Objects.Get(guard).Position, new Vector3(8, HalfHeight, 0)) < 1, 600);
        Run(world, 120);
        Assert.Equal(90 * (MathF.PI / 180), world.Bipeds.Get(guard).Yaw, 0.05f);
        world.Objects.SetTransform(guard, new Vector3(-6, HalfHeight, 6), Quaternion.Identity);
        Run(world, 5);
        RunUntil(world, () => Vector3.Distance(world.Objects.Get(guard).Position, new Vector3(8, HalfHeight, 0)) < 1, 900);
    }

    /// <summary>Runs a squad of one around three move positions. Returns the ones it set off for, numbered from 1.</summary>
    private List<int> Patrol(SquadState state, int count, float[]? weights = null)
    {
        AddSquad("gate", [new Vector3(0, 0, 1)], ("initial_state", state));
        Vector3[] places = [new(0, 0, 0), new(6, 0, 0), new(6, 0, 6)];
        for (int i = 0; i < places.Length; i++)
        {
            _level.AddMovePosition("yard", "gate", places[i], seconds: 0.25f);
        }

        if (weights is not null)
        {
            TagField encounters = _level.Field("encounters");
            TagField squads = encounters.Element!.Fields.First(field => field.Name == "squads");
            TagField moves = squads.Element!.Fields.First(field => field.Name == "move_positions");
            var block = (ITagBlock)moves.Get(((ScenarioTag)_level.Document.Slot.Tag).Encounters[0].Squads[0]);
            for (int i = 0; i < weights.Length; i++)
            {
                block = TagEdits.Replace(block, i, TagEdits.Set(moves.Element!, block[i], "weight", weights[i]));
            }

            _level.SetSquad("yard", "gate", "move_positions", block);
        }

        World world = Start();
        var visits = new List<int>();
        for (int tick = 0; tick < 9000 && visits.Count < count; tick++)
        {
            world.Update();
            int position = FindActors(world)[0].Actor.MovePosition;
            if (position != 0 && position != visits.LastOrDefault())
            {
                visits.Add(position);
            }
        }

        Assert.Equal(count, visits.Count);
        return visits;
    }

    [Fact]
    public void AfterAFight_TheyDoWhatTheirReturnStateSays()
    {
        _level.Place("scenery", "screen.scenery", new Vector3(0, 2, -15));
        AddSquad("stays", [Vector3.Zero]);
        AddSquad("walks", [new Vector3(3, 0, 0)], ("return_state", SquadState.MovingLoop));
        _level.AddMovePosition("yard", "walks", new Vector3(12, 0, 12));
        World world = Start(new Vector3(1.5f, 0, -10));
        List<(DatumHandle Biped, ActorData Actor)> actors = FindActors(world);
        RunUntil(world, () => FindActors(world).All(actor => actor.Actor.Action == ActorAction.Fight), 200);
        Assert.Equal(SquadState.None, FindActors(world)[1].Actor.State);

        // The player vanishes. Both look, give up, and settle.
        PutPlayer(world, new Vector3(40, 0, 45));
        RunUntil(world, () => FindActors(world).All(actor => actor.Actor.Props[0].Unit.IsNone), 1500);
        Run(world, 2);
        Assert.Equal(SquadState.MovingLoop, FindActors(world)[1].Actor.State);
        Vector3 ended = world.Objects.Get(actors[0].Biped).Position;
        Assert.True(Vector3.Distance(ended, new Vector3(0, HalfHeight, 0)) > 3, "It went looking.");
        RunUntil(world, () => Vector3.Distance(world.Objects.Get(actors[1].Biped).Position, new Vector3(12, HalfHeight, 12)) < 1, 1200);

        // With no state to send it anywhere, the first stays where its search ended.
        Assert.True(Vector3.Distance(world.Objects.Get(actors[0].Biped).Position, ended) < 0.5f);
        Assert.Equal(ActorAction.Wait, FindActors(world)[0].Actor.Action);
    }

    [Theory]
    [InlineData(false, SearchBehavior.Normal, true, 8)]
    [InlineData(false, SearchBehavior.Tenacious, true, 24)]
    [InlineData(false, SearchBehavior.Never, false, 0)]
    [InlineData(true, SearchBehavior.Tenacious, false, 0)]
    public void Searching_IsUpToTheSquadAndTheEncounter(bool neverSearch, SearchBehavior behavior, bool searches, float seconds)
    {
        _level.Place("scenery", "screen.scenery", new Vector3(0, 2, -15));
        AddSquad("gate", [Vector3.Zero], ("flags", neverSearch ? SquadFlags.NeverSearch : SquadFlags.None));
        _level.SetEncounter("yard", "search_behavior", behavior);
        World world = Start(new Vector3(0, 0, -10));
        RunUntil(world, () => Ask(world, "(ai_status yard)") == 6, 200);
        PutPlayer(world, new Vector3(40, 0, 45));
        RunUntil(world, () => FindActors(world)[0].Actor.Action is ActorAction.Search or ActorAction.Wait, 200);
        ActorData actor = FindActors(world)[0].Actor;
        Assert.Equal(searches ? ActorAction.Search : ActorAction.Wait, actor.Action);
        if (searches)
        {
            Assert.Equal(seconds * 60, (float)(actor.SearchEnd - world.Tick), 2f);
        }
        else
        {
            // It watched for a while, then let it go without moving.
            Assert.True(actor.Props[0].Unit.IsNone);
            Assert.True(Vector3.Distance(world.Objects.Get(FindActors(world)[0].Biped).Position, new Vector3(0, HalfHeight, 0)) < 0.5f);
        }
    }

    [Fact]
    public void AlertSquads_AreOnGuardFromTheStart()
    {
        AddSquad("gate", [Vector3.Zero], ("initial_state", SquadState.Alert));
        AddSquad("idle", [new Vector3(5, 0, 0)]);
        World world = Start();
        Assert.Equal([Alertness.Guard, Alertness.NonCombat], FindActors(world).Select(actor => actor.Actor.Alertness));
        Assert.Equal((2, 1), (Ask(world, "(ai_status yard/gate)"), Ask(world, "(ai_status yard/idle)")));
    }

    // ---- Moving between squads ----

    [Fact]
    public void Migrate_MovesThemToAnotherSquad_WhichTheyThenBelongTo()
    {
        AddSquad("gate", [new Vector3(0, 0, 0), new Vector3(3, 0, 0)]);
        _level.AddSquad("yard", "tower", "guard.actor_variant", [(new Vector3(15, HalfHeight, 15), 90)], ("count", 0));
        _level.AddSquad("far", "hill", "guard.actor_variant", [(new Vector3(-15, HalfHeight, 15), 0)], ("count", 0));
        _level.SetEncounter("far", "team_index", Team.Player);
        World world = Start();
        List<(DatumHandle Biped, ActorData Actor)> actors = FindActors(world);
        Tell(world, "(ai_migrate yard/gate yard/tower)");
        Assert.Equal((0, 2, 2), (Ask(world, "(ai_living_count yard/gate)"), Ask(world, "(ai_living_count yard/tower)"), Ask(world, "(ai_living_count yard)")));
        Assert.Equal((0f, 1f), (AskReal(world, "(ai_living_fraction yard/gate)"), AskReal(world, "(ai_living_fraction yard/tower)")));

        // They walk to the new squad's starting location, and face the way it says.
        RunUntil(world, () => Vector3.Distance(world.Objects.Get(actors[0].Biped).Position, new Vector3(15, HalfHeight, 15)) < 1.5f, 900);
        Run(world, 200);
        Assert.Equal(90 * (MathF.PI / 180), world.Bipeds.Get(actors[0].Biped).Yaw, 0.05f);

        // Given a whole encounter, they join its first squad, and take its side.
        Tell(world, "(ai_migrate yard far)");
        Assert.Equal((0, 2), (Ask(world, "(ai_living_count yard)"), Ask(world, "(ai_living_count far/hill)")));
        Assert.Equal(Team.Player, world.Bipeds.Get(actors[1].Biped).Team);
        Tell(world, "(ai_kill far)");
        Assert.Equal(0, AskReal(world, "(ai_living_fraction far)"));
    }

    // ---- Scripts and files ----

    [Fact]
    public void Scripts_NameEncountersAndSquads_AndAreToldWhenThereIsNoSuchThing()
    {
        AddSquad("gate", [Vector3.Zero]);
        AddSquad("", [new Vector3(5, 0, 0)]);
        World world = Start();
        Assert.Contains("no encounter or squad called 'nobody'", world.Evaluate("(ai_place nobody)").Error);
        Assert.Contains("no encounter or squad called 'yard/nobody'", world.Evaluate("(ai_kill yard/nobody)").Error);
        Assert.Contains("without quotes", world.Evaluate("(ai_kill \"yard\")").Error);
        Assert.Contains("<encounter or squad>", world.Level.Program.Verbs.All.First(verb => verb.Name == "ai_place").Usage);

        // A level script can use them too, and the level then depends on the names staying.
        _level.Set("script", "(script startup main (sleep 10) (ai_kill yard/gate))");
        World scripted = _level.Start();
        Run(scripted, 20);
        Assert.Equal(1, Ask(scripted, "(ai_living_count yard)"));
        _level.SetSquad("yard", "gate", "name", "door");
        Assert.Contains(TagValidator.Validate(_level.Document.Slot), issue => issue.IsError && issue.Field == "script");
    }

    [Theory]
    [InlineData("Yard", "gate", "encounters[0].name")]
    [InlineData("", "gate", "encounters[0].name")]
    [InlineData("sleep", "gate", "encounters[0].name")]
    [InlineData("yard", "the gate", "encounters[0].squads[0].name")]
    public void BadNames_AreProblems(string encounter, string squad, string field)
    {
        _level.AddSquad(encounter, squad, "guard.actor_variant", [(Vector3.Zero, 0)]);
        Assert.Contains(TagValidator.Validate(_level.Document.Slot), issue => issue.IsError && issue.Field == field);
    }

    [Fact]
    public void TwoWithTheSameName_AreAProblem()
    {
        AddSquad("gate", [Vector3.Zero]);
        AddSquad("gate", [new Vector3(5, 0, 0)]);
        Assert.Contains(TagValidator.Validate(_level.Document.Slot), issue => issue.IsError && issue.Field == "encounters[0].squads[1].name");
    }

    [Fact]
    public void LevelsFromBeforeEncounters_BecomeOneSquadForEachActor()
    {
        _level.Write("old.scenario", """
            {
              "tag": "scenario", "version": 1,
              "actor_palette": [{ "actor": "guard.actor_variant" }],
              "actors": [
                { "name": "left", "palette": 0, "position": [1, 0.97, 2], "rotation": [90, 0, 0] },
                { "name": "", "palette": 0, "position": [5, 0.97, 2], "rotation": [0, 0, 0] }
              ]
            }
            """);
        TagSlot slot = _level.FindTag("old.scenario");
        Assert.Equal(TagState.Loaded, slot.State);
        Encounter encounter = Assert.Single(((ScenarioTag)slot.Tag).Encounters);
        Assert.Equal(("actors", 2), (encounter.Name, encounter.Squads.Count));
        Squad left = encounter.Squads[0];
        Assert.Equal(("left", 0, 1), (left.Name, left.ActorType, left.Count));
        Assert.Equal((new Vector3(1, 0.97f, 2), 90f), (left.StartingLocations[0].Position, left.StartingLocations[0].Facing));
        Assert.DoesNotContain(TagValidator.Validate(slot), issue => issue.IsError);
        Assert.Equal(2, Level.Load(slot).Placements.Length);
    }

    // ---- Overlays ----

    [Fact]
    public void OverlayFunctions_TellTheFrontEnd_AndChangeNothingInTheLevel()
    {
        AddSquad("gate", [Vector3.Zero]);
        _level.Set("script", "(script startup show (sleep 5) (ai_render_states true))");
        _level.SetPlayer("player.biped", new Vector3(40, 0, 45));
        var log = new ScriptLog();
        using var world = new World(_level.Load(), log);
        using var plain = new World(world.Level, new ScriptLog());
        log.System = world;
        string[] functions =
        [
            "ai_render", "ai_render_paths", "ai_render_vision_cones", "ai_render_props", "ai_render_states",
            "ai_render_firing_positions", "ai_render_evaluations",
        ];
        foreach (string function in functions)
        {
            Assert.Null(world.Evaluate($"({function} false)").Error);
        }

        Assert.Equal(
            [
                "0: SHOW Everything False", "0: SHOW Paths False", "0: SHOW VisionCones False", "0: SHOW Props False", "0: SHOW States False",
                "0: SHOW FiringPositions False", "0: SHOW Evaluations False",
            ],
            log.Lines);

        // A level's own script can ask too. Either way, the level plays out exactly as it would have.
        for (int i = 0; i < 30; i++)
        {
            world.Update();
            plain.Update();
        }

        Assert.Equal("5: SHOW States True", log.Lines[^1]);
        Assert.Equal(plain.Checksum(), world.Checksum());
    }

    // ---- Keeping it repeatable (Laws 2 and 3) ----

    [Fact]
    public void Squads_RestoreExactly_FromAnyMoment()
    {
        const int Ticks = 1200;
        AddSquad("walkers", [new Vector3(0, 0, 0), new Vector3(2, 0, 0), new Vector3(4, 0, 0)], ("initial_state", SquadState.MovingLoopRandomly));
        AddSquad("waves", [new Vector3(-8, 0, 0), new Vector3(-8, 0, 3)], ("initial_state", SquadState.MovingLoopBackAndForth));
        foreach (string squad in (ReadOnlySpan<string>)["walkers", "waves"])
        {
            _level.AddMovePosition("yard", squad, new Vector3(10, 0, 10), seconds: 0.5f);
            _level.AddMovePosition("yard", squad, new Vector3(-10, 0, 10), seconds: 1);
            _level.AddMovePosition("yard", squad, new Vector3(0, 0, -10), seconds: 0.2f);
        }

        _level.Set("script", """
            (script continuous waves
              (sleep 200)
              (ai_kill yard/waves)
              (sleep 30)
              (ai_place yard/waves)
              (ai_migrate yard/walkers yard/waves))
            (script startup quiet (sleep 500) (ai_grenades false) (ai_set_deaf yard true))
            """);
        World whole = Start(new Vector3(0, 0, 30));
        World other = _level.Start(whole.Level, 9);
        var checksums = new ulong[Ticks + 1];
        var saves = new List<(int Tick, byte[] Data)>();
        for (int tick = 0; tick < Ticks; tick++)
        {
            checksums[tick] = whole.Checksum();
            if (tick % 97 == 0)
            {
                saves.Add((tick, new byte[whole.SnapshotSize]));
                whole.Save(saves[^1].Data);
            }

            whole.Update();
        }

        // The walkers joined the waves early on, and were killed along with them.
        Assert.Equal((0, 2), (Ask(whole, "(ai_living_count yard/walkers)"), Ask(whole, "(ai_living_count yard/waves)")));
        Assert.Equal(1, whole.State.AreGrenadesOff);
        foreach ((int start, byte[] save) in saves)
        {
            Assert.True(other.TryRestore(save));
            for (int tick = start; tick < Math.Min(start + 150, Ticks); tick++)
            {
                Assert.Equal(checksums[tick], other.Checksum());
                other.Update();
            }
        }
    }

    [Fact]
    public void PatrollingSquads_DoNotAllocate()
    {
        AddSquad("walkers", Enumerable.Range(0, 12).Select(i => new Vector3(i * 2 - 12, 0, 0)), ("initial_state", SquadState.MovingRandomly));
        for (int i = 0; i < 6; i++)
        {
            _level.AddMovePosition("yard", "walkers", new Vector3(i * 5 - 12, 0, i % 2 * 16 - 8), seconds: 0.3f);
        }

        _level.Set("script", "(script continuous count (sleep 5) (ai_living_count yard) (ai_status yard) (ai_strength yard))");
        World world = Start();
        Run(world, 300);
        // Measured a second at a time, thirteen times over, which allows for the one charge .NET makes on a thread now and then.
        SteadyState.AssertNoAllocation(() => Run(world, 60));
    }
}

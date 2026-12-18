using System.Numerics;
using Engine.Core.Actors;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Tests;

/// <summary>Platoons, which change what their squads do as a fight goes, and squads that are topped up.</summary>
public sealed class PlatoonTests : IDisposable
{
    private const float HalfHeight = 0.97f;

    private readonly TestLevel _level = new();

    public PlatoonTests()
    {
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "health": 100000 }""");
        _level.Write("guard.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "health": 100, "shield": 0 }""");
        _level.Write("guard.actor", """{ "tag": "actor", "version": 1, "idle_facing_range": 0 }""");
        _level.Write("guard.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "guard.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    /// <summary>Adds a squad to the encounter "yard", with a guard at each place.</summary>
    private void AddSquad(string name, IEnumerable<Vector3> feet, params (string Field, object Value)[] settings) =>
        _level.AddSquad("yard", name, "guard.actor_variant", feet.Select(place => (place + new Vector3(0, HalfHeight, 0), 0f)), settings);

    /// <summary>Adds a platoon to the encounter "yard". Do this after adding its squads.</summary>
    private void AddPlatoon(string name, params (string Field, object Value)[] settings)
    {
        TagField encounters = _level.Field("encounters");
        TagField platoons = encounters.Element!.Fields.First(field => field.Name == "platoons");
        TagStruct platoon = TagEdits.Set(platoons.Element!, platoons.Element!.Create(), "name", name);
        foreach ((string field, object value) in settings)
        {
            platoon = TagEdits.Set(platoons.Element, platoon, field, value);
        }

        var block = (ITagBlock)platoons.Get(((ScenarioTag)_level.Document.Slot.Tag).Encounters[0]);
        _level.SetEncounter("yard", "platoons", TagEdits.Insert(platoons, block, block.Count, platoon));
    }

    private World Start()
    {
        _level.SetPlayer("player.biped", new Vector3(40, 0, 45));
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

    private static int Ask(World world, string script)
    {
        ScriptEvaluation result = world.Evaluate(script);
        Assert.Null(result.Error);
        return result.Value.AsInteger;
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

    /// <summary>Kills actors, starting with the first that was placed.</summary>
    private static void Kill(World world, int count)
    {
        foreach ((DatumHandle biped, _) in FindActors(world).Take(count))
        {
            world.Bipeds.Hurt(biped, 100000, Vector3.Zero, DatumHandle.None);
        }
    }

    private static bool IsDefending(World world, int squad) => world.State.Squads.Items[squad].IsDefending != 0;

    // ---- Attacking and defending ----

    [Theory]
    [InlineData(PlatoonCondition.Never, 4, 99)]
    [InlineData(PlatoonCondition.AnybodyDead, 4, 1)]
    [InlineData(PlatoonCondition.Dead25, 4, 1)]
    [InlineData(PlatoonCondition.Dead50, 4, 2)]
    [InlineData(PlatoonCondition.Dead75, 4, 3)]
    [InlineData(PlatoonCondition.AllButOneDead, 4, 3)]
    [InlineData(PlatoonCondition.AllDead, 4, 4)]
    [InlineData(PlatoonCondition.Strength75, 4, 1)]
    [InlineData(PlatoonCondition.Strength50, 4, 2)]
    [InlineData(PlatoonCondition.Strength25, 4, 3)]
    public void APlatoonSwitchesToDefending_OnceEnoughOfItIsDead(PlatoonCondition condition, int actors, int deaths)
    {
        AddSquad("left", Enumerable.Range(0, actors / 2).Select(i => new Vector3(i * 3, 0, 0)), ("platoon", 0));
        AddSquad("right", Enumerable.Range(0, actors / 2).Select(i => new Vector3(i * 3, 0, 6)), ("platoon", 0));
        AddSquad("others", [new Vector3(0, 0, 12)]);
        AddPlatoon("front", ("change_attacking_defending_state_when", condition));
        World world = Start();
        for (int dead = 0; dead <= actors; dead++)
        {
            Run(world, 12);
            Assert.Equal((dead >= deaths, dead >= deaths, false), (IsDefending(world, 0), IsDefending(world, 1), IsDefending(world, 2)));
            if (dead < actors)
            {
                Kill(world, 1);
            }
        }
    }

    [Fact]
    public void Strength_CountsTheHealthThatIsLeft_NotOnlyTheDead()
    {
        AddSquad("left", [Vector3.Zero, new Vector3(3, 0, 0)], ("platoon", 0));
        AddPlatoon("front", ("change_attacking_defending_state_when", PlatoonCondition.Strength50));
        World world = Start();
        foreach ((DatumHandle biped, _) in FindActors(world))
        {
            world.Bipeds.Hurt(biped, 45, Vector3.Zero, DatumHandle.None);
        }

        Run(world, 12);
        Assert.False(IsDefending(world, 0));
        world.Bipeds.Hurt(FindActors(world)[0].Biped, 15, Vector3.Zero, DatumHandle.None);
        Run(world, 12);
        Assert.True(IsDefending(world, 0));
    }

    [Fact]
    public void ACondition_OnlyComesTrueOnce_AndCanChangeAnotherPlatoon()
    {
        AddSquad("left", [Vector3.Zero, new Vector3(3, 0, 0)], ("platoon", 0));
        AddSquad("back", [new Vector3(0, 0, 9)], ("platoon", 1));
        AddPlatoon("front", ("change_attacking_defending_state_when", PlatoonCondition.AnybodyDead), ("happens_to", 1));
        AddPlatoon("rear", ("flags", PlatoonFlags.StartInDefendingState));
        World world = Start();

        // The rear starts out defending. When the front loses someone, it is the rear that changes, and so attacks.
        Assert.Equal((false, true), (IsDefending(world, 0), IsDefending(world, 1)));
        Kill(world, 1);
        Run(world, 12);
        Assert.Equal((false, false), (IsDefending(world, 0), IsDefending(world, 1)));

        // A script puts it back, and the platoon does not change it a second time.
        Assert.Null(world.Evaluate("(ai_defend yard/rear)").Error);
        Run(world, 30);
        Assert.True(IsDefending(world, 1));
    }

    // ---- Maneuvering ----

    [Theory]
    [InlineData(PlatoonFlags.None)]
    [InlineData(PlatoonFlags.FleeWhenManeuvering)]
    public void WhenAPlatoonManeuvers_ItsActorsJoinTheSquadsTheirsName(PlatoonFlags flags)
    {
        AddSquad("left", [Vector3.Zero, new Vector3(3, 0, 0)], ("platoon", 0), ("maneuver_to_squad", 2));
        AddSquad("stays", [new Vector3(0, 0, 6)], ("platoon", 0));
        _level.AddSquad("yard", "back", "guard.actor_variant", [(new Vector3(0, HalfHeight, 25), 90)], ("count", 0));
        AddPlatoon("front", ("flags", flags), ("maneuver_when", PlatoonCondition.AnybodyDead));
        World world = Start();
        Kill(world, 1);
        Run(world, 12);
        Assert.Equal((0, 1, 1), (Ask(world, "(ai_living_count yard/left)"), Ask(world, "(ai_living_count yard/stays)"), Ask(world, "(ai_living_count yard/back)")));

        // Told to flee, it runs there. Either way it ends up where its new squad starts.
        (DatumHandle biped, ActorData actor) = FindActors(world).Single(found => found.Actor.Squad == 2);
        Assert.Equal(flags == PlatoonFlags.None ? ActorAction.Return : ActorAction.Flee, actor.Action);
        for (int i = 0; i < 900 && Vector3.Distance(world.Objects.Get(biped).Position, new Vector3(0, HalfHeight, 25)) > 1.6f; i++)
        {
            world.Update();
        }

        Run(world, 60);
        Assert.True(Vector3.Distance(world.Objects.Get(biped).Position, new Vector3(0, HalfHeight, 25)) < 1.7f);
        Assert.Equal(ActorAction.Wait, world.Actors.Get(biped).Action);
    }

    [Fact]
    public void Scripts_CanStopAPlatoonManeuvering_OrMakeItDoSo()
    {
        AddSquad("left", [Vector3.Zero, new Vector3(3, 0, 0)], ("platoon", 0), ("maneuver_to_squad", 1));
        _level.AddSquad("yard", "back", "guard.actor_variant", [(new Vector3(0, HalfHeight, 25), 0)], ("count", 0));
        AddPlatoon("front", ("maneuver_when", PlatoonCondition.AnybodyDead));
        World world = Start();
        Assert.Null(world.Evaluate("(ai_maneuver_enable yard/front false)").Error);
        Kill(world, 1);
        Run(world, 30);
        Assert.Equal(1, Ask(world, "(ai_living_count yard/left)"));

        // Its condition has come true and gone, so turning it back on changes nothing. A script can still say so.
        Assert.Null(world.Evaluate("(ai_maneuver_enable yard false)").Error);
        Assert.Null(world.Evaluate("(ai_maneuver_enable yard/left true)").Error);
        Run(world, 30);
        Assert.Equal(1, Ask(world, "(ai_living_count yard/left)"));
        Assert.Null(world.Evaluate("(ai_retreat yard/front)").Error);
        Assert.Equal((0, 1), (Ask(world, "(ai_living_count yard/left)"), Ask(world, "(ai_living_count yard/back)")));
        Assert.Equal(ActorAction.Wait, FindActors(world)[0].Actor.Action);
        world.Update();
        Assert.Equal(ActorAction.Flee, FindActors(world)[0].Actor.Action);
    }

    // ---- Names ----

    [Fact]
    public void Scripts_NamePlatoonsLikeSquads()
    {
        AddSquad("left", [Vector3.Zero, new Vector3(3, 0, 0)], ("platoon", 0));
        AddSquad("right", [new Vector3(0, 0, 6)], ("platoon", 0));
        AddSquad("others", [new Vector3(0, 0, 12)]);
        AddPlatoon("front");
        World world = Start();
        Assert.Equal((3, 4), (Ask(world, "(ai_living_count yard/front)"), Ask(world, "(ai_living_count yard)")));
        Assert.Null(world.Evaluate("(ai_defend yard/front)").Error);
        Assert.Equal((true, true, false), (IsDefending(world, 0), IsDefending(world, 1), IsDefending(world, 2)));
        Assert.Null(world.Evaluate("(ai_kill yard/front)").Error);
        Assert.Equal(1, Ask(world, "(ai_living_count yard)"));
        Assert.Null(world.Evaluate("(ai_place yard/front)").Error);
        Assert.Equal(4, Ask(world, "(ai_living_count yard)"));
    }

    [Fact]
    public void PlatoonsAndSquads_ThatDoNotFit_AreProblems()
    {
        AddSquad("left", [Vector3.Zero], ("platoon", 3), ("maneuver_to_squad", 0));
        AddPlatoon("left", ("happens_to", 5), ("maneuver_happens_to", 2));
        string[] fields = [.. TagValidator.Validate(_level.Document.Slot).Where(issue => issue.IsError).Select(issue => issue.Field).Order()];
        Assert.Equal(
            [
                "encounters[0].platoons[0].happens_to", "encounters[0].platoons[0].maneuver_happens_to", "encounters[0].platoons[0].name",
                "encounters[0].squads[0].maneuver_to_squad", "encounters[0].squads[0].platoon",
            ],
            fields);
    }

    // ---- Topping up ----

    [Fact]
    public void WithRespawningOn_ASquadIsToppedUp_UntilItsTotalRunsOut()
    {
        AddSquad("gate", [Vector3.Zero, new Vector3(3, 0, 0), new Vector3(6, 0, 0)],
            ("respawn_min_actors", 2), ("respawn_max_actors", 3), ("respawn_total", 3), ("respawn_delay", new TagBounds(1, 1)));
        AddSquad("plain", [new Vector3(0, 0, 9)]);
        _level.SetEncounter("yard", "flags", EncounterFlags.RespawnEnabled);
        World world = Start();

        // Losing one leaves two, which is enough. Losing another is not.
        Kill(world, 1);
        Run(world, 120);
        Assert.Equal(2, Ask(world, "(ai_living_count yard/gate)"));
        Kill(world, 1);
        Run(world, 40);
        Assert.Equal(1, Ask(world, "(ai_living_count yard/gate)"));
        Run(world, 60);
        Assert.Equal(3, Ask(world, "(ai_living_count yard/gate)"));

        // It only has one more to give, and a squad that asks for nothing gets nothing.
        Assert.Null(world.Evaluate("(ai_kill yard)").Error);
        Run(world, 120);
        Assert.Equal((1, 0), (Ask(world, "(ai_living_count yard/gate)"), Ask(world, "(ai_living_count yard/plain)")));
        Assert.Null(world.Evaluate("(ai_kill yard)").Error);
        Run(world, 200);
        Assert.Equal(0, Ask(world, "(ai_living_count yard)"));
    }

    [Fact]
    public void Respawning_IsOffUnlessTheEncounterOrAScriptSaysSo()
    {
        AddSquad("gate", [Vector3.Zero], ("respawn_min_actors", 1), ("respawn_max_actors", 1), ("respawn_delay", new TagBounds(0.5f, 0.5f)));
        World world = Start();
        Kill(world, 1);
        Run(world, 120);
        Assert.Equal(0, Ask(world, "(ai_living_count yard)"));
        Assert.Null(world.Evaluate("(ai_set_respawn yard true)").Error);
        Run(world, 60);
        Assert.Equal(1, Ask(world, "(ai_living_count yard)"));
        Assert.Null(world.Evaluate("(ai_set_respawn yard false)").Error);
        Kill(world, 1);
        Run(world, 120);
        Assert.Equal(0, Ask(world, "(ai_living_count yard)"));
    }
}

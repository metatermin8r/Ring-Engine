using System.Numerics;
using Engine.Core.Actors;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// Dying: which clip a biped dies with, the body it leaves, what the rest of the
/// level makes of a body, and how bodies are cleared away. The level is a floor
/// and soldiers whose character has a few clips for dying.
/// </summary>
public sealed class BodyTests : IDisposable
{
    private const float HalfHeight = 0.95f;

    // The clips, by their numbers: 0 idle, 1 soft front gut, 2 soft back gut, 3 hard front gut, 4 soft front head, 5 soft left leg.
    private const string Falls = """
        {
          "tag": "animation_graph", "version": 1,
          "animations": [{ "name": "idle" }, { "name": "soft front gut" }, { "name": "soft back gut" }, { "name": "hard front gut" },
            { "name": "soft front head" }, { "name": "soft left leg" }, { "name": "in the air" }, { "name": "landed" }],
          "units": [{ "label": "stand",
            "weapons": [{ "label": "unarmed", "animations": [{ "action": "idle", "animation": 0 },
              { "action": "airborne_dead", "animation": 6 }, { "action": "landing_dead", "animation": 7 }] }],
            "damage": [
              { "kind": "soft_kill", "direction": "front", "region": "gut", "animation": 1 },
              { "kind": "soft_kill", "direction": "back", "region": "gut", "animation": 2 },
              { "kind": "hard_kill", "direction": "front", "region": "gut", "animation": 3 },
              { "kind": "soft_kill", "direction": "front", "region": "head", "animation": 4 },
              { "kind": "soft_kill", "direction": "left", "region": "left_leg", "animation": 5 }] }]
        }
        """;

    private readonly TestLevel _level = new();

    public BodyTests()
    {
        _level.Write("falls.animation_graph", Falls);
        _level.Write("one.animation_graph", """
            {
              "tag": "animation_graph", "version": 1, "animations": [{ "name": "idle" }, { "name": "thrown" }],
              "units": [{ "label": "stand", "damage": [{ "kind": "hard_kill", "direction": "right", "region": "right_hand", "animation": 1 }] }]
            }
            """);

        // A head, legs, and a body for the rest. A blow of half its health or more is a hard one.
        _level.Write("soldier.biped", """
            {
              "tag": "biped", "version": 1, "default_team": "enemy", "health": 100, "shield": 0, "animation_graph": "falls.animation_graph",
              "materials": [
                { "name": "head", "heights": [1.55, 10], "damage_part": "head" },
                { "name": "legs", "heights": [0, 0.9], "damage_part": "left_leg" },
                { "name": "body", "heights": [0, 10] }]
            }
            """);
        _level.Write("friend.biped", """
            { "tag": "biped", "version": 1, "default_team": "ally", "health": 100, "shield": 0, "animation_graph": "falls.animation_graph" }
            """);
        _level.Write("capsule.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "health": 100, "shield": 0 }""");
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "health": 100, "shield": 0, "animation_graph": "falls.animation_graph" }""");
        _level.Write("mind.actor", """
            { "tag": "actor", "version": 1, "max_vision_distance": 30, "non_combat_perception_time": 0.2, "surprise_distance": 0, "idle_facing_range": 0 }
            """);
        _level.Write("soldier.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "mind.actor", "unit": "soldier.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.Write("friend.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "mind.actor", "unit": "friend.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.Write("game.globals", """{ "tag": "globals", "version": 1, "body_garbage_time": 2, "body_garbage_distance": 10 }""");
        _level.Set("globals", _level.Field("globals").MakeReference(_level.FindTag("game.globals")));
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    /// <summary>Places a soldier standing on the floor, facing along negative Z.</summary>
    private void PlaceSoldier(string name, Vector3 feet, string kind = "soldier") =>
        _level.Place("bipeds", kind + ".biped", feet + new Vector3(0, HalfHeight + 0.02f, 0), name);

    private static void Run(World world, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update();
        }
    }

    private static void Tell(World world, string script) => Assert.Null(world.Evaluate(script).Error);

    [Fact]
    public void SomeoneKilledInTheAir_FallsLimp_AndLiesDownWhenTheyLand()
    {
        PlaceSoldier("high", new Vector3(0, 9, 0));
        _level.SetPlayer("player.biped", new Vector3(0, 0, 12));
        World world = _level.Start();
        DatumHandle soldier = _level.FindHandle(world, "high");
        Run(world, 10);
        Assert.Equal(0, world.Bipeds.Get(soldier).IsOnGround);
        world.Bipeds.Hurt(soldier, new DamageHit { Amount = 1000 });

        // Clip 6 is the one for a body in the air, whatever the blow was.
        Assert.True(world.Bipeds.Get(soldier).IsDead);
        Assert.Equal(7, world.Bipeds.Get(soldier).Animation);
        for (int i = 0; i < 300 && world.Bipeds.Get(soldier).IsOnGround == 0; i++)
        {
            world.Update();
        }

        // And clip 7 the one for coming down.
        Run(world, 2);
        Assert.Equal(8, world.Bipeds.Get(soldier).Animation);
        Assert.Equal(7, world.Bipeds.Get(soldier).LastAnimation);

        // One killed on the ground still falls by where it was hit.
        PlaceSoldier("low", new Vector3(3, 0, 0));
    }

    private static int Count(World world, string script)
    {
        ScriptEvaluation result = world.Evaluate(script);
        Assert.Null(result.Error);
        return result.Value.AsInteger;
    }

    /// <summary>Hurts a soldier with a blow that pushes it one way, and lands at a height above its feet.</summary>
    private static void Hit(World world, DatumHandle victim, float amount, Vector3 push, float height = 1.2f)
    {
        Vector3 place = world.Objects.Get(victim).Position;
        world.Bipeds.Hurt(victim, new DamageHit
        {
            Amount = amount,
            Push = push,
            IsDirect = true,
            Point = place + new Vector3(0, height - HalfHeight, 0),
        });
    }

    /// <summary>The clip a soldier dies with when one blow from a side, at a height, kills it.</summary>
    private int FindClip(Vector3 push, float height = 1.2f, float amount = 40)
    {
        PlaceSoldier("target", Vector3.Zero);
        World world = _level.Start();
        Run(world, 10);
        DatumHandle soldier = _level.FindHandle(world, "target");
        world.Bipeds.Hurt(soldier, 100 - amount, Vector3.Zero, DatumHandle.None);
        Hit(world, soldier, amount, push, height);
        Assert.True(world.Bipeds.Get(soldier).IsDead);
        return world.Bipeds.Get(soldier).Animation - 1;
    }

    // ---- Which clip ----

    [Fact]
    public void AHitFromInFront_HasAClipOfItsOwn()
    {
        // A push towards its back came from in front, and so on. It faces along negative Z.
        Assert.Equal(1, FindClip(new Vector3(0, 0, 1)));
    }

    [Fact]
    public void AHitFromBehind_HasAClipOfItsOwn()
    {
        Assert.Equal(2, FindClip(new Vector3(0, 0, -1)));
    }

    [Fact]
    public void AHardBlow_ThrowsIt()
    {
        Assert.Equal(3, FindClip(new Vector3(0, 0, 1), amount: 60));
    }

    [Fact]
    public void AHitOnTheHead_HasAClipOfItsOwn()
    {
        Assert.Equal(4, FindClip(new Vector3(0, 0, 1), height: 1.7f));
    }

    [Fact]
    public void AMissingClip_IsFilledInHalosOrder()
    {
        var graph = (AnimationGraphTag)_level.FindTag("falls.animation_graph").Tag;
        int Find(DamageKind kind, DamageDirection direction, DamageRegion region) => graph.FindDamage("stand", kind, direction, region);

        // The exact one.
        Assert.Equal(5, Find(DamageKind.SoftKill, DamageDirection.Left, DamageRegion.LeftLeg));

        // The same part from another side comes before any other part.
        Assert.Equal(5, Find(DamageKind.SoftKill, DamageDirection.Front, DamageRegion.LeftLeg));
        Assert.Equal(4, Find(DamageKind.SoftKill, DamageDirection.Back, DamageRegion.Head));
        Assert.Equal(1, Find(DamageKind.SoftKill, DamageDirection.Left, DamageRegion.Gut));

        // Then parts nearer the middle: a foot gives way to its leg, a hand to its arm and then the chest.
        Assert.Equal(5, Find(DamageKind.SoftKill, DamageDirection.Right, DamageRegion.LeftFoot));
        Assert.Equal(2, Find(DamageKind.SoftKill, DamageDirection.Back, DamageRegion.RightFoot));
        Assert.Equal(1, Find(DamageKind.SoftKill, DamageDirection.Front, DamageRegion.RightHand));
        Assert.Equal(2, Find(DamageKind.SoftKill, DamageDirection.Back, DamageRegion.Chest));

        // The only hard one does for every hard death, and a stance it does not have uses its first.
        Assert.Equal(3, Find(DamageKind.HardKill, DamageDirection.Back, DamageRegion.Head));
        Assert.Equal(3, graph.FindDamage("crouch", DamageKind.HardKill, DamageDirection.Left, DamageRegion.LeftFoot));

        // One clip of any kind is enough for a character to leave a body.
        var one = (AnimationGraphTag)_level.FindTag("one.animation_graph").Tag;
        Assert.Equal(1, one.FindDamage("stand", DamageKind.SoftKill, DamageDirection.Front, DamageRegion.Gut));
        Assert.Equal(-1, new AnimationGraphTag().FindDamage("stand", DamageKind.SoftKill, DamageDirection.Front, DamageRegion.Gut));
    }

    [Fact]
    public void ALegShotFromTheSide_UsesTheLegsClip()
    {
        // The push is to its right, so the blow came from its left.
        Assert.Equal(5, FindClip(new Vector3(1, 0, 0), height: 0.4f));
    }

    // ---- The body ----

    [Fact]
    public void ADeadBiped_StaysAsABody_AndNothingMoreHappensToIt()
    {
        PlaceSoldier("target", Vector3.Zero);
        World world = _level.Start();
        Run(world, 10);
        DatumHandle soldier = _level.FindHandle(world, "target");
        int clipBefore = world.Bipeds.Get(soldier).Animation;
        Assert.True(world.Bipeds.IsAlive(soldier));
        Assert.Equal(soldier, RayCaster.Cast(world, new Vector3(0, 1, -5), Vector3.UnitZ, 20, RayTarget.Solid)?.Handle);

        world.Bipeds.Kill(soldier);
        BipedData body = world.Bipeds.Get(soldier);
        Assert.True(world.Objects.Exists(soldier) && body.IsDead && !world.Bipeds.IsAlive(soldier));
        Assert.Equal((0f, world.Tick + 1, world.Tick, clipBefore), (body.Health, body.Died, body.AnimationStart, body.LastAnimation));
        Assert.Equal(0, Count(world, "(list_count_not_dead target)"));
        Assert.Equal(1, Count(world, "(list_count target)"));

        // It comes to rest, and from then on it is only there to be seen.
        Run(world, 30);
        Assert.Equal(1, world.Bipeds.Get(soldier).IsAtRest);
        Vector3 place = world.Objects.Get(soldier).Position;
        Assert.Null(RayCaster.Cast(world, new Vector3(0, 1, -5), Vector3.UnitZ, 4, RayTarget.Solid));
        world.Bipeds.Hurt(soldier, 500, new Vector3(900, 0, 0), DatumHandle.None);
        world.Bipeds.Kill(soldier);
        Run(world, 20);
        Assert.Equal(place, world.Objects.Get(soldier).Position);
        Assert.Equal(body.Animation, world.Bipeds.Get(soldier).Animation);

        // Scripts cannot walk it anywhere or have it play anything, but they can still remove it.
        Assert.False(world.Navigation.WalkTo(soldier, new Vector3(5, 0, 5)));
        Tell(world, "(object_destroy target)");
        Assert.False(world.Objects.Exists(soldier));
    }

    [Fact]
    public void OneWithNoClipForDying_IsRemovedAtOnce()
    {
        PlaceSoldier("target", Vector3.Zero, "capsule");
        World world = _level.Start();
        Run(world, 10);
        DatumHandle soldier = _level.FindHandle(world, "target");
        world.Bipeds.Kill(soldier);
        Assert.False(world.Objects.Exists(soldier));
    }

    [Fact]
    public void OneThatDiesInTheAir_FallsToTheGround()
    {
        _level.Place("bipeds", "soldier.biped", new Vector3(0, 8, 0), "target");
        World world = _level.Start();
        DatumHandle soldier = _level.FindHandle(world, "target");
        Run(world, 5);
        world.Bipeds.Kill(soldier);
        Assert.Equal(0, world.Bipeds.Get(soldier).IsAtRest);
        Run(world, 105);
        Assert.Equal(1, world.Bipeds.Get(soldier).IsAtRest);
        Assert.InRange(world.Objects.Get(soldier).Position.Y, HalfHeight - 0.05f, HalfHeight + 0.1f);
    }

    [Fact]
    public void ABody_IsNobodysEnemy_AndCountsForNothing()
    {
        _level.AddSquad("foes", "guard", "soldier.actor_variant", [(new Vector3(0, HalfHeight, -6), 180f)]);
        _level.AddSquad("friends", "scout", "friend.actor_variant", [(new Vector3(0, HalfHeight, 6), 0f)]);
        _level.GeneratePathfinding();
        World world = _level.Start();
        DatumHandle guard = _level.FindHandle(world, "guard");
        DatumHandle scout = _level.FindHandle(world, "scout");

        // They face each other across the floor, and each notices the other.
        for (int i = 0; i < 200 && world.Actors.Get(scout).Alertness != Alertness.Combat; i++)
        {
            world.Update();
        }

        Assert.Equal(Alertness.Combat, world.Actors.Get(scout).Alertness);
        world.Bipeds.Kill(guard);
        Assert.False(world.Actors.Get(guard).IsActive);
        Assert.Equal(0, Count(world, "(ai_living_count foes)"));

        // The scout saw it die, and has nobody left to fight. It does not go on attacking the body.
        Run(world, 120);
        ActorData mind = world.Actors.Get(scout);
        for (int i = 0; i < Props.Count; i++)
        {
            Assert.True(mind.Props[i].Unit.IsNone);
        }

        Assert.NotEqual(Alertness.Combat, mind.Alertness);
        Assert.True(world.Objects.Exists(guard));

        // A new guard in the same place is an enemy again.
        Tell(world, "(ai_place foes)");
        for (int i = 0; i < 300 && world.Actors.Get(scout).Alertness != Alertness.Combat; i++)
        {
            world.Update();
        }

        Assert.Equal(Alertness.Combat, world.Actors.Get(scout).Alertness);
    }

    // ---- Clearing away ----

    [Fact]
    public void ABody_IsClearedAway_OnceItHasLainAWhile_WithNoPlayerNear()
    {
        PlaceSoldier("near", new Vector3(0, 0, -4));
        PlaceSoldier("far", new Vector3(0, 0, -30));
        _level.SetPlayer("player.biped", Vector3.Zero);
        World world = _level.Start();
        Run(world, 10);
        DatumHandle near = _level.FindHandle(world, "near");
        DatumHandle far = _level.FindHandle(world, "far");
        world.Bipeds.Kill(near);
        world.Bipeds.Kill(far);

        // Two seconds, by this level's globals. Before that, both lie there.
        Run(world, 100);
        Assert.True(world.Objects.Exists(near) && world.Objects.Exists(far));
        Run(world, 40);
        Assert.True(world.Objects.Exists(near));
        Assert.False(world.Objects.Exists(far));

        // The one beside the player stays for as long as they do.
        Run(world, 600);
        Assert.True(world.Objects.Exists(near));
        world.Objects.SetTransform(world.Player.Biped, new Vector3(0, 0.97f, 40), Quaternion.Identity);
        Run(world, 2);
        Assert.False(world.Objects.Exists(near));
    }

    [Fact]
    public void AScript_CanClearAwayBodiesThatNoPlayerIsNear_AtOnce()
    {
        PlaceSoldier("near", new Vector3(0, 0, -4));
        PlaceSoldier("far", new Vector3(0, 0, -30));
        PlaceSoldier("alive", new Vector3(8, 0, -30));
        _level.SetPlayer("player.biped", Vector3.Zero);
        World world = _level.Start();
        Run(world, 10);
        world.Bipeds.Kill(_level.FindHandle(world, "near"));
        world.Bipeds.Kill(_level.FindHandle(world, "far"));
        Tell(world, "(garbage_collect_now)");
        Assert.Equal((1, 0, 1), (Count(world, "(list_count near)"), Count(world, "(list_count far)"), Count(world, "(list_count_not_dead alive)")));
    }

    [Fact]
    public void WhenThereIsNoRoomForTheLiving_TheOldestBodyGoes()
    {
        PlaceSoldier("first", new Vector3(-10, 0, 0));
        PlaceSoldier("second", new Vector3(10, 0, 0));
        _level.SetPlayer("player.biped", Vector3.Zero);
        World world = _level.Start();
        Run(world, 5);
        DatumHandle first = _level.FindHandle(world, "first");
        DatumHandle second = _level.FindHandle(world, "second");
        int soldier = world.Level.FindDefinition(_level.FindTag("soldier.biped"));
        world.Bipeds.Kill(second);
        Run(world, 3);
        world.Bipeds.Kill(first);

        // Fill every place there is. The two bodies are still among them.
        var made = new List<DatumHandle>();
        for (int i = 0; i < GameState.MaxBipeds - 3; i++)
        {
            made.Add(world.Objects.Create(soldier, new Vector3(-40 + i * 1.3f, HalfHeight + 0.02f, 20), Quaternion.Identity));
        }

        Assert.DoesNotContain(DatumHandle.None, made);
        Assert.True(world.Objects.Exists(first) && world.Objects.Exists(second));

        // One more takes the place of the body that died first, and another the other's. After that there is no room.
        Assert.False(world.Objects.Create(soldier, new Vector3(0, HalfHeight + 0.02f, 30), Quaternion.Identity).IsNone);
        Assert.True(world.Objects.Exists(first) && !world.Objects.Exists(second));
        Assert.False(world.Objects.Create(soldier, new Vector3(2, HalfHeight + 0.02f, 30), Quaternion.Identity).IsNone);
        Assert.False(world.Objects.Exists(first));
        Assert.True(world.Objects.Create(soldier, new Vector3(4, HalfHeight + 0.02f, 30), Quaternion.Identity).IsNone);
    }

    // ---- The player ----

    [Fact]
    public void ADeadPlayer_LeavesABody_AndComesBack()
    {
        _level.SetPlayer("player.biped", Vector3.Zero);
        World world = _level.Start();
        Run(world, 10);
        DatumHandle before = world.Player.Biped;
        world.Bipeds.Kill(before);
        Assert.True(world.Player.Biped.IsNone && world.Objects.Exists(before));
        Assert.Equal(0, Count(world, "(list_count (players))"));

        // Three seconds later there is a new one. The body is still where it fell.
        Run(world, 200);
        Assert.False(world.Player.Biped.IsNone);
        Assert.NotEqual(before, world.Player.Biped);
        Assert.True(world.Objects.Exists(before) && world.Bipeds.Get(before).IsDead);
        Assert.Equal(1, Count(world, "(list_count (players))"));
    }

    // ---- The laws ----

    [Fact]
    public void Bodies_ComeBackWithASnapshot_FallingOrAtRest()
    {
        _level.Place("bipeds", "soldier.biped", new Vector3(0, 6, 0), "faller");
        PlaceSoldier("target", new Vector3(5, 0, 0));
        PlaceSoldier("walker", new Vector3(-5, 0, 5), "friend");
        World world = _level.Start();
        Run(world, 5);
        world.Bipeds.Kill(_level.FindHandle(world, "faller"));
        world.Bipeds.Kill(_level.FindHandle(world, "target"));
        Run(world, 10);

        // One is still in the air here.
        var falling = new byte[world.SnapshotSize];
        world.Save(falling);
        Run(world, 90);
        var resting = new byte[world.SnapshotSize];
        world.Save(resting);

        // By the end both have been cleared away, which is two seconds after dying in this level.
        Run(world, 60);
        ulong after = world.Checksum();
        Assert.Equal(0, Count(world, "(list_count faller)"));

        Assert.True(world.TryRestore(resting));
        Assert.Equal(1, world.Bipeds.Get(_level.FindHandle(world, "faller")).IsAtRest);
        Run(world, 60);
        Assert.Equal(after, world.Checksum());

        Assert.True(world.TryRestore(falling));
        Assert.Equal(0, world.Bipeds.Get(_level.FindHandle(world, "faller")).IsAtRest);
        Run(world, 150);
        Assert.Equal(after, world.Checksum());
    }

    [Fact]
    public void DyingAndLyingThere_DoNotAllocate()
    {
        _level.AddSquad("foes", "guards", "soldier.actor_variant",
            Enumerable.Range(0, 6).Select(i => (new Vector3(-8 + i * 3, HalfHeight, -8), 180f)),
            ("respawn_min_actors", 6), ("respawn_max_actors", 6));
        _level.SetEncounter("foes", "flags", EncounterFlags.RespawnEnabled);
        _level.SetPlayer("player.biped", new Vector3(0, 0, 30));
        _level.GeneratePathfinding();
        World world = _level.Start();
        Run(world, 30);
        SteadyState.AssertNoAllocation(() =>
        {
            // Everyone dies, lies there, is cleared away after two seconds, and is replaced.
            world.Actors.Squads.Kill(0);
            for (int i = 0; i < 200; i++)
            {
                world.Update();
            }
        });
        Assert.Equal(6, Count(world, "(ai_living_count foes)"));
    }

    // ---- What is in the repository ----

    [Fact]
    public void TheTrooper_HasClipsForDying_SoItLeavesABody()
    {
        var library = new TagLibrary(Path.Combine(Repository.Root, "tags"), TagTypes.Engine);
        var graph = (AnimationGraphTag)library.Load("objects/characters/trooper/trooper.animation_graph")!.Tag;
        string Find(DamageKind kind, DamageDirection direction, DamageRegion region) =>
            graph.Animations[graph.FindDamage(AnimationGraphTag.Standing, kind, direction, region)].Name;

        Assert.Equal("stand s-kill front gut", Find(DamageKind.SoftKill, DamageDirection.Front, DamageRegion.Gut));
        Assert.Equal("stand s-kill back gut", Find(DamageKind.SoftKill, DamageDirection.Back, DamageRegion.Chest));
        Assert.Equal("stand s-kill front head", Find(DamageKind.SoftKill, DamageDirection.Left, DamageRegion.Head));
        Assert.Equal("stand h-kill front gut", Find(DamageKind.HardKill, DamageDirection.Back, DamageRegion.RightFoot));
        var biped = (BipedTag)library.Load("objects/characters/trooper/trooper.biped")!.Tag;
        Assert.Equal(DamageRegion.Head, biped.FindMaterial(1.7f)!.DamagePart);
    }
}

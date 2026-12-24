using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// Flinching and staggering: Halo's soft and hard pings. A hit that gets through
/// to a biped's body lays a clip over what it is doing, and a heavy one stops it
/// for a moment. The level is a floor and soldiers whose character has a flinch
/// from in front and from behind, one stagger, and one clip for dying.
/// </summary>
public sealed class FlinchTests : IDisposable
{
    private const float HalfHeight = 0.95f;

    // The clips, by their numbers: 0 idle, 1 flinch front, 2 flinch back, 3 stagger front, 4 dying.
    private const int FlinchFront = 1;
    private const int FlinchBack = 2;
    private const int Stagger = 3;

    private static readonly Vector3 FromInFront = new(0, 0, 1);
    private static readonly Vector3 FromBehind = new(0, 0, -1);

    private readonly TestLevel _level = new();

    public FlinchTests()
    {
        _level.Write("hits.animation_graph", """
            {
              "tag": "animation_graph", "version": 1,
              "animations": [{ "name": "idle" }, { "name": "flinch front" }, { "name": "flinch back" }, { "name": "stagger" }, { "name": "dying" }],
              "units": [{ "label": "stand",
                "weapons": [{ "label": "unarmed", "animations": [{ "action": "idle", "animation": 0 }] }],
                "damage": [
                  { "kind": "soft_ping", "direction": "front", "region": "gut", "animation": 1 },
                  { "kind": "soft_ping", "direction": "back", "region": "gut", "animation": 2 },
                  { "kind": "hard_ping", "direction": "front", "region": "gut", "animation": 3 },
                  { "kind": "soft_kill", "direction": "front", "region": "gut", "animation": 4 }] }]
            }
            """);
        _level.Write("dies.animation_graph", """
            {
              "tag": "animation_graph", "version": 1, "animations": [{ "name": "idle" }, { "name": "dying" }, { "name": "flinch" }],
              "units": [{ "label": "stand", "damage": [
                { "kind": "hard_kill", "direction": "front", "region": "gut", "animation": 1 },
                { "kind": "soft_ping", "direction": "left", "region": "left_foot", "animation": 2 }] }]
            }
            """);

        // The usual settings: any hit to the body is a flinch, and one that takes a quarter of its health is a stagger.
        const string Soldier = """ "tag": "biped", "version": 1, "default_team": "enemy", "health": 100, "animation_graph": "hits.animation_graph" """;
        _level.Write("soldier.biped", "{" + Soldier + """, "shield": 0 }""");
        _level.Write("tough.biped", "{" + Soldier + """, "shield": 0, "flags": ["resists_pings"] }""");
        _level.Write("shielded.biped", "{" + Soldier + """, "shield": 50 }""");
        _level.Write("capsule.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "health": 100, "shield": 0 }""");
        _level.Write("player.biped", "{" + Soldier.Replace("\"enemy\"", "\"player\"", StringComparison.Ordinal) + """, "shield": 0 }""");
        _level.Write("poke.damage_effect", """{ "tag": "damage_effect", "version": 1, "damage": 5 }""");
        _level.Write("quiet.damage_effect", """{ "tag": "damage_effect", "version": 1, "damage": 5, "flags": ["does_not_ping_units"] }""");
        _level.Write("heavy.damage_effect", """{ "tag": "damage_effect", "version": 1, "damage": 5, "flags": ["pings_resistant_units"] }""");
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    /// <summary>Starts a level with one biped of a kind standing on the floor, facing along negative Z.</summary>
    private (World World, DatumHandle Biped) Start(string kind = "soldier")
    {
        _level.Place("bipeds", kind + ".biped", new Vector3(0, HalfHeight + 0.02f, 0), "target");
        World world = _level.Start();
        Run(world, 10);
        return (world, _level.FindHandle(world, "target"));
    }

    private static void Run(World world, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update();
        }
    }

    /// <summary>Hurts a biped with a blow to its middle that pushes it one way, too lightly to move it.</summary>
    private void Hit(World world, DatumHandle victim, float amount, Vector3 push, string? effect = null) =>
        world.Bipeds.Hurt(victim, new DamageHit
        {
            Amount = amount,
            Push = push * 0.001f,
            IsDirect = true,
            Point = world.Objects.Get(victim).Position,
            Effect = effect is null ? null : (DamageEffectTag)_level.FindTag(effect + ".damage_effect").Tag,
        });

    private static (int Clip, int Start) Overlay(World world, DatumHandle biped) =>
        (world.Bipeds.Get(biped).Overlay - 1, world.Bipeds.Get(biped).OverlayStart);

    [Fact]
    public void ALightHit_IsAFlinch_FromTheSideItCameFrom()
    {
        (World world, DatumHandle soldier) = Start();
        Assert.Equal(-1, Overlay(world, soldier).Clip);
        Hit(world, soldier, 5, FromInFront);
        Assert.Equal((FlinchFront, world.Tick), Overlay(world, soldier));
        BipedData hurt = world.Bipeds.Get(soldier);
        Assert.Equal((world.Tick + 12, 0), (hurt.PingEnd, hurt.StaggerEnd));

        // Another hit so soon does not start it again, which under fire would leave it twitching.
        int first = world.Tick;
        Run(world, 5);
        Hit(world, soldier, 5, FromBehind);
        Assert.Equal((FlinchFront, first), Overlay(world, soldier));

        // A fifth of a second after the first, one does. This one is from behind.
        Run(world, 7);
        Hit(world, soldier, 5, FromBehind);
        Assert.Equal((FlinchBack, world.Tick), Overlay(world, soldier));
    }

    [Fact]
    public void AHeavyHit_IsAStagger_AndCutsInOnAFlinch()
    {
        (World world, DatumHandle soldier) = Start();
        Hit(world, soldier, 5, FromInFront);
        Run(world, 2);

        // A quarter of its health or more. There is no stagger for a hit from behind, so the one from in front does.
        Hit(world, soldier, 30, FromBehind);
        Assert.Equal((Stagger, world.Tick), Overlay(world, soldier));
        BipedData hurt = world.Bipeds.Get(soldier);
        Assert.Equal((world.Tick + 36, world.Tick + 36), (hurt.PingEnd, hurt.StaggerEnd));
    }

    [Fact]
    public void AStagger_StopsWhoeverItIs_UnlessAPlayerHasTheControls()
    {
        _level.SetPlayer("player.biped", new Vector3(10, 0, 0));
        _level.GeneratePathfinding();
        (World world, DatumHandle soldier) = Start();
        Assert.True(world.Navigation.WalkTo(soldier, new Vector3(0, 0, -30)));
        var forward = PlayerInput.From(new Vector2(0, 1), 0, 0, PlayerButtons.None);
        for (int i = 0; i < 40; i++)
        {
            world.Update(forward);
        }

        DatumHandle player = world.Player.Biped;
        Assert.True(world.Bipeds.Get(soldier).Velocity.Length() > 3 && world.Bipeds.Get(player).Velocity.Length() > 3);
        Hit(world, soldier, 30, FromInFront);
        Hit(world, player, 30, FromInFront);
        Assert.Equal(Stagger, Overlay(world, player).Clip);
        for (int i = 0; i < 20; i++)
        {
            world.Update(forward);
        }

        // The soldier has stopped in its tracks. The player reels, but goes where they like.
        Assert.True(world.Bipeds.Get(soldier).Velocity.Length() < 0.5f);
        Assert.True(world.Bipeds.Get(player).Velocity.Length() > 3);

        // Once it is over, the soldier goes on to where it was going.
        for (int i = 0; i < 40; i++)
        {
            world.Update(forward);
        }

        Assert.True(world.Bipeds.Get(soldier).Velocity.Length() > 3);
    }

    [Fact]
    public void AHitThatItsShieldTakes_IsNotFelt()
    {
        (World world, DatumHandle soldier) = Start("shielded");
        Hit(world, soldier, 40, FromInFront);
        Assert.Equal(-1, Overlay(world, soldier).Clip);

        // What gets past the shield is.
        Hit(world, soldier, 40, FromInFront);
        Assert.Equal(Stagger, Overlay(world, soldier).Clip);
    }

    [Fact]
    public void SomeBipedsResist_AndSomeDamageNeverMakesAnyoneFlinch()
    {
        (World world, DatumHandle tough) = Start("tough");
        Hit(world, tough, 5, FromInFront, "poke");
        Hit(world, tough, 30, FromInFront);
        Assert.Equal(-1, Overlay(world, tough).Clip);
        Hit(world, tough, 5, FromInFront, "heavy");
        Assert.Equal(FlinchFront, Overlay(world, tough).Clip);
    }

    [Fact]
    public void DamageThatDoesNotPing_IsTakenWithoutAFlinch()
    {
        (World world, DatumHandle soldier) = Start();
        Hit(world, soldier, 30, FromInFront, "quiet");
        Assert.Equal((70f, -1), (world.Bipeds.Get(soldier).Health, Overlay(world, soldier).Clip));
    }

    [Fact]
    public void AKillingHit_IsAnsweredByDying_NotByAFlinch()
    {
        (World world, DatumHandle soldier) = Start();
        Hit(world, soldier, 5, FromInFront);
        Hit(world, soldier, 200, FromInFront);
        BipedData body = world.Bipeds.Get(soldier);
        Assert.True(body.IsDead);
        Assert.Equal((4, 0, 0, 0), (body.Animation - 1, body.Overlay, body.PingEnd, body.StaggerEnd));

        // Nothing makes a body flinch.
        Hit(world, soldier, 5, FromInFront);
        Assert.Equal(0, world.Bipeds.Get(soldier).Overlay);
    }

    [Fact]
    public void WithNoClipForIt_AHitGoesUnanswered()
    {
        (World world, DatumHandle capsule) = Start("capsule");
        Hit(world, capsule, 30, FromInFront);
        Assert.Equal((70f, 0, 0), (world.Bipeds.Get(capsule).Health, world.Bipeds.Get(capsule).Overlay, world.Bipeds.Get(capsule).StaggerEnd));

        // A clip for dying never does for a flinch. A flinch does for a stagger, and never the other way about.
        var dies = (AnimationGraphTag)_level.FindTag("dies.animation_graph").Tag;
        Assert.Equal(2, dies.FindDamage("stand", DamageKind.SoftPing, DamageDirection.Front, DamageRegion.LeftFoot));
        Assert.Equal(-1, dies.FindDamage("stand", DamageKind.SoftPing, DamageDirection.Front, DamageRegion.Gut));
        Assert.Equal(-1, dies.FindDamage("stand", DamageKind.HardPing, DamageDirection.Front, DamageRegion.Gut));
        Assert.Equal(2, dies.FindDamage("stand", DamageKind.HardPing, DamageDirection.Right, DamageRegion.LeftFoot));
        Assert.Equal(1, dies.FindDamage("stand", DamageKind.SoftKill, DamageDirection.Back, DamageRegion.Head));
        var hits = (AnimationGraphTag)_level.FindTag("hits.animation_graph").Tag;
        Assert.Equal(Stagger, hits.FindDamage("stand", DamageKind.HardPing, DamageDirection.Left, DamageRegion.RightHand));
        Assert.Equal(FlinchBack, hits.FindDamage("stand", DamageKind.SoftPing, DamageDirection.Back, DamageRegion.Chest));
    }

    [Fact]
    public void BeingHit_DoesNotAllocate()
    {
        (World world, DatumHandle soldier) = Start();
        world.Bipeds.SetOrder(soldier, BipedOrders.CannotDie, true);
        int step = 0;
        SteadyState.AssertNoAllocation(() =>
        {
            for (int i = 0; i < 120; i++)
            {
                Hit(world, soldier, step++ % 4 == 0 ? 30 : 1, step % 3 == 0 ? FromBehind : FromInFront);
                world.Update();
            }
        });
    }

    [Fact]
    public void TheTrooper_HasClipsForBeingHit()
    {
        var library = new TagLibrary(Path.Combine(Repository.Root, "tags"), TagTypes.Engine);
        var graph = (AnimationGraphTag)library.Load("objects/characters/trooper/trooper.animation_graph")!.Tag;
        string Find(DamageKind kind, DamageDirection direction, DamageRegion region) =>
            graph.Animations[graph.FindDamage(AnimationGraphTag.Standing, kind, direction, region)].Name;

        Assert.Equal("stand s-ping front gut", Find(DamageKind.SoftPing, DamageDirection.Left, DamageRegion.Head));
        Assert.Equal("stand s-ping back gut", Find(DamageKind.SoftPing, DamageDirection.Back, DamageRegion.RightFoot));
        Assert.Equal("stand h-ping back gut", Find(DamageKind.HardPing, DamageDirection.Back, DamageRegion.Chest));

        // The flinches turn only the back and the head, so the legs go on running. The staggers are the whole body.
        int flinch = graph.FindDamage(AnimationGraphTag.Standing, DamageKind.SoftPing, DamageDirection.Front, DamageRegion.Gut);
        int stagger = graph.FindDamage(AnimationGraphTag.Standing, DamageKind.HardPing, DamageDirection.Front, DamageRegion.Gut);
        int thigh = Enumerable.Range(0, graph.Nodes.Count).First(i => graph.Nodes[i].Name == "r thigh");
        Assert.False(graph.Moves(flinch, thigh));
        Assert.True(graph.Moves(stagger, thigh));
    }
}

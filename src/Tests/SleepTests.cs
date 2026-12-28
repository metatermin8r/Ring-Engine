using System.Numerics;
using Engine.Core.Actors;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// A squad's sleeping state, as in Halo: Combat Evolved: its actors see nothing, and
/// only a sound or a touch wakes them. Being hurt wakes them too. Asleep, they are
/// unsuspecting from any side. Awake, they are on guard, until the squad's return
/// state puts them back to sleep.
/// </summary>
public sealed class SleepTests : IDisposable
{
    private const float HalfHeight = 0.97f;

    private readonly TestLevel _level = new();

    public SleepTests()
    {
        _level.Write("slug.damage_effect", """{ "tag": "damage_effect", "version": 2, "damage_upper_bound": [5, 5] }""");
        _level.Write("slug.projectile", """{ "tag": "projectile", "version": 1, "speed": 120, "impact_damage": "slug.damage_effect" }""");
        _level.Write("tap.damage_effect", """
            { "tag": "damage_effect", "version": 2, "damage_lower_bound": 10, "damage_upper_bound": [10, 10], "push": 0, "side_effect": "lethal_to_the_unsuspecting" }
            """);
        _level.Write("rifle.weapon", """
            { "tag": "weapon", "version": 3, "projectile": "slug.projectile", "error_angle": [0, 0], "firing_noise": "loud", "melee_damage": "tap.damage_effect", "melee_lunge_range": 0 }
            """);
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "weapon": "rifle.weapon", "health": 100000 }""");
        _level.Write("guard.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "weapon": "rifle.weapon", "health": 100, "shield": 0 }""");
        _level.Write("guard.actor", """
            {
              "tag": "actor", "version": 1, "max_vision_distance": 30, "central_vision_angle": 90, "max_vision_angle": 90, "hearing_distance": 40,
              "non_combat_perception_time": 0.2, "surprise_distance": 0, "target_search_time": [2, 2], "idle_facing_range": 0
            }
            """);
        _level.Write("guard.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "guard.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    /// <summary>Starts with one guard at the middle facing along negative Z, and the player somewhere.</summary>
    private (World World, DatumHandle Guard) Start(SquadState state, Vector3 player, float facing = 0, SquadState after = SquadState.None)
    {
        _level.AddSquad(
            "yard", "gate", "guard.actor_variant", [(new Vector3(0, HalfHeight, 0), facing)], ("initial_state", state), ("return_state", after));
        _level.SetPlayer("player.biped", player);
        World world = _level.Start();
        world.Update();
        return (world, world.Evaluate("(list_get (ai_actors yard) 0)").Value.AsHandle);
    }

    private static void Run(World world, int ticks, PlayerButtons buttons = PlayerButtons.None, float pitch = 0)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(PlayerInput.From(Vector2.Zero, 0, pitch, buttons));
        }
    }

    [Theory]
    [InlineData(SquadState.None, false)]
    [InlineData(SquadState.Sleeping, true)]
    public void ASleeper_SeesNothing_AndLiesLow(SquadState state, bool sleeps)
    {
        // The player stands four meters in front of it, in plain sight, and does nothing.
        (World world, DatumHandle guard) = Start(state, new Vector3(0, 0, -4));
        Run(world, 120);
        ActorData actor = world.Actors.Get(guard);
        Assert.Equal(sleeps, actor.State == SquadState.Sleeping);
        Assert.Equal(sleeps, world.Actors.IsAsleep(guard));
        Assert.Equal(sleeps ? Alertness.NonCombat : Alertness.Combat, actor.Alertness);
        Assert.Equal(sleeps, world.Bipeds.Get(guard).Crouch > 0.5f);
    }

    [Fact]
    public void ASound_WakesIt()
    {
        // The player is behind it, and fires at nothing.
        (World world, DatumHandle guard) = Start(SquadState.Sleeping, new Vector3(0, 0, 12));
        Run(world, 60);
        Assert.True(world.Actors.IsAsleep(guard));
        Run(world, 2, PlayerButtons.Fire);
        Run(world, 2);
        ActorData actor = world.Actors.Get(guard);
        Assert.Equal(SquadState.Alert, actor.State);
        Assert.True(actor.Alertness >= Alertness.Guard);

        // Awake, it can see again, and stands up.
        Run(world, 60);
        Assert.True(world.Bipeds.Get(guard).Crouch < 0.5f);
    }

    [Theory]
    [InlineData(2.5f, false)]
    [InlineData(0.7f, true)]
    public void ATouch_WakesIt_AndItKnowsWhoItWas(float away, bool wakes)
    {
        // The player stands still behind it, so there is nothing to hear.
        (World world, DatumHandle guard) = Start(SquadState.Sleeping, new Vector3(0, 0, away));
        Run(world, 30);
        Assert.Equal(!wakes, world.Actors.IsAsleep(guard));
        // Asleep it suspects nothing, which is 1. Woken by an enemy's touch, it knows they are there.
        Assert.Equal(wakes, world.Evaluate("(ai_status yard)").Value.AsInteger >= 4);
    }

    [Fact]
    public void BeingHurt_WakesIt()
    {
        (World world, DatumHandle guard) = Start(SquadState.Sleeping, new Vector3(40, 0, 45));
        Run(world, 30);
        world.Bipeds.Hurt(guard, 1, Vector3.Zero, DatumHandle.None);
        Run(world, 1);
        Assert.False(world.Actors.IsAsleep(guard));
        Assert.Equal(SquadState.Alert, world.Actors.Get(guard).State);
    }

    [Theory]
    [InlineData(SquadState.None, false)]
    [InlineData(SquadState.Sleeping, true)]
    public void ASleeper_IsUnsuspecting_EvenFromTheFront(SquadState state, bool dies)
    {
        // It faces the player, who hits it once with a blow that only kills the unsuspecting. An actor that is
        // awake is blind and deaf here, so that it is still facing the player when the blow lands.
        (World world, DatumHandle guard) = Start(state, new Vector3(0, 0, 1.3f), facing: 180);
        Assert.Null(world.Evaluate("(ai_set_blind yard true)").Error);
        Assert.Null(world.Evaluate("(ai_set_deaf yard true)").Error);
        // A sleeper lies low, so the player looks down at it. Whether the blow lands is checked by the other case.
        Run(world, 5, pitch: -0.5f);
        Run(world, 40, PlayerButtons.Melee, -0.5f);
        // It has no clip to die by, so once it is dead it is gone, and there is nothing left to ask about.
        Assert.Equal(dies, !world.Bipeds.IsAlive(guard));
        Assert.Equal(dies, !world.Objects.Exists(guard));
        Assert.True(dies || world.Bipeds.Get(guard).Health < 100, "The blow should have landed.");
    }

    [Fact]
    public void ASquadThatReturnsToSleeping_GoesBackToSleep_OnceItHasLostWhoWokeIt()
    {
        // The player is far off and out of sight. Something of theirs hurts it, and it never finds them.
        (World world, DatumHandle guard) = Start(SquadState.Sleeping, new Vector3(40, 0, 45), after: SquadState.Sleeping);
        Run(world, 30);
        world.Bipeds.Hurt(guard, 1, Vector3.Zero, world.State.Player.Biped);
        Run(world, 2);
        Assert.False(world.Actors.IsAsleep(guard));
        int ticks = 0;
        while (!world.Actors.IsAsleep(guard) && ticks++ < 1800)
        {
            Run(world, 1);
        }

        Assert.True(world.Actors.IsAsleep(guard), "It should have gone back to sleep.");

        // It is not woken by what it already knew: it stays asleep.
        Run(world, 120);
        Assert.True(world.Actors.IsAsleep(guard));
    }
}

using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// A melee: when its blow lands, what it reaches, how hard it is, the run at an
/// enemy close by, and the kill from behind. The player has a club that does 20
/// standing and 40 at a run, and stands at the middle facing along negative Z.
/// </summary>
public sealed class MeleeTests : IDisposable
{
    private readonly TestLevel _level = new();

    public MeleeTests()
    {
        _level.Write("hit.damage_effect", """
            { "tag": "damage_effect", "version": 2, "damage_lower_bound": 20, "damage_upper_bound": [40, 40], "push": 0 }
            """);
        _level.Write("stab.damage_effect", """
            {
              "tag": "damage_effect", "version": 2, "damage_lower_bound": 20, "damage_upper_bound": [40, 40], "push": 0,
              "side_effect": "lethal_to_the_unsuspecting"
            }
            """);
        _level.Write("club.weapon", """{ "tag": "weapon", "version": 3, "melee_damage": "hit.damage_effect", "melee_lunge_range": 0 }""");
        _level.Write("knife.weapon", """{ "tag": "weapon", "version": 3, "melee_damage": "stab.damage_effect", "melee_lunge_range": 0 }""");
        _level.Write("sword.weapon", """{ "tag": "weapon", "version": 3, "melee_damage": "hit.damage_effect" }""");
        _level.Write("guard.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "health": 1000, "shield": 0 }""");
        _level.Write("giant.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "health": 1000, "shield": 0, "height": 5 }""");
        _level.Write("wary.biped", """
            { "tag": "biped", "version": 1, "default_team": "enemy", "health": 1000, "shield": 0, "flags": ["not_instantly_killed_by_melee"] }
            """);
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    /// <summary>Starts the level with the player at the middle, holding a weapon.</summary>
    private World Start(string weapon = "club.weapon", float z = 0)
    {
        string held = weapon.Length > 0 ? $", \"weapon\": \"{weapon}\"" : "";
        _level.Write("player.biped", $$"""{ "tag": "biped", "version": 1{{held}} }""");
        _level.SetPlayer("player.biped", new Vector3(0, 0, z));
        return _level.Start();
    }

    /// <summary>Places an enemy this far in front of the middle. Turned 180, it faces the player.</summary>
    private void Stand(string name, float ahead, float turned = 180, string tag = "guard.biped", float across = 0)
    {
        float middle = ((BipedTag)_level.FindTag(tag).Tag).Size.Y / 2 + 0.02f;
        _level.Place("bipeds", tag, new Vector3(across, middle, -ahead), name, new Vector3(turned, 0, 0));
    }

    private static void Step(World world, int ticks = 1, PlayerButtons buttons = PlayerButtons.None, Vector2 move = default)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(PlayerInput.From(move, 0, 0, buttons));
        }
    }

    private float Lost(World world, string name) => 1000 - world.Bipeds.Get(_level.FindHandle(world, name)).Health;

    [Fact]
    public void TheBlow_LandsPartWayThroughTheSwing_AndTheHandsAreBusyUntilItEnds()
    {
        Stand("guard", 1.5f);
        World world = Start();
        Step(world, 3);
        Step(world, 1, PlayerButtons.Melee);
        BipedData biped = world.Bipeds.Get(world.Player.Biped);
        Assert.Equal((3, 12, 48), (biped.MeleeStart, biped.MeleeHit, biped.MeleeEnd));

        // Nine ticks after the button, standing still, it does the least it can.
        Step(world, 8);
        Assert.Equal(0, Lost(world, "guard"));
        Step(world, 1);
        Assert.Equal(20, Lost(world, "guard"));

        // Pressing again before it is over does nothing. Holding the button swings again as soon as it is.
        Step(world, 20, PlayerButtons.Melee);
        Assert.Equal(3, world.Bipeds.Get(world.Player.Biped).MeleeStart);
        Step(world, 30, PlayerButtons.Melee);
        Assert.Equal(48, world.Bipeds.Get(world.Player.Biped).MeleeStart);
        Assert.Equal(40, Lost(world, "guard"));
    }

    [Fact]
    public void TheTimes_ComeFromTheWeaponsFirstPersonClip()
    {
        _level.Write("arms.animation_graph", """
            {
              "tag": "animation_graph", "version": 1,
              "animations": [{ "name": "first-person melee", "frame_count": 30, "frames_per_second": 30, "key_frame_index": 5 }],
              "first_person": [{ "action": "melee", "animation": 0 }]
            }
            """);
        _level.Write("mace.weapon", """
            { "tag": "weapon", "version": 3, "melee_damage": "hit.damage_effect", "first_person_animations": "arms.animation_graph" }
            """);
        Stand("guard", 1.5f);
        World world = Start("mace.weapon");
        Step(world, 1, PlayerButtons.Melee);

        // The frame after the key frame, and three quarters of the clip, at two ticks to a frame.
        BipedData biped = world.Bipeds.Get(world.Player.Biped);
        Assert.Equal((12, 46), (biped.MeleeHit - biped.MeleeStart, biped.MeleeEnd - biped.MeleeStart));
    }

    [Fact]
    public void ItIsHarderAtARun_AndHardestFromTheAir()
    {
        Stand("runner", 6, tag: "giant.biped");
        World world = Start();

        // Up to speed, then swung while still running at it.
        Step(world, 38, move: new Vector2(0, 1));
        Step(world, 10, PlayerButtons.Melee, new Vector2(0, 1));
        Assert.Equal(40, Lost(world, "runner"));

        // From a jump, after half a second off the ground: half as much again as the running share.
        Step(world, 60);
        Step(world, 1, PlayerButtons.Jump);
        Step(world, 32);
        Assert.Equal(0, world.Bipeds.Get(world.Player.Biped).IsOnGround);
        Step(world, 10, PlayerButtons.Melee);
        Assert.Equal(40 + 50, Lost(world, "runner"));
    }

    [Fact]
    public void FromBehind_ItKillsOutright_UnlessTheyAreNotThatKind()
    {
        Stand("facing", 1.5f, turned: 180, across: -1);
        Stand("unaware", 1.5f, turned: 0);
        Stand("wary", 1.5f, turned: 0, tag: "wary.biped", across: 1);
        World world = Start("knife.weapon");
        DatumHandle unaware = _level.FindHandle(world, "unaware");
        Step(world, 12, PlayerButtons.Melee);
        Assert.False(world.Objects.Exists(unaware));

        // Seen coming, or done to the wrong kind, it is only a blow.
        TurnAndSwing(world, 0.55f);
        Assert.Equal(20, Lost(world, "facing"));
        TurnAndSwing(world, -0.55f);
        Assert.Equal(20, Lost(world, "wary"));

        static void TurnAndSwing(World world, float yaw)
        {
            for (int i = 0; i < 60; i++)
            {
                world.Update(PlayerInput.From(Vector2.Zero, yaw, 0, i > 45 ? PlayerButtons.Melee : PlayerButtons.None));
            }
        }
    }

    [Fact]
    public void AnEnemyCloseToTheAim_IsRunAt_SoABlowThatWouldFallShortLands()
    {
        Stand("guard", 2.6f, across: 0.1f);
        World reach = Start("sword.weapon");
        Step(reach, 5);
        Step(reach, 12, PlayerButtons.Melee);
        Assert.True(reach.Objects.Get(reach.Player.Biped).Position.Z < -0.3f);
        Assert.Equal(_level.FindHandle(reach, "guard"), reach.Bipeds.Get(reach.Player.Biped).MeleeTarget);
        Assert.True(Lost(reach, "guard") > 0);

        // The same swing with a weapon that never does this stays where it is, and misses.
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "weapon": "club.weapon" }""");
        _level.ReloadTags();
        World still = _level.Start();
        Step(still, 5);
        Step(still, 12, PlayerButtons.Melee);
        Assert.Equal(0, still.Objects.Get(still.Player.Biped).Position.Z, 0.01f);
        Assert.Equal(0, Lost(still, "guard"));
    }

    [Fact]
    public void ACrate_IsShoved()
    {
        _level.Write("push.damage_effect", """{ "tag": "damage_effect", "version": 2, "damage_upper_bound": [40, 40], "push": 400 }""");
        _level.Write("bat.weapon", """{ "tag": "weapon", "version": 3, "melee_damage": "push.damage_effect", "melee_lunge_range": 0 }""");
        _level.Place("crates", "box.crate", new Vector3(0, 0.5f, -1.4f), "box");
        World world = Start("bat.weapon");
        Step(world, 20);
        float before = _level.Find(world, "box").Position.Z;

        // The crate only comes up to the waist, so the swing is aimed down at it.
        for (int i = 0; i < 40; i++)
        {
            world.Update(PlayerInput.From(Vector2.Zero, 0, -0.6f, PlayerButtons.Melee));
        }

        Assert.True(_level.Find(world, "box").Position.Z < before - 0.05f);
    }

    [Fact]
    public void WithNothingInHand_ItUsesItsOwn_AndWithNeitherItCannot()
    {
        Stand("guard", 1.5f);
        World none = Start("");
        Step(none, 12, PlayerButtons.Melee);
        Assert.Equal(0, none.Bipeds.Get(none.Player.Biped).MeleeStart + none.Bipeds.Get(none.Player.Biped).MeleeEnd);
        Assert.Equal(0, Lost(none, "guard"));

        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "melee_damage": "hit.damage_effect" }""");
        _level.ReloadTags();
        World fists = _level.Start();
        Step(fists, 12, PlayerButtons.Melee);

        // Bare hands reach as far as a weapon nobody has changed, and run at an enemy as one does, which adds to the blow.
        Assert.InRange(Lost(fists, "guard"), 20, 40);
    }

    [Fact]
    public void AMelee_IsNeverAHeadshot_AndGoesThroughTheShieldLikeAnyHit()
    {
        _level.Write("crack.damage_effect", """
            { "tag": "damage_effect", "version": 2, "damage_lower_bound": 30, "damage_upper_bound": [30, 30], "push": 0, "flags": ["can_cause_headshots"] }
            """);
        _level.Write("rod.weapon", """{ "tag": "weapon", "version": 3, "melee_damage": "crack.damage_effect", "melee_lunge_range": 0 }""");
        _level.Write("soldier.biped", """
            {
              "tag": "biped", "version": 1, "default_team": "enemy", "health": 1000, "shield": 20,
              "materials": [ { "name": "all", "flags": ["head"] } ]
            }
            """);
        Stand("soldier", 1.5f, tag: "soldier.biped");
        World world = Start("rod.weapon");
        Step(world, 12, PlayerButtons.Melee);
        BipedData soldier = world.Bipeds.Get(_level.FindHandle(world, "soldier"));
        Assert.Equal((990, 0), (soldier.Health, soldier.Shield));
    }

    [Fact]
    public void Swinging_DoesNotAllocate()
    {
        Stand("guard", 1.5f, tag: "giant.biped");
        World world = Start("sword.weapon");
        SteadyState.AssertNoAllocation(() => Step(world, 60, PlayerButtons.Melee));
    }
}

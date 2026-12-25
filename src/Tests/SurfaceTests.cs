using System.Numerics;
using Engine.Core.Importing;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// What things are made of, and what that changes: the effect under a foot, the mark
/// a shot leaves and what a melee makes, each chosen by the material that was met, as
/// in Halo. The floor here is stone, which is what anything is that does not say. A
/// plate of thick metal lies on it to one side.
/// </summary>
public sealed class SurfaceTests : IDisposable
{
    private readonly TestLevel _level = new();

    public SurfaceTests()
    {
        foreach (string name in (string[])["step", "clank", "splash", "leap", "thud", "dust", "spark", "flare", "blood", "bang", "ring", "swipe"])
        {
            _level.Write($"{name}.effect", """{ "tag": "effect", "version": 1 }""");
        }

        _level.Write("feet.material_effects", """
            {
              "tag": "material_effects", "version": 1,
              "effects": [
                { "type": "walk", "default_effect": "step.effect", "materials": [
                  { "material": "thick_metal", "effect": "clank.effect" }, { "material": "water", "effect": "splash.effect" },
                  { "material": "snow", "effect": null } ] },
                { "type": "jump", "default_effect": "leap.effect" },
                { "type": "jump_land", "default_effect": "thud.effect", "materials": [ { "material": "thick_metal", "effect": "clank.effect" } ] }
              ]
            }
            """);
        _level.Write("steps.animation_graph", """
            {
              "tag": "animation_graph", "version": 1,
              "animations": [{ "name": "idle" }, { "name": "run", "frame_count": 19, "left_foot_frame_index": 13, "right_foot_frame_index": 4 }],
              "units": [{ "label": "stand", "weapons": [
                { "label": "rifle", "animations": [{ "action": "idle", "animation": 0 }, { "action": "move_front", "animation": 1 }] }] }]
            }
            """);
        _level.Write("slug.damage_effect", """{ "tag": "damage_effect", "version": 2, "damage_lower_bound": 10, "damage_upper_bound": [10, 10] }""");
        _level.Write("slug.projectile", """
            {
              "tag": "projectile", "version": 1, "speed": 200, "impact_damage": "slug.damage_effect", "impact_effect": "dust.effect",
              "detonation_effect": "bang.effect",
              "material_responses": [
                { "material": "thick_metal", "effect": "spark.effect", "detonation_effect": "ring.effect" },
                { "material": "energy_shield", "effect": "flare.effect" },
                { "material": "flesh", "effect": "blood.effect" },
                { "material": "glass", "effect": null }
              ]
            }
            """);
        _level.Write("rifle.weapon", """
            {
              "tag": "weapon", "version": 3, "label": "rifle", "projectile": "slug.projectile", "error_angle": [0, 0],
              "minimum_error": 0, "shots_per_second": 2, "melee_damage": "slug.damage_effect", "melee_lunge_range": 0
            }
            """);
        _level.Write("player.biped", """
            {
              "tag": "biped", "version": 1, "weapon": "rifle.weapon", "health": 100000, "animation_graph": "steps.animation_graph",
              "footsteps": "feet.material_effects"
            }
            """);
        _level.Write("plate.scenery", """{ "tag": "scenery", "version": 1, "size": [6, 0.1, 6], "material_type": "thick_metal" }""");
        _level.Write("block.scenery", """{ "tag": "scenery", "version": 1, "size": [2, 4, 0.5] }""");
        _level.Write("locker.crate", """{ "tag": "crate", "version": 1, "size": [2, 4, 0.5], "mass": 5000, "material_type": "thick_metal" }""");
        _level.Write("pane.crate", """{ "tag": "crate", "version": 1, "size": [2, 4, 0.5], "mass": 5000, "material_type": "glass" }""");
        _level.Write("bare.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "health": 1000, "shield": 0 }""");
        _level.Write("shielded.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "health": 1000, "shield": 1000 }""");
        _level.Write("game.globals", """
            {
              "tag": "globals", "version": 1, "melee_hit_effect": "swipe.effect",
              "materials": [ { "material": "thick_metal", "melee_hit_effect": "clank.effect" }, { "material": "wood" } ]
            }
            """);
        _level.Set("globals", _level.Field("globals").MakeReference(_level.FindTag("game.globals")));
        _level.AddFloor();
        _level.Place("scenery", "plate.scenery", new Vector3(20, 0.05f, 0), "plate");
    }

    public void Dispose() => _level.Dispose();

    private World Start(Vector3 at)
    {
        _level.SetPlayer("player.biped", at);
        World world = _level.Start();
        Made(world, 40);
        return world;
    }

    /// <summary>Runs the level and names each effect as it appears, by the file it came from.</summary>
    private List<string> Made(World world, int ticks, float forward = 0, PlayerButtons buttons = PlayerButtons.None, int holdFor = int.MaxValue)
    {
        var seen = new HashSet<DatumHandle>();
        foreach (DatumHandle handle in world.Objects)
        {
            seen.Add(handle);
        }

        var made = new List<string>();
        for (int i = 0; i < ticks; i++)
        {
            world.Update(PlayerInput.From(new Vector2(0, forward), 0, 0, i < holdFor ? buttons : PlayerButtons.None));
            foreach (DatumHandle handle in world.Objects)
            {
                if (world.Objects.Get(handle).Type == ObjectType.EffectInstance && seen.Add(handle))
                {
                    made.Add(Name(world.Objects.GetDefinition(handle)));
                }
            }
        }

        return made;
    }

    private string Name(Tag tag)
    {
        foreach (string file in Directory.EnumerateFiles(_level.Folder, "*.effect"))
        {
            if (ReferenceEquals(_level.FindTag(Path.GetFileName(file)).Tag, tag))
            {
                return Path.GetFileNameWithoutExtension(file);
            }
        }

        return "?";
    }

    // ---- The table ----

    [Fact]
    public void ATableOfEffects_GivesAMaterialsOwn_OrTheDefault_OrNothing()
    {
        var feet = (MaterialEffectsTag)_level.FindTag("feet.material_effects").Tag;
        TagSlot Effect(string name) => _level.FindTag(name);
        Assert.Same(Effect("clank.effect"), feet.Find(MaterialEffectType.Walk, MaterialType.ThickMetal));
        Assert.Same(Effect("step.effect"), feet.Find(MaterialEffectType.Walk, MaterialType.Stone));
        Assert.Same(Effect("step.effect"), feet.Find(MaterialEffectType.Walk, MaterialType.ThinMetal));

        // A material listed with nothing makes nothing: snow that swallows a step.
        Assert.Null(feet.Find(MaterialEffectType.Walk, MaterialType.Snow));

        // Nothing is said about running, so a run is a walk.
        Assert.Same(Effect("splash.effect"), feet.Find(MaterialEffectType.Run, MaterialType.Water));
        Assert.Same(Effect("leap.effect"), feet.Find(MaterialEffectType.Jump, MaterialType.Ice));
        Assert.Null(new MaterialEffectsTag().Find(MaterialEffectType.Walk, MaterialType.Stone));

        // The same kind twice is a mistake that the tag points out.
        _level.Write("twice.material_effects", """
            { "tag": "material_effects", "version": 1, "effects": [ { "type": "walk" }, { "type": "jump" }, { "type": "walk" } ] }
            """);
        Assert.Equal("effects[2].type", Assert.Single(_level.FindTag("twice.material_effects").Tag.FindProblems()).Field);
    }

    // ---- Underfoot ----

    [Theory]
    [InlineData(0, "step")]
    [InlineData(20, "clank")]
    public void AStep_SoundsOfWhatIsUnderfoot(float x, string effect)
    {
        World world = Start(new Vector3(x, 0, 2));
        List<string> made = Made(world, 60, forward: 1);
        Assert.Equal(3, made.Count);
        Assert.All(made, name => Assert.Equal(effect, name));
    }

    [Fact]
    public void WalkingOntoMetal_ChangesTheStep_PartWayAlong()
    {
        // The plate reaches from 17 to 23. Walking east is not possible with these controls, so walk north along its edge and off it.
        World world = Start(new Vector3(20, 0, 5));
        List<string> made = Made(world, 150, forward: 1);
        Assert.Contains("step", made);
        Assert.Contains("clank", made);
        Assert.Equal("step", made[0]);
        Assert.Equal("step", made[^1]);
    }

    [Theory]
    [InlineData(0, "thud")]
    [InlineData(20, "clank")]
    public void JumpingAndLanding_EachMakeTheirOwn_ByWhatIsUnderfoot(float x, string landing)
    {
        World world = Start(new Vector3(x, 0, 0));
        List<string> made = Made(world, 90, buttons: PlayerButtons.Jump, holdFor: 2);
        Assert.Equal(["leap", landing], made);

        // Standing about makes nothing.
        Assert.Empty(Made(world, 60));
    }

    // ---- Shots ----

    [Theory]
    [InlineData("scenery", "block.scenery", "dust", "bang")]
    [InlineData("crates", "locker.crate", "spark", "ring")]
    [InlineData("bipeds", "bare.biped", "blood", "bang")]
    [InlineData("bipeds", "shielded.biped", "flare", "bang")]
    public void AShot_LeavesTheMarkOfWhatItHit(string block, string tag, string mark, string detonation)
    {
        _level.Place(block, tag, new Vector3(0, block == "bipeds" ? 0.97f : 2, -10), "target");
        World world = Start(Vector3.Zero);
        List<string> made = Made(world, 30, buttons: PlayerButtons.Fire, holdFor: 1);
        Assert.Equal([mark, detonation], made);
    }

    [Fact]
    public void AMaterialListedWithNothing_LeavesNoMark()
    {
        _level.Place("crates", "pane.crate", new Vector3(0, 2, -10), "target");
        World world = Start(Vector3.Zero);
        Assert.Equal(["bang"], Made(world, 30, buttons: PlayerButtons.Fire, holdFor: 1));
    }

    [Fact]
    public void OnceAShieldIsDown_ShotsMarkTheBodyUnderIt()
    {
        _level.Place("bipeds", "shielded.biped", new Vector3(0, 0.97f, -10), "target");
        World world = Start(Vector3.Zero);
        DatumHandle target = _level.FindHandle(world, "target");
        Assert.Equal(MaterialType.EnergyShield, MaterialFinder.Find(world, Aim(world)));
        world.State.Bipeds.Get(world.Objects.Get(target).Details).Shield = 0;
        Assert.Equal(MaterialType.Flesh, MaterialFinder.Find(world, Aim(world)));
        Assert.Contains("blood", Made(world, 30, buttons: PlayerButtons.Fire, holdFor: 1));

        static RayHit Aim(World world) =>
            RayCaster.Cast(world, new Vector3(0, 1.5f, 0), -Vector3.UnitZ, 50, RayTarget.Solid, 0, world.Player.Biped)!.Value;
    }

    // ---- Melee ----

    [Theory]
    [InlineData("scenery", "block.scenery", "swipe")]
    [InlineData("crates", "locker.crate", "clank")]
    public void AMelee_MakesWhatTheGlobalsHaveForWhatWasStruck(string block, string tag, string effect)
    {
        _level.Place(block, tag, new Vector3(0, 2, -1.2f), "target");
        World world = Start(Vector3.Zero);
        Assert.Equal([effect], Made(world, 60, buttons: PlayerButtons.Melee, holdFor: 1));
    }

    [Fact]
    public void AMaterialTheGlobalsListWithNothing_GetsTheUsualMelee()
    {
        var globals = (GlobalsTag)_level.FindTag("game.globals").Tag;
        Assert.Same(_level.FindTag("swipe.effect"), globals.FindMeleeHitEffect(MaterialType.Wood));
        Assert.Same(_level.FindTag("clank.effect"), globals.FindMeleeHitEffect(MaterialType.ThickMetal));
    }

    // ---- What things are made of ----

    [Fact]
    public void WhatALineHits_SaysWhatItIsMadeOf()
    {
        _level.Place("crates", "locker.crate", new Vector3(5, 2, -10), "locker");
        World world = Start(Vector3.Zero);
        MaterialType Under(float x) =>
            MaterialFinder.Find(world, RayCaster.Cast(world, new Vector3(x, 3, 0), -Vector3.UnitY, 10, RayTarget.Solid, 0, world.Player.Biped)!.Value);
        Assert.Equal(MaterialType.Stone, Under(5));
        Assert.Equal(MaterialType.ThickMetal, Under(20));

        // The player has a shield, so that is what a hit on them meets.
        Assert.Equal(MaterialType.EnergyShield, MaterialFinder.Find(world, new RayHit(world.Player.Biped, 1, world.Objects.Get(world.Player.Biped).Position, Vector3.UnitY)));

        // Nothing at all, and a hit on the level where there is no level, are stone like everything else that does not say.
        Assert.Equal(MaterialFinder.Default, MaterialFinder.Find(world, new RayHit(DatumHandle.None, 1, Vector3.Zero, Vector3.UnitY)));
        Assert.Equal(MaterialFinder.Default, MaterialFinder.Find(world, new RayHit(DatumHandle.None, 1, Vector3.Zero, Vector3.UnitY, IsStructure: true, Triangle: 3)));
    }

    [Theory]
    [InlineData("floor_concrete", MaterialType.Stone)]
    [InlineData("Metal_Plate", MaterialType.ThickMetal)]
    [InlineData("grating_02", MaterialType.ThinMetal)]
    [InlineData("air duct", MaterialType.HollowMetal)]
    [InlineData("crate_planks", MaterialType.Wood)]
    [InlineData("WindowGlass", MaterialType.Glass)]
    [InlineData("grass", MaterialType.Dirt)]
    [InlineData("deep snow", MaterialType.Snow)]
    [InlineData("default", MaterialType.Stone)]
    public void ANewMaterial_IsGuessedFromAWordInItsName(string name, MaterialType expected)
    {
        Assert.Equal(expected, Importer.GuessMaterialType(name));
    }

    // ---- Cost ----

    [Fact]
    public void WalkingJumpingAndShooting_CostNoMemory_AndGoTheSameWayFromASnapshot()
    {
        _level.Place("crates", "locker.crate", new Vector3(20, 2, -12), "target");
        World world = Start(new Vector3(20, 0, 2));
        void Play(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                PlayerButtons buttons = (world.Tick % 40 == 0 ? PlayerButtons.Jump : 0) | (world.Tick % 25 == 0 ? PlayerButtons.Fire : 0);
                world.Update(PlayerInput.From(new Vector2(0, world.Tick % 200 < 100 ? 1 : -1), 0, 0, buttons));
            }
        }

        Play(20);
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        Play(300);
        ulong after = world.Checksum();
        Assert.True(world.TryRestore(snapshot));
        Play(300);
        Assert.Equal(after, world.Checksum());
        Assert.True(world.TryRestore(snapshot));
        SteadyState.AssertNoAllocation(() => Play(200));
    }
}

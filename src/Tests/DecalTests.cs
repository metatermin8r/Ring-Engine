using System.Numerics;
using Engine.Core.Importing;
using Engine.Core.Objects;
using Engine.Core.Rendering;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Tests;

/// <summary>
/// Decals: the marks that effects leave on the level and its scenery. They are in
/// the state block, they go only on what never moves, and when every place is taken
/// the oldest makes way.
/// </summary>
public sealed class DecalTests : IDisposable
{
    private readonly TestLevel _level = new();

    public DecalTests()
    {
        _level.Write("mark.decal", """
            { "tag": "decal", "version": 1, "radius": [0.1, 0.2], "lifetime": [2, 2], "decay_time": [1, 1], "framebuffer_blend_function": "multiply" }
            """);
        _level.Write("stain.decal", """{ "tag": "decal", "version": 1 }""");
        _level.Write("glow.decal", """{ "tag": "decal", "version": 1, "next_decal_in_chain": "mark.decal", "lifetime": [1, 1] }""");
        _level.Write("marks.effect", """{ "tag": "effect", "version": 1, "decal": "mark.decal" }""");
        _level.Write("stains.effect", """{ "tag": "effect", "version": 1, "decal": "stain.decal" }""");
        _level.Write("glows.effect", """{ "tag": "effect", "version": 1, "decal": "glow.decal" }""");
        _level.Write("plain.effect", """{ "tag": "effect", "version": 1 }""");
        _level.Write("slug.projectile", """
            { "tag": "projectile", "version": 1, "speed": 120, "impact_effect": "marks.effect" }
            """);
        _level.Write("rifle.weapon", """
            {
              "tag": "weapon", "version": 1, "projectile": "slug.projectile", "error_angle": [0, 0], "shots_per_second": 10,
              "firing_effect": "plain.effect", "empty_effect": "glows.effect", "reloading_effect": "stains.effect"
            }
            """);
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "weapon": "rifle.weapon" }""");
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    private World Start()
    {
        _level.SetPlayer("player.biped", new Vector3(-20, 0, -20));
        World world = _level.Start();
        Run(world, 30);
        return world;
    }

    private static void Run(World world, int ticks, PlayerInput input = default)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(input);
        }
    }

    private void Make(World world, string effect, Vector3 position, Vector3? direction = null) =>
        world.Effects.Create(_level.FindTag(effect + ".effect"), position, direction ?? Vector3.UnitY);

    private static DecalData Only(World world)
    {
        Assert.Equal(1, world.Decals.Count);
        foreach (DecalData decal in world.Decals.All)
        {
            if (decal.End > world.Tick)
            {
                return decal;
            }
        }

        throw new InvalidOperationException();
    }

    // ---- Where one is left ----

    [Fact]
    public void AnEffectWithADecal_LeavesItOnTheFloorItAppearsAt()
    {
        World world = Start();
        Assert.Equal(0, world.Decals.Count);
        Make(world, "marks", new Vector3(2, 0, 3));
        DecalData decal = Only(world);
        Assert.Equal(new Vector3(2, 0, 3), decal.Position, (a, b) => Vector3.Distance(a, b) < 0.001f);
        Assert.Equal(Vector3.UnitY, decal.Normal);
        Assert.Equal(world.Tick, decal.Start);
        Assert.Equal(world.Tick + 120, decal.End);
        Assert.Same(_level.FindTag("mark.decal").Tag, world.Decals.FindTag(decal));
    }

    [Fact]
    public void AnEffectWithNoDecal_LeavesNothing()
    {
        World world = Start();
        Make(world, "plain", new Vector3(2, 0, 3));
        Assert.Equal(0, world.Decals.Count);
    }

    [Fact]
    public void JustOffASurface_ItIsLeftOnIt_AndFurtherOff_NothingIs()
    {
        World world = Start();
        Make(world, "marks", new Vector3(2, 0.4f, 3));
        Assert.Equal(0, Only(world).Position.Y, 3);
        Make(world, "marks", new Vector3(5, 0.8f, 3));
        Assert.Equal(1, world.Decals.Count);
    }

    [Fact]
    public void OnAWall_ItFacesTheWayTheWallDoes()
    {
        _level.Place("scenery", "wall.scenery", new Vector3(4.5f, 10, 0));
        World world = Start();

        // The wall's near face is at 4. Something that hit it throws its sparks back along -X.
        Make(world, "marks", new Vector3(4, 1.5f, 1), -Vector3.UnitX);
        DecalData decal = Only(world);
        Assert.Equal(new Vector3(4, 1.5f, 1), decal.Position, (a, b) => Vector3.Distance(a, b) < 0.001f);
        Assert.Equal(-Vector3.UnitX, decal.Normal, (a, b) => Vector3.Distance(a, b) < 0.001f);
    }

    [Fact]
    public void WhatMoves_TakesNoDecal_AndNorDoesTheFloorBehindIt()
    {
        // A crate's top is half a meter up, so the floor under it is within reach too.
        _level.Write("slab.crate", """{ "tag": "crate", "version": 1, "size": [1, 0.3, 1], "mass": 500 }""");
        _level.Place("crates", "slab.crate", new Vector3(2, 0.15f, 3));
        World world = Start();
        Run(world, 60);
        Make(world, "marks", new Vector3(2, 0.3f, 3));
        Assert.Equal(0, world.Decals.Count);
    }

    [Fact]
    public void AShotThatHitsTheFloor_LeavesItsImpactEffectsDecal()
    {
        World world = Start();
        Run(world, 30, PlayerInput.From(Vector2.Zero, 0, -1, PlayerButtons.Fire));
        Assert.InRange(world.Decals.Count, 2, 6);
        foreach (DecalData decal in world.Decals.All)
        {
            if (decal.End > world.Tick)
            {
                Assert.Equal(0, decal.Position.Y, 3);
                Assert.Equal(Vector3.UnitY, decal.Normal);
            }
        }
    }

    // ---- Made by a script ----

    /// <summary>Lets the level's script name an effect, as importing a script that names it would.</summary>
    private void Name(string effect)
    {
        TagField field = _level.Field("references");
        TagField reference = field.Element!.Fields.First(part => part.Name == "effect");
        var block = (ITagBlock)field.Get(_level.Document.Slot.Tag);
        TagStruct element = TagEdits.Set(field.Element, field.Element.Create(), "effect", reference.MakeReference(_level.FindTag(effect + ".effect")));
        _level.Set("references", TagEdits.Insert(field, block, block.Count, element));
    }

    [Fact]
    public void EffectNew_MakesAnEffectAtAFlag_AndItsDecalOnTheFloorUnderIt()
    {
        // Nothing else in the level makes this one, so naming it is all that brings it in.
        _level.Write("puff.effect", """{ "tag": "effect", "version": 1, "bursts": [{ "lifetime": 0.5 }], "decal": "stain.decal" }""");
        _level.AddElement("cutscene_flags", ("name", "spot"), ("position", new Vector3(3, 0.3f, 4)));
        _level.AddElement("cutscene_flags", ("name", "sky"), ("position", new Vector3(3, 5, 4)));
        Name("puff");
        World world = Start();
        Assert.Empty(world.Level.ScriptErrors);
        Assert.Null(world.Evaluate("(effect_new \"puff\" spot)").Error);

        DatumHandle made = DatumHandle.None;
        foreach (DatumHandle handle in world.Objects)
        {
            made = world.Objects.Get(handle).Type == ObjectType.EffectInstance ? handle : made;
        }

        Assert.Equal(ObjectType.EffectInstance, world.Objects.Get(made).Type);
        Assert.Same(_level.FindTag("puff.effect").Tag, world.Objects.GetDefinition(made));
        Assert.Equal(new Vector3(3, 0.3f, 4), world.Objects.Get(made).Position);
        Assert.Equal(new Vector3(3, 0, 4), Only(world).Position, (a, b) => Vector3.Distance(a, b) < 0.001f);

        // In the air there is the effect, and no mark.
        Assert.Null(world.Evaluate("(effect_new \"puff\" sky)").Error);
        Assert.Equal(1, world.Decals.Count);

        // One the script never named cannot be named in the console either.
        Assert.Contains("is not one of the effects", world.Evaluate("(effect_new \"marks\" spot)").Error);
    }

    [Fact]
    public void EffectNewOnObjectMarker_MakesAnEffectWhereTheMarkerIs_WithTheObjectAtRest()
    {
        _level.Write("puff.effect", """{ "tag": "effect", "version": 1, "bursts": [{ "lifetime": 0.5 }] }""");
        _level.Write("post.model", """
            { "tag": "model", "version": 1, "markers": [{ "name": "top", "node": -1, "position": [0, 1.5, 0.25], "rotation": [0, 0, 0] }] }
            """);
        _level.Write("post.scenery", """{ "tag": "scenery", "version": 1, "model": "post.model", "size": [0.5, 3, 0.5] }""");
        _level.Place("scenery", "post.scenery", new Vector3(6, 1.5f, 2), "post", new Vector3(90, 0, 0));
        Name("puff");
        World world = Start();

        // The post is turned a quarter round, so what is behind its middle is to one side of it in the level.
        Assert.Null(world.Evaluate("(effect_new_on_object_marker \"puff\" post \"top\")").Error);
        Assert.Equal(new Vector3(6.25f, 3, 2), FindLastEffect(world), (a, b) => Vector3.Distance(a, b) < 0.001f);

        // With no name, the object's middle. With one it does not have, nothing.
        Assert.Null(world.Evaluate("(effect_new_on_object_marker \"puff\" post \"\")").Error);
        Assert.Equal(new Vector3(6, 1.5f, 2), FindLastEffect(world), (a, b) => Vector3.Distance(a, b) < 0.001f);
        int before = world.Objects.Count;
        Assert.Null(world.Evaluate("(effect_new_on_object_marker \"puff\" post \"nowhere\")").Error);
        Assert.Equal(before, world.Objects.Count);

        static Vector3 FindLastEffect(World world)
        {
            Vector3 place = default;
            foreach (DatumHandle handle in world.Objects)
            {
                place = world.Objects.Get(handle).Type == ObjectType.EffectInstance ? world.Objects.Get(handle).Position : place;
            }

            return place;
        }
    }

    [Fact]
    public void AnEffect_ReachesNoFurtherThanItsParticlesCanGet()
    {
        _level.Write("burst.effect", """
            { "tag": "effect", "version": 1, "bursts": [{ "speed": 6, "gravity": 1, "lifetime": 1, "size": 0.1, "end_size": 0.4 }, { "speed": 1, "gravity": 0, "lifetime": 0.2 }] }
            """);

        // 2 m before the air stops it, 4.9 m of falling in a second, and 0.4 m across.
        Assert.Equal(2 + 4.905f + 0.4f, ParticleRenderer.FindReach((EffectTag)_level.FindTag("burst.effect").Tag), 3);
        Assert.Equal(0, ParticleRenderer.FindReach((EffectTag)_level.FindTag("plain.effect").Tag));
    }

    [Fact]
    public void ImportingAScript_ListsTheEffectsItNames_AndRefusesOneThatIsNotThere()
    {
        _level.AddElement("cutscene_flags", ("name", "spot"), ("position", new Vector3(3, 0.3f, 4)));
        _level.SetPlayer("player.biped", new Vector3(-20, 0, -20));
        _level.Document.Save();
        var library = new TagLibrary(_level.Folder, TagTypes.Engine);
        string folder = Directory.CreateTempSubdirectory("ring-decal-").FullName;
        try
        {
            string script = Path.Combine(folder, "level.rsc");
            File.WriteAllText(script, "(script startup mark (effect_new \"marks\" spot))");
            Importer.ImportScript(library, script, "level", "level.rsc");
            var scenario = (ScenarioTag)new TagLibrary(_level.Folder, TagTypes.Engine).Load("level.scenario")!.Tag;
            Assert.Equal(["marks"], scenario.References.Select(reference => reference.EffectName));

            // The level's own script leaves its mark when it starts.
            using var world = new World(Level.Load(new TagLibrary(_level.Folder, TagTypes.Engine).Load("level.scenario")!), new ScriptLog());
            Assert.Empty(world.Level.ScriptErrors);
            Run(world, 3);
            Assert.Equal(1, world.Decals.Count);

            File.WriteAllText(script, "(script startup mark (effect_new \"nothing/here\" spot))");
            Assert.Contains("there is no effect tag at nothing/here.effect",
                Assert.Throws<ImportException>(() => Importer.ImportScript(library, script, "level", "level.rsc")).Message);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // ---- How long one stays ----

    [Fact]
    public void ItFadesAtTheEndOfItsLifetime_AndThenItsPlaceIsFree()
    {
        World world = Start();
        Make(world, "marks", new Vector3(2, 0, 3));
        DecalData decal = Only(world);
        var looks = new DecalLook[DecalTag.MaxChain];
        Assert.Equal(1, DecalSystem.FindLooks(world.Decals.FindTag(decal)!, decal.Seed, decal.Start, looks));
        DecalLook look = looks[0];
        Assert.InRange(look.Radius, 0.1f, 0.2f);
        Assert.Equal((decal.Start + 120, 60), (look.End, look.Decay));

        // Full strength for its first second, then less, then none.
        Assert.Equal(1, look.FindStrength(decal.Start + 30));
        Assert.Equal(0.5f, look.FindStrength(decal.Start + 90), 3);
        Assert.Equal(0, look.FindStrength(decal.Start + 120));

        Run(world, 119);
        Assert.Equal(1, world.Decals.Count);
        Run(world, 1);
        Assert.Equal(0, world.Decals.Count);
    }

    [Fact]
    public void OneWithNoLifetime_Stays()
    {
        World world = Start();
        Make(world, "stains", new Vector3(2, 0, 3));
        Assert.Equal(int.MaxValue, Only(world).End);
        Run(world, 3000);
        Assert.Equal(1, world.Decals.Count);
    }

    [Fact]
    public void AChain_IsMadeInOnePlace_WhichIsKeptUntilTheLastOfItHasGone()
    {
        World world = Start();
        Make(world, "glows", new Vector3(2, 0, 3));
        DecalData decal = Only(world);
        var looks = new DecalLook[DecalTag.MaxChain];
        Assert.Equal(2, DecalSystem.FindLooks(world.Decals.FindTag(decal)!, decal.Seed, decal.Start, looks));
        Assert.Same(_level.FindTag("glow.decal").Tag, looks[0].Tag);
        Assert.Same(_level.FindTag("mark.decal").Tag, looks[1].Tag);
        Assert.Equal((decal.Start + 60, decal.Start + 120), (looks[0].End, looks[1].End));
        Assert.Equal(decal.Start + 120, decal.End);
    }

    [Fact]
    public void TheSameSeed_AlwaysLooksTheSame_AndAnotherLooksDifferent()
    {
        var tag = (DecalTag)_level.FindTag("mark.decal").Tag;
        var first = new DecalLook[1];
        var second = new DecalLook[1];
        var third = new DecalLook[1];
        DecalSystem.FindLooks(tag, 7, 100, first);
        DecalSystem.FindLooks(tag, 7, 100, second);
        DecalSystem.FindLooks(tag, 8, 100, third);
        Assert.Equal(first[0], second[0]);
        Assert.NotEqual(first[0].Turn, third[0].Turn);
    }

    [Fact]
    public void AChainThatComesBackRound_IsAProblem_AndStopsAfterFour()
    {
        _level.Write("round.decal", """{ "tag": "decal", "version": 1, "next_decal_in_chain": "round.decal" }""");
        var tag = (DecalTag)_level.FindTag("round.decal").Tag;
        Assert.Contains(tag.FindProblems(), problem => problem.Field == "next_decal_in_chain");
        Assert.Equal(DecalTag.MaxChain, DecalSystem.FindLooks(tag, 1, 0, new DecalLook[8]));
    }

    // ---- The state block ----

    [Fact]
    public void WhenEveryPlaceIsTaken_TheOldestMakesWay()
    {
        World world = Start();
        var first = new Vector3(-40, 0, -40);
        Make(world, "stains", first);
        Run(world, 1);
        for (int i = 1; i < GameState.MaxDecals; i++)
        {
            Make(world, "stains", new Vector3(-40 + i % 64, 0, -40 + i / 64));
            if (i % 100 == 0)
            {
                // Effects with nothing to show last a tick, and there is room for 256 of them.
                Run(world, 1);
            }
        }

        Run(world, 1);
        Assert.Equal(GameState.MaxDecals, world.Decals.Count);
        Assert.Contains(world.Decals.All.ToArray(), decal => IsAt(decal, first));

        var last = new Vector3(30, 0, 30);
        Make(world, "stains", last);
        Assert.Equal(GameState.MaxDecals, world.Decals.Count);
        Assert.DoesNotContain(world.Decals.All.ToArray(), decal => IsAt(decal, first));
        Assert.Contains(world.Decals.All.ToArray(), decal => IsAt(decal, last));

        static bool IsAt(DecalData decal, Vector3 place) => Vector3.Distance(decal.Position, place) < 0.001f;
    }

    [Fact]
    public void OneThatHasGone_GivesUpItsPlaceBeforeOneThatIsStillThere()
    {
        World world = Start();
        Make(world, "marks", new Vector3(1, 0, 1));
        Make(world, "stains", new Vector3(2, 0, 2));
        Run(world, 130);
        Assert.Equal(1, world.Decals.Count);
        Make(world, "stains", new Vector3(3, 0, 3));
        Assert.Equal(2, world.Decals.Count);

        // The new one is where the first was, and the one that stays is where it was.
        Assert.Equal(new Vector3(3, 0, 3), world.Decals.All[0].Position, (a, b) => Vector3.Distance(a, b) < 0.001f);
        Assert.Equal(new Vector3(2, 0, 2), world.Decals.All[1].Position, (a, b) => Vector3.Distance(a, b) < 0.001f);
    }

    [Fact]
    public void ASnapshotKeepsThem_AndAResetClearsThem()
    {
        World world = Start();
        Make(world, "marks", new Vector3(2, 0, 3));
        Run(world, 10);
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        ulong then = world.Checksum();
        Run(world, 200);
        Assert.Equal(0, world.Decals.Count);
        ulong after = world.Checksum();

        Assert.True(world.TryRestore(snapshot));
        Assert.Equal(then, world.Checksum());
        Assert.Equal(1, world.Decals.Count);
        Run(world, 200);
        Assert.Equal(after, world.Checksum());

        Make(world, "stains", new Vector3(2, 0, 3));
        world.Reset(0);
        Assert.Equal(0, world.Decals.Count);
    }

    [Fact]
    public void LeavingDecals_DoesNotAllocate()
    {
        World world = Start();
        TagSlot marks = _level.FindTag("marks.effect");
        SteadyState.AssertNoAllocation(() =>
        {
            for (int i = 0; i < 50; i++)
            {
                world.Effects.Create(marks, new Vector3(i % 10, 0, i / 10), Vector3.UnitY);
                world.Update(default);
            }
        });
    }

    // ---- The surfaces one lies on ----

    /// <summary>A floor from -2 to 2 each way at height 0, with a wall standing along its far edge.</summary>
    private static SurfaceCatcher MakeFloorAndWall()
    {
        List<Vector3> corners =
        [
            new(-2, 0, -2), new(-2, 0, 2), new(2, 0, 2), new(-2, 0, -2), new(2, 0, 2), new(2, 0, -2),
            new(-2, 0, -2), new(2, 0, -2), new(2, 3, -2), new(-2, 0, -2), new(2, 3, -2), new(-2, 3, -2),
        ];
        return new SurfaceCatcher(corners);
    }

    [Fact]
    public void ADecal_IsCutToItsSquare()
    {
        var corners = new List<SurfaceCorner>();
        MakeFloorAndWall().Lay(Vector3.Zero, Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitY, 0.5f, 0.1f, corners);
        Assert.NotEmpty(corners);
        Assert.Equal(0, corners.Count % 3);
        Assert.All(corners, corner =>
        {
            Assert.InRange(corner.Position.X, -0.501f, 0.501f);
            Assert.InRange(corner.Position.Z, -0.501f, 0.501f);
            Assert.Equal(0, corner.Position.Y, 3);

            // Where it is across the square says which part of the image goes there.
            Assert.Equal(corner.Position.X / 0.5f, corner.Place.X, 3);
            Assert.Equal(-corner.Position.Z / 0.5f, corner.Place.Y, 3);
        });

        // All of the square is covered: one square meter.
        Assert.Equal(1, FindArea(corners), 3);
    }

    [Fact]
    public void AtAnEdge_ItStops_AndItDoesNotClimbTheWall()
    {
        var corners = new List<SurfaceCorner>();
        SurfaceCatcher surfaces = MakeFloorAndWall();

        // Half of it is past the floor's side edge, so half is left.
        surfaces.Lay(new Vector3(2, 0, 0), Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitY, 0.5f, 0.1f, corners);
        Assert.Equal(0.5f, FindArea(corners), 3);
        Assert.All(corners, corner => Assert.InRange(corner.Position.X, 1.499f, 2.001f));

        // Against the wall, only the floor takes it.
        corners.Clear();
        surfaces.Lay(new Vector3(0, 0, -1.8f), Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitY, 0.5f, 0.1f, corners);
        Assert.All(corners, corner => Assert.Equal(0, corner.Position.Y, 3));
        Assert.Equal(0.7f, FindArea(corners), 3);
    }

    private static float FindArea(List<SurfaceCorner> corners)
    {
        float area = 0;
        for (int i = 0; i < corners.Count; i += 3)
        {
            area += Vector3.Cross(corners[i + 1].Position - corners[i].Position, corners[i + 2].Position - corners[i].Position).Length() / 2;
        }

        return area;
    }
}

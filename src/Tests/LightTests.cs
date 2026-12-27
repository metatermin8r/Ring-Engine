using Engine.Core.Rendering;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// Lights that move or come and go: what a light tag says, and what in the game has
/// one. Drawing them needs a graphics card, and is not tested here.
/// </summary>
public sealed class LightTests : IDisposable
{
    private readonly TestLevel _level = new();

    public void Dispose() => _level.Dispose();

    private LightTag Make(string fields, string name = "lamp")
    {
        _level.Write(name + ".light", $$"""{ "tag": "light", "version": 1{{fields}} }""");
        return (LightTag)_level.FindTag(name + ".light").Tag;
    }

    [Fact]
    public void ALightAnEffectMakes_FadesEvenlyOverItsDuration()
    {
        LightTag flash = Make(", \"duration\": 0.5");
        Assert.Equal(1, flash.FindStrength(0));
        Assert.Equal(0.5f, flash.FindStrength(0.25f), 4);
        Assert.Equal(0, flash.FindStrength(0.5f));
        Assert.Equal(0, flash.FindStrength(3));

        // One with no duration lasts as long as what made it, at full strength.
        LightTag steady = Make("", "steady");
        Assert.Equal(1, steady.FindStrength(100));
    }

    [Fact]
    public void ASpot_IsFullInsideOneAngle_AndGoneOutsideAnother()
    {
        LightTag spot = Make(", \"falloff_angle\": 20, \"cutoff_angle\": 60", "spot");
        Assert.False(spot.IsOmni);
        (float cutoff, float falloff) = spot.FindCone();
        Assert.Equal(0.5f, cutoff, 4);
        Assert.Equal(MathF.Cos(20 * MathF.PI / 180), falloff, 4);

        // A falloff wider than the cutoff is taken as the cutoff, and the two never meet.
        (cutoff, falloff) = Make(", \"falloff_angle\": 90, \"cutoff_angle\": 60", "blunt").FindCone();
        Assert.True(falloff > cutoff);
        Assert.Equal(0.5f, falloff, 3);
    }

    [Fact]
    public void ALightThatShinesEveryWay_IsFullEverywhere()
    {
        // A cosine is never less than -1, so these put everything inside the full part.
        LightTag lamp = Make("");
        Assert.True(lamp.IsOmni);
        (float cutoff, float falloff) = lamp.FindCone();
        Assert.True(cutoff < falloff && falloff < -1);
    }

    [Fact]
    public void AnEffect_ABiped_AndWhatIsFixedToAnObject_CanEachNameALight()
    {
        Make(", \"flags\": [\"dont_light_own_object\"]", "beam");
        _level.Write("flash.effect", """{ "tag": "effect", "version": 1, "light": "beam.light" }""");
        _level.Write("guard.biped", """{ "tag": "biped", "version": 1, "flashlight": "beam.light" }""");
        _level.Write("post.scenery", """{ "tag": "scenery", "version": 1, "attachments": [{ "light": "beam.light", "marker": "top" }] }""");
        _level.Write("lift.device_machine", """{ "tag": "device_machine", "version": 1, "attachments": [{ "light": "beam.light" }] }""");
        _level.Write("truck.vehicle", """{ "tag": "vehicle", "version": 1, "attachments": [{ "light": "beam.light" }, { "light": "beam.light", "marker": "rear" }] }""");
        var beam = (LightTag)_level.FindTag("beam.light").Tag;
        Assert.Equal(LightFlags.DontLightOwnObject, beam.Flags);
        Assert.Same(beam, ((EffectTag)_level.FindTag("flash.effect").Tag).Light.Tag);
        Assert.Same(beam, ((BipedTag)_level.FindTag("guard.biped").Tag).Flashlight.Tag);
        ObjectAttachment fixedOn = Assert.Single(((SceneryTag)_level.FindTag("post.scenery").Tag).Attachments);
        Assert.Equal(("top", beam), (fixedOn.Marker, fixedOn.Light.Tag));
        Assert.Equal("", Assert.Single(((DeviceMachineTag)_level.FindTag("lift.device_machine").Tag).Attachments).Marker);
        Assert.Equal(2, ((VehicleTag)_level.FindTag("truck.vehicle").Tag).Attachments.Count);
    }

    [Fact]
    public void TheGame_HasAFlashlight_AFlashForItsShots_AndALightForItsExplosion()
    {
        var library = new TagLibrary(Path.Combine(Repository.Root, "tags"), TagTypes.Engine);
        var trooper = (BipedTag)library.Load("objects/characters/trooper/trooper.biped")!.Tag;
        Assert.False(trooper.Flashlight.Tag!.IsOmni);
        Assert.True(trooper.FlashlightTime > 0);
        Assert.True(((EffectTag)library.Load("effects/rifle_fire.effect")!.Tag).Light.Tag!.Duration > 0);
        Assert.True(((EffectTag)library.Load("effects/explosion.effect")!.Tag).Light.Tag!.Radius > 10);
        Assert.Single(((VehicleTag)library.Load("objects/vehicles/dropship/dropship.vehicle")!.Tag).Attachments);
    }

    [Fact]
    public void ASpotCanHaveAPatternInItsBeam_AndAnyLightAFlare()
    {
        var library = new TagLibrary(Path.Combine(Repository.Root, "tags"), TagTypes.Engine);
        var beam = (LightTag)library.Load("objects/characters/trooper/flashlight.light")!.Tag;
        Assert.NotNull(beam.FindGel());
        Assert.Equal(beam.FindGel()!.Width, beam.FindGel()!.Height);
        Assert.NotEmpty(beam.LensFlare.Tag!.Reflections);

        // The explosion's light shines every way: it has a flare, and no pattern.
        var blast = (LightTag)library.Load("effects/explosion.light")!.Tag;
        Assert.Null(blast.FindGel());
        Assert.NotNull(blast.LensFlare.Tag);

        // Nor does a light that names an image it cannot have: one that is too wide for a flat image, or whose image is missing.
        LightTag wide = Make($", \"cutoff_angle\": {LightTag.WidestGel + 1}, \"gel_map\": \"nothing.bitmap\"", "wide");
        Assert.Null(wide.FindGel());
        Assert.Null(Make(", \"cutoff_angle\": 30, \"gel_map\": \"nothing.bitmap\"", "lost").FindGel());
    }

    [Fact]
    public void AFlareOnASpot_ShowsOnlyFromInsideItsBeam()
    {
        // A spot pointing along x, full within 20° and gone past 60°.
        var spot = new LevelRenderer.ViewLight
        {
            Aim = System.Numerics.Vector3.UnitX,
            CosCutoff = 0.5f,
            CosFalloff = MathF.Cos(20 * MathF.PI / 180),
        };
        Assert.Equal(1, LevelRenderer.FindConeShare(spot, System.Numerics.Vector3.UnitX));
        Assert.Equal(0, LevelRenderer.FindConeShare(spot, -System.Numerics.Vector3.UnitX));
        Assert.Equal(0, LevelRenderer.FindConeShare(spot, System.Numerics.Vector3.UnitY));
        float between = LevelRenderer.FindConeShare(spot, System.Numerics.Vector3.Normalize(new System.Numerics.Vector3(1, 1, 0)));
        Assert.InRange(between, 0.01f, 0.99f);

        // One that shines every way shows from anywhere.
        (float cutoff, float falloff) = Make("", "every_way").FindCone();
        var lamp = new LevelRenderer.ViewLight { Aim = System.Numerics.Vector3.UnitY, CosCutoff = cutoff, CosFalloff = falloff };
        Assert.Equal(1, LevelRenderer.FindConeShare(lamp, -System.Numerics.Vector3.UnitY));
    }

    [Fact]
    public void TheBakedLightOnASurface_CanBeReadWhereADecalLies()
    {
        // The room's floor is in the sun in one place and in a wall's shade in another. A decal is tinted by what is read here.
        var library = new TagLibrary(Path.Combine(Repository.Root, "tags"), TagTypes.Engine);
        var structure = (StructureTag)((ScenarioTag)library.Load("levels/room/room.scenario")!.Tag).Structure.Tag!;
        var model = (ModelTag)structure.Model.Tag!;
        var probe = new LightProbe(model, structure.FindLightmap(model)!);
        System.Numerics.Vector3 sunlit = probe.FindAt(new(-2.9f, 0, 4.5f), System.Numerics.Vector3.UnitY)!.Value;
        System.Numerics.Vector3 shaded = probe.FindAt(new(0, 0, 7.2f), System.Numerics.Vector3.UnitY)!.Value;
        Assert.True(sunlit.Y > shaded.Y * 1.5f, $"sunlit {sunlit}, shaded {shaded}");

        // It agrees with what something standing there is lit by, and there is nothing to read in mid air.
        Assert.Equal(probe.FindLightUnder(new(-2.9f, 0.5f, 4.5f))!.Value.Y, sunlit.Y, 1);
        Assert.Null(probe.FindAt(new(-2.9f, 1.5f, 4.5f), System.Numerics.Vector3.UnitY));

        // A decal is drawn in that light pixel by pixel, so each of its corners is found on the image of it:
        // inside the image, and somewhere else for a corner somewhere else.
        Assert.True(probe.TryFindPlace(new(-2.9f, 0, 4.5f), System.Numerics.Vector3.UnitY, out System.Numerics.Vector2 one, out int page));
        Assert.True(probe.TryFindPlace(new(-2.4f, 0, 4.5f), System.Numerics.Vector3.UnitY, out System.Numerics.Vector2 other, out int otherPage));
        Assert.InRange(page, 0, structure.FindLightmap(model)!.Pages - 1);
        Assert.InRange(one.X, 0, 1);
        Assert.InRange(one.Y, 0, 1);
        Assert.True(page != otherPage || System.Numerics.Vector2.Distance(one, other) > 0.001f);
        Assert.False(probe.TryFindPlace(new(-2.9f, 1.5f, 4.5f), System.Numerics.Vector3.UnitY, out _, out int none));
        Assert.Equal(-1, none);
    }

    [Fact]
    public void OnlyASpotFlaggedForIt_IsStoppedByWhatIsInItsWay()
    {
        // The flag is Halo 3's. A light that shines every way cannot have it, and nor can a spot too wide to draw what it sees.
        Assert.True(Make(", \"flags\": [\"shadow_casting\"], \"cutoff_angle\": 30", "torch").CastsShadows);
        Assert.False(Make(", \"cutoff_angle\": 30", "plain").CastsShadows);
        Assert.False(Make(", \"flags\": [\"shadow_casting\"]", "lamp_all_round").CastsShadows);
        Assert.False(Make($", \"flags\": [\"shadow_casting\"], \"cutoff_angle\": {LightTag.WidestGel + 1}", "too_wide").CastsShadows);

        // The trooper's flashlight is one, and still does not light its holder.
        var library = new TagLibrary(Path.Combine(Repository.Root, "tags"), TagTypes.Engine);
        var beam = (LightTag)library.Load("objects/characters/trooper/flashlight.light")!.Tag;
        Assert.True(beam.CastsShadows);
        Assert.Equal(LightFlags.DontLightOwnObject | LightFlags.ShadowCasting, beam.Flags);
    }

    [Fact]
    public void ALightsThreeLines_AreSquareToEachOther_WhateverItIsGiven()
    {
        // Pointing level, with up given roughly: the lines come out exact.
        var aim = new System.Numerics.Vector3(0, 0, -3);
        var rise = new System.Numerics.Vector3(0.2f, 1, -0.4f);
        LevelRenderer.FindLightLines(ref aim, ref rise, out System.Numerics.Vector3 side);
        Assert.Equal(1, aim.Length(), 5);
        Assert.Equal(1, side.Length(), 5);
        Assert.Equal(1, rise.Length(), 5);
        Assert.Equal(0, System.Numerics.Vector3.Dot(aim, side), 5);
        Assert.Equal(0, System.Numerics.Vector3.Dot(aim, rise), 5);
        Assert.Equal(0, System.Numerics.Vector3.Dot(side, rise), 5);
        Assert.True(rise.Y > 0.9f);

        // Looking the way the camera does, right is to the right.
        Assert.True(side.X > 0.9f);

        // Pointing straight along what it was told is up, it still gets a right and a top.
        aim = System.Numerics.Vector3.UnitY;
        rise = System.Numerics.Vector3.UnitY;
        LevelRenderer.FindLightLines(ref aim, ref rise, out side);
        Assert.Equal(1, side.Length(), 5);
        Assert.Equal(0, System.Numerics.Vector3.Dot(aim, rise), 5);
    }

    [Fact]
    public void EachLightThatIsStopped_HasAQuarterOfTheImageToItself()
    {
        var seen = new HashSet<(float, float)>();
        for (int square = 0; square < LevelRenderer.MaxShadowLights; square++)
        {
            Microsoft.Xna.Framework.Vector4 at = LevelRenderer.FindLightSquare(square);
            Assert.Equal((0.25f, 0.25f), (at.Z, at.W));
            Assert.InRange(at.X - at.Z, 0, 0.5f);
            Assert.InRange(at.Y - at.W, 0, 0.5f);
            Assert.True(seen.Add((at.X, at.Y)));
        }
    }

    [Fact]
    public void TheEnginesOwnShader_IsBuiltIntoIt()
    {
        // The compiled shader is kept in the repository and carried in the engine, so nothing needs the compiler to run.
        using Stream? shader = typeof(LevelRenderer).Assembly.GetManifestResourceStream("Shaders.Lights");
        Assert.NotNull(shader);
        Assert.True(shader.Length > 1000);

        // And it is the one made from the source beside it: both are there, and the compiled one is not older.
        string folder = Path.Combine(Repository.Root, "src", "Engine.Core", "Shaders");
        Assert.True(File.Exists(Path.Combine(folder, "Lights.fx")));
        Assert.Equal(new FileInfo(Path.Combine(folder, "Lights.mgfxo")).Length, shader.Length);

        // So is the one that draws every surface, and the fog rules all of them share are beside them.
        using Stream? surface = typeof(LevelRenderer).Assembly.GetManifestResourceStream("Shaders.Surface");
        Assert.NotNull(surface);
        Assert.Equal(new FileInfo(Path.Combine(folder, "Surface.mgfxo")).Length, surface.Length);
        Assert.True(File.Exists(Path.Combine(folder, "Fog.fxh")));

        // And the one that smears the sun's light outward.
        using Stream? beams = typeof(LevelRenderer).Assembly.GetManifestResourceStream("Shaders.Beams");
        Assert.NotNull(beams);
        Assert.Equal(new FileInfo(Path.Combine(folder, "Beams.mgfxo")).Length, beams.Length);
    }
}

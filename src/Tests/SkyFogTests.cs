using System.Numerics;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// The fog a sky tag describes: where it starts, how thick it gets, and how the fog
/// out of doors gives way to the fog indoors. Drawing it is not tested here.
/// </summary>
public sealed class SkyFogTests : IDisposable
{
    private readonly TestLevel _level = new();

    public void Dispose() => _level.Dispose();

    [Fact]
    public void Fog_HidesNothingNear_AndThickensEvenlyToItsOpaqueDistance()
    {
        var fog = new SkyFog(new Vector3(0.5f), 1, 10, 110);
        Assert.True(fog.IsOn);
        Assert.Equal(0, fog.FindShare(0));
        Assert.Equal(0, fog.FindShare(10));
        Assert.Equal(0.5f, fog.FindShare(60), 4);
        Assert.Equal(1, fog.FindShare(110));
        Assert.Equal(1, fog.FindShare(500));
        Assert.Equal(110, fog.End);
    }

    [Fact]
    public void AMaximumDensity_IsHowMuchIsHiddenAtTheOpaqueDistance()
    {
        // Half of what is 110 m away is hidden. Past that it goes on thickening, which Halo's does not.
        var fog = new SkyFog(new Vector3(0.5f), 0.5f, 10, 110);
        Assert.Equal(0.25f, fog.FindShare(60), 4);
        Assert.Equal(0.5f, fog.FindShare(110), 4);
        Assert.Equal(210, fog.End, 3);
        Assert.Equal(1, fog.FindShare(210), 4);
    }

    [Theory]
    [InlineData(0, 10, 110)]
    [InlineData(1, 0, 0)]
    [InlineData(1, 50, 50)]
    [InlineData(1, 80, 20)]
    public void NoDensity_OrNoDistance_IsNoFog(float density, float start, float opaque)
    {
        var fog = new SkyFog(Vector3.One, density, start, opaque);
        Assert.False(fog.IsOn);
        Assert.Equal(0, fog.FindShare(1000));
        Assert.Equal(float.MaxValue, fog.End);
    }

    [Fact]
    public void BetweenIndoorsAndOut_EachPartOfTheFogIsBetweenTheTwo()
    {
        var outdoor = new SkyFog(new Vector3(1, 0, 0), 1, 10, 200);
        var indoor = new SkyFog(new Vector3(0, 0, 1), 0.5f, 4, 40);
        Assert.Equal(outdoor, SkyFog.Blend(outdoor, indoor, 0));
        Assert.Equal(indoor, SkyFog.Blend(outdoor, indoor, 1));
        Assert.Equal(new SkyFog(new Vector3(0.5f, 0, 0.5f), 0.75f, 7, 120), SkyFog.Blend(outdoor, indoor, 0.5f));

        // A share outside 0 to 1 is all one or all the other.
        Assert.Equal(indoor, SkyFog.Blend(outdoor, indoor, 3));
    }

    [Fact]
    public void WhereOneOfTheTwoIsNoFog_TheOtherThinsAwayToNothing()
    {
        var outdoor = new SkyFog(new Vector3(1, 0, 0), 0.8f, 10, 200);
        SkyFog half = SkyFog.Blend(outdoor, default, 0.5f);
        Assert.Equal(new SkyFog(new Vector3(1, 0, 0), 0.4f, 10, 200), half);
        Assert.True(half.FindShare(200) < outdoor.FindShare(200));
        Assert.False(SkyFog.Blend(outdoor, default, 1).IsOn);

        // The same the other way round, and nothing at all from two of nothing.
        Assert.Equal(0.4f, SkyFog.Blend(default, outdoor, 0.5f).Density, 4);
        Assert.False(SkyFog.Blend(default, default, 0.5f).IsOn);
    }

    [Fact]
    public void ASkyTag_SaysWhatItsFogIs_AndNamesTheModelThatIsSeen()
    {
        _level.Write("dome.model", """{ "tag": "model", "version": 1 }""");
        _level.Write("dusk.sky", """
            {
              "tag": "sky", "version": 1, "model": "dome.model",
              "outdoor_fog_color": [0.9, 0.5, 0.3], "outdoor_fog_maximum_density": 0.75,
              "outdoor_fog_start_distance": 5, "outdoor_fog_opaque_distance": 150,
              "indoor_fog_color": [0.2, 0.2, 0.3], "indoor_fog_maximum_density": 2,
              "indoor_fog_start_distance": 1, "indoor_fog_opaque_distance": 30
            }
            """);
        var sky = (SkyTag)_level.FindTag("dusk.sky").Tag;
        Assert.Same(_level.FindTag("dome.model").Tag, sky.Model.Tag);
        Assert.Equal(new SkyFog(new Vector3(0.9f, 0.5f, 0.3f), 0.75f, 5, 150), SkyFog.Outdoor(sky));

        // A density over 1 is 1.
        Assert.Equal(new SkyFog(new Vector3(0.2f, 0.2f, 0.3f), 1, 1, 30), SkyFog.Indoor(sky));
    }

    [Fact]
    public void ASkyThatSaysNothingAboutFog_HasNone_AndNoModel()
    {
        _level.Write("plain.sky", """{ "tag": "sky", "version": 1 }""");
        var sky = (SkyTag)_level.FindTag("plain.sky").Tag;
        Assert.Null(sky.Model.Tag);
        Assert.False(SkyFog.Outdoor(sky).IsOn);
        Assert.False(SkyFog.Indoor(sky).IsOn);
    }

    [Fact]
    public void ALevelPlaysTheSame_WhateverItsSkyLooksLike()
    {
        // Neither the fog nor the model is anything the game reads: the same level with and without ends the same.
        _level.Write("dome.model", """{ "tag": "model", "version": 1 }""");
        _level.Write("clear.sky", """{ "tag": "sky", "version": 1 }""");
        _level.Write("thick.sky", """
            { "tag": "sky", "version": 1, "model": "dome.model", "outdoor_fog_maximum_density": 1, "outdoor_fog_opaque_distance": 20 }
            """);
        _level.Write("player.biped", """{ "tag": "biped", "version": 1 }""");
        _level.AddFloor();
        _level.Place("crates", "box.crate", new Vector3(2, 4, 2));
        _level.SetPlayer("player.biped", Vector3.Zero);
        ulong[] ends = new ulong[2];
        string[] skies = ["clear.sky", "thick.sky"];
        for (int i = 0; i < 2; i++)
        {
            _level.Set("sky", _level.Field("sky").MakeReference(_level.FindTag(skies[i])));
            World world = _level.Start();
            for (int tick = 0; tick < 120; tick++)
            {
                world.Update(PlayerInput.From(new Vector2(0, 1), 0, 0, PlayerButtons.None));
            }

            ends[i] = StateOf(world);
        }

        Assert.Equal(ends[0], ends[1]);
    }

    // ---- The flare round a light in the sky ----

    private LensFlareTag MakeFlare(string extra = "")
    {
        _level.Write("glare.lens_flare", $$"""
            {
              "tag": "lens_flare", "version": 1{{extra}},
              "reflections": [
                { "position": 0, "radius": [0.1, 0.1], "brightness": [0.5, 0.5], "tint_color": [1, 0.5, 0] },
                { "position": 1, "radius": [0.05, 0.25], "radius_scaled_by": "distance_from_center", "brightness": [0, 1], "brightness_scaled_by": "distance_from_center" },
                { "position": 2, "radius": [0.02, 0.02] }
              ]
            }
            """);
        return (LensFlareTag)_level.FindTag("glare.lens_flare").Tag;
    }

    [Fact]
    public void AFlaresShapes_LieAlongTheLineFromItsLightThroughTheMiddle()
    {
        var spots = new FlareSpot[LensFlareTag.MaxReflections];
        var light = new Vector2(0.6f, 0.8f);
        Assert.Equal(3, MakeFlare().FindSpots(light, 2, 1, spots));

        // On the light, in the middle, and as far past the middle as the light is short of it.
        Assert.Equal(light, spots[0].Center);
        Assert.Equal(Vector2.Zero, spots[1].Center);
        Assert.Equal(-light, spots[2].Center, (a, b) => Vector2.Distance(a, b) < 1e-5f);

        // A tenth of the picture's height is 0.2 of the 2 it is tall, and half that across a picture twice as wide.
        Assert.Equal(new Vector2(0.1f, 0.2f), spots[0].HalfSize);
        Assert.Equal(new Vector3(0.5f, 0.25f, 0), spots[0].Color);

        // The light is as far out as the edge, so what goes by that is at the far end of its range.
        Assert.Equal(0.5f, spots[1].HalfSize.Y, 4);
        Assert.Equal(Vector3.One, spots[1].Color);
    }

    [Fact]
    public void InTheMiddle_WhatGoesByDistanceIsAtTheNearEndOfItsRange_AndAHiddenLightDimsEveryShape()
    {
        var spots = new FlareSpot[LensFlareTag.MaxReflections];
        LensFlareTag flare = MakeFlare();
        flare.FindSpots(Vector2.Zero, 1, 1, spots);
        Assert.Equal(0.1f, spots[1].HalfSize.Y, 4);
        Assert.Equal(Vector3.Zero, spots[1].Color);

        flare.FindSpots(Vector2.Zero, 1, 0.5f, spots);
        Assert.Equal(new Vector3(0.25f, 0.125f, 0), spots[0].Color);
        flare.FindSpots(Vector2.Zero, 1, 0, spots);
        Assert.Equal(Vector3.Zero, spots[0].Color);
    }

    [Fact]
    public void OnlyTheFirstShape_IsStretchedByTheFlaresScales()
    {
        var spots = new FlareSpot[LensFlareTag.MaxReflections];
        MakeFlare(", \"horizontal_scale\": 3, \"vertical_scale\": 0").FindSpots(Vector2.Zero, 1, 1, spots);
        Assert.Equal(new Vector2(0.6f, 0.2f), spots[0].HalfSize, (a, b) => Vector2.Distance(a, b) < 1e-5f);
        Assert.Equal(new Vector2(0.04f, 0.04f), spots[2].HalfSize, (a, b) => Vector2.Distance(a, b) < 1e-5f);
    }

    // ---- A sky that moves ----

    [Fact]
    public void TheAfternoonSky_PlaysItsClipOnceInItsPeriod_AndGoesRoundAgain()
    {
        var library = new TagLibrary(Path.Combine(Repository.Root, "tags"), TagTypes.Engine);
        var sky = (SkyTag)library.Load("sky/afternoon.sky")!.Tag;
        float period = sky.Animations[0].Period;
        (AnimationGraphTag graph, int animation, float seconds) = sky.FindPlaying(0)!.Value;
        float length = graph.GetDuration(animation);
        Assert.Equal((0, 0f), (animation, seconds));
        Assert.True(length > 0);

        // Halfway through its period it is halfway through its clip, however long the clip was made.
        Assert.Equal(length / 2, sky.FindPlaying(period / 2)!.Value.Seconds, 3);
        Assert.Equal(length / 4, sky.FindPlaying(period * 3.25f)!.Value.Seconds, 3);

        // Its model has the bones the clip moves, and a light with a flare.
        Assert.True(sky.Model.Tag!.HasSkeleton);
        Assert.NotNull(sky.Lights[0].LensFlare.Tag);
    }

    [Fact]
    public void ASkyWithNoClip_OrNoPeriod_IsStill()
    {
        _level.Write("plain.sky", """{ "tag": "sky", "version": 1, "animations": [{ "animation_index": 0, "period": 60 }] }""");
        Assert.Null(((SkyTag)_level.FindTag("plain.sky").Tag).FindPlaying(10));
    }

    // ---- Fog under a plane ----

    [Theory]
    [InlineData(1f)]
    [InlineData(0.6f)]
    public void TheSheetsOfAFog_HideEvenlyMoreWithDepth_UpToItsMaximumDensity(float density)
    {
        _level.Write("mist.fog", $$"""{ "tag": "fog", "version": 1, "maximum_density": {{density.ToString(System.Globalization.CultureInfo.InvariantCulture)}} }""");
        var fog = (FogTag)_level.FindTag("mist.fog").Tag;
        float seen = 1;
        for (int layer = 1; layer <= FogTag.Layers; layer++)
        {
            // What is left to see through each sheet in turn.
            seen *= 1 - fog.FindLayerAlpha(layer);
            Assert.Equal(density * layer / FogTag.Layers, 1 - seen, 4);
        }

        // Someone inside it sees by its distance, from no fog close up.
        Assert.Equal((density, 0f, 30f), (fog.Inside.Density, fog.Inside.Start, fog.Inside.Opaque));
    }

    [Fact]
    public void AFogPlane_HasFogUnderIt_WithinItsSides_HoweverItIsTurned()
    {
        _level.Write("mist.fog", """{ "tag": "fog", "version": 1 }""");
        _level.AddElement("fog_planes", ("position", new Vector3(10, 2, 0)), ("width", 4f), ("length", 20f), ("rotation", new Vector3(90, 0, 0)));
        FogPlane plane = _level.Scenario.FogPlanes[0];

        // Turned a quarter round, its long side lies along X.
        Assert.True(plane.IsOver(new Vector3(18, 1, 0)));
        Assert.True(plane.IsOver(new Vector3(2, -50, 1.5f)));
        Assert.False(plane.IsOver(new Vector3(18, 2.5f, 0)));
        Assert.False(plane.IsOver(new Vector3(10, 1, 3)));
        Assert.False(plane.IsOver(new Vector3(21, 1, 0)));
        for (int corner = 0; corner < 4; corner++)
        {
            Vector3 at = plane.FindCorner(corner);
            Assert.Equal((10f, 2f, 2f), (MathF.Abs(at.X - 10), at.Y, MathF.Abs(at.Z)), (a, b) =>
                MathF.Abs(a.Item1 - b.Item1) < 1e-4f && a.Item2 == b.Item2 && MathF.Abs(a.Item3 - b.Item3) < 1e-4f);
        }
    }

    /// <summary>Where everything is, without the part of a checksum that says which level it is.</summary>
    private static ulong StateOf(World world)
    {
        var hash = default(HashCode);
        foreach (Engine.Core.Simulation.DatumHandle handle in world.Objects)
        {
            hash.Add(world.Objects.Get(handle).Position);
            hash.Add(world.Objects.Get(handle).Rotation);
        }

        return (ulong)hash.ToHashCode();
    }
}

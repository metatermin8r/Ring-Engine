using System.Numerics;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// Weather: where its particles are, how many there are and how much of each shows.
/// Drawing them is not tested here.
/// </summary>
public sealed class WeatherTests : IDisposable
{
    private readonly TestLevel _level = new();

    public void Dispose() => _level.Dispose();

    private WeatherParticleSystemTag Make(string types, string name = "storm")
    {
        _level.Write(name + ".weather_particle_system", $$"""{ "tag": "weather_particle_system", "version": 1, "particle_types": [{{types}}] }""");
        return (WeatherParticleSystemTag)_level.FindTag(name + ".weather_particle_system").Tag;
    }

    [Fact]
    public void AParticle_IsAlwaysInTheCubeOfAirRoundTheCamera()
    {
        var start = new Vector3(3, 7, 11);
        var velocity = new Vector3(2, -9, 1);
        foreach (Vector3 camera in (Vector3[])[Vector3.Zero, new(500, -40, 2000), new(-123.4f, 55, -9)])
        {
            for (float seconds = 0; seconds < 100; seconds += 3.7f)
            {
                Vector3 place = WeatherParticleSystemTag.FindPlace(start, velocity, seconds, camera, 20);
                Vector3 from = place - camera;
                Assert.InRange(from.X, -20, 20);
                Assert.InRange(from.Y, -20, 20);
                Assert.InRange(from.Z, -20, 20);
            }
        }
    }

    [Fact]
    public void AParticle_StaysWhereItIsInTheLevel_WhenOnlyTheCameraMoves()
    {
        // It is in the level, not stuck to the camera: a step by the camera leaves it where it was, unless it
        // has gone out of one side of the cube, when it comes back in by the other, a whole cube away.
        var start = new Vector3(3, 7, 11);
        Vector3 before = WeatherParticleSystemTag.FindPlace(start, Vector3.Zero, 0, new Vector3(0, 0, 0), 20);
        Vector3 after = WeatherParticleSystemTag.FindPlace(start, Vector3.Zero, 0, new Vector3(0.5f, 0, 0), 20);
        Assert.Equal(before, after, (a, b) => Vector3.Distance(a, b) < 1e-4f);

        Vector3 far = WeatherParticleSystemTag.FindPlace(start, Vector3.Zero, 0, new Vector3(30, 0, 0), 20);
        Assert.Equal(before + new Vector3(40, 0, 0), far, (a, b) => Vector3.Distance(a, b) < 1e-3f);
    }

    [Fact]
    public void AParticle_FallsAtItsSpeed_AndComesBackInAtTheTop()
    {
        var start = new Vector3(20, 39, 20);
        var velocity = new Vector3(0, -10, 0);
        Vector3 first = WeatherParticleSystemTag.FindPlace(start, velocity, 0, Vector3.Zero, 20);
        Vector3 later = WeatherParticleSystemTag.FindPlace(start, velocity, 1, Vector3.Zero, 20);
        Assert.Equal(first.Y - 10, later.Y, 3);

        // Four seconds and forty meters on, it is back where it began.
        Assert.Equal(first, WeatherParticleSystemTag.FindPlace(start, velocity, 4, Vector3.Zero, 20), (a, b) => Vector3.Distance(a, b) < 1e-3f);
    }

    [Fact]
    public void HowMuchOfOneShows_GoesByItsDistance_AndItsHeight()
    {
        WeatherParticleType kind = Make("""
            {
              "fade_in_start_distance": 1, "fade_in_end_distance": 3, "fade_out_start_distance": 10, "fade_out_end_distance": 20,
              "fade_in_start_height": 0, "fade_in_end_height": 2, "fade_out_start_height": 50, "fade_out_end_height": 60
            }
            """).ParticleTypes[0];
        Assert.Equal(0, kind.FindShown(0.5f, 10));
        Assert.Equal(0.5f, kind.FindShown(2, 10), 4);
        Assert.Equal(1, kind.FindShown(5, 10));
        Assert.Equal(0.5f, kind.FindShown(15, 10), 4);
        Assert.Equal(0, kind.FindShown(25, 10));

        // Too low or too high, none of it.
        Assert.Equal(0, kind.FindShown(5, -1));
        Assert.Equal(0.5f, kind.FindShown(5, 1), 4);
        Assert.Equal(0.5f, kind.FindShown(5, 55), 4);
        Assert.Equal(0, kind.FindShown(5, 61));
    }

    [Fact]
    public void HowManyThereAre_GoesByDensity_AndTheKindsShareTheRoom()
    {
        // A cube 10 m each way holds 1,000 cubic meters.
        WeatherParticleSystemTag weather = Make("""
            { "fade_out_end_distance": 5, "particle_count": [0.5, 0.5] },
            { "fade_out_end_distance": 5, "particle_count": [5, 5] },
            { "fade_out_end_distance": 5, "particle_count": [1, 1] }
            """);
        Assert.Equal(500, weather.FindCount(0, 0));

        // The second wants 5,000 and gets what is left. The third gets none.
        Assert.Equal(WeatherParticleSystemTag.MaxParticles - 500, weather.FindCount(1, 500));
        Assert.Equal(0, weather.FindCount(2, WeatherParticleSystemTag.MaxParticles));
    }

    private WindTag MakeWind(string fields)
    {
        _level.Write("gale.wind", $$"""{ "tag": "wind", "version": 1, {{fields}} }""");
        return (WindTag)_level.FindTag("gale.wind").Tag;
    }

    [Fact]
    public void AWind_GustsBetweenItsTwoSpeeds_AlongTheWayItBlows()
    {
        // North is -Z. It blows between 2 and 6 m/s, with nothing to swing it.
        WindTag wind = MakeWind("\"velocity\": [2, 6]");
        Assert.Equal(4, wind.MeanSpeed);
        float slowest = float.MaxValue, fastest = 0;
        for (float seconds = 0; seconds < 14; seconds += 0.1f)
        {
            Vector3 now = wind.Find(0, 1, seconds).Now;
            Assert.Equal(0, now.X, 4);
            Assert.Equal(0, now.Y, 4);
            (slowest, fastest) = (MathF.Min(slowest, -now.Z), MathF.Max(fastest, -now.Z));
        }

        Assert.Equal(2, slowest, 1);
        Assert.Equal(6, fastest, 1);

        // Twice as strong, twice as fast.
        Assert.Equal(wind.Find(0, 1, 3).Now * 2, wind.Find(0, 2, 3).Now, (a, b) => Vector3.Distance(a, b) < 1e-4f);
    }

    [Fact]
    public void HowFarAWindHasCarriedSomething_IsHowItHasBlownSinceTheStart()
    {
        // Wherever it is carried to, the next small step is the wind's speed now times the step.
        WindTag wind = MakeWind("\"velocity\": [1, 5], \"variation_area_yaw\": 80, \"variation_area_pitch\": 20");
        Assert.Equal(Vector3.Zero, wind.Find(30, 1, 0).Carried);
        for (float seconds = 0; seconds < 30; seconds += 1.3f)
        {
            const float Step = 0.001f;
            Vector3 moved = wind.Find(30, 1, seconds + Step).Carried - wind.Find(30, 1, seconds - Step).Carried;
            Assert.Equal(wind.Find(30, 1, seconds).Now, moved / (2 * Step), (a, b) => Vector3.Distance(a, b) < 0.02f);
        }

        // It swings to either side of the way it blows, and up and down, and comes back.
        Assert.Contains(Enumerable.Range(0, 110).Select(i => wind.Find(0, 1, i * 0.1f).Now.X), across => across > 1);
        Assert.Contains(Enumerable.Range(0, 110).Select(i => wind.Find(0, 1, i * 0.1f).Now.X), across => across < -1);
        Assert.Contains(Enumerable.Range(0, 50).Select(i => wind.Find(0, 1, i * 0.1f).Now.Y), up => up > 0.3f);
    }

    [Fact]
    public void AParticleThatFliesOnItsOwn_GoesRoundALoop_AndOneThatDoesNotStaysPut()
    {
        WeatherParticleType still = Make("{ }").ParticleTypes[0];
        Assert.Equal(Vector3.Zero, still.FindWander(5, 0.3f, 2));

        // Pushed at 8 m/s² and turning once a second, it swings about 0.2 m: 8 over the square of 2 pi.
        WeatherParticleType insect = Make("""{ "acceleration_magnitude": [8, 8], "acceleration_turning_rate": 1 }""", "swarm").ParticleTypes[0];
        float furthest = 0;
        for (float seconds = 0; seconds < 20; seconds += 0.05f)
        {
            furthest = MathF.Max(furthest, MathF.Abs(insect.FindWander(8, 0.3f, seconds).X));
        }

        Assert.Equal(8 / (MathF.Tau * MathF.Tau), furthest, 2);
        Assert.Equal(Vector3.Zero, insect.FindWander(0, 0.3f, 2));
        Assert.NotEqual(insect.FindWander(8, 0.3f, 2), insect.FindWander(8, 0.6f, 2));
    }

    [Fact]
    public void ALevel_NamesItsWeather_AndItsWind()
    {
        Make("""{ "name": "flake" }""");
        _level.Set("weather", _level.Field("weather").MakeReference(_level.FindTag("storm.weather_particle_system")));
        _level.Set("wind_direction", 90f);
        _level.Set("wind_magnitude", 2.5f);
        ScenarioTag scenario = _level.Scenario;
        Assert.Equal("flake", scenario.Weather.Tag!.ParticleTypes[0].Name);
        Assert.Equal((90f, 2.5f), (scenario.WindDirection, scenario.WindMagnitude));
    }

    [Fact]
    public void TheRepositorysSnowAndRain_FitInTheRoomThereIs()
    {
        var library = new TagLibrary(Path.Combine(Repository.Root, "tags"), TagTypes.Engine);
        foreach (string name in (string[])["sky/snow", "sky/rain"])
        {
            var weather = (WeatherParticleSystemTag)library.Load(name + ".weather_particle_system")!.Tag;
            int count = weather.FindCount(0, 0);
            Assert.InRange(count, 500, WeatherParticleSystemTag.MaxParticles);
        }
    }
}

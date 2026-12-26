using System.Numerics;

namespace Engine.Core.Tags;

/// <summary>Which way a weather particle's image is turned. Halo has more of these.</summary>
public enum WeatherRenderMode
{
    /// <summary>Flat to the camera, as wide as it is tall: a snowflake.</summary>
    ScreenFacing,
    /// <summary>Drawn out along the way it is going, as long as it travels in one frame of film: a streak of rain.</summary>
    ParallelToDirection,
}

/// <summary>One kind of particle in a weather system. The fields are Halo's, but for how fast it falls.</summary>
public sealed class WeatherParticleType : TagStruct
{
    [TagField("What it is called. Only for whoever edits this.")]
    public string Name { get; private set; } = "";

    [TagField("Nearer the camera than this, none are seen.", Unit = "m", Min = 0, Max = 1000)]
    public float FadeInStartDistance { get; private set; } = 0.5f;

    [TagField("From here outward they are seen in full.", Unit = "m", Min = 0, Max = 1000)]
    public float FadeInEndDistance { get; private set; } = 2;

    [TagField("From here outward they start to fade.", Unit = "m", Min = 0, Max = 1000)]
    public float FadeOutStartDistance { get; private set; } = 14;

    [TagField("Further than this, none are seen. Particles are only kept this near the camera, so it also sets how many there are room for.", Unit = "m", Min = 0.5f, Max = 1000)]
    public float FadeOutEndDistance { get; private set; } = 20;

    [TagField("Below this height in the level, none are seen.", Unit = "m", Min = -10_000, Max = 10_000)]
    public float FadeInStartHeight { get; private set; } = -1000;

    [TagField("From this height up they are seen in full.", Unit = "m", Min = -10_000, Max = 10_000)]
    public float FadeInEndHeight { get; private set; } = -1000;

    [TagField("From this height up they start to fade.", Unit = "m", Min = -10_000, Max = 10_000)]
    public float FadeOutStartHeight { get; private set; } = 1000;

    [TagField("Above this height, none are seen.", Unit = "m", Min = -10_000, Max = 10_000)]
    public float FadeOutEndHeight { get; private set; } = 1000;

    [TagField("How many there are in each cubic meter of air. The first number is used. All the kinds in one system share room for 2,048.", Min = 0, Max = 100)]
    public TagBounds ParticleCount { get; private set; } = new(0.02f, 0.02f);

    [TagField("How fast each falls, picked between the two. Halo gets this from a point physics tag: how heavy a particle is, and how the air slows it.", Unit = "m/s", Min = -100, Max = 100)]
    public TagBounds FallSpeed { get; private set; } = new(1, 1.5f);

    [TagField("How hard each pushes itself about, picked between the two, for particles that fly on their own such as insects. 0 for ones that only fall and drift.", Unit = "m/s²", Min = 0, Max = 100)]
    public TagBounds AccelerationMagnitude { get; private set; }

    [TagField("How often such a particle turns: about this many times a second. In Halo this is a share of a turn each frame, so it depends on how fast the picture is drawn. Ours does not.", Min = 0, Max = 10)]
    public float AccelerationTurningRate { get; private set; }

    [TagField("How big each is, picked between the two.", Unit = "m", Min = 0.001f, Max = 10)]
    public TagBounds ParticleRadius { get; private set; } = new(0.02f, 0.03f);

    /// <summary>
    /// How far a particle that flies on its own is from where it would otherwise be: a
    /// loop it goes round and round, bigger the harder it pushes and the less often it turns.
    /// </summary>
    /// <param name="push">How hard this one pushes, in meters a second squared.</param>
    /// <param name="phase">A number from 0 to 1 that is this particle's own, so that no two keep step.</param>
    public Vector3 FindWander(float push, float phase, float seconds)
    {
        if (push <= 0 || AccelerationTurningRate <= 0)
        {
            return Vector3.Zero;
        }

        // Something pushed back and forth this hard, this often, swings this far.
        float rate = MathF.Tau * AccelerationTurningRate;
        float reach = push / (rate * rate);
        float turn = phase * MathF.Tau;
        return new Vector3(
            MathF.Sin(rate * seconds + turn), 0.5f * MathF.Sin(0.8f * rate * seconds + turn * 3), MathF.Sin(1.3f * rate * seconds + turn * 7)) * reach;
    }

    [TagField("Each is a color picked between this one and the next.")]
    public TagColor ColorLowerBound { get; private set; } = new(1, 1, 1);

    [TagField("The other end of the range of colors.")]
    public TagColor ColorUpperBound { get; private set; } = new(1, 1, 1);

    [TagField("How solid each is, picked between the two. Halo keeps this as the alpha of its two colors.", Min = 0, Max = 1)]
    public TagBounds Opacity { get; private set; } = new(0.8f, 1);

    [TagField("Its image. With none it is a round dot that is soft at the edge.")]
    public TagReference<BitmapTag> SpriteBitmap { get; private set; }

    [TagField("Which way its image is turned.")]
    public WeatherRenderMode RenderMode { get; private set; }

    [TagField("How it is mixed with what is behind it: alpha_blend for snow or rain, add for sparks. multiply is drawn as alpha_blend.")]
    public DecalBlend FramebufferBlendFunction { get; private set; }

    /// <summary>
    /// How much of a particle shows, from 0 to 1, by how far it is from the camera and
    /// how high it is in the level: none too near or too far, or too low or too high.
    /// </summary>
    public float FindShown(float distance, float height) =>
        Ramp(distance, FadeInStartDistance, FadeInEndDistance) * (1 - Ramp(distance, FadeOutStartDistance, FadeOutEndDistance))
        * Ramp(height, FadeInStartHeight, FadeInEndHeight) * (1 - Ramp(height, FadeOutStartHeight, FadeOutEndHeight));

    private static float Ramp(float value, float from, float to) =>
        to > from ? Math.Clamp((value - from) / (to - from), 0, 1) : value >= to ? 1 : 0;
}

/// <summary>
/// Weather: rain, snow, drifting ash. This is Halo's tag of the same name. A level's
/// scenario names the one it has. It is only drawn, round the camera, and nothing in
/// the game knows it is there: Halo's depends on how fast the picture is drawn, so it
/// could not be part of the game there either.
/// </summary>
[Tag("weather_particle_system", 1, IsArt = true)]
public sealed class WeatherParticleSystemTag : Tag
{
    /// <summary>The most particles drawn at once, shared between a system's kinds. Halo's is 512.</summary>
    public const int MaxParticles = 2048;

    [TagField("The kinds of particle in it.", MaxCount = 8)]
    public TagBlock<WeatherParticleType> ParticleTypes { get; private set; } = TagBlock<WeatherParticleType>.Empty;

    /// <summary>
    /// How many particles of one kind there are: enough for its density in the cube of air
    /// kept round the camera, or what is left of the room there is.
    /// </summary>
    /// <param name="used">How many the kinds before it have taken.</param>
    public int FindCount(int type, int used)
    {
        WeatherParticleType kind = ParticleTypes[type];
        float side = kind.FadeOutEndDistance * 2;
        return Math.Clamp((int)MathF.Round(Math.Max(kind.ParticleCount.Min, 0) * side * side * side), 0, Math.Max(MaxParticles - used, 0));
    }

    /// <summary>
    /// Where a particle is now. Each drifts from where it began at its own steady speed.
    /// Only the cube of air round the camera is kept, and one that leaves by a side comes
    /// back in by the other. So the same particles follow the camera wherever it goes,
    /// and nothing about them has to be stored.
    /// </summary>
    /// <param name="start">Where it began, anywhere.</param>
    /// <param name="reach">Half the cube's side.</param>
    public static Vector3 FindPlace(Vector3 start, Vector3 velocity, float seconds, Vector3 camera, float reach)
    {
        Vector3 from = start + velocity * seconds - camera + new Vector3(reach);
        float side = reach * 2;
        return camera - new Vector3(reach) + new Vector3(Wrap(from.X, side), Wrap(from.Y, side), Wrap(from.Z, side));

        static float Wrap(float value, float side) => value - MathF.Floor(value / side) * side;
    }
}

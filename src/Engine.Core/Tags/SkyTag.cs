using System.Numerics;

namespace Engine.Core.Tags;

/// <summary>One light in the sky, such as the sun. It is so far away that its light falls the same way everywhere.</summary>
public sealed class SkyLight : TagStruct
{
    [TagField("Its color.")]
    public TagColor Color { get; private set; } = new(1, 1, 1);

    [TagField("How strong it is. At 1, a surface that faces it squarely shows its own colors as they are.", Min = 0, Max = 16)]
    public float Power { get; private set; } = 1;

    [TagField("Which way it lies: 0 is north, and more turns it to the left as seen from above.", Unit = "°", Min = -360, Max = 360)]
    public float Yaw { get; private set; }

    [TagField("How high it stands above the horizon. 90 is straight overhead.", Unit = "°", Min = -90, Max = 90)]
    public float Pitch { get; private set; } = 45;

    [TagField("How wide it looks from the ground. A wider light gives softer shadows: use more for an overcast sky.", Unit = "°", Min = 0, Max = 90)]
    public float Diameter { get; private set; } = 2;

    [TagField("The glare seen round it when it is in view, and the shapes that throws across the picture. With none, nothing is added.")]
    public TagReference<LensFlareTag> LensFlare { get; private set; }

    /// <summary>A line from the ground toward the light, one meter long.</summary>
    public Vector3 Direction => Vector3.Transform(
        -Vector3.UnitZ, Quaternion.CreateFromYawPitchRoll(Yaw * (MathF.PI / 180), Pitch * (MathF.PI / 180), 0));
}

/// <summary>A clip that the sky's model plays, over and over. The fields are Halo's.</summary>
public sealed class SkyAnimation : TagStruct
{
    [TagField("Which clip of the sky's animation graph, counting from 0.", Min = 0, Max = 10_000)]
    public int AnimationIndex { get; private set; }

    [TagField("How long the clip takes to play through once, however long it was made. 0 leaves the model still.", Unit = "s", Min = 0, Max = 100_000)]
    public float Period { get; private set; }
}

/// <summary>
/// What lights a level from above: the sun, and the glow of the sky itself. Tool's
/// lightmaps verb bakes a level's light from it, and everything that moves is lit by
/// it as it is drawn. It also has the sky that is seen, as a model, and the fog that
/// hides what is far away. The fields are those of Halo's sky tag.
/// </summary>
/// <remarks>
/// Halo keeps one ambient light for clusters that can see the sky and one for those
/// that cannot. A level here has no clusters, so the bake works out how much of the
/// sky each spot can see: the outdoor light is scaled by that, and the indoor light
/// is added everywhere.
/// </remarks>
[Tag("sky", 1, IsArt = true)]
public sealed class SkyTag : Tag
{
    /// <summary>The most lights a sky can have.</summary>
    public const int MaxLights = 8;

    [TagField("The sky that is seen: a model drawn round the camera, behind everything else. It is drawn as it is, with no light on it and no fog over it. With none, the background is one flat color.")]
    public TagReference<ModelTag> Model { get; private set; }

    [TagField("The clips that move the sky's model, such as clouds that drift.")]
    public TagReference<AnimationGraphTag> AnimationGraph { get; private set; }

    [TagField("Which clip the model plays, and how long it takes. Only the first is played.", MaxCount = 8)]
    public TagBlock<SkyAnimation> Animations { get; private set; } = TagBlock<SkyAnimation>.Empty;

    /// <summary>
    /// What the sky's model is playing at some time: its first clip, at the place in it
    /// that its period puts it. Nothing if it has no clip to play, which leaves the model at rest.
    /// </summary>
    /// <param name="seconds">How long the level has been running.</param>
    public (AnimationGraphTag Graph, int Animation, float Seconds)? FindPlaying(float seconds)
    {
        if (AnimationGraph.Tag is not AnimationGraphTag graph || Animations.Count == 0 || Animations[0].Period <= 0
            || (uint)Animations[0].AnimationIndex >= (uint)graph.Animations.Count)
        {
            return null;
        }

        // The clip's own length is stretched to the period, and it goes round again when the period is up.
        float through = seconds / Animations[0].Period;
        return (graph, Animations[0].AnimationIndex, (through - MathF.Floor(through)) * graph.GetDuration(Animations[0].AnimationIndex));
    }

    [TagField("The sun, and any other light in the sky. The first is the one that lights whatever moves.", MaxCount = MaxLights)]
    public TagBlock<SkyLight> Lights { get; private set; } = TagBlock<SkyLight>.Empty;

    [TagField("The color of the light that reaches everywhere, even where nothing else does.")]
    public TagColor IndoorAmbientColor { get; private set; } = new(1, 1, 1);

    [TagField("How strong that light is. It sets how dark the darkest corner can be.", Min = 0, Max = 16)]
    public float IndoorAmbientPower { get; private set; } = 0.02f;

    [TagField("The color of the light from the sky itself, which fills in shadows out of doors. Usually near the color of the sky.")]
    public TagColor OutdoorAmbientColor { get; private set; } = new(0.6f, 0.75f, 1);

    [TagField("How strong that light is, for a spot that can see the whole sky. Too much makes a level look flat.", Min = 0, Max = 16)]
    public float OutdoorAmbientPower { get; private set; } = 0.25f;

    [TagField("The color of the fog that hides what is far away, seen from under the open sky. Usually the color of the sky's edge.")]
    public TagColor OutdoorFogColor { get; private set; } = new(1, 1, 1);

    [TagField("How much of something the fog hides at the opaque distance: 1 for all of it. 0 for no fog out of doors.", Min = 0, Max = 1)]
    public float OutdoorFogMaximumDensity { get; private set; } = 1;

    [TagField("Nearer than this there is no fog.", Unit = "m", Min = 0, Max = 10_000)]
    public float OutdoorFogStartDistance { get; private set; }

    [TagField("How far away the fog is at its maximum density. 0 for no fog out of doors.", Unit = "m", Min = 0, Max = 10_000)]
    public float OutdoorFogOpaqueDistance { get; private set; }

    [TagField("The color of the fog seen from under a roof.")]
    public TagColor IndoorFogColor { get; private set; } = new(1, 1, 1);

    [TagField("How much of something the fog hides at the opaque distance, indoors. 0 for no fog indoors.", Min = 0, Max = 1)]
    public float IndoorFogMaximumDensity { get; private set; } = 1;

    [TagField("Nearer than this there is no fog, indoors.", Unit = "m", Min = 0, Max = 10_000)]
    public float IndoorFogStartDistance { get; private set; }

    [TagField("How far away the fog is at its maximum density, indoors. 0 for no fog indoors.", Unit = "m", Min = 0, Max = 10_000)]
    public float IndoorFogOpaqueDistance { get; private set; }
}

/// <summary>
/// Fog as plain numbers, for whatever draws with it. It hides nothing nearer than
/// <paramref name="Start"/>, and <paramref name="Density"/> of whatever is
/// <paramref name="Opaque"/> away, thickening evenly between the two.
/// </summary>
/// <remarks>
/// Past the opaque distance Halo's fog stays at its maximum density. This one goes on
/// thickening at the same rate until it hides everything, at <see cref="End"/>. The
/// two are the same for a density of 1. Stopping at less would take a shader of our own.
/// </remarks>
public readonly record struct SkyFog(Vector3 Color, float Density, float Start, float Opaque)
{
    /// <summary>False for no fog at all.</summary>
    public bool IsOn => Density > 0 && Opaque > Start;

    /// <summary>How far away the fog hides everything.</summary>
    public float End => IsOn ? Start + (Opaque - Start) / Density : float.MaxValue;

    /// <summary>How much of something this far away is hidden, from 0 to 1.</summary>
    public float FindShare(float distance) => IsOn ? Math.Clamp((distance - Start) / (End - Start), 0, 1) : 0;

    /// <summary>The fog a sky has for someone under the open sky.</summary>
    public static SkyFog Outdoor(SkyTag sky) => new(
        new Vector3(sky.OutdoorFogColor.Red, sky.OutdoorFogColor.Green, sky.OutdoorFogColor.Blue),
        Math.Clamp(sky.OutdoorFogMaximumDensity, 0, 1), sky.OutdoorFogStartDistance, sky.OutdoorFogOpaqueDistance);

    /// <summary>The fog a sky has for someone under a roof.</summary>
    public static SkyFog Indoor(SkyTag sky) => new(
        new Vector3(sky.IndoorFogColor.Red, sky.IndoorFogColor.Green, sky.IndoorFogColor.Blue),
        Math.Clamp(sky.IndoorFogMaximumDensity, 0, 1), sky.IndoorFogStartDistance, sky.IndoorFogOpaqueDistance);

    /// <summary>
    /// Part way between the fog out of doors and the fog indoors. Where one of the two
    /// is no fog, the other thins away to nothing and keeps its color and distances.
    /// </summary>
    /// <param name="indoorShare">0 for all outdoor, 1 for all indoor.</param>
    public static SkyFog Blend(SkyFog outdoor, SkyFog indoor, float indoorShare)
    {
        if (!outdoor.IsOn && !indoor.IsOn)
        {
            return default;
        }

        outdoor = outdoor.IsOn ? outdoor : indoor with { Density = 0 };
        indoor = indoor.IsOn ? indoor : outdoor with { Density = 0 };
        float share = Math.Clamp(indoorShare, 0, 1);
        return new SkyFog(
            Vector3.Lerp(outdoor.Color, indoor.Color, share), float.Lerp(outdoor.Density, indoor.Density, share),
            float.Lerp(outdoor.Start, indoor.Start, share), float.Lerp(outdoor.Opaque, indoor.Opaque, share));
    }
}

/// <summary>A sky's light as plain numbers, for whatever bakes or draws with it. A level with no sky gets a plain daylight.</summary>
/// <param name="Directions">For each light, a line from the ground toward it, one meter long.</param>
/// <param name="Colors">For each light, its color times its power.</param>
/// <param name="Diameters">For each light, how wide it looks, in degrees.</param>
/// <param name="Indoor">The light that reaches everywhere.</param>
/// <param name="Outdoor">The light from the whole sky.</param>
public sealed record SkySettings(Vector3[] Directions, Vector3[] Colors, float[] Diameters, Vector3 Indoor, Vector3 Outdoor)
{
    /// <summary>What a level with no sky of its own is lit by: a sun in the afternoon, and a blue sky.</summary>
    public static SkySettings Daylight { get; } = new(
        [Vector3.Normalize(new Vector3(0.5f, 1, 0.35f))], [new Vector3(1, 0.96f, 0.88f)], [2], new Vector3(0.02f), new Vector3(0.6f, 0.75f, 1) * 0.25f);

    public static SkySettings From(SkyTag? sky)
    {
        if (sky is null)
        {
            return Daylight;
        }

        var directions = new Vector3[sky.Lights.Count];
        var colors = new Vector3[sky.Lights.Count];
        var diameters = new float[sky.Lights.Count];
        for (int i = 0; i < sky.Lights.Count; i++)
        {
            SkyLight light = sky.Lights[i];
            directions[i] = light.Direction;
            colors[i] = new Vector3(light.Color.Red, light.Color.Green, light.Color.Blue) * MathF.Max(light.Power, 0);
            diameters[i] = Math.Clamp(light.Diameter, 0, 90);
        }

        return new SkySettings(
            directions, colors, diameters,
            new Vector3(sky.IndoorAmbientColor.Red, sky.IndoorAmbientColor.Green, sky.IndoorAmbientColor.Blue) * MathF.Max(sky.IndoorAmbientPower, 0),
            new Vector3(sky.OutdoorAmbientColor.Red, sky.OutdoorAmbientColor.Green, sky.OutdoorAmbientColor.Blue) * MathF.Max(sky.OutdoorAmbientPower, 0));
    }
}

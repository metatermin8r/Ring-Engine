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

    [TagField("A marker on the sky's model that the flare is drawn at, so that it goes where the model's clip takes it. With no name it is drawn where the light is. With the name of a marker the model does not have, it is not drawn at all, as in Halo.")]
    public string LensFlareMarkerName { get; private set; } = "";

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

    [TagField("The sky that is seen: a model drawn round the camera, behind everything else. It is drawn as it is, with no light on it and no fog over it. With none, the background is one flat color.", Group = "Looks")]
    public TagReference<ModelTag> Model { get; private set; }

    [TagField("The clips that move the sky's model, such as clouds that drift.", Group = "Looks")]
    public TagReference<AnimationGraphTag> AnimationGraph { get; private set; }

    [TagField("The clips the model plays, and how long each takes. All play at once: each moves the bones it has, over those before it.", MaxCount = 8, Group = "Looks")]
    public TagBlock<SkyAnimation> Animations { get; private set; } = TagBlock<SkyAnimation>.Empty;

    /// <summary>
    /// What one of the sky's animations is playing at some time: its clip, at the place in
    /// it that its period puts it. Nothing if it has no clip to play.
    /// </summary>
    /// <param name="seconds">How long the level has been running.</param>
    /// <param name="which">Which of the sky's animations.</param>
    public (AnimationGraphTag Graph, int Animation, float Seconds)? FindPlaying(float seconds, int which = 0)
    {
        if (AnimationGraph.Tag is not AnimationGraphTag graph || (uint)which >= (uint)Animations.Count || Animations[which].Period <= 0
            || (uint)Animations[which].AnimationIndex >= (uint)graph.Animations.Count)
        {
            return null;
        }

        // The clip's own length is stretched to the period, and it goes round again when the period is up.
        float through = seconds / Animations[which].Period;
        return (graph, Animations[which].AnimationIndex, (through - MathF.Floor(through)) * graph.GetDuration(Animations[which].AnimationIndex));
    }

    [TagField("The sun, and any other light in the sky. The first is the one that lights whatever moves.", MaxCount = MaxLights, Group = "Lights")]
    public TagBlock<SkyLight> Lights { get; private set; } = TagBlock<SkyLight>.Empty;

    [TagField("The color of the light that reaches everywhere, even where nothing else does.", Group = "Lights")]
    public TagColor IndoorAmbientColor { get; private set; } = new(1, 1, 1);

    [TagField("How strong that light is. It sets how dark the darkest corner can be.", Min = 0, Max = 16, Group = "Lights")]
    public float IndoorAmbientPower { get; private set; } = 0.02f;

    [TagField("The color of the light from the sky itself, which fills in shadows out of doors. Usually near the color of the sky.", Group = "Lights")]
    public TagColor OutdoorAmbientColor { get; private set; } = new(0.6f, 0.75f, 1);

    [TagField("How strong that light is, for a spot that can see the whole sky. Too much makes a level look flat.", Min = 0, Max = 16, Group = "Lights")]
    public float OutdoorAmbientPower { get; private set; } = 0.25f;

    [TagField("The color of the fog that hides what is far away, seen from under the open sky. Usually the color of the sky's edge.", Group = "Fog outdoors")]
    public TagColor OutdoorFogColor { get; private set; } = new(1, 1, 1);

    [TagField("How much of something the fog hides at the opaque distance: 1 for all of it. 0 for no fog out of doors.", Min = 0, Max = 1, Group = "Fog outdoors")]
    public float OutdoorFogMaximumDensity { get; private set; } = 1;

    [TagField("Nearer than this there is no fog.", Unit = "m", Min = 0, Max = 10_000, Group = "Fog outdoors")]
    public float OutdoorFogStartDistance { get; private set; }

    [TagField("How far away the fog is at its maximum density. 0 for no fog out of doors.", Unit = "m", Min = 0, Max = 10_000, Group = "Fog outdoors")]
    public float OutdoorFogOpaqueDistance { get; private set; }

    [TagField("The color of the fog seen from under a roof.", Group = "Fog indoors")]
    public TagColor IndoorFogColor { get; private set; } = new(1, 1, 1);

    [TagField("How much of something the fog hides at the opaque distance, indoors. 0 for no fog indoors.", Min = 0, Max = 1, Group = "Fog indoors")]
    public float IndoorFogMaximumDensity { get; private set; } = 1;

    [TagField("Nearer than this there is no fog, indoors.", Unit = "m", Min = 0, Max = 10_000, Group = "Fog indoors")]
    public float IndoorFogStartDistance { get; private set; }

    [TagField("How far away the fog is at its maximum density, indoors. 0 for no fog indoors.", Unit = "m", Min = 0, Max = 10_000, Group = "Fog indoors")]
    public float IndoorFogOpaqueDistance { get; private set; }
}

/// <summary>
/// Fog as plain numbers, for whatever draws with it. It hides nothing nearer than
/// <paramref name="Start"/>, and <paramref name="Density"/> of whatever is
/// <paramref name="Opaque"/> away, thickening evenly between the two.
/// </summary>
/// <remarks>
/// Past the opaque distance it stays at its maximum density, as Halo's does. The
/// distance is the straight line from the camera, whichever way the camera looks.
/// </remarks>
public readonly record struct SkyFog(Vector3 Color, float Density, float Start, float Opaque)
{
    /// <summary>False for no fog at all.</summary>
    public bool IsOn => Density > 0 && Opaque > Start;

    /// <summary>How much of something this far away is hidden, from 0 to the maximum density.</summary>
    public float FindShare(float distance) => IsOn ? Density * Math.Clamp((distance - Start) / (Opaque - Start), 0, 1) : 0;

    /// <summary>
    /// The fog as the engine's shaders are given it: where it starts, one over how far it then takes to
    /// reach its maximum density, and that density. All nothing for no fog.
    /// </summary>
    public Vector3 Line => IsOn ? new Vector3(Start, 1 / (Opaque - Start), Density) : Vector3.Zero;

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

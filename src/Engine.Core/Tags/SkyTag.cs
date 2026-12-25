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

    /// <summary>A line from the ground toward the light, one meter long.</summary>
    public Vector3 Direction => Vector3.Transform(
        -Vector3.UnitZ, Quaternion.CreateFromYawPitchRoll(Yaw * (MathF.PI / 180), Pitch * (MathF.PI / 180), 0));
}

/// <summary>
/// What lights a level from above: the sun, and the glow of the sky itself. Tool's
/// lightmaps verb bakes a level's light from it, and everything that moves is lit by
/// it as it is drawn. The fields are those of Halo's sky tag that light a level.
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

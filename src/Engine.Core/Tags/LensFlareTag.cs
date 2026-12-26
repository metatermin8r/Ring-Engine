using System.Numerics;

namespace Engine.Core.Tags;

[Flags]
public enum LensFlareFlags
{
    None = 0,
    /// <summary>It shows whatever is in front of its light, and does not fade as its light leaves the picture. The name is Halo's.</summary>
    NoOcclusionTest = 1 << 0,
    /// <summary>Beams spread from its light, slowly turning, as Halo gives a sun. They are the color of its first reflection.</summary>
    Sun = 1 << 1,
}

/// <summary>What changes a reflection's size or brightness between the two ends of its range. Halo has more of these: two for turning and moving.</summary>
public enum LensFlareScaledBy
{
    /// <summary>Nothing does. The first number of the range is used.</summary>
    None,
    /// <summary>How far its light is from the middle of the picture: the first number in the middle, the second at the edge.</summary>
    DistanceFromCenter,
}

/// <summary>One bright shape of a lens flare. The fields are Halo's.</summary>
public sealed class LensFlareReflection : TagStruct
{
    [TagField("Where it is along the line from the light through the middle of the picture: 0 is on the light, 1 is the middle, 2 is as far past the middle as the light is short of it.", Min = -10, Max = 10)]
    public float Position { get; private set; }

    [TagField("How big it is, as a share of the picture's height. Which end of the range depends on what it is scaled by.", Min = 0, Max = 4)]
    public TagBounds Radius { get; private set; } = new(0.1f, 0.1f);

    [TagField("What changes its size between the two.")]
    public LensFlareScaledBy RadiusScaledBy { get; private set; }

    [TagField("How bright it is, from 0 to 1.", Min = 0, Max = 1)]
    public TagBounds Brightness { get; private set; } = new(1, 1);

    [TagField("What changes its brightness between the two.")]
    public LensFlareScaledBy BrightnessScaledBy { get; private set; }

    [TagField("Its color.")]
    public TagColor TintColor { get; private set; } = new(1, 1, 1);
}

/// <summary>One shape of a flare as it is drawn: where it is in the picture, how far it reaches each way, and its color at its brightest.</summary>
/// <param name="Center">Across and up, each from -1 at one edge of the picture to 1 at the other.</param>
public readonly record struct FlareSpot(Vector2 Center, Vector2 HalfSize, Vector3 Color);

/// <summary>
/// The glare round a bright light, and the row of shapes it throws across the
/// picture as a camera's lens would. This is Halo's tag of the same name, with the
/// fields that a light in the sky uses. A sky's light names its flare.
/// </summary>
[Tag("lens_flare", 1, IsArt = true)]
public sealed class LensFlareTag : Tag
{
    public const int MaxReflections = 32;

    [TagField("How wide the patch round the light is that must be clear for the flare to show in full. The more of it something hides, the fainter the flare. Halo measures this in world units at the light. A light in the sky is at no distance, so ours is an angle.", Unit = "°", Min = 0, Max = 20)]
    public float OcclusionRadius { get; private set; } = 1;

    [TagField("Things to turn on.")]
    public LensFlareFlags Flags { get; private set; }

    [TagField("The image every reflection is drawn with. Where it is see-through, nothing is added. With none each is a round glow that is soft at the edge.")]
    public TagReference<BitmapTag> Bitmap { get; private set; }

    [TagField("Stretches the first reflection sideways. 0 is taken as 1.", Min = 0, Max = 100)]
    public float HorizontalScale { get; private set; } = 1;

    [TagField("Stretches the first reflection upwards. 0 is taken as 1.", Min = 0, Max = 100)]
    public float VerticalScale { get; private set; } = 1;

    [TagField("The shapes that make it up.", MaxCount = MaxReflections)]
    public TagBlock<LensFlareReflection> Reflections { get; private set; } = TagBlock<LensFlareReflection>.Empty;

    /// <summary>
    /// Where each reflection is drawn for a light at some place in the picture.
    /// </summary>
    /// <param name="light">Where the light is: across and up, each from -1 to 1 inside the picture.</param>
    /// <param name="aspect">The picture's width over its height.</param>
    /// <param name="shown">How much of the flare shows, from 0 to 1: less as its light is hidden.</param>
    /// <returns>How many there are.</returns>
    public int FindSpots(Vector2 light, float aspect, float shown, Span<FlareSpot> spots)
    {
        float off = Math.Min(light.Length(), 1);
        int count = Math.Min(Reflections.Count, spots.Length);
        for (int i = 0; i < count; i++)
        {
            LensFlareReflection reflection = Reflections[i];
            float radius = Pick(reflection.Radius, reflection.RadiusScaledBy, off);
            float brightness = Pick(reflection.Brightness, reflection.BrightnessScaledBy, off) * Math.Clamp(shown, 0, 1);

            // The picture is two high, from -1 to 1, and wider than that by its aspect.
            var half = new Vector2(radius * 2 / Math.Max(aspect, 0.01f), radius * 2);
            if (i == 0)
            {
                half *= new Vector2(HorizontalScale > 0 ? HorizontalScale : 1, VerticalScale > 0 ? VerticalScale : 1);
            }

            TagColor tint = reflection.TintColor;
            spots[i] = new FlareSpot(light * (1 - reflection.Position), half, new Vector3(tint.Red, tint.Green, tint.Blue) * brightness);
        }

        return count;

        static float Pick(TagBounds range, LensFlareScaledBy by, float off) =>
            by == LensFlareScaledBy.DistanceFromCenter ? range.Min + (range.Max - range.Min) * off : range.Min;
    }
}

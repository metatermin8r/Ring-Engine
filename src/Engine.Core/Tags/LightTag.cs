namespace Engine.Core.Tags;

[Flags]
public enum LightFlags
{
    None = 0,
    /// <summary>It does not light the thing it is on: a flashlight does not light its holder. The name is Halo's.</summary>
    DontLightOwnObject = 1 << 0,

    /// <summary>
    /// What is in its way stops its light: the level, and whatever moves. The name is Halo 3's, where only a
    /// light with a frustum can have it. Here that is a spot of 85° or less. It costs a drawing of what the
    /// light sees, so only the few nearest the camera that have it are drawn so.
    /// </summary>
    ShadowCasting = 1 << 1,
}

/// <summary>
/// A light that moves or comes and goes: a flashlight's beam, a lamp, the flash of a
/// shot. This is Halo's tag of the same name, with the fields that say how far it
/// reaches, how wide, and what color. An effect, a biped or an attachment names one.
/// The light a level's sun gives is baked, and is not this.
/// </summary>
/// <remarks>
/// It is only drawn. Nothing in the game knows how brightly anything is lit, and
/// nobody sees better or worse by it.
/// </remarks>
[Tag("light", 1, IsArt = true)]
public sealed class LightTag : Tag
{
    [TagField("Things to turn on.")]
    public LightFlags Flags { get; private set; }

    [TagField("How far it reaches. It is brightest at the light and gone at this distance.", Unit = "m", Min = 0.1f, Max = 500)]
    public float Radius { get; private set; } = 5;

    [TagField("For a spot: inside this angle from the way it points, the light is full. 180 for a light that shines every way.", Unit = "°", Min = 0, Max = 180)]
    public float FalloffAngle { get; private set; } = 180;

    [TagField("For a spot: outside this angle there is none. It fades between the two. 180 for a light that shines every way.", Unit = "°", Min = 0, Max = 180)]
    public float CutoffAngle { get; private set; } = 180;

    [TagField("Its color.")]
    public TagColor Color { get; private set; } = new(1, 1, 1);

    [TagField("How strong it is. At 1, a surface right at the light and facing it shows its own colors as they are.", Min = 0, Max = 16)]
    public float Intensity { get; private set; } = 1;

    [TagField("For a light an effect makes: how long it lasts, fading evenly to nothing. 0 lasts as long as the effect, without fading.", Unit = "s", Min = 0, Max = 600)]
    public float Duration { get; private set; }

    [TagField("For a spot: an image its light shines through, spread across the beam with its edge where the light ends. White lets all of it through and black none. Halo wraps an image all the way round a light. Ours is flat, and a light that shines every way has none.")]
    public TagReference<BitmapTag> GelMap { get; private set; }

    [TagField("The glare seen round the light itself. A spot's shows only from where its light reaches.")]
    public TagReference<LensFlareTag> LensFlare { get; private set; }

    /// <summary>The widest a spot can be and still have a pattern in its beam: past this a flat image cannot be spread across it.</summary>
    public const float WidestGel = 85;

    /// <summary>True if what is in its way stops its light: it is flagged so, and is a spot narrow enough to be drawn so.</summary>
    public bool CastsShadows => (Flags & LightFlags.ShadowCasting) != 0 && CutoffAngle <= WidestGel;

    /// <summary>The image in its beam, if it is a spot narrow enough to have one and the image can be drawn.</summary>
    public BitmapTag? FindGel() => CutoffAngle <= WidestGel && GelMap is { Slot.State: TagState.Loaded, Tag: BitmapTag { Width: > 0, Height: > 0 } image }
        && image.FindDataProblem() is null ? image : null;

    /// <summary>True for a light that shines every way.</summary>
    public bool IsOmni => CutoffAngle >= 179.99f;

    /// <summary>
    /// How much of a light an effect made is left: all of it at first, fading evenly to
    /// nothing by the end of its duration. All of it throughout for one with no duration.
    /// </summary>
    /// <param name="age">How long ago the effect appeared, in seconds.</param>
    public float FindStrength(float age) => Duration <= 0 ? 1 : Math.Clamp(1 - age / Duration, 0, 1);

    /// <summary>The cosines of the angles where a spot's light ends and where it is full. Set wide for a light that shines every way, so that it is full everywhere.</summary>
    public (float Cutoff, float Falloff) FindCone()
    {
        if (IsOmni)
        {
            return (-3, -2);
        }

        float cutoff = MathF.Cos(CutoffAngle * (MathF.PI / 180));
        float falloff = MathF.Cos(Math.Min(FalloffAngle, CutoffAngle) * (MathF.PI / 180));
        return (cutoff, Math.Max(falloff, cutoff + 0.0001f));
    }
}

/// <summary>Something fixed to an object at one of its model's markers. Halo's attachments can be several kinds of thing. Ours are lights.</summary>
public sealed class ObjectAttachment : TagStruct
{
    [TagField("The light.")]
    public TagReference<LightTag> Light { get; private set; }

    [TagField("The marker on the object's model that it is at, and points the way of: along the marker's top. With no name, or one the model does not have, the object's middle.")]
    public string Marker { get; private set; } = "";
}

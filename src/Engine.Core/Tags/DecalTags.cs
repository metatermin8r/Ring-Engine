namespace Engine.Core.Tags;

[Flags]
public enum DecalFlags
{
    None = 0,
    /// <summary>Every one lies the same way round. Without this each is turned a random amount, so that no two look alike. The name is Halo's.</summary>
    NoRandomRotation = 1 << 0,
}

/// <summary>
/// How a decal is mixed with the surface under it. Halo calls this the framebuffer
/// blend function and has eight. These are the three its own notes give a use for.
/// </summary>
public enum DecalBlend
{
    /// <summary>Painted over the surface, as thickly as its image is solid.</summary>
    AlphaBlend,
    /// <summary>Darkens the surface, for burns, holes and stains. White in the image changes nothing.</summary>
    Multiply,
    /// <summary>Brightens the surface, for anything that glows. Black in the image changes nothing.</summary>
    Add,
}

/// <summary>
/// A flat mark left on a surface: a bullet hole, a scorch, a stain. This is Halo's
/// tag of the same name, with its fields. An <see cref="EffectTag"/> names the decal
/// it leaves. A decal goes only on what never moves, which is the level's own walls
/// and floors and its solid scenery, and it is cut to fit the surfaces it lies on.
/// </summary>
[Tag("decal", 1)]
public sealed class DecalTag : Tag
{
    /// <summary>The most decals made in one place by following <see cref="NextDecalInChain"/>. This limit is ours.</summary>
    public const int MaxChain = 4;

    [TagField("Things to turn on.")]
    public DecalFlags Flags { get; private set; }

    [TagField("Another decal left in the same place at the same time, such as a glow that fades over a scorch that stays. No more than four are made in a row.")]
    public TagReference<DecalTag> NextDecalInChain { get; private set; }

    [TagField("How far it reaches from its middle. Each one picks its own between the two.", Unit = "m", Min = 0.005f, Max = 16)]
    public TagBounds Radius { get; private set; } = new(0.125f, 0.125f);

    [TagField("How strongly it shows, from 0 to 1. Each one picks its own between the two.", Min = 0, Max = 1)]
    public TagBounds Intensity { get; private set; } = new(1, 1);

    [TagField("Its image is tinted a color between this one and the next. White leaves the image as it is.")]
    public TagColor ColorLowerBounds { get; private set; } = new(1, 1, 1);

    [TagField("The other end of the range of tints.")]
    public TagColor ColorUpperBounds { get; private set; } = new(1, 1, 1);

    [TagField("How long it stays. Each one picks its own between the two. 0 stays until its place is needed for a newer one.", Unit = "s", Min = 0, Max = 3600)]
    public TagBounds Lifetime { get; private set; }

    [TagField("How long it takes to fade away, at the end of its lifetime and not after it.", Unit = "s", Min = 0, Max = 3600)]
    public TagBounds DecayTime { get; private set; }

    [TagField("How it is mixed with the surface under it.")]
    public DecalBlend FramebufferBlendFunction { get; private set; }

    [TagField("Its image. Where the image is see-through, the surface shows. With none it is a round mark that is soft at the edge.")]
    public TagReference<BitmapTag> Map { get; private set; }

    public override IEnumerable<(string Field, string Message)> FindProblems()
    {
        DecalTag? next = NextDecalInChain.Tag;
        for (int i = 1; next is not null; i++)
        {
            if (ReferenceEquals(next, this))
            {
                yield return ("next_decal_in_chain", "This chain comes back round to this decal. It stops after four.");
                yield break;
            }

            if (i >= MaxChain)
            {
                yield return ("next_decal_in_chain", "This chain is longer than four. The rest are not made.");
                yield break;
            }

            next = next.NextDecalInChain.Tag;
        }
    }
}

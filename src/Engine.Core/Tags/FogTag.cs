using System.Numerics;

namespace Engine.Core.Tags;

/// <summary>
/// Fog that lies under a level plane, such as mist in a hollow. This is Halo's tag of
/// the same name, with the fields that say how thick it is. A level's scenario says
/// where each plane of it is. It is only drawn: nothing in the game knows it is there.
/// </summary>
/// <remarks>
/// A place is hidden by how far the line of sight to it runs through the fog. Along the
/// level it takes the opaque distance to hide all the fog can, and straight down only
/// the opaque depth. Halo thickens its fog by both as well. How it weighs one against
/// the other on a slant is not written down anywhere we may read, so that rule is ours.
/// </remarks>
[Tag("fog", 1, IsArt = true)]
public sealed class FogTag : Tag
{
    [TagField("How much of something the fog hides at its opaque depth, or through its opaque distance: 1 for all of it.", Min = 0, Max = 1)]
    public float MaximumDensity { get; private set; } = 1;

    [TagField("How far the line of sight must run along the level through the fog for it to be at its maximum density.", Unit = "m", Min = 0.1f, Max = 10_000)]
    public float OpaqueDistance { get; private set; } = 30;

    [TagField("How far the line of sight must run straight down or up through the fog for it to be at its maximum density. From above, that is how far under the plane.", Unit = "m", Min = 0.01f, Max = 1_000)]
    public float OpaqueDepth { get; private set; } = 2;

    [TagField("Its color.")]
    public TagColor Color { get; private set; } = new(0.8f, 0.85f, 0.9f);
}

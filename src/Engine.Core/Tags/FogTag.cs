using System.Numerics;

namespace Engine.Core.Tags;

/// <summary>
/// Fog that lies under a level plane, such as mist in a hollow. This is Halo's tag of
/// the same name, with the fields that say how thick it is. A level's scenario says
/// where each plane of it is. It is only drawn: nothing in the game knows it is there.
/// </summary>
/// <remarks>
/// Halo thickens this fog by how far the line of sight runs through it. That needs a
/// shader of our own, so ours is drawn as a stack of thin sheets under the plane, each
/// a little see-through: what is deeper is behind more of them. Seen from above that
/// comes to the same thing. Seen from the side, the sheets show edge on and hide little.
/// </remarks>
[Tag("fog", 1, IsArt = true)]
public sealed class FogTag : Tag
{
    /// <summary>How many sheets the fog under a plane is drawn as. More is smoother where they cut through the ground.</summary>
    public const int Layers = 16;

    [TagField("How much of something the fog hides at its opaque depth, or at its opaque distance for someone inside it: 1 for all of it.", Min = 0, Max = 1)]
    public float MaximumDensity { get; private set; } = 1;

    [TagField("For someone inside the fog: how far away it is at its maximum density.", Unit = "m", Min = 0.1f, Max = 10_000)]
    public float OpaqueDistance { get; private set; } = 30;

    [TagField("How far under the plane the fog is at its maximum density.", Unit = "m", Min = 0.01f, Max = 1_000)]
    public float OpaqueDepth { get; private set; } = 2;

    [TagField("Its color.")]
    public TagColor Color { get; private set; } = new(0.8f, 0.85f, 0.9f);

    /// <summary>The fog someone inside it sees by: none close up, and its maximum density at its opaque distance.</summary>
    public SkyFog Inside => new(new Vector3(Color.Red, Color.Green, Color.Blue), Math.Clamp(MaximumDensity, 0, 1), 0, Math.Max(OpaqueDistance, 0.1f));

    /// <summary>
    /// How solid one sheet is, so that what is under the first so many of them is hidden
    /// by that share of the maximum density: thickening evenly with depth, as Halo's does.
    /// </summary>
    /// <param name="layer">Which sheet, counting from 1 at the top to <see cref="Layers"/> at the opaque depth.</param>
    public float FindLayerAlpha(int layer)
    {
        float density = Math.Clamp(MaximumDensity, 0, 1);
        float above = density * (layer - 1) / Layers;
        return above >= 1 ? 1 : Math.Clamp(density / Layers / (1 - above), 0, 1);
    }
}

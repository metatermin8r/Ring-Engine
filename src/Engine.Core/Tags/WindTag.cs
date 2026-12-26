using System.Numerics;

namespace Engine.Core.Tags;

/// <summary>
/// A wind that gusts and veers, for a level's weather. This is Halo's tag of the same
/// name. A scenario names it, and says which way it blows. It is only drawn with:
/// nothing in the game feels it.
/// </summary>
[Tag("wind", 1, IsArt = true)]
public sealed class WindTag : Tag
{
    /// <summary>How long a gust takes to come and go, and how long the wind takes to swing from side to side and up and down. These are ours.</summary>
    private const float GustPeriod = 7;
    private const float VeerPeriod = 11;
    private const float LiftPeriod = 5;

    [TagField("How fast it blows: between these two, rising and falling in gusts.", Unit = "m/s", Min = 0, Max = 100)]
    public TagBounds Velocity { get; private set; } = new(1, 3);

    [TagField("How far it swings from side to side, in all: 90 is up to 45 degrees either way. Halo keeps this and the next as one field, the variation area.", Unit = "°", Min = 0, Max = 360)]
    public float VariationAreaYaw { get; private set; }

    [TagField("How far it swings up and down, in all.", Unit = "°", Min = 0, Max = 180)]
    public float VariationAreaPitch { get; private set; }

    [TagField("How much each particle goes its own way, as a share of the wind's speed.", Min = 0, Max = 1)]
    public float LocalVariationWeight { get; private set; }

    /// <summary>The speed it blows at on average.</summary>
    public float MeanSpeed => (Velocity.Min + Math.Max(Velocity.Max, Velocity.Min)) / 2;

    /// <summary>
    /// How far the wind has carried something since the level began, and how fast and
    /// which way it is blowing now. Both follow from the time alone, so weather needs
    /// nothing stored to know where the wind has taken it.
    /// </summary>
    /// <param name="direction">Which way it blows, in degrees: 0 is north, and more turns it to the left as seen from above.</param>
    /// <param name="scale">What its speed is multiplied by.</param>
    public (Vector3 Carried, Vector3 Now) Find(float direction, float scale, float seconds)
    {
        (float sin, float cos) = MathF.SinCos(direction * (MathF.PI / 180));
        var along = new Vector3(-sin, 0, -cos);
        var side = new Vector3(cos, 0, -sin);
        float mean = MeanSpeed * scale;
        float gust = (Math.Max(Velocity.Max, Velocity.Min) - Velocity.Min) / 2 * scale;
        float veer = mean * (VariationAreaYaw / 2 * (MathF.PI / 180));
        float lift = mean * (VariationAreaPitch / 2 * (MathF.PI / 180));
        (float gustRate, float veerRate, float liftRate) = (MathF.Tau / GustPeriod, MathF.Tau / VeerPeriod, MathF.Tau / LiftPeriod);

        // Each part of how fast it blows is a wave, so how far it has carried something is that wave added up.
        Vector3 now = along * (mean + gust * MathF.Sin(gustRate * seconds))
            + side * (veer * MathF.Sin(veerRate * seconds)) + Vector3.UnitY * (lift * MathF.Sin(liftRate * seconds));
        Vector3 carried = along * (mean * seconds + gust * (1 - MathF.Cos(gustRate * seconds)) / gustRate)
            + side * (veer * (1 - MathF.Cos(veerRate * seconds)) / veerRate) + Vector3.UnitY * (lift * (1 - MathF.Cos(liftRate * seconds)) / liftRate);
        return (carried, now);
    }
}

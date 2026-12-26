using System.Numerics;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Objects;

/// <summary>What one decal looks like: what it picked from its tag's ranges, which its seed decides.</summary>
/// <param name="Turn">How far round it is turned on its surface, in radians.</param>
/// <param name="End">The tick it is gone, or the largest number there is for one that stays.</param>
/// <param name="Decay">How many ticks before its end it starts to fade.</param>
public readonly record struct DecalLook(DecalTag Tag, float Radius, float Turn, Vector3 Color, float Intensity, int End, int Decay)
{
    /// <summary>How strongly it shows at some time, in ticks: its intensity, less as it fades, and 0 once it is gone.</summary>
    public float FindStrength(float now)
    {
        if (End == int.MaxValue)
        {
            return Intensity;
        }

        float left = End - now;
        return left <= 0 ? 0 : Decay > 0 ? Intensity * Math.Min(left / Decay, 1) : Intensity;
    }
}

/// <summary>
/// Marks left on surfaces: bullet holes, scorches, stains. An effect whose tag names
/// a decal leaves one where it appears, if that is on or just off something that
/// never moves: the level's own walls and floors, or solid scenery. As in Halo:
/// Combat Evolved they are in the state block, so a checkpoint keeps them, and they
/// never go on anything that moves or on glass that breaks. Nothing in the game reads
/// them back: they are only there to be drawn.
/// </summary>
public sealed class DecalSystem
{
    /// <summary>An effect leaves its mark on a surface no further than this from where it appears. This distance is ours.</summary>
    internal const float Reach = 0.5f;

    /// <summary>The surface is looked for from this far out, since an effect made where something hit is on the surface already.</summary>
    private const float Lift = 0.05f;

    private readonly World _world;

    internal DecalSystem(World world) => _world = world;

    /// <summary>Every place a decal can be. One is in use while <see cref="DecalData.End"/> is later than the tick.</summary>
    public ReadOnlySpan<DecalData> All => _world.State.Decals.Items;

    /// <summary>How many there are now.</summary>
    public int Count
    {
        get
        {
            int count = 0;
            foreach (ref readonly DecalData decal in All)
            {
                count += decal.End > _world.Tick ? 1 : 0;
            }

            return count;
        }
    }

    /// <summary>The decal tag that a place in the list is showing, or null if the effect it came from no longer names one.</summary>
    public DecalTag? FindTag(in DecalData decal) =>
        (uint)decal.Definition < (uint)_world.Level.Definitions.Length && _world.Level.Definitions[decal.Definition].Tag is EffectTag effect
            ? effect.Decal.Tag
            : null;

    /// <summary>
    /// What each decal made in one place looks like: the first, then each next one in
    /// its chain. Always the same for the same seed, so it is worked out whenever it
    /// is wanted and never stored.
    /// </summary>
    /// <param name="start">The tick they were made.</param>
    /// <returns>How many there are.</returns>
    public static int FindLooks(DecalTag first, uint seed, int start, Span<DecalLook> looks)
    {
        var random = new SimulationRandom(seed);
        int count = 0;
        for (DecalTag? tag = first; tag is not null && count < Math.Min(looks.Length, DecalTag.MaxChain); tag = tag.NextDecalInChain.Tag)
        {
            looks[count++] = Pick(tag, ref random, start);
        }

        return count;
    }

    /// <summary>What one decal picks from its tag's ranges. Each takes the same six numbers, whatever it does with them.</summary>
    private static DecalLook Pick(DecalTag tag, ref SimulationRandom random, int start)
    {
        float radius = Between(tag.Radius, random.NextUnit());
        float turn = random.NextUnit() * MathF.Tau;
        float tint = random.NextUnit();
        float intensity = Between(tag.Intensity, random.NextUnit());
        float seconds = Between(tag.Lifetime, random.NextUnit());
        int life = seconds > 0 ? Math.Max(EngineInfo.ToTicks(seconds), 1) : 0;
        int decay = EngineInfo.ToTicks(Between(tag.DecayTime, random.NextUnit()));
        (TagColor low, TagColor high) = (tag.ColorLowerBounds, tag.ColorUpperBounds);
        return new DecalLook(
            tag,
            radius > 0 ? radius : 0.125f,
            (tag.Flags & DecalFlags.NoRandomRotation) != 0 ? 0 : turn,
            Vector3.Lerp(new Vector3(low.Red, low.Green, low.Blue), new Vector3(high.Red, high.Green, high.Blue), tint),
            // As in Halo, one whose tag gives no intensity shows in full.
            tag.Intensity is { Min: <= 0, Max: <= 0 } ? 1 : intensity,
            life <= 0 ? int.MaxValue : start + life,
            Math.Min(decay, Math.Max(life, 0)));

        static float Between(TagBounds range, float share) => range.Min + (Math.Max(range.Max, range.Min) - range.Min) * share;
    }

    /// <summary>
    /// Leaves an effect's decal on the surface it appeared at, if there is one near
    /// enough that never moves. When every place is taken, the new one has the place
    /// of the one made longest ago, which is Halo's rule for a full pool of decals.
    /// </summary>
    /// <param name="definition">The effect's number in the level's definitions.</param>
    /// <param name="rotation">The effect's own. Its up is the way out of the surface, as for something that hit one.</param>
    internal void Leave(EffectTag effect, int definition, Vector3 position, Quaternion rotation, uint seed)
    {
        if (effect.Decal.Tag is not DecalTag first)
        {
            return;
        }

        // Whatever stops a shot is looked at, so that a mark is not left on the wall behind somebody who was hit.
        Vector3 away = Vector3.Transform(Vector3.UnitY, rotation);
        if (RayCaster.Cast(_world, position + away * Lift, -away, Lift + Reach, RayTarget.Solid) is not RayHit hit || !CanTake(hit))
        {
            return;
        }

        // Its place is kept until the last of its chain has gone.
        var random = new SimulationRandom(seed);
        int end = 0;
        int count = 0;
        for (DecalTag? tag = first; tag is not null && count < DecalTag.MaxChain; tag = tag.NextDecalInChain.Tag, count++)
        {
            end = Math.Max(end, Pick(tag, ref random, _world.Tick).End);
        }

        Span<DecalData> decals = _world.State.Decals.Items;
        int place = 0;
        for (int i = 0; i < decals.Length; i++)
        {
            if (decals[i].End <= _world.Tick)
            {
                place = i;
                break;
            }

            place = decals[i].Start < decals[place].Start ? i : place;
        }

        decals[place] = new DecalData
        {
            Position = hit.Point,
            Normal = Vector3.Dot(hit.Normal, away) < 0 ? -hit.Normal : hit.Normal,
            Definition = definition,
            Start = _world.Tick,
            End = end,
            Seed = seed,
        };
    }

    /// <summary>True for the level's own walls and floors, but for glass that breaks, and for scenery. Never anything that moves.</summary>
    private bool CanTake(in RayHit hit) =>
        hit.IsStructure ? hit.Surface < 0 : _world.Objects.Get(hit.Handle).Type == ObjectType.Scenery;
}

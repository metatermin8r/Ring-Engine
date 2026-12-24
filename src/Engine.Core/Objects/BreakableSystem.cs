using System.Numerics;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Objects;

/// <summary>
/// The pieces of a level that break, as Halo: Combat Evolved's glass does. Which
/// pieces there are comes from the level's materials. All this keeps is one bit for
/// each, set once it has broken. A broken piece is not there for any line through the
/// level, nothing stands on it, and it is not drawn. A piece never cracks first: one
/// hit that does enough breaks it, and less does nothing. Starting the level again
/// mends everything.
/// </summary>
public sealed class BreakableSystem
{
    private readonly World _world;

    internal BreakableSystem(World world) => _world = world;

    /// <summary>The breakable pieces of the level, or none if it has no walls of its own.</summary>
    public ReadOnlySpan<BreakableSurface> Surfaces => _world.Level.Structure is StructureGrid grid ? grid.Surfaces.AsSpan() : default;

    /// <summary>The bits that say which pieces have broken, for lines through the level.</summary>
    internal ReadOnlySpan<int> Broken => _world.State.BrokenSurfaces.Items;

    /// <summary>True once a piece has broken.</summary>
    public bool IsBroken(int surface) => StructureGrid.IsBroken(Broken, surface);

    /// <summary>Breaks a piece if this is enough to. A shot, a blow or a blast: whatever hits it.</summary>
    /// <returns>True if it broke.</returns>
    internal bool Hurt(int surface, float damage)
    {
        if ((uint)surface >= (uint)Surfaces.Length || IsBroken(surface) || damage <= 0 || damage < _world.Level.Globals.BreakableSurfaceVitality)
        {
            return false;
        }

        Break(surface);
        return true;
    }

    /// <summary>Breaks every piece near enough to an explosion for it to do enough.</summary>
    /// <param name="scale">How many times as much it hurts.</param>
    internal void Blast(DamageEffectTag damage, Vector3 center, float scale)
    {
        ReadOnlySpan<BreakableSurface> surfaces = Surfaces;
        for (int i = 0; i < surfaces.Length; i++)
        {
            // Measured to the nearest side of the box around the piece. The least it could do, so that no random number is spent on glass.
            float distance = surfaces[i].FindDistance(center);
            if (distance < damage.Radius)
            {
                float strength = 1 - distance / damage.Radius;
                Hurt(i, (damage.DamageLowerBound + (damage.DamageUpperBound.Min - damage.DamageLowerBound) * strength) * scale);
            }
        }
    }

    /// <summary>Breaks a piece, whatever it would take. Whatever was resting on it falls.</summary>
    internal void Break(int surface)
    {
        if ((uint)surface >= (uint)Surfaces.Length || IsBroken(surface))
        {
            return;
        }

        _world.State.BrokenSurfaces.Items[surface >> 5] |= 1 << (surface & 31);
        BreakableSurface piece = Surfaces[surface];
        _world.Physics.SetSurface(surface, isBroken: true, piece.Middle, piece.Radius);
        _world.Effects.Create(_world.Level.Globals.BreakableSurfaceEffect.Slot, piece.Middle, Vector3.UnitY);
        _world.Actors.MakeNoise(NoiseVolume.Loud, piece.Middle, DatumHandle.None, isAtSource: true);
    }
}

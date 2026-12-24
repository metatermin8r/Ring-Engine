using System.Collections.Immutable;
using Engine.Core.Scripting;

namespace Engine.Core.Simulation;

/// <summary>A looping sound that a script asked for. This is all of it that is part of the level.</summary>
public struct LoopingSoundData
{
    /// <summary>Which: one more than its place in <see cref="Level.ScriptLoops"/>, or 0 for none.</summary>
    public int Sound;

    /// <summary>What it comes from, or none for one that is heard everywhere, as music is.</summary>
    public DatumHandle Object;

    /// <summary>How loud the script wants it, from 0 to 1.</summary>
    public float Scale;

    /// <summary>The tick it was asked for.</summary>
    public int Start;

    /// <summary>1 while a script has it on its alternate loop.</summary>
    public int IsAlternate;
}

/// <summary>
/// Keeps what scripts have asked of looping sounds: which are going, from what,
/// how loud, since when, and whether on their alternate. As Halo 2 split it, that
/// is all the level knows. Where in its start or its loop each has got to is for
/// whoever plays it, and never comes back into the level (Law 3). So after going
/// back to a checkpoint, one that was still asked for is simply still going.
/// </summary>
public sealed class LoopingSoundSystem
{
    private readonly World _world;

    internal LoopingSoundSystem(World world) => _world = world;

    /// <summary>Every slot for a looping sound, in use or not.</summary>
    public ReadOnlySpan<LoopingSoundData> Slots => _world.State.LoopingSounds.Items;

    private Span<LoopingSoundData> Items => _world.State.LoopingSounds.Items;

    /// <summary>Starts a looping sound. One that is already going is left as it is, but for how loud it is and what it comes from.</summary>
    /// <returns>False if there is no room for one more.</returns>
    internal bool Start(int sound, DatumHandle from, float scale)
    {
        int slot = Find(sound);
        for (int i = 0; slot < 0 && i < Items.Length; i++)
        {
            slot = Items[i].Sound == 0 ? i : -1;
        }

        if (slot < 0)
        {
            return false;
        }

        bool isNew = Items[slot].Sound == 0;
        Items[slot] = new LoopingSoundData
        {
            Sound = sound + 1,
            Object = from,
            Scale = Math.Clamp(scale, 0, 1),
            Start = isNew ? _world.Tick : Items[slot].Start,
            IsAlternate = isNew ? 0 : Items[slot].IsAlternate,
        };
        return true;
    }

    /// <summary>Stops a looping sound. Whoever plays it lets it end as its tag says.</summary>
    internal void Stop(int sound)
    {
        if (Find(sound) is >= 0 and int slot)
        {
            Items[slot] = default;
        }
    }

    internal void SetScale(int sound, float scale)
    {
        if (Find(sound) is >= 0 and int slot)
        {
            Items[slot].Scale = Math.Clamp(scale, 0, 1);
        }
    }

    internal void SetAlternate(int sound, bool isAlternate)
    {
        if (Find(sound) is >= 0 and int slot)
        {
            Items[slot].IsAlternate = isAlternate ? 1 : 0;
        }
    }

    /// <summary>True if a script has a looping sound going.</summary>
    public bool IsPlaying(int sound) => Find(sound) >= 0;

    private int Find(int sound)
    {
        for (int i = 0; i < Items.Length; i++)
        {
            if (Items[i].Sound == sound + 1)
            {
                return i;
            }
        }

        return -1;
    }
}

/// <summary>What scripts can do with looping sounds. The names and meanings are Halo: Combat Evolved's.</summary>
internal static class LoopingSoundVerbs
{
    public static ImmutableArray<ScriptVerb> All { get; } =
    [
        new("sound_looping_start", ScriptType.Void, [ScriptType.LoopingSound, ScriptType.Object, ScriptType.Real],
            "Starts a looping sound from an object, or everywhere for none, this loud from 0 to 1. It goes on until it is stopped.",
            (context, arguments) =>
            {
                if (!context.World.LoopingSounds.Start(arguments[0].Bits, context.GetObject(arguments[1]), arguments[2].AsReal))
                {
                    context.Output.Print("sound_looping_start was ignored, because too many looping sounds are going already.");
                }

                return ScriptValue.Void;
            }),
        new("sound_looping_stop", ScriptType.Void, [ScriptType.LoopingSound], "Stops a looping sound, which plays its end if it has one.",
            (context, arguments) =>
            {
                context.World.LoopingSounds.Stop(arguments[0].Bits);
                return ScriptValue.Void;
            }),
        new("sound_looping_set_scale", ScriptType.Void, [ScriptType.LoopingSound, ScriptType.Real],
            "Changes how loud a looping sound is, from 0 to 1.",
            (context, arguments) =>
            {
                context.World.LoopingSounds.SetScale(arguments[0].Bits, arguments[1].AsReal);
                return ScriptValue.Void;
            }),
        new("sound_looping_set_alternate", ScriptType.Void, [ScriptType.LoopingSound, ScriptType.Boolean],
            "Has a looping sound play its alternate loop, or go back to its usual one.",
            (context, arguments) =>
            {
                context.World.LoopingSounds.SetAlternate(arguments[0].Bits, arguments[1].AsBoolean);
                return ScriptValue.Void;
            }),
    ];
}

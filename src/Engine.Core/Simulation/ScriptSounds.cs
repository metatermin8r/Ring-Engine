using System.Collections.Immutable;
using Engine.Core.Actors;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Tags;

namespace Engine.Core.Simulation;

/// <summary>A sound that a script started. All times are ticks.</summary>
public struct ScriptSoundData
{
    /// <summary>Which sound: one more than its place in <see cref="Level.ScriptSounds"/>, or 0 for none.</summary>
    public int Sound;

    /// <summary>Which of its versions was picked.</summary>
    public int Version;

    /// <summary>What it comes from, or none for a sound that is heard everywhere.</summary>
    public DatumHandle Object;

    /// <summary>How loud the script wants it, from 0 to 1.</summary>
    public float Scale;

    /// <summary>The tick it started, and the tick it is over.</summary>
    public int Start;
    public int End;
}

/// <summary>
/// Keeps track of the sounds scripts have started: which, since when, and until
/// when. How long one lasts is read from its tag, so a script can wait for a line
/// to finish whether or not anything is playing it (Law 3). Playing them is for
/// whoever shows the level.
/// </summary>
public sealed class ScriptSoundSystem
{
    /// <summary>While a script's line comes from an actor, only its dying cuts in.</summary>
    private const int LinePriority = 4;

    private readonly World _world;

    internal ScriptSoundSystem(World world) => _world = world;

    /// <summary>Every slot for a script's sound, in use or not. One whose end has passed is over.</summary>
    public ReadOnlySpan<ScriptSoundData> Slots => _world.State.ScriptSounds.Items;

    /// <summary>
    /// Starts a sound. If it is already playing it starts again, which is Ring's
    /// own rule: Halo does not say. Returns false if there is no room for one more.
    /// </summary>
    /// <param name="sound">Its place in <see cref="Level.ScriptSounds"/>.</param>
    /// <param name="from">What it comes from, or none.</param>
    internal bool Start(int sound, DatumHandle from, float scale)
    {
        Span<ScriptSoundData> slots = _world.State.ScriptSounds.Items;
        int tick = _world.Tick;
        int slot = Find(sound);
        for (int i = 0; slot < 0 && i < slots.Length; i++)
        {
            slot = slots[i].Sound == 0 || tick >= slots[i].End ? i : -1;
        }

        if (slot < 0)
        {
            return false;
        }

        // A sound with nothing in it, or whose tag is missing, is over at once.
        SoundTag? tag = (uint)sound < (uint)_world.Level.ScriptSounds.Length ? _world.Level.ScriptSounds[sound] : null;
        int count = tag?.Permutations.Count ?? 0;
        int version = SoundTag.PickVersion(count, tick, 0x5C000000 | (uint)sound);
        int length = count > 0 ? Math.Max(EngineInfo.ToTicks(tag!.GetSeconds(version)), 1) : 0;
        slots[slot] = new ScriptSoundData
        {
            Sound = sound + 1,
            Version = version,
            Object = from,
            Scale = Math.Clamp(scale, 0, 1),
            Start = tick,
            End = tick + length,
        };

        // An actor it comes from is speaking for as long as it lasts, so it says nothing of its own over the top.
        if (_world.Objects.Exists(from) && _world.Objects.Get(from) is { Type: ObjectType.Biped } body)
        {
            ref ActorData actor = ref _world.State.Actors.Items[body.Details.Index];
            if (actor.IsActive && tick + length > actor.NextSpeech)
            {
                (actor.NextSpeech, actor.SpeechPriority) = (tick + length, LinePriority);
            }
        }

        return true;
    }

    /// <summary>How many ticks a sound has left to play. 0 if it is not playing.</summary>
    internal int FindTimeLeft(int sound) =>
        Find(sound) is >= 0 and int slot ? Math.Max(_world.State.ScriptSounds.Items[slot].End - _world.Tick, 0) : 0;

    /// <summary>Stops a sound, if it is playing.</summary>
    internal void Stop(int sound)
    {
        if (Find(sound) is >= 0 and int slot)
        {
            _world.State.ScriptSounds.Items[slot] = default;
        }
    }

    private int Find(int sound)
    {
        Span<ScriptSoundData> slots = _world.State.ScriptSounds.Items;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].Sound == sound + 1)
            {
                return i;
            }
        }

        return -1;
    }
}

/// <summary>What scripts can do with sounds. The names and meanings are Halo's.</summary>
internal static class SoundVerbs
{
    public static ImmutableArray<ScriptVerb> All { get; } =
    [
        new("sound_impulse_start", ScriptType.Void, [ScriptType.Sound, ScriptType.Object, ScriptType.Real],
            "Plays a sound once from an object, or everywhere for none, this loud from 0 to 1.",
            (context, arguments) =>
            {
                if (!context.World.ScriptSounds.Start(arguments[0].Bits, context.GetObject(arguments[1]), arguments[2].AsReal))
                {
                    context.Output.Print(
                        $"sound_impulse_start was ignored, because {GameState.MaxScriptSounds} sounds from scripts are playing already.");
                }

                return ScriptValue.Void;
            }),
        new("sound_impulse_time", ScriptType.Long, [ScriptType.Sound],
            "The ticks a sound has left to play, going by how long its tag says it is. 0 if it is not playing.",
            (context, arguments) => ScriptValue.FromLong(context.World.ScriptSounds.FindTimeLeft(arguments[0].Bits))),
        new("sound_impulse_stop", ScriptType.Void, [ScriptType.Sound], "Stops a sound that a script started.",
            (context, arguments) =>
            {
                context.World.ScriptSounds.Stop(arguments[0].Bits);
                return ScriptValue.Void;
            }),
    ];
}

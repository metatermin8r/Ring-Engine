using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Audio;

/// <summary>A sound that was started, for showing or checking what was heard.</summary>
/// <param name="Path">The sound tag's path.</param>
/// <param name="Version">Which of its versions was picked.</param>
/// <param name="Volume">How loud it was where the listener is, from 0 to 1.</param>
public readonly record struct HeardSound(string Path, Vector3 Position, int Version, float Volume);

/// <summary>
/// Where a level is heard from. It turns a sound at a place into a volume and a side,
/// and hands it on to be played. Which version of a sound is heard, and how high,
/// follows from the tick and from what made it, so a replay sounds the same.
/// </summary>
public sealed class SoundListener
{
    /// <summary>How far to one side something beside the listener is heard.</summary>
    private const float MostPan = 0.8f;

    private readonly List<HeardSound> _heard = new(64);

    /// <summary>What plays the sounds, or null to play nothing and only keep track.</summary>
    public SoundPlayer? Sounds { get; set; }

    public Vector3 Position { get; set; }

    /// <summary>Which way is to the listener's right.</summary>
    public Vector3 Right { get; set; } = Vector3.UnitX;

    /// <summary>The sounds of effects that started in the last tick, whether or not anything played them.</summary>
    public IReadOnlyList<HeardSound> Heard => _heard;

    /// <summary>Puts the listener where a camera is.</summary>
    /// <param name="view">The camera's view matrix.</param>
    public void Listen(Matrix4x4 view)
    {
        if (Matrix4x4.Invert(view, out Matrix4x4 camera))
        {
            (Position, Right) = (camera.Translation, new Vector3(camera.M11, camera.M12, camera.M13));
        }
    }

    /// <summary>Starts the sound of every effect that appeared in the tick just run. Call after every tick.</summary>
    public void HearEffects(World world)
    {
        _heard.Clear();
        foreach (DatumHandle details in world.State.Effects)
        {
            EffectData effect = world.State.Effects.Get(details);
            if (effect.Start == world.Tick - 1 && world.Objects.GetDefinition(effect.Object) is EffectTag { Sound: { Tag: { Permutations.Count: > 0 } sound } named })
            {
                Vector3 position = world.Objects.Get(effect.Object).Position;
                (int version, float volume) = Play(sound, position, effect.Start, effect.Seed);
                if (_heard.Count < _heard.Capacity)
                {
                    _heard.Add(new HeardSound(named.Slot!.Path, position, version, volume));
                }
            }
        }
    }

    /// <summary>Plays a sound at a place, and says which version was picked and how loud it is from here.</summary>
    /// <param name="source">A number for whatever made it, so that two things in one tick do not sound alike.</param>
    /// <param name="voice">Whose voice it is, or 0 for nobody's. See <see cref="SoundPlayer.Play"/>.</param>
    public (int Version, float Volume) Play(SoundTag sound, Vector3 position, int tick, uint source, uint voice = 0)
    {
        int version = FindVersion(sound.Permutations.Count, tick, source);
        Vector3 to = position - Position;
        float volume = FindVolume(sound, to.Length()) * sound.Permutations[version].Gain;
        float pan = to.Length() < 0.5f ? 0 : Vector3.Dot(Vector3.Normalize(to), Right) * MostPan;
        Sounds?.Play(sound, version, volume, pan, FindPitch(sound, tick, source), voice);
        return (version, volume);
    }

    /// <summary>Which version of a sound is heard. The same tick and source always give the same one.</summary>
    public static int FindVersion(int count, int tick, uint source) => (int)(Mix(tick, source) % (uint)count);

    /// <summary>How loud a sound is at a distance: all of it inside its nearest distance, fading to nothing at its furthest.</summary>
    public static float FindVolume(SoundTag sound, float distance)
    {
        float fade = sound.MaximumDistance - sound.MinimumDistance;
        float share = fade <= 0 ? distance <= sound.MinimumDistance ? 1 : 0 : 1 - (distance - sound.MinimumDistance) / fade;
        return Math.Clamp(share, 0, 1) * sound.Gain;
    }

    /// <summary>How much higher or lower a sound is played, within what its tag allows.</summary>
    public static float FindPitch(SoundTag sound, int tick, uint source)
    {
        float share = (Mix(tick + 7919, source) & 0xFFFF) / 65535f;
        return sound.RandomPitchBounds.Min + (sound.RandomPitchBounds.Max - sound.RandomPitchBounds.Min) * share;
    }

    /// <summary>Scrambles a tick and a source into a number that looks random but is always the same.</summary>
    private static uint Mix(int tick, uint source)
    {
        uint mixed = (uint)tick * 2654435761 ^ source * 2246822519;
        mixed ^= mixed >> 15;
        mixed *= 2246822519;
        return mixed ^ mixed >> 13;
    }
}

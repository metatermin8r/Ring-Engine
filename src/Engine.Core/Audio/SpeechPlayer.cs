using System.Numerics;
using Engine.Core.Actors;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Audio;

/// <summary>Something that was said a moment ago, for drawing over the level.</summary>
/// <param name="Position">Where the speaker was, in case they are gone.</param>
/// <param name="Text">What they said, or the name of the line in brackets if they have no sound for it.</param>
/// <param name="End">The tick at which to stop showing it.</param>
public readonly record struct SpokenLine(DatumHandle Speaker, Vector3 Position, string Text, int End);

/// <summary>
/// Turns what the simulation says was spoken into sound, and remembers it for a
/// moment so that it can be shown as text. Which version of a line is heard
/// follows from the tick and the speaker, so a replay sounds the same.
/// </summary>
public sealed class SpeechPlayer
{
    /// <summary>How long a line stays on screen.</summary>
    private const float SecondsShown = 2.5f;

    /// <summary>How far to one side a speaker beside the listener is heard.</summary>
    private const float MostPan = 0.8f;

    private static readonly string[] Unspoken =
        [.. Enum.GetNames<DialogueSlot>().Select(name => $"({string.Concat(name.Select((c, i) => char.IsUpper(c) && i > 0 ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()))})")];

    private readonly List<SpokenLine> _recent = new(64);

    /// <summary>What plays the sounds, or null to play nothing and only keep track.</summary>
    public SoundPlayer? Sounds { get; set; }

    /// <summary>Where the listener is, and which way is to their right.</summary>
    public Vector3 Listener { get; set; }

    public Vector3 ListenerRight { get; set; } = Vector3.UnitX;

    /// <summary>What has been said in the last few seconds.</summary>
    public IReadOnlyList<SpokenLine> Recent => _recent;

    /// <summary>Call after every tick, before the next one starts.</summary>
    public void Collect(World world)
    {
        // Going back in time, as a reset does, drops whatever has not been said yet.
        int tick = world.Tick;
        for (int i = _recent.Count - 1; i >= 0; i--)
        {
            if (tick >= _recent[i].End || tick < _recent[i].End - EngineInfo.ToTicks(SecondsShown))
            {
                _recent.RemoveAt(i);
            }
        }
        foreach (ref readonly SpeechData line in world.Actors.Spoken)
        {
            string text = Unspoken[(int)line.Slot];
            if (world.Level.Definitions[line.Definition].Tag is BipedTag { Dialogue.Tag: DialogueTag dialogue }
                && dialogue.Find(line.Slot) is { Permutations.Count: > 0 } sound)
            {
                int version = FindVersion(sound.Permutations.Count, tick, line.Speaker);
                text = sound.Permutations[version].Name;
                Vector3 to = line.Position - Listener;
                float pan = to.Length() < 0.5f ? 0 : Vector3.Dot(Vector3.Normalize(to), ListenerRight) * MostPan;
                Sounds?.Play(
                    sound, version, FindVolume(sound, to.Length()) * sound.Permutations[version].Gain, pan,
                    FindPitch(sound, tick, line.Speaker), (uint)line.Speaker.Index << 16 | line.Speaker.Salt);
            }

            if (_recent.Count < _recent.Capacity)
            {
                _recent.Add(new SpokenLine(line.Speaker, line.Position, text, tick + EngineInfo.ToTicks(SecondsShown)));
            }
        }
    }

    /// <summary>Puts the listener where a camera is.</summary>
    /// <param name="view">The camera's view matrix.</param>
    public void Listen(Matrix4x4 view)
    {
        if (Matrix4x4.Invert(view, out Matrix4x4 camera))
        {
            (Listener, ListenerRight) = (camera.Translation, new Vector3(camera.M11, camera.M12, camera.M13));
        }
    }

    /// <summary>Which version of a sound is heard. The same tick and speaker always give the same one.</summary>
    public static int FindVersion(int count, int tick, DatumHandle speaker) => (int)(Mix(tick, speaker) % (uint)count);

    /// <summary>How loud a sound is at a distance: all of it inside its nearest distance, fading to nothing at its furthest.</summary>
    public static float FindVolume(SoundTag sound, float distance)
    {
        float fade = sound.MaximumDistance - sound.MinimumDistance;
        float share = fade <= 0 ? distance <= sound.MinimumDistance ? 1 : 0 : 1 - (distance - sound.MinimumDistance) / fade;
        return Math.Clamp(share, 0, 1) * sound.Gain;
    }

    /// <summary>How much higher or lower a sound is played, within what its tag allows.</summary>
    public static float FindPitch(SoundTag sound, int tick, DatumHandle speaker)
    {
        float share = (Mix(tick + 7919, speaker) & 0xFFFF) / 65535f;
        return sound.RandomPitchBounds.Min + (sound.RandomPitchBounds.Max - sound.RandomPitchBounds.Min) * share;
    }

    /// <summary>Scrambles a tick and a speaker into a number that looks random but is always the same.</summary>
    private static uint Mix(int tick, DatumHandle speaker)
    {
        uint mixed = (uint)tick * 2654435761 ^ ((uint)speaker.Index << 16 | speaker.Salt) * 2246822519;
        mixed ^= mixed >> 15;
        mixed *= 2246822519;
        return mixed ^ mixed >> 13;
    }
}

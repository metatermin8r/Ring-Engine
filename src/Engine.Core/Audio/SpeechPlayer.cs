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
/// moment so that it can be shown as text.
/// </summary>
public sealed class SpeechPlayer
{
    /// <summary>How long a line stays on screen.</summary>
    private const float SecondsShown = 2.5f;

    private static readonly string[] Unspoken =
        [.. Enum.GetNames<DialogueSlot>().Select(name => $"({string.Concat(name.Select((c, i) => char.IsUpper(c) && i > 0 ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()))})")];

    private readonly List<SpokenLine> _recent = new(64);

    /// <summary>What has been said in the last few seconds.</summary>
    public IReadOnlyList<SpokenLine> Recent => _recent;

    /// <summary>Call after every tick, before the next one starts.</summary>
    /// <param name="listener">Where it is heard from.</param>
    public void Collect(World world, SoundListener listener)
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
                // A speaker only says one thing at a time, so its handle is also its voice.
                uint speaker = (uint)line.Speaker.Index << 16 | line.Speaker.Salt;
                text = sound.Permutations[listener.Play(sound, line.Position, tick, speaker, speaker, line.Version).Version].Name;
            }

            if (_recent.Count < _recent.Capacity)
            {
                _recent.Add(new SpokenLine(line.Speaker, line.Position, text, tick + EngineInfo.ToTicks(SecondsShown)));
            }
        }

        // The lines of conversations are heard through the listener, and only written here.
        ReadOnlySpan<ConversationData> states = world.Actors.Conversations.States;
        for (int i = 0; i < states.Length; i++)
        {
            ConversationData now = states[i];
            DatumHandle speaker = world.Actors.Conversations.FindSpeaker(i);
            if (now.Status != ConversationStatus.Playing || now.IsSaid == 0 || now.LineStart != tick - 1
                || _recent.Count == _recent.Capacity || !world.Objects.Exists(speaker))
            {
                continue;
            }

            string text = world.Actors.Conversations.FindSound(i) is { Permutations.Count: > 0 } sound
                ? sound.Permutations[Math.Clamp(now.Version, 0, sound.Permutations.Count - 1)].Name
                : $"({world.Level.Conversations[i].Source.Name} {now.Line})";
            _recent.Add(new SpokenLine(speaker, world.Objects.Get(speaker).Position, text, tick + EngineInfo.ToTicks(SecondsShown)));
        }
    }
}

using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Actors;

/// <summary>Something a biped said during the last tick.</summary>
public struct SpeechData
{
    /// <summary>Who said it. They may already be gone, if it was the last thing they said.</summary>
    public DatumHandle Speaker;

    /// <summary>Where their middle was.</summary>
    public Vector3 Position;

    /// <summary>What they are: an index into <see cref="Level.Definitions"/>. Their tag says which dialogue they speak with.</summary>
    public int Definition;

    public DialogueSlot Slot;

    /// <summary>Which version of the line it is, if its dialogue has a sound for it.</summary>
    public int Version;
}

/// <summary>
/// Decides who says what, and when. It only decides: the lines for a tick are left
/// in the state block for a front-end to play. As in Halo, a speaker is busy for
/// as long as its line lasts, which is read from the sound's tag and never from
/// anything that plays it. So a level plays out the same with the sound on, off,
/// or with no sound card at all (Law 3).
/// </summary>
internal sealed class Speech(World world)
{
    /// <summary>
    /// How long an actor counts as still speaking when its dialogue has no sound for the line.
    /// About as long as a short one. Only something more urgent cuts in before then.
    /// </summary>
    private const float SecondsPerLine = 1.25f;

    /// <summary>How long the rest of an encounter stays quiet after one of them speaks, so they do not all say the same thing.</summary>
    private const float SecondsBetweenSpeakers = 0.7f;

    /// <summary>How long an actor that has cried out in pain takes small hits without a sound. Under fire it would otherwise never stop.</summary>
    private const float SecondsBetweenGrunts = 5;

    /// <summary>How long ago an enemy must have been lost for seeing them again to be worth a remark.</summary>
    internal const float SecondsToForget = 2;

    private Span<SpeechData> Lines => world.State.Speech.Items;

    private ref int Count => ref world.State.SpeechCount;

    /// <summary>What was said during the last tick.</summary>
    internal ReadOnlySpan<SpeechData> Spoken => Lines[..Count];

    /// <summary>Forgets the last tick's lines. Call at the start of every tick.</summary>
    internal void StartTick()
    {
        Lines[..Count].Clear();
        Count = 0;
    }

    /// <summary>Has a biped say its line for a situation, unless it is busy speaking or someone beside it just spoke.</summary>
    /// <summary>Says a line if the speaker's character has one for it, and a plainer line if not.</summary>
    internal void Say(DatumHandle biped, DialogueSlot slot, DialogueSlot otherwise) =>
        Say(biped, slot != otherwise && world.Objects.Exists(biped) && world.Objects.Get(biped) is { Type: ObjectType.Biped } body
            && world.Level.Definitions[body.Definition].Tag is BipedTag { Dialogue.Tag: DialogueTag dialogue } && dialogue.Find(slot) is not null
            ? slot : otherwise);

    internal void Say(DatumHandle biped, DialogueSlot slot)
    {
        if (world.State.IsSpeechOff != 0 || Count == Lines.Length || !world.Objects.Exists(biped))
        {
            return;
        }

        ObjectData body = world.Objects.Get(biped);
        if (body.Type != ObjectType.Biped)
        {
            return;
        }

        int tick = world.Tick;
        int priority = FindPriority(slot);

        // Which version of the line it would be, and how long that lasts.
        int version = 0;
        float seconds = SecondsPerLine;
        if (world.Level.Definitions[body.Definition].Tag is BipedTag { Dialogue.Tag: DialogueTag dialogue }
            && dialogue.Find(slot) is { Permutations.Count: > 0 } sound)
        {
            version = SoundTag.PickVersion(sound.Permutations.Count, tick, (uint)biped.Index << 16 | biped.Salt);
            seconds = sound.GetSeconds(version);
        }

        ref ActorData actor = ref world.State.Actors.Items[body.Details.Index];
        if (actor.IsActive)
        {
            bool isGrunt = slot is DialogueSlot.PainShield or DialogueSlot.PainBodyMinor;
            if ((tick < actor.NextSpeech && priority <= actor.SpeechPriority) || (isGrunt && tick < actor.NextGrunt))
            {
                return;
            }

            if (isGrunt || slot is DialogueSlot.PainBodyMajor or DialogueSlot.PainFalling)
            {
                actor.NextGrunt = tick + EngineInfo.ToTicks(SecondsBetweenGrunts);
            }

            if (actor.Encounter != 0 && !IsItsOwn(slot))
            {
                // One says it for all of them.
                ref EncounterData encounter = ref world.State.Encounters.Items[actor.Encounter - 1];
                if (tick < encounter.NextSpeech)
                {
                    return;
                }

                encounter.NextSpeech = tick + EngineInfo.ToTicks(SecondsBetweenSpeakers);
            }

            (actor.NextSpeech, actor.SpeechPriority) = (tick + Math.Max(EngineInfo.ToTicks(seconds), 1), priority);
        }
        else if (slot is not (DialogueSlot.DeathQuiet or DialogueSlot.DeathViolent or DialogueSlot.DeathFalling
            or DialogueSlot.DeathAgonizing or DialogueSlot.DeathFlying))
        {
            // Nobody keeps track of when a biped with no mind last spoke, so it only gets its last words.
            return;
        }

        Lines[Count++] = new SpeechData
        {
            Speaker = biped,
            Position = body.Position,
            Definition = body.Definition,
            Slot = slot,
            Version = version,
        };
    }

    /// <summary>Has an actor say something now and then when nothing else has made it speak. Call once per tick.</summary>
    /// <param name="index">Which actor it is, so that they do not all pick the same wait.</param>
    internal void Idle(ref ActorData actor, in BipedData biped, ActorTag tag, int index)
    {
        // Speaking for any reason puts off the next idle remark.
        TagBounds time = actor.Alertness == Alertness.Combat ? tag.CombatIdleSpeechTime : tag.NoncombatIdleSpeechTime;
        if (actor.NextIdleSpeech == 0 || actor.NextSpeech > actor.LastSpeechSeen)
        {
            actor.NextIdleSpeech = world.Tick + PickWait(time, index);
            actor.LastSpeechSeen = actor.NextSpeech;
            return;
        }

        // A wait that was picked while all was quiet is too long once a fight has started.
        actor.NextIdleSpeech = Math.Min(actor.NextIdleSpeech, world.Tick + EngineInfo.ToTicks(time.Max));

        if (world.Tick >= actor.NextIdleSpeech && actor.Action is not (ActorAction.Flee or ActorAction.Cower))
        {
            Say(biped.Object, actor.Alertness == Alertness.Combat ? DialogueSlot.IdleCombat : DialogueSlot.IdleNoncombat);
            actor.NextIdleSpeech = world.Tick + PickWait(time, index);
            actor.LastSpeechSeen = actor.NextSpeech;
        }
    }

    /// <summary>
    /// Picks a wait between two times, in ticks. It is worked out from the tick and the
    /// actor, and not drawn from the level's random numbers, so that talk never changes
    /// how a fight goes: turning it off, or changing how often they speak, leaves the rest alone.
    /// </summary>
    private int PickWait(TagBounds seconds, int index)
    {
        uint mixed = (uint)world.Tick * 2654435761 ^ (uint)(index + 1) * 2246822519;
        mixed ^= mixed >> 15;
        mixed *= 2246822519;
        mixed ^= mixed >> 13;
        float share = (mixed & 0xFFFF) / 65535f;
        return Math.Max(EngineInfo.ToTicks(seconds.Min + (seconds.Max - seconds.Min) * share), 1);
    }

    /// <summary>How readily a line cuts in on what the speaker is already saying. A higher number cuts in on a lower.</summary>
    private static int FindPriority(DialogueSlot slot) => slot switch
    {
        DialogueSlot.IdleNoncombat or DialogueSlot.IdleCombat => 0,

        // A grunt at a small hit gives way to anything worth saying.
        DialogueSlot.PainShield or DialogueSlot.PainBodyMinor => 1,
        DialogueSlot.PainBodyMajor or DialogueSlot.PainFalling or DialogueSlot.Surprise => 3,
        DialogueSlot.Flee or DialogueSlot.FleeLeaderDied or DialogueSlot.Berserk => 4,
        DialogueSlot.DeathQuiet or DialogueSlot.DeathViolent or DialogueSlot.DeathFalling or DialogueSlot.DeathAgonizing
            or DialogueSlot.DeathFlying => 5,
        _ => 2,
    };

    /// <summary>True for what each says for itself, such as pain. Anything else, one of an encounter says for all.</summary>
    private static bool IsItsOwn(DialogueSlot slot) => slot is DialogueSlot.PainBodyMinor or DialogueSlot.PainBodyMajor
        or DialogueSlot.PainShield or DialogueSlot.DeathQuiet or DialogueSlot.DeathViolent or DialogueSlot.Surprise
        or DialogueSlot.PainFalling or DialogueSlot.DeathFalling or DialogueSlot.DeathAgonizing or DialogueSlot.DeathFlying
        or DialogueSlot.Flee or DialogueSlot.FleeLeaderDied or DialogueSlot.Berserk;
}

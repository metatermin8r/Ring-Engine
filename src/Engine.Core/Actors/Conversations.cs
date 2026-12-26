using System.Numerics;
using System.Runtime.CompilerServices;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Actors;

/// <summary>How far a conversation has got. The numbers are Halo's, and scripts read them.</summary>
public enum ConversationStatus
{
    None,
    /// <summary>It could not begin yet, and goes on trying.</summary>
    TryingToBegin,
    /// <summary>Its next line waits for someone to come near a player.</summary>
    WaitingForPosition,
    Playing,
    /// <summary>Its last line is over, and it waits for a script to let it go on.</summary>
    WaitingToAdvance,
    CouldNotBegin,
    Finished,
    /// <summary>It began, and stopped before its last line was over.</summary>
    Aborted,
}

/// <summary>How one of the level's conversations is going. All times are ticks.</summary>
public struct ConversationData
{
    public ConversationStatus Status;

    /// <summary>When it began.</summary>
    public int Began;

    /// <summary>The line it is on, counting from 0: one being said, or the next one due.</summary>
    public int Line;

    /// <summary>When that line may be said, once its delay is over.</summary>
    public int LineReady;

    /// <summary>1 once that line has been started. It then started and ends at these ticks.</summary>
    public int IsSaid;
    public int LineStart;
    public int LineEnd;

    /// <summary>Which of the line's variants is heard, or -1 if it has no sound, and which version of that sound.</summary>
    public int Variant;
    public int Version;

    /// <summary>1 once a script has said it may go on past a line that waits to be told.</summary>
    public int MayAdvance;

    /// <summary>Which participants take part: one bit each.</summary>
    public int Present;

    /// <summary>Which participants it has had come up to a player, one bit each. They stay there until it is over.</summary>
    public int Moved;

    /// <summary>Who fills each participant's place. None for a voice from nowhere, and for one that does not take part.</summary>
    public ConversationSpeakers Speakers;
}

[InlineArray(GameState.MaxConversationParticipants)]
public struct ConversationSpeakers
{
    private DatumHandle _first;
}

/// <summary>
/// Plays the level's conversations, as in Halo: a script starts one by name,
/// someone is found for each participant, and the lines are said in turn. Like
/// all speech it only decides who says what and when. How long a line lasts is
/// read from its sound's tag, so a level plays out the same with the sound on or
/// off (Law 3).
/// </summary>
public sealed class Conversations
{
    /// <summary>What scripts get for the line of a conversation that is not playing. Halo's number.</summary>
    public const int NoLine = 999;

    /// <summary>While a line is said, only dying makes anyone taking part say something of their own.</summary>
    private const int LinePriority = 4;

    /// <summary>How far from straight ahead a player may be looking and still count as looking at someone.</summary>
    private const float LookingAngle = 30 * MathF.PI / 180;

    /// <summary>How often someone who has to come nearer picks a new way to the player, who may have moved.</summary>
    private const float SecondsBetweenWalks = 1;

    private readonly World _world;
    private readonly Senses _senses;

    internal Conversations(World world, Senses senses)
    {
        _world = world;
        _senses = senses;
    }

    private Span<ConversationData> All => _world.State.Conversations.Items;

    private Span<ActorData> Actors => _world.State.Actors.Items;

    /// <summary>How each of the level's conversations is going, in the scenario's order. Only valid until the next tick.</summary>
    public ReadOnlySpan<ConversationData> States => All[..Math.Min(_world.Level.Conversations.Length, All.Length)];

    private static bool IsGoing(ConversationStatus status) =>
        status is ConversationStatus.WaitingForPosition or ConversationStatus.Playing or ConversationStatus.WaitingToAdvance;

    // ---- What scripts ask ----

    /// <summary>
    /// Starts a conversation. Returns false if it could not begin and does not
    /// keep trying. Asking for one that is already going changes nothing.
    /// </summary>
    internal bool Start(int index)
    {
        ref ConversationData data = ref All[index];
        if (IsGoing(data.Status) || data.Status == ConversationStatus.TryingToBegin)
        {
            return true;
        }

        data = default;
        if (TryBegin(index, ref data))
        {
            return true;
        }

        bool keepsTrying = (_world.Level.Conversations[index].Source.Flags & ConversationFlags.KeepTryingToPlay) != 0;
        data.Status = keepsTrying ? ConversationStatus.TryingToBegin : ConversationStatus.CouldNotBegin;
        return keepsTrying;
    }

    /// <summary>Stops a conversation that is going, or that is trying to begin.</summary>
    internal void Stop(int index)
    {
        ref ConversationData data = ref All[index];
        if (IsGoing(data.Status))
        {
            Abort(ref data);
        }
        else if (data.Status == ConversationStatus.TryingToBegin)
        {
            data = default;
        }
    }

    /// <summary>
    /// Lets a conversation go on past a line that waits to be told. Said during
    /// that line, it is remembered until the line is over.
    /// </summary>
    internal void Advance(int index)
    {
        if (IsGoing(All[index].Status))
        {
            All[index].MayAdvance = 1;
        }
    }

    /// <summary>The line a conversation is on, counting from 0, or <see cref="NoLine"/> if it is not going.</summary>
    public int FindLine(int index) => IsGoing(All[index].Status) ? All[index].Line : NoLine;

    public ConversationStatus FindStatus(int index) => All[index].Status;

    // ---- What whoever plays the sound asks ----

    /// <summary>The sound of the line a conversation is saying, or null if it is saying nothing, or the line has no sound.</summary>
    public SoundTag? FindSound(int index)
    {
        ConversationData data = All[index];
        Conversation tag = _world.Level.Conversations[index].Source;
        return data.Status == ConversationStatus.Playing && data.IsSaid != 0 && (uint)data.Line < (uint)tag.Lines.Count
            && (uint)data.Variant < (uint)tag.Lines[data.Line].Variants.Count
            ? tag.Lines[data.Line].Variants[data.Variant].Sound.Tag
            : null;
    }

    /// <summary>
    /// Who is saying a conversation's line. None if it is a voice from nowhere or
    /// over a radio, which is heard as if beside whoever listens.
    /// </summary>
    public DatumHandle FindSpeaker(int index)
    {
        ConversationData data = All[index];
        ConversationInfo info = _world.Level.Conversations[index];
        if (!IsGoing(data.Status) || (uint)data.Line >= (uint)info.Source.Lines.Count)
        {
            return DatumHandle.None;
        }

        int speaker = info.Source.Lines[data.Line].Participant;
        return IsHeardEverywhere(info, speaker) ? DatumHandle.None : data.Speakers[speaker];
    }

    private static bool IsHeardEverywhere(ConversationInfo info, int participant) =>
        info.Participants[participant] is
        {
            Placement: < 0,
            Source.SelectionType: ConversationSelection.Disembodied or ConversationSelection.RadioUnit or ConversationSelection.RadioSergeant
        };

    // ---- Beginning ----

    /// <summary>Finds someone for each participant, and starts on the first line if everything it needs is so.</summary>
    private bool TryBegin(int index, ref ConversationData data)
    {
        ConversationInfo info = _world.Level.Conversations[index];
        Conversation tag = info.Source;
        DatumHandle player = _world.Player.Biped;
        Vector3? playerAt = player.IsNone ? null : _world.Objects.Get(player).Position;
        Team side = player.IsNone ? Team.Player : _world.Bipeds.Get(player).Team;

        var chosen = default(ConversationSpeakers);
        int present = 0;
        bool wantsAlternate = false;
        for (int i = 0; i < info.Participants.Length; i++)
        {
            ParticipantInfo part = info.Participants[i];
            ConversationParticipantFlags flags = part.Source.Flags;
            if ((flags & ConversationParticipantFlags.IsAlternate) != 0 && !wantsAlternate)
            {
                // Someone was found for the one it stands in for.
                continue;
            }

            wantsAlternate = false;
            bool isVoice = part.Placement == ParticipantInfo.Unnamed && part.Source.SelectionType == ConversationSelection.Disembodied;
            DatumHandle unit = isVoice ? DatumHandle.None
                : part.Placement != ParticipantInfo.Unnamed ? FindNamed(part, playerAt, tag.TriggerDistance)
                : Pick(part, chosen, side, player, playerAt, tag.TriggerDistance);
            if (isVoice || !unit.IsNone)
            {
                chosen[i] = unit;
                present |= 1 << i;
                continue;
            }

            bool hasAlternate = (flags & ConversationParticipantFlags.HasAlternate) != 0 && i + 1 < info.Participants.Length
                && (info.Participants[i + 1].Source.Flags & ConversationParticipantFlags.IsAlternate) != 0;
            if (hasAlternate)
            {
                wantsAlternate = true;
            }
            else if ((flags & ConversationParticipantFlags.Optional) == 0)
            {
                return false;
            }
        }

        var begun = new ConversationData { Began = _world.Tick, Line = -1, Variant = -1, Present = present, Speakers = chosen };
        if (!SuitsPlayer(info, begun, player) || ShouldStop(tag, begun))
        {
            return false;
        }

        // Whoever was picked for a participant that gives a name has that name from now on, as in Halo.
        for (int i = 0; i < info.Participants.Length; i++)
        {
            if (info.Participants[i].NewName >= 0 && !chosen[i].IsNone)
            {
                _world.Objects.SetName(info.Participants[i].NewName, chosen[i]);
            }
        }

        data = begun;
        GoToNext(tag, ref data);
        return true;
    }

    /// <summary>The object a participant names, if it is there, alive, free and near enough.</summary>
    private DatumHandle FindNamed(in ParticipantInfo part, Vector3? playerAt, float triggerDistance)
    {
        if (part.Placement < 0 || _world.Objects.FindPlaced(part.Placement) is not { IsNone: false } unit || IsTakingPart(unit))
        {
            return DatumHandle.None;
        }

        ObjectData body = _world.Objects.Get(unit);
        if (body.Type == ObjectType.Biped && _world.State.Bipeds.Get(body.Details).Health <= 0)
        {
            return DatumHandle.None;
        }

        return IsInReach(body.Position, playerAt, triggerDistance) ? unit : DatumHandle.None;
    }

    /// <summary>
    /// Picks an actor for a participant: the nearest to the player of those that
    /// suit it. Halo does not say which of several it takes.
    /// </summary>
    private DatumHandle Pick(
        in ParticipantInfo part, in ConversationSpeakers chosen, Team side, DatumHandle player, Vector3? playerAt, float triggerDistance)
    {
        ConversationSelection selection = part.Source.SelectionType;
        DatumHandle best = DatumHandle.None;
        float nearest = float.MaxValue;
        bool isRadio = selection is ConversationSelection.RadioUnit or ConversationSelection.RadioSergeant;
        bool bestLeads = false;

        // The vehicle the player is riding in, if any, for the two kinds that ask.
        DatumHandle ride = player.IsNone ? DatumHandle.None : _world.Bipeds.FindVehicle(player);
        foreach (DatumHandle details in _world.State.Bipeds)
        {
            ref readonly ActorData actor = ref Actors[details.Index];
            ref readonly BipedData biped = ref _world.State.Bipeds.Get(details);
            if (!actor.IsActive || biped.Health <= 0 || biped.Object == player
                || (part.Encounter != ParticipantInfo.Any && actor.Encounter != part.Encounter + 1)
                || (part.Actor != ParticipantInfo.Any && actor.Variant != part.Actor + 1)
                || (selection != ConversationSelection.AnyActor && _world.Actors.Allegiances.AreEnemies(side, biped.Team)))
            {
                continue;
            }

            // A sergeant is of a kind that some other kind in the level names as its leader.
            bool leads = actor.Variant > 0 && _world.Level.Leaders[actor.Variant - 1];
            if ((selection == ConversationSelection.InPlayersVehicle && (ride.IsNone || !biped.IsSeated || biped.Vehicle != ride))
                || (selection == ConversationSelection.NotInAVehicle && biped.IsSeated)
                || (selection == ConversationSelection.RadioSergeant && !leads))
            {
                continue;
            }

            // Where a sergeant is preferred, any sergeant comes before anyone nearer who is not one.
            bool isPreferred = selection == ConversationSelection.PreferSergeant && leads;
            Vector3 place = _world.Objects.Get(biped.Object).Position;
            float distance = playerAt is Vector3 at ? Vector3.DistanceSquared(place, at) : 0;
            if ((bestLeads && !isPreferred) || (distance >= nearest && isPreferred == bestLeads)
                || (!isRadio && !IsInReach(place, playerAt, triggerDistance)))
            {
                continue;
            }

            bool isChosen = false;
            for (int i = 0; i < GameState.MaxConversationParticipants; i++)
            {
                isChosen |= chosen[i] == biped.Object;
            }

            if (!isChosen && !IsTakingPart(biped.Object))
            {
                (best, nearest, bestLeads) = (biped.Object, distance, isPreferred);
            }
        }

        return best;
    }

    /// <summary>True if a place is within a conversation's trigger distance of the player. With no distance set, everywhere is.</summary>
    private static bool IsInReach(Vector3 place, Vector3? playerAt, float triggerDistance) =>
        triggerDistance <= 0 || (playerAt is Vector3 at && Vector3.DistanceSquared(place, at) <= triggerDistance * triggerDistance);

    /// <summary>True if someone is in a conversation that is going. Nobody is in two at once.</summary>
    internal bool IsTakingPart(DatumHandle unit) => FindPart(unit, out _) >= 0;

    /// <summary>True while a conversation has someone stand still, or come up to the player, so that nothing else should send them anywhere.</summary>
    internal bool Holds(DatumHandle unit) =>
        FindPart(unit, out int participant) is >= 0 and int index
        && (All[index].Status == ConversationStatus.WaitingForPosition || (All[index].Moved & 1 << participant) != 0
            || (_world.Level.Conversations[index].Source.Flags & ConversationFlags.StopOtherActions) != 0);

    /// <summary>The conversation that someone is taking part in, and as which participant. -1 if they are in none.</summary>
    private int FindPart(DatumHandle unit, out int participant)
    {
        participant = -1;
        if (unit.IsNone)
        {
            return -1;
        }

        ReadOnlySpan<ConversationData> states = States;
        for (int i = 0; i < states.Length; i++)
        {
            if (!IsGoing(states[i].Status))
            {
                continue;
            }

            for (int j = 0; j < GameState.MaxConversationParticipants; j++)
            {
                if ((states[i].Present & 1 << j) != 0 && states[i].Speakers[j] == unit)
                {
                    participant = j;
                    return i;
                }
            }
        }

        return -1;
    }

    /// <summary>True if the player is where a conversation needs them: in view of someone taking part, or looking their way.</summary>
    private bool SuitsPlayer(ConversationInfo info, in ConversationData data, DatumHandle player)
    {
        ConversationFlags flags = info.Source.Flags;
        bool mustSee = (flags & ConversationFlags.PlayerMustBeVisible) != 0;
        bool mustLook = (flags & ConversationFlags.PlayerMustBeLooking) != 0;
        if (!mustSee && !mustLook)
        {
            return true;
        }

        if (player.IsNone)
        {
            return false;
        }

        BipedData biped = _world.Bipeds.Get(player);
        Vector3 eye = FindHead(player);
        var ahead = new Vector3(
            -MathF.Sin(biped.Yaw) * MathF.Cos(biped.Pitch), MathF.Sin(biped.Pitch), -MathF.Cos(biped.Yaw) * MathF.Cos(biped.Pitch));
        float furthest = 0;
        for (int i = 0; i < info.Participants.Length; i++)
        {
            if (HasBody(info, data, i))
            {
                furthest = Math.Max(furthest, Vector3.Distance(FindHead(data.Speakers[i]), eye));
            }
        }

        _senses.WatchPlace(eye, furthest + 1);
        bool isSeen = false;
        bool isLookedAt = false;
        for (int i = 0; i < info.Participants.Length; i++)
        {
            if (!HasBody(info, data, i))
            {
                continue;
            }

            Vector3 head = FindHead(data.Speakers[i]);
            Vector3 to = head - eye;
            isSeen |= mustSee && _senses.CanSeePlace(head, eye);
            isLookedAt |= mustLook && (to.LengthSquared() < 0.0001f || Vector3.Dot(Vector3.Normalize(to), ahead) >= MathF.Cos(LookingAngle));
        }

        return (!mustSee || isSeen) && (!mustLook || isLookedAt);
    }

    /// <summary>True for a participant who is somewhere near the player, and not a voice from nowhere or over a radio.</summary>
    private bool HasBody(ConversationInfo info, in ConversationData data, int participant) =>
        (data.Present & 1 << participant) != 0 && !IsHeardEverywhere(info, participant) && _world.Objects.Exists(data.Speakers[participant]);

    /// <summary>Where the eyes of a biped are, or the middle of anything else.</summary>
    private Vector3 FindHead(DatumHandle unit)
    {
        ObjectData body = _world.Objects.Get(unit);
        return body.Type == ObjectType.Biped
            ? body.Position + new Vector3(0, BipedSystem.EyeOffset((BipedTag)_world.Objects.GetDefinition(unit)), 0)
            : body.Position;
    }

    // ---- Playing ----

    /// <summary>Moves every conversation on. Call once per tick, before actors act.</summary>
    internal void Update()
    {
        Span<ConversationData> all = All;
        for (int i = 0; i < _world.Level.Conversations.Length && i < all.Length; i++)
        {
            if (all[i].Status == ConversationStatus.TryingToBegin)
            {
                TryBegin(i, ref all[i]);
            }
            else if (IsGoing(all[i].Status))
            {
                Run(_world.Level.Conversations[i], ref all[i]);
            }
        }
    }

    private void Run(ConversationInfo info, ref ConversationData data)
    {
        Conversation tag = info.Source;
        if (ShouldStop(tag, data))
        {
            Abort(ref data);
            return;
        }

        int tick = _world.Tick;
        ConversationLine line = tag.Lines[data.Line];
        bool isThere = IsThere(data, line.Participant);
        if (data.IsSaid == 0)
        {
            if (tick < data.LineReady)
            {
                return;
            }

            if (!isThere)
            {
                // Its speaker died while it waited, so it is left out.
                GoToNext(tag, ref data);
            }
            else if (!AreNearby(info, data, line))
            {
                data.Status = ConversationStatus.WaitingForPosition;
            }
            else
            {
                Say(info, ref data, line);
            }

            return;
        }

        if (tick < data.LineEnd && isThere)
        {
            return;
        }

        // A speaker who dies is cut off.
        data.LineEnd = Math.Min(data.LineEnd, tick);
        if ((line.Flags & ConversationLineFlags.WaitAfterUntilToldToAdvance) != 0 && data.MayAdvance == 0)
        {
            data.Status = ConversationStatus.WaitingToAdvance;
            return;
        }

        GoToNext(tag, ref data);
    }

    /// <summary>Goes on to the next line whose speaker is there to say it. After the last, the conversation is over.</summary>
    private void GoToNext(Conversation tag, ref ConversationData data)
    {
        for (int next = data.Line + 1; next < tag.Lines.Count; next++)
        {
            ConversationLine line = tag.Lines[next];
            if (line.Participant < tag.Participants.Count && IsThere(data, line.Participant))
            {
                data.Status = ConversationStatus.Playing;
                data.Line = next;
                data.LineReady = _world.Tick + EngineInfo.ToTicks(line.LineDelayTime);
                (data.IsSaid, data.LineStart, data.LineEnd, data.Variant, data.Version, data.MayAdvance) = (0, 0, 0, -1, 0, 0);
                return;
            }
        }

        data.Status = ConversationStatus.Finished;
        (data.IsSaid, data.MayAdvance) = (0, 0);
    }

    private void Say(ConversationInfo info, ref ConversationData data, ConversationLine line)
    {
        // The speaker's own voice if the line has it, and otherwise the first voice it has.
        DatumHandle speaker = data.Speakers[line.Participant];
        int voice = !speaker.IsNone && _world.Objects.GetDefinition(speaker) is BipedTag body ? body.DialogueVariantNumber : -1;
        int variant = -1;
        for (int i = 0; i < line.Variants.Count; i++)
        {
            if (line.Variants[i].Sound.Tag is not { Permutations.Count: > 0 })
            {
                continue;
            }

            if (line.Variants[i].VariantNumber == voice)
            {
                variant = i;
                break;
            }

            variant = variant < 0 ? i : variant;
        }

        // A line with no sound is over at once.
        int tick = _world.Tick;
        int version = 0;
        int length = 0;
        if (variant >= 0)
        {
            SoundTag sound = line.Variants[variant].Sound.Tag!;
            version = SoundTag.PickVersion(sound.Permutations.Count, tick, 0xC0000000 | (uint)info.Index << 8 | (uint)data.Line);
            length = Math.Max(EngineInfo.ToTicks(sound.GetSeconds(version)), 1);
        }

        data.Status = ConversationStatus.Playing;
        (data.IsSaid, data.LineStart, data.LineEnd, data.Variant, data.Version) = (1, tick, tick + length, variant, version);

        // Nobody taking part says anything of their own over the top.
        for (int i = 0; i < GameState.MaxConversationParticipants; i++)
        {
            if ((data.Present & 1 << i) != 0 && _world.Objects.Exists(data.Speakers[i])
                && _world.Objects.Get(data.Speakers[i]) is { Type: ObjectType.Biped } member)
            {
                ref ActorData actor = ref Actors[member.Details.Index];
                if (actor.IsActive && data.LineEnd > actor.NextSpeech)
                {
                    (actor.NextSpeech, actor.SpeechPriority) = (data.LineEnd, LinePriority);
                }
            }
        }
    }

    private static void Abort(ref ConversationData data)
    {
        data.Status = ConversationStatus.Aborted;
        (data.IsSaid, data.MayAdvance) = (0, 0);
    }

    /// <summary>True if a participant takes part and can still speak: a voice from nowhere always can.</summary>
    private bool IsThere(in ConversationData data, int participant)
    {
        if ((data.Present & 1 << participant) == 0)
        {
            return false;
        }

        DatumHandle unit = data.Speakers[participant];
        return unit.IsNone || IsAlive(unit);
    }

    private bool IsAlive(DatumHandle unit) =>
        _world.Objects.Exists(unit)
        && (_world.Objects.Get(unit) is not { Type: ObjectType.Biped } body || _world.State.Bipeds.Get(body.Details).Health > 0);

    /// <summary>True if something a conversation's flags name has happened to someone taking part.</summary>
    private bool ShouldStop(Conversation tag, in ConversationData data)
    {
        ConversationFlags flags = tag.Flags;
        for (int i = 0; i < GameState.MaxConversationParticipants; i++)
        {
            DatumHandle unit = data.Speakers[i];
            if ((data.Present & 1 << i) == 0 || unit.IsNone)
            {
                continue;
            }

            if (!IsAlive(unit))
            {
                if ((flags & ConversationFlags.StopIfDeath) != 0)
                {
                    return true;
                }

                continue;
            }

            if (_world.Objects.Get(unit) is not { Type: ObjectType.Biped } body)
            {
                continue;
            }

            int lastHurt = _world.State.Bipeds.Get(body.Details).LastHurt;
            if ((flags & ConversationFlags.StopIfDamaged) != 0 && lastHurt > 0 && lastHurt >= data.Began)
            {
                return true;
            }

            ref readonly ActorData actor = ref Actors[body.Details.Index];
            for (int j = 0; actor.IsActive && j < Props.Count; j++)
            {
                ref readonly Prop prop = ref actor.Props[j];
                if (prop.Unit.IsNone)
                {
                    continue;
                }

                if (((flags & ConversationFlags.StopIfVisibleEnemy) != 0 && prop.IsVisible != 0)
                    || ((flags & ConversationFlags.StopIfAlertedToEnemy) != 0 && prop.Knowledge != Knowledge.Glimpsed))
                {
                    return true;
                }
            }
        }

        return false;
    }

    // ---- Coming near, and looking ----

    /// <summary>True if everyone a line waits for is within the run-to-player distance of the player.</summary>
    private bool AreNearby(ConversationInfo info, in ConversationData data, ConversationLine line)
    {
        for (int i = 0; i < info.Participants.Length; i++)
        {
            if (MustComeNearer(info, data, line, i))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>True if a line waits for a participant who is still too far from the player.</summary>
    private bool MustComeNearer(ConversationInfo info, in ConversationData data, ConversationLine line, int participant)
    {
        bool isWaitedFor = (line.Flags & ConversationLineFlags.WaitUntilEveryoneNearby) != 0
            || ((line.Flags & ConversationLineFlags.WaitUntilSpeakerNearby) != 0 && participant == line.Participant);
        float distance = info.Source.RunToPlayerDist;
        if (!isWaitedFor || distance <= 0 || _world.Player.Biped is not { IsNone: false } player || !HasBody(info, data, participant)
            || !IsAlive(data.Speakers[participant]) || data.Speakers[participant] == player)
        {
            return false;
        }

        Vector3 from = _world.Objects.Get(data.Speakers[participant]).Position;
        return Vector3.DistanceSquared(from, _world.Objects.Get(player).Position) > distance * distance;
    }

    /// <summary>
    /// Has an actor do what its conversation asks of it: come nearer, stand still,
    /// or look at someone. Call when it has nobody to fight. Returns true if that
    /// is all it does this tick.
    /// </summary>
    /// <param name="slot">Which actor it is, so that they do not all look for a way in the same tick.</param>
    internal bool Direct(ref ActorData actor, ref BipedData biped, BipedTag bodyTag, Vector3 eye, int slot)
    {
        int index = FindPart(biped.Object, out int participant);
        if (index < 0)
        {
            return false;
        }

        ConversationInfo info = _world.Level.Conversations[index];
        ref ConversationData data = ref All[index];
        ConversationLine line = info.Source.Lines[data.Line];
        bool isWalking = _world.Navigation.Get(biped.Object).State == WalkState.Walking;
        if (data.Status == ConversationStatus.WaitingForPosition && MustComeNearer(info, data, line, participant))
        {
            // The player may have moved since it set off, so it looks for a way again now and then.
            if (!isWalking || (_world.Tick + slot) % EngineInfo.ToTicks(SecondsBetweenWalks) == 0)
            {
                _world.Navigation.Walk(biped.Object, _world.Objects.Get(_world.Player.Biped).Position);
            }

            data.Moved |= 1 << participant;
            actor.Action = ActorAction.Wait;
            return true;
        }

        // One that came up to the player stays to hear the rest.
        bool staysStill = data.Status == ConversationStatus.WaitingForPosition || (data.Moved & 1 << participant) != 0
            || (info.Source.Flags & ConversationFlags.StopOtherActions) != 0;
        Vector3? look = FindLook(info, data, line, participant);
        if (!staysStill && (look is null || isWalking))
        {
            return false;
        }

        if (isWalking)
        {
            _world.Navigation.Halt(biped.Object);
        }

        // It goes back to where it belongs once the talk is over.
        actor.Action = ActorAction.Wait;
        if (look is Vector3 place)
        {
            ActorSystem.Face(ref biped, bodyTag, eye, place);
        }

        return true;
    }

    /// <summary>Where a participant looks while a line is said, or null if the line does not say.</summary>
    private Vector3? FindLook(ConversationInfo info, in ConversationData data, ConversationLine line, int participant)
    {
        if (data.Status != ConversationStatus.Playing || data.IsSaid == 0 || _world.Tick >= data.LineEnd)
        {
            return null;
        }

        int speaker = line.Participant;
        bool isAddressee = line.Addressee == ConversationAddressee.Participant && participant == line.AddresseeParticipant;
        bool looksAtSpeaker = (line.Flags & ConversationLineFlags.EveryoneLookAtSpeaker) != 0
            || ((line.Flags & ConversationLineFlags.AddresseeLookAtSpeaker) != 0 && isAddressee);
        if (participant != speaker && looksAtSpeaker && HasBody(info, data, speaker))
        {
            return FindHead(data.Speakers[speaker]);
        }

        if (isAddressee || (line.Flags & ConversationLineFlags.EveryoneLookAtAddressee) == 0)
        {
            return null;
        }

        return line.Addressee switch
        {
            ConversationAddressee.Player when _world.Player.Biped is { IsNone: false } player => FindHead(player),
            ConversationAddressee.Participant when line.AddresseeParticipant < info.Participants.Length
                && HasBody(info, data, line.AddresseeParticipant) => FindHead(data.Speakers[line.AddresseeParticipant]),
            _ => null,
        };
    }

    /// <summary>Call after an edit. A conversation that was changed is forgotten, since its lines and participants may not be the same.</summary>
    internal void Renumber(Level old)
    {
        Span<ConversationData> all = All;
        for (int i = 0; i < all.Length; i++)
        {
            // An edit leaves every conversation it did not touch as the very same instance.
            if (i >= old.Conversations.Length || i >= _world.Level.Conversations.Length
                || !ReferenceEquals(old.Conversations[i].Source, _world.Level.Conversations[i].Source))
            {
                all[i] = default;
            }
        }
    }
}

using System.Numerics;
using Engine.Core.Actors;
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

    /// <summary>Marks the voice of a script's sound, so that it never matches a speaker's.</summary>
    private const uint ScriptVoice = 0xFFFF0000;

    /// <summary>Marks the voice of a conversation's line, in the same way.</summary>
    private const uint ConversationVoice = 0xFFFE0000;

    private readonly List<HeardSound> _heard = new(64);

    // Which line each of the level's conversations was saying when it was last looked at, and since when.
    private readonly (int Line, int Start)[] _talking = new (int, int)[GameState.MaxConversations];

    // Which sound each of the level's slots for scripts held when it was last looked at, and since when.
    private readonly (int Sound, int Start)[] _scripted = new (int, int)[GameState.MaxScriptSounds];

    // What each of the level's slots for looping sounds was doing when it was last looked at. None of it is part of the level.
    private readonly LoopState[] _looping = new LoopState[GameState.MaxLoopingSounds];

    /// <summary>The voices of looping sounds, one for each slot.</summary>
    private const uint LoopVoice = 0xFFFE0000;

    /// <summary>The voices of the player's warning sounds: their shield coming back, low and gone, and their health low.</summary>
    private const uint WarningVoice = 0xFFFD0000;

    /// <summary>The voices of vehicles' engines, one for each vehicle a level can hold.</summary>
    private const uint EngineVoice = 0xFFFC0000;

    // What each vehicle's engine was doing when it was last looked at. None of it is part of the level.
    private readonly EngineState[] _engines = new EngineState[GameState.MaxVehicles];

    // Which of the four warnings was going round when the player was last looked at, how much shield
    // they had then, and the last tick looked at. None of it is part of the level.
    private readonly bool[] _warning = new bool[4];
    private float _shieldBefore;
    private int _warnedAt = -1;

    /// <summary>What plays the sounds, or null to play nothing and only keep track.</summary>
    public SoundPlayer? Sounds { get; set; }

    public Vector3 Position { get; set; }

    /// <summary>Which way is to the listener's right.</summary>
    public Vector3 Right { get; set; } = Vector3.UnitX;

    /// <summary>The sounds of effects, and those scripts asked for, that started in the last tick, whether or not anything played them.</summary>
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

    /// <summary>
    /// Starts every sound a script asked for in the tick just run, and stops any
    /// that a script stopped. Call after <see cref="HearEffects"/>. A sound found
    /// part way through, as after going back to a checkpoint, is not joined.
    /// </summary>
    public void HearScriptSounds(World world)
    {
        ReadOnlySpan<ScriptSoundData> slots = world.ScriptSounds.Slots;
        for (int i = 0; i < slots.Length; i++)
        {
            ScriptSoundData now = slots[i];
            bool isOn = now.Sound != 0 && now.End > world.Tick - 1;
            (int Sound, int Start) wanted = isOn ? (now.Sound, now.Start) : default;
            if (wanted == _scripted[i])
            {
                continue;
            }

            uint voice = ScriptVoice | (uint)i;
            if (_scripted[i].Sound != 0)
            {
                Sounds?.Stop(voice);
            }

            _scripted[i] = wanted;
            if (!isOn || now.Start < world.Tick - 1 || now.Sound > world.Level.ScriptSounds.Length
                || world.Level.ScriptSounds[now.Sound - 1] is not { Permutations.Count: > 0 } sound)
            {
                continue;
            }

            // With nothing to come from, it is heard right where the listener is.
            Vector3 position = world.Objects.Exists(now.Object) ? world.Objects.Get(now.Object).Position : Position;
            (int version, float volume) = Play(sound, position, now.Start, voice, voice, now.Version, now.Scale);
            if (_heard.Count < _heard.Capacity)
            {
                _heard.Add(new HeardSound(world.Level.Scenario.References[now.Sound - 1].Sound.Slot!.Path, position, version, volume));
            }
        }
    }

    /// <summary>
    /// Starts every line a conversation began in the tick just run, and cuts off
    /// any that was stopped. Call after <see cref="HearEffects"/>. Like a script's
    /// sound, a line found part way through is not joined.
    /// </summary>
    public void HearConversations(World world)
    {
        ReadOnlySpan<ConversationData> states = world.Actors.Conversations.States;
        for (int i = 0; i < _talking.Length; i++)
        {
            ConversationData now = i < states.Length ? states[i] : default;
            bool isOn = now.Status == ConversationStatus.Playing && now.IsSaid != 0 && now.LineEnd > world.Tick - 1;
            (int Line, int Start) wanted = isOn ? (now.Line + 1, now.LineStart) : default;
            if (wanted == _talking[i])
            {
                continue;
            }

            uint voice = ConversationVoice | (uint)i;
            if (_talking[i].Line != 0)
            {
                Sounds?.Stop(voice);
            }

            _talking[i] = wanted;
            if (!isOn || now.LineStart < world.Tick - 1 || world.Actors.Conversations.FindSound(i) is not { Permutations.Count: > 0 } sound)
            {
                continue;
            }

            // A voice from nowhere, or over a radio, is heard right where the listener is.
            DatumHandle speaker = world.Actors.Conversations.FindSpeaker(i);
            Vector3 position = world.Objects.Exists(speaker) ? world.Objects.Get(speaker).Position : Position;
            (int version, float volume) = Play(sound, position, now.LineStart, voice, voice, now.Version);
            if (_heard.Count < _heard.Capacity)
            {
                string path = world.Level.Conversations[i].Source.Lines[now.Line].Variants[now.Variant].Sound.Slot!.Path;
                _heard.Add(new HeardSound(path, position, version, volume));
            }
        }
    }

    /// <summary>Where the playing of one looping sound has got to.</summary>
    /// <param name="Phase">0 for nothing, 1 while its start plays, 2 once its loop is going round.</param>
    /// <param name="LoopAt">The tick its loop takes over from its start.</param>
    private record struct LoopState(int Sound, int Start, int Phase, int LoopAt, int IsAlternate, float Scale);

    /// <summary>What one vehicle's engine sounds like.</summary>
    /// <param name="Sound">The loop that is going round, or null for none.</param>
    /// <param name="Vehicle">Whose it is, so that another made in its place starts afresh.</param>
    /// <param name="Scale">Its speed as a share of its top speed, from 0 to 1.</param>
    /// <param name="Volume">How loud it is where the listener is.</param>
    /// <param name="Pitch">How high it sounds. 1 is as recorded.</param>
    public readonly record struct EngineState(SoundTag? Sound, DatumHandle Vehicle, float Scale, float Volume, float Pitch);

    /// <summary>What a vehicle's engine sounds like now. For tests and for Builder.</summary>
    /// <param name="slot">Which of the level's vehicles, by its place in their pool.</param>
    public EngineState GetEngine(int slot) => _engines[slot];

    /// <summary>
    /// Keeps the engine of every vehicle with a driver going round, as loud and as high as its speed makes
    /// it. Halo attaches a looping sound to the vehicle and scales it by one of the vehicle's own numbers.
    /// Here the number is always its speed as a share of its top speed, and the loop's sound says what that
    /// does, by Halo's zero and one modifiers. Nothing is kept in the level: an engine found already running,
    /// as after going back to a checkpoint, just goes on. Call after every tick.
    /// </summary>
    public void HearVehicles(World world)
    {
        for (int slot = 0; slot < _engines.Length; slot++)
        {
            ref EngineState was = ref _engines[slot];
            uint voice = EngineVoice | (uint)slot;
            DatumHandle handle = world.Vehicles.FindInSlot(slot);
            SoundLoopingTag? tag = handle.IsNone ? null : ((VehicleTag)world.Objects.GetDefinition(handle)).EngineSound.Tag;
            SoundTag? loop = tag?.Loop.Tag is { Permutations.Count: > 0 } sound && !world.Vehicles.IsWreck(handle)
                && !world.Vehicles.FindDriver(handle).IsNone ? sound : null;
            if (loop is null)
            {
                if (was.Sound is not null)
                {
                    // The driver is out, or it is gone. It runs down, if it has a sound for that.
                    Sounds?.Stop(voice);
                    if (world.Objects.Exists(was.Vehicle) && world.Objects.GetDefinition(was.Vehicle) is VehicleTag { EngineSound.Tag: { End.Tag: { Permutations.Count: > 0 } end } ended })
                    {
                        Vector3 where = world.Objects.Get(was.Vehicle).Position;
                        Note(ended.End.Slot!.Path, where, Play(end, where, world.Tick, voice, 0, 0, ended.Gain).Volume);
                    }
                }

                was = default;
                continue;
            }

            var vehicle = (VehicleTag)world.Objects.GetDefinition(handle);
            Vector3 position = world.Objects.Get(handle).Position;
            Vector3 to = position - Position;
            float scale = Math.Clamp(world.Vehicles.Get(handle).Velocity.Length() / Math.Max(vehicle.MaximumForwardSpeed, 0.01f), 0, 1);
            float volume = FindVolume(loop, to.Length()) * loop.Permutations[0].Gain * tag!.Gain
                * (loop.ZeroGainModifier + (loop.OneGainModifier - loop.ZeroGainModifier) * scale);
            float pitch = loop.ZeroPitchModifier + (loop.OnePitchModifier - loop.ZeroPitchModifier) * scale;
            float pan = to.Length() < 0.5f ? 0 : Vector3.Dot(Vector3.Normalize(to), Right) * MostPan;
            if (!ReferenceEquals(was.Sound, loop) || was.Vehicle != handle)
            {
                // Somebody has just got in. Its start is heard over the loop, if it has one.
                Sounds?.Stop(voice);
                Sounds?.Play(loop, 0, volume, pan, pitch, voice, loops: true);
                Note(tag.Loop.Slot!.Path, position, volume);
                if (tag.Start.Tag is { Permutations.Count: > 0 } start)
                {
                    Note(tag.Start.Slot!.Path, position, Play(start, position, world.Tick, voice, 0, 0, tag.Gain).Volume);
                }
            }
            else
            {
                Sounds?.SetVolume(voice, volume);
                Sounds?.SetPitch(voice, pitch, pan);
            }

            was = new EngineState(loop, handle, scale, volume, pitch);
        }

        void Note(string path, Vector3 place, float volume)
        {
            if (_heard.Count < _heard.Capacity)
            {
                _heard.Add(new HeardSound(path, place, 0, volume));
            }
        }
    }

    /// <summary>What each looping sound is playing now: 0 for nothing, 1 for its start, 2 for its loop. For tests and for Builder.</summary>
    public int GetLoopPhase(int slot) => _looping[slot].Phase;

    /// <summary>
    /// Keeps the looping sounds going that scripts have asked for. One that has only
    /// just been asked for plays its start and then its loop. One found already
    /// going, as after going back to a checkpoint, goes straight into its loop with
    /// no start. One that has been stopped plays its end. Call after every tick.
    /// </summary>
    public void HearLoopingSounds(World world)
    {
        ReadOnlySpan<LoopingSoundData> slots = world.LoopingSounds.Slots;
        System.Collections.Immutable.ImmutableArray<SoundLoopingTag?> tags = world.Level.ScriptLoops;
        for (int i = 0; i < slots.Length; i++)
        {
            LoopingSoundData now = slots[i];
            ref LoopState was = ref _looping[i];
            uint voice = LoopVoice | (uint)i;
            Vector3 position = world.Objects.Exists(now.Object) ? world.Objects.Get(now.Object).Position : Position;
            if (now.Sound != was.Sound || now.Start != was.Start)
            {
                // What was going has been stopped, or the level has gone back to a time before it.
                if (was.Phase != 0)
                {
                    Sounds?.Stop(voice);
                    if (now.Sound == 0 && (uint)(was.Sound - 1) < (uint)tags.Length && tags[was.Sound - 1] is SoundLoopingTag ended
                        && (was.IsAlternate != 0 && ended.AlternateEnd.Tag is not null ? ended.AlternateEnd : ended.End)
                            is { Tag: { Permutations.Count: > 0 } end } ending)
                    {
                        Note(ending.Slot!.Path, position, Play(end, position, world.Tick, voice, 0, 0, ended.Gain * was.Scale).Volume);
                    }
                }

                was = default;
                if ((uint)(now.Sound - 1) >= (uint)tags.Length || tags[now.Sound - 1] is not SoundLoopingTag started)
                {
                    continue;
                }

                was = new LoopState(now.Sound, now.Start, 1, world.Tick, now.IsAlternate, now.Scale);
                if (now.Start >= world.Tick - 1 && started.Start.Tag is { Permutations.Count: > 0 } start)
                {
                    Note(started.Start.Slot!.Path, position, Play(start, position, now.Start, voice, voice, 0, started.Gain * now.Scale).Volume);
                    was.LoopAt = now.Start + Math.Max(EngineInfo.ToTicks(start.GetSeconds(0)), 1);
                }
            }

            if (was.Phase == 0 || tags[was.Sound - 1] is not SoundLoopingTag tag)
            {
                continue;
            }

            if ((was.Phase == 1 && world.Tick >= was.LoopAt) || (was.Phase == 2 && was.IsAlternate != now.IsAlternate))
            {
                // Into the loop, or over to the other one.
                SoundTag? loop = (now.IsAlternate != 0 ? tag.AlternateLoop.Tag : null) ?? tag.Loop.Tag;
                (was.Phase, was.IsAlternate) = (2, now.IsAlternate);
                Sounds?.Stop(voice);
                if (loop is { Permutations.Count: > 0 })
                {
                    Vector3 to = position - Position;
                    float volume = FindVolume(loop, to.Length()) * loop.Permutations[0].Gain * tag.Gain * now.Scale;
                    float pan = to.Length() < 0.5f ? 0 : Vector3.Dot(Vector3.Normalize(to), Right) * MostPan;
                    Sounds?.Play(loop, 0, volume, pan, 1, voice, loops: true);
                    Note((now.IsAlternate != 0 && tag.AlternateLoop.Tag is not null ? tag.AlternateLoop : tag.Loop).Slot!.Path, position, volume);
                }
            }
            else if (was.Phase == 2 && was.Scale != now.Scale)
            {
                SoundTag? loop = (now.IsAlternate != 0 ? tag.AlternateLoop.Tag : null) ?? tag.Loop.Tag;
                Sounds?.SetVolume(voice, (loop?.Gain ?? 1) * tag.Gain * now.Scale);
            }

            was.Scale = now.Scale;
        }

        void Note(string path, Vector3 place, float volume)
        {
            if (_heard.Count < _heard.Capacity)
            {
                _heard.Add(new HeardSound(path, place, 0, volume));
            }
        }
    }

    /// <summary>
    /// Keeps the player's warning sounds going, as Halo's unit display does: a sound
    /// each time their shield is hit, and one going round while it comes back, while
    /// it is low, while it is gone, and while their health is low. They are worked out
    /// from the level each tick and nothing about them is kept in it, so after going
    /// back to a checkpoint they are whatever that moment calls for. Call after every tick.
    /// </summary>
    public void HearWarnings(World world)
    {
        Tags.GlobalsTag globals = world.Level.Globals;
        DatumHandle player = world.Player.Biped;
        Span<bool> wanted = stackalloc bool[4];
        if (!player.IsNone)
        {
            BipedData biped = world.Bipeds.Get(player);
            (float mostHealth, float mostShield) = world.Bipeds.FindVitality(player);
            bool isNext = world.Tick == _warnedAt + 1;
            if (isNext && biped.Shield < _shieldBefore && globals.ShieldHitSound.Tag is { Permutations.Count: > 0 } hit)
            {
                Note(globals.ShieldHitSound.Slot!.Path, Play(hit, Position, world.Tick, (uint)player.Index).Volume);
            }

            wanted[0] = isNext && mostShield > 0 && biped.Shield > _shieldBefore && biped.Shield < mostShield;
            wanted[1] = mostShield > 0 && biped.Shield > 0 && biped.Shield < mostShield * 0.25f && !wanted[0];
            wanted[2] = mostShield > 0 && biped.Shield <= 0;
            wanted[3] = biped.Health < mostHealth * 0.25f;
            _shieldBefore = biped.Shield;
        }

        _warnedAt = world.Tick;
        for (int i = 0; i < wanted.Length; i++)
        {
            Tags.TagReference<Tags.SoundTag> named = i switch
            {
                0 => globals.ShieldChargingSound,
                1 => globals.ShieldLowSound,
                2 => globals.ShieldEmptySound,
                _ => globals.HealthLowSound,
            };
            bool isOn = wanted[i] && named.Tag is { Permutations.Count: > 0 };
            if (isOn == _warning[i])
            {
                continue;
            }

            _warning[i] = isOn;
            Sounds?.Stop(WarningVoice | (uint)i);
            if (isOn)
            {
                Tags.SoundTag sound = named.Tag!;
                float volume = sound.Gain * sound.Permutations[0].Gain;
                Sounds?.Play(sound, 0, volume, 0, 1, WarningVoice | (uint)i, loops: true);
                Note(named.Slot!.Path, volume);
            }
        }

        void Note(string path, float volume)
        {
            if (_heard.Count < _heard.Capacity)
            {
                _heard.Add(new HeardSound(path, Position, 0, volume));
            }
        }
    }

    /// <summary>Plays a sound at a place, and says which version was picked and how loud it is from here.</summary>
    /// <param name="source">A number for whatever made it, so that two things in one tick do not sound alike.</param>
    /// <param name="voice">Whose voice it is, or 0 for nobody's. See <see cref="SoundPlayer.Play"/>.</param>
    /// <param name="version">The version the level has already picked, or -1 to pick one here.</param>
    /// <param name="scale">How loud whoever asked for it wants it, from 0 to 1.</param>
    public (int Version, float Volume) Play(
        SoundTag sound, Vector3 position, int tick, uint source, uint voice = 0, int version = -1, float scale = 1)
    {
        version = (uint)version < (uint)sound.Permutations.Count ? version : FindVersion(sound.Permutations.Count, tick, source);
        Vector3 to = position - Position;
        float volume = FindVolume(sound, to.Length()) * sound.Permutations[version].Gain * Math.Clamp(scale, 0, 1);
        float pan = to.Length() < 0.5f ? 0 : Vector3.Dot(Vector3.Normalize(to), Right) * MostPan;
        Sounds?.Play(sound, version, volume, pan, FindPitch(sound, tick, source), voice);
        return (version, volume);
    }

    /// <summary>Which version of a sound is heard. The same tick and source always give the same one.</summary>
    public static int FindVersion(int count, int tick, uint source) => SoundTag.PickVersion(count, tick, source);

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
        float share = (SoundTag.Mix(tick + 7919, source) & 0xFFFF) / 65535f;
        return sound.RandomPitchBounds.Min + (sound.RandomPitchBounds.Max - sound.RandomPitchBounds.Min) * share;
    }
}

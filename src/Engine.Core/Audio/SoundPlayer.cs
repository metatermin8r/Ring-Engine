using Engine.Core.Tags;
using Microsoft.Xna.Framework.Audio;

namespace Engine.Core.Audio;

/// <summary>
/// Plays sound tags through the computer's speakers. Only front-ends use it, and
/// nothing it does can be read back by the simulation (Law 3).
/// </summary>
public sealed class SoundPlayer : IDisposable
{
    /// <summary>Set this to 1 in the environment to keep every front-end quiet.</summary>
    public const string SilentVariable = "RING_SILENT";

    /// <summary>The most sounds that play at once. A firefight makes far more than anyone could tell apart.</summary>
    public const int MostAtOnce = 32;

    /// <summary>How many sound tags to keep ready. Reloading tags makes new ones, and the old are then dropped.</summary>
    private const int MostKept = 512;

    private readonly Dictionary<SoundTag, SoundEffect?[]> _ready = [];
    private readonly List<Playing> _playing = new(MostAtOnce);

    private SoundPlayer()
    {
    }

    /// <summary>What scripts have asked for. A front-end points this at the settings its console keeps.</summary>
    public SoundSettings Settings { get; set; } = new();

    /// <summary>Returns null if there is nothing to play sound with, or the environment asks for quiet.</summary>
    public static SoundPlayer? TryCreate()
    {
        if (Environment.GetEnvironmentVariable(SilentVariable) == "1")
        {
            return null;
        }

        try
        {
            // Making any sound at all shows whether there is a sound card to play it on.
            using var probe = new SoundEffect(new byte[2], SoundTag.LowestRate, AudioChannels.Mono);
            return new SoundPlayer();
        }
        catch (Exception exception) when (exception is NoAudioHardwareException or DllNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>
    /// Says which of the sounds that are playing a new one should take the place of,
    /// when there is no room for one more: the quietest that is not speech, if the new
    /// one is louder. Returns -1 if the new one should not be played.
    /// </summary>
    /// <param name="volumes">How loud each playing sound was when it started.</param>
    /// <param name="isSpeech">Which of them are speech, which is never cut off for another sound.</param>
    public static int FindOneToReplace(ReadOnlySpan<float> volumes, ReadOnlySpan<bool> isSpeech, float volume)
    {
        int quietest = -1;
        for (int i = 0; i < volumes.Length; i++)
        {
            if (!isSpeech[i] && (quietest < 0 || volumes[i] < volumes[quietest]))
            {
                quietest = i;
            }
        }

        return quietest >= 0 && volumes[quietest] < volume ? quietest : -1;
    }

    /// <summary>Cuts off whatever a voice is saying.</summary>
    public void Stop(uint voice)
    {
        for (int i = _playing.Count - 1; i >= 0; i--)
        {
            if (voice != 0 && _playing[i].Voice == voice)
            {
                Stop(i);
            }
        }
    }

    /// <summary>Changes how loud whatever a voice is saying is, from 0 to 1.</summary>
    public void SetVolume(uint voice, float volume)
    {
        for (int i = 0; i < _playing.Count; i++)
        {
            if (voice != 0 && _playing[i].Voice == voice)
            {
                _playing[i].Sound.Volume = Math.Clamp(volume * Settings.Gain, 0, 1);
            }
        }
    }

    /// <summary>Changes how high or low whatever a voice is saying sounds, and which side it comes from.</summary>
    /// <param name="pitch">1 is as recorded, 2 an octave up, and 0.5 an octave down.</param>
    /// <param name="pan">From -1 for the left to 1 for the right.</param>
    public void SetPitch(uint voice, float pitch, float pan)
    {
        for (int i = 0; i < _playing.Count; i++)
        {
            if (voice != 0 && _playing[i].Voice == voice)
            {
                _playing[i].Sound.Pitch = Math.Clamp(MathF.Log2(Math.Max(pitch, 0.01f)), -1, 1);
                _playing[i].Sound.Pan = Math.Clamp(pan, -1, 1);
            }
        }
    }

    /// <summary>Plays one version of a sound.</summary>
    /// <param name="volume">From 0 to 1.</param>
    /// <param name="pan">From -1 for the left to 1 for the right.</param>
    /// <param name="pitch">1 is as recorded, 2 an octave up, and 0.5 an octave down.</param>
    /// <param name="voice">Whose voice it is, or 0 for nobody's. A voice only says one thing at a time: this cuts off whatever it was saying.</param>
    /// <param name="loops">True to go round until the voice is stopped or says something else.</param>
    public void Play(SoundTag sound, int version, float volume, float pan, float pitch, uint voice = 0, bool loops = false)
    {
        for (int i = _playing.Count - 1; i >= 0; i--)
        {
            if (_playing[i].Sound.State == SoundState.Stopped || (voice != 0 && _playing[i].Voice == voice))
            {
                Stop(i);
            }
        }

        volume = Math.Clamp(volume * Settings.Gain, 0, 1);
        if (!Settings.IsOn || volume <= 0 || sound.FindDataProblem() is not null || (uint)version >= (uint)sound.Permutations.Count
            || sound.GetSamples(version).Length == 0)
        {
            return;
        }

        bool isSpeech = sound.SoundClass == SoundClass.UnitDialog;
        if (_playing.Count >= MostAtOnce)
        {
            Span<float> volumes = stackalloc float[_playing.Count];
            Span<bool> speech = stackalloc bool[_playing.Count];
            for (int i = 0; i < _playing.Count; i++)
            {
                (volumes[i], speech[i]) = (_playing[i].Volume, _playing[i].IsSpeech);
            }

            // Speech is always worth hearing, so it gets in whatever its volume.
            int replaced = FindOneToReplace(volumes, speech, isSpeech ? 2 : volume);
            if (replaced < 0)
            {
                return;
            }

            Stop(replaced);
        }

        if (!_ready.TryGetValue(sound, out SoundEffect?[]? effects))
        {
            if (_ready.Count >= MostKept)
            {
                Clear();
            }

            effects = new SoundEffect?[sound.Permutations.Count];
            _ready.Add(sound, effects);
        }

        effects[version] ??= new SoundEffect(
            sound.GetSamples(version).ToArray(), sound.SampleRate, sound.Channels == 2 ? AudioChannels.Stereo : AudioChannels.Mono);
        SoundEffectInstance playing = effects[version]!.CreateInstance();
        playing.Volume = volume;
        playing.Pitch = Math.Clamp(MathF.Log2(Math.Max(pitch, 0.01f)), -1, 1);
        playing.Pan = Math.Clamp(pan, -1, 1);
        playing.IsLooped = loops;
        try
        {
            playing.Play();
            _playing.Add(new Playing(voice, playing, volume, isSpeech));
        }
        catch (InstancePlayLimitException)
        {
            // The sound card has less room than we allow ourselves.
            playing.Dispose();
        }
    }

    public void Dispose() => Clear();

    private void Stop(int index)
    {
        _playing[index].Sound.Dispose();
        _playing.RemoveAt(index);
    }

    private void Clear()
    {
        foreach (Playing playing in _playing)
        {
            playing.Sound.Dispose();
        }

        _playing.Clear();
        foreach (SoundEffect? effect in _ready.Values.SelectMany(effects => effects))
        {
            effect?.Dispose();
        }

        _ready.Clear();
    }

    private readonly record struct Playing(uint Voice, SoundEffectInstance Sound, float Volume, bool IsSpeech);
}

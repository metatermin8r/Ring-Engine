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

    /// <summary>How many sound tags to keep ready. Reloading tags makes new ones, and the old are then dropped.</summary>
    private const int MostKept = 512;

    private readonly Dictionary<SoundTag, SoundEffect?[]> _ready = [];
    private readonly List<(uint Voice, SoundEffectInstance Sound)> _playing = [];

    private SoundPlayer()
    {
    }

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

    /// <summary>Plays one version of a sound.</summary>
    /// <param name="volume">From 0 to 1.</param>
    /// <param name="pan">From -1 for the left to 1 for the right.</param>
    /// <param name="pitch">1 is as recorded, 2 an octave up, and 0.5 an octave down.</param>
    /// <param name="voice">Whose voice it is, or 0 for nobody's. A voice only says one thing at a time: this cuts off whatever it was saying.</param>
    public void Play(SoundTag sound, int version, float volume, float pan, float pitch, uint voice = 0)
    {
        for (int i = _playing.Count - 1; i >= 0; i--)
        {
            if (_playing[i].Sound.State == SoundState.Stopped || (voice != 0 && _playing[i].Voice == voice))
            {
                _playing[i].Sound.Dispose();
                _playing.RemoveAt(i);
            }
        }

        if (volume <= 0 || sound.FindDataProblem() is not null || (uint)version >= (uint)sound.Permutations.Count)
        {
            return;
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

        if (sound.GetSamples(version).Length == 0)
        {
            return;
        }

        effects[version] ??= new SoundEffect(
            sound.GetSamples(version).ToArray(), sound.SampleRate, sound.Channels == 2 ? AudioChannels.Stereo : AudioChannels.Mono);
        SoundEffectInstance playing = effects[version]!.CreateInstance();
        playing.Volume = Math.Clamp(volume, 0, 1);
        playing.Pitch = Math.Clamp(MathF.Log2(Math.Max(pitch, 0.01f)), -1, 1);
        playing.Pan = Math.Clamp(pan, -1, 1);
        try
        {
            playing.Play();
            _playing.Add((voice, playing));
        }
        catch (InstancePlayLimitException)
        {
            // Too much is playing at once to fit this in as well.
            playing.Dispose();
        }
    }

    public void Dispose() => Clear();

    private void Clear()
    {
        foreach ((_, SoundEffectInstance sound) in _playing)
        {
            sound.Dispose();
        }

        _playing.Clear();
        foreach (SoundEffect? effect in _ready.Values.SelectMany(effects => effects))
        {
            effect?.Dispose();
        }

        _ready.Clear();
    }
}

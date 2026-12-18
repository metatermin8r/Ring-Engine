namespace Engine.Core.Audio;

/// <summary>What scripts and the console have asked of the sound. Only a front-end reads it: it changes nothing in a level.</summary>
public sealed class SoundSettings
{
    /// <summary>False to play nothing at all.</summary>
    public bool IsOn { get; set; } = true;

    /// <summary>How loud everything is, from 0 to 1.</summary>
    public float Gain { get; set; } = 1;
}

namespace CasaEngine.Framework.Audio;

/// <summary>How the final mix leaves the engine. See <see cref="AudioService.OutputMode"/>.</summary>
public enum AudioOutputMode
{
    /// <summary>The left and the right channel of the mix, as they are.</summary>
    Stereo = 0,

    /// <summary>Both channels carry the mean of the two channels of the mix.</summary>
    Mono,
}

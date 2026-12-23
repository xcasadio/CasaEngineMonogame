namespace CasaEngine.Framework.Audio;

/// <summary>
/// Optional capability of an <see cref="IAudioBackend"/> (ADR-0395): the backend owns the final mix, so it can fold it to
/// mono. <see cref="AudioService"/> detects it with a type test; <see cref="IAudioBackend"/> is unchanged and only
/// <c>SoftwareAudioBackend</c> implements it. Without it the output stays in stereo.
/// </summary>
public interface IAudioOutputModeBackend
{
    /// <summary>
    /// Changes the mode of the output, with a short fade and without touching the voices being played. False when the
    /// command could not be sent; the caller may retry.
    /// </summary>
    bool TrySetOutputMode(AudioOutputMode mode);
}

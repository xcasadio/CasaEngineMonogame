namespace CasaEngine.Framework.Audio;

/// <summary>
/// A backend that starts a voice already paused, in the order that starts it. Pausing it with a second order leaves the
/// audio thread free to render a block in between.
/// </summary>
internal interface IAudioPausedStartBackend
{
    /// <summary>Makes the voice of the next <c>Play</c> or <c>PlayStereo</c> call start paused.</summary>
    void SetNextVoicePaused();

    /// <summary><see cref="IAudioBackend.Start"/> of a streaming voice, started paused.</summary>
    void StartPaused(AudioVoiceHandle voice);
}

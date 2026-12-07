namespace CasaEngine.Framework.Audio;

/// <summary>
/// Optional capability of an <see cref="IAudioBackend"/>: reports how many source frames a streaming voice has pulled
/// from its queue since it was created, which is the played position of the stream. <see cref="AudioService"/> detects it
/// with a type test, like <see cref="IAudioVoiceModulationBackend"/> (ADR-0056); <see cref="IAudioBackend"/> is unchanged,
/// <c>SoftwareAudioBackend</c> implements it and a backend without it reports no position.
/// </summary>
/// <remarks>
/// <para>
/// The count is in frames of the stream, at the rate the voice was created with, and is independent of the pitch and of
/// the output rate. It starts at 0, grows only while the voice is started, not paused and fed, and so stands still before
/// the start, during a pause and during an underrun.
/// </para>
/// <para>
/// It is the position the mixer has read, not the one the speakers play: it leads the audible position by the two frames
/// of the interpolation window and does not subtract the latency of the output device. Every member must be called from
/// the game thread.
/// </para>
/// </remarks>
public interface IAudioStreamPositionBackend
{
    /// <summary>
    /// Gets the source frames pulled by a live streaming voice. Returns false for a stale or unknown handle and for a voice
    /// that is not a streaming voice; <paramref name="frames"/> is 0 then. Never throws and never waits.
    /// </summary>
    bool TryGetPlayedFrames(AudioVoiceHandle voice, out long frames);
}

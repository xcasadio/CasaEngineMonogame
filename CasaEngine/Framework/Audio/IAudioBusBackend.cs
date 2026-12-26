using CasaEngine.Framework.Audio.Psx;

namespace CasaEngine.Framework.Audio;

/// <summary>
/// Optional capability of an <see cref="IAudioBackend"/> (plan decision P18): the backend mixes a real graph of
/// buses itself, so each voice is routed to its bus and every bus applies its own gain, smoothed per block, on the
/// audio thread. <see cref="AudioService"/> detects it with a type test; <see cref="IAudioBackend"/> is unchanged
/// and only <c>SoftwareAudioBackend</c> implements it. A backend without it keeps the previous behaviour: the bus
/// gain is multiplied into the volume of each voice by <see cref="AudioService"/>.
/// </summary>
/// <remarks>
/// <para>
/// Buses are identified by an index handed out in creation order. Index 0 always exists: it is Master, the root
/// every bus ends in and the bus a voice goes to when none was chosen. A parent exists before its children, so the
/// parent index is always lower than the child index. The backend holds <see cref="BusCapacity"/> buses at most.
/// </para>
/// <para>
/// A bus gain is its own gain, in [0, 1] (zero for a muted bus); the product along the chain up to Master is
/// computed by the mix itself. It is published as a last value, never queued, so a change is never lost.
/// Every member must be called from the game thread.
/// </para>
/// </remarks>
public interface IAudioBusBackend
{
    /// <summary>Number of buses the backend can hold, Master included.</summary>
    int BusCapacity { get; }

    /// <summary>
    /// Creates a bus as a child of <paramref name="parentBus"/> and returns its index. Returns false, with
    /// <paramref name="busIndex"/> at -1, when the backend is unavailable, when the parent does not exist or when
    /// <see cref="BusCapacity"/> buses already exist (one warning is logged; the caller then routes to Master).
    /// </summary>
    bool TryCreateBus(int parentBus, out int busIndex);

    /// <summary>Sets the own gain of a bus (a last value, ramped across the next audio block). Ignored for an unknown bus.</summary>
    void SetBusGain(int busIndex, float gain);

    /// <summary>
    /// Chooses the bus of the next voice this backend starts (<see cref="IAudioBackend.Play"/>,
    /// <see cref="IAudioBackend.CreateStreamingVoice"/> or <see cref="IStereoVoiceBackend.PlayStereo"/>): the bus is
    /// part of the start order, so the voice never sounds on another bus first. It applies to that one voice only;
    /// the next one goes to Master again unless this is called again. An unknown bus means Master.
    /// </summary>
    void SetNextVoiceBus(int busIndex);

    /// <summary>Routes the output of a hosted SPU (<see cref="IPsxSpuHost"/>) to a bus. Returns false when it cannot be sent.</summary>
    bool TrySetPsxSpuBus(PsxSpuPort port, int busIndex);

    /// <summary>
    /// Ramps the volume of a voice to <paramref name="targetVolume"/> over <paramref name="durationSeconds"/> (plan
    /// decision P21): the audio thread interpolates it linearly, sample by sample, from the value the voice has at that
    /// moment. The ramp starts at the start of the next audio block (at most one block, about 10 ms, after the call: no
    /// command carries a timestamp). The command is not lost: a full command ring is waited for like a voice start.
    /// Returns false when it could not be sent (unavailable backend, stale handle, ring still full), in which case the
    /// caller steps the volume itself. While the ramp runs, <see cref="IAudioBackend.SetVolume"/> ends it and the volume
    /// of <see cref="IAudioBackend.SetParameters"/> is ignored. A ramp advances while the voice is paused.
    /// </summary>
    bool TryRampVoiceVolume(AudioVoiceHandle voice, float targetVolume, float durationSeconds);

    /// <summary>
    /// <see cref="TryRampVoiceVolume(AudioVoiceHandle, float, float)"/> from <paramref name="startVolume"/>: the volume the
    /// caller knows the voice has now, which can differ from the one the backend holds (a volume set during a ramp is only
    /// kept by the caller). NaN means the volume the backend holds.
    /// </summary>
    bool TryRampVoiceVolume(AudioVoiceHandle voice, float startVolume, float targetVolume, float durationSeconds);

    /// <summary>
    /// Releases a voice like <see cref="IAudioBackend.Release"/>, but lets its running ramp be heard to its end first: the
    /// handle is stale at once, and the audio thread ends the voice with the ramp. The caller counts the time of a ramp in game
    /// frames, the audio thread in rendered samples, so a stop sent when the caller finds the ramp finished would cut it, and
    /// even skip one shorter than a frame. Without a running ramp the voice ends at the next audio block. A voice that ends this
    /// way no longer counts in <see cref="IAudioBackend.ActiveVoiceCount"/>, and gives its place up at once when no other is free.
    /// </summary>
    void ReleaseAfterRamp(AudioVoiceHandle voice);

    /// <summary>Stops the volume ramp of a voice at the value it has reached. Ignored when no ramp runs.</summary>
    void FreezeVoiceVolume(AudioVoiceHandle voice);

    /// <summary>
    /// Ramps the own gain of a bus to <paramref name="targetGain"/> over <paramref name="durationSeconds"/>, like
    /// <see cref="TryRampVoiceVolume"/>. The ramp owns the gain of the bus until it ends; the gain then stays at the target
    /// until a different value is published with <see cref="SetBusGain"/>, which also ends a running ramp. Returns false
    /// when it could not be sent.
    /// </summary>
    bool TryRampBusGain(int busIndex, float targetGain, float durationSeconds);

    /// <summary>
    /// <see cref="TryRampBusGain(int, float, float)"/> from <paramref name="startGain"/>: the gain the caller knows the bus
    /// has now. A caller that changed the bus volume earlier in the same frame has not published it yet (a ramped bus is not
    /// published meanwhile), so the backend must not start from the gain it still holds. NaN means that held gain.
    /// </summary>
    bool TryRampBusGain(int busIndex, float startGain, float targetGain, float durationSeconds);

    /// <summary>Stops the gain ramp of a bus at the value it has reached. Ignored when no ramp runs.</summary>
    void FreezeBusGain(int busIndex);

    /// <summary>
    /// Appends an insert effect to a bus (plan decision P20): it runs on the audio thread, on the buffer of the bus, in
    /// insertion order, between the voices and the bus gain. The effect object is built on the game thread and its
    /// parameters are published as last values; the DSP state lives in the backend. A bus runs at most
    /// <see cref="Mixing.AudioBus.MaxEffects"/> effects. A full command ring is waited for like a voice start.
    /// Returns false when it could not be sent.
    /// </summary>
    bool TryAddBusEffect(int busIndex, Effects.AudioEffect effect);

    /// <summary>
    /// Appends a ducking effect to a bus, like <see cref="TryAddBusEffect"/> (it takes one of the effect slots of the bus), driven
    /// by the level of <paramref name="sourceBusIndex"/>: the backend mixes the source before the bus, in the same block, and
    /// reads its buffer. Returns false when it could not be sent: unavailable backend, unknown bus, no free effect slot, a cycle
    /// (the source is the bus itself or a bus it feeds through parents, sends or other ducking relations) or a command ring still
    /// full after the wait of a voice start. <see cref="TryAddBusEffect"/> refuses a <see cref="Effects.DuckingEffect"/>.
    /// </summary>
    bool TryAddBusDucking(int busIndex, Effects.DuckingEffect effect, int sourceBusIndex);

    /// <summary>Removes an insert effect from a bus (a ducking effect included); the effects after it move up. Returns false when it could not be sent.</summary>
    bool TryRemoveBusEffect(int busIndex, Effects.AudioEffect effect);

    /// <summary>
    /// Sets the send of a bus to a return bus (plan decision P20): after the insert effects and the gain of the bus, its
    /// signal times <paramref name="level"/> (in [0, 1], ramped across each audio block) is added to the buffer of
    /// <paramref name="targetBusIndex"/>, which is mixed after the buses that feed it. A level of 0 removes the send. A bus
    /// holds at most <see cref="Mixing.AudioBus.MaxSends"/> sends. Returns false when it could not be sent: unavailable
    /// backend, unknown bus, no free slot, a send cycle (a bus sending to itself, or to a bus that reaches it through the
    /// graph) or a command ring still full after the wait of a voice start.
    /// </summary>
    bool TrySetBusSend(int busIndex, int targetBusIndex, float level);

    /// <summary>
    /// Sets the limiter of the Master output (null removes it): it runs on the final mix, after the Master gain and before the
    /// hard clip that stays as the last resort. Its parameters are published as last values like any effect. Returns false when
    /// it could not be sent.
    /// </summary>
    bool TrySetMasterLimiter(Effects.LimiterEffect limiter);
}

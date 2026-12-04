# ADR-0162: A video plays its WAV audio section and paces its frames on the played position of its voice

- **Status**: Superseded by ADR-0281 (one video player for both lines, 2026-12-04)
- **Date**: 2026-11-26
- **Source**: this chantier: `docs/tasks/video-audio-and-voice-lifetime-tasks.md` (decisions D5 and D7, points O1 to O5, task T0.2), branch `chantier/video-audio-and-voice-lifetime-video`. Amends ADR-0128 (its "No sound in this decision" bullet); relies on ADR-0056 for the way optional audio behaviour is added, without adding a capability.

## Context

Verified on the code before the work:

- ADR-0128 reserves the audio section of a `.mdecvideo` as a WAV file validated as bounds only, and defers sound and audio-clock sync because voices expose no playback position. `MdecVideoPlayer.Advance` adds the time it is given and picks the frame due.
- `WavStreamReader` only reads a seekable stream whose byte 0 is the start of the RIFF, and only 16 bit PCM; no bounded or sub-stream type exists in the engine.
- A streaming voice is fed with `AudioService.PlayStream`, `SubmitStreamBuffer` and `StartVoice`. `GetPendingBufferCount` already gives the number of queued buffers not played yet on every backend: submitted minus consumed on the software backend (a buffer is consumed once its last frame is read by the mixer, about two frames ahead of what is audible, `SoftwareMixer.cs` remarks), `DynamicSoundEffectInstance.PendingBufferCount` on the MonoGame backend, always 0 on the null backend. The MonoGame backend refuses a stream outside 8000-48000 Hz and both backends refuse more than 2 channels.
- `World.Clear` stops the voices owned by the world only (`StopVoicesOwnedBy`); a voice with another owner is not touched.
- The three existing video samples have no sound.

## Decision

- **Content of the audio section (O1, D5).** A complete WAV file, 16 bit PCM, mono or stereo, at a rate inside the range every backend accepts (8000-48000 Hz). The tool that writes the container decodes any source format (for example console ADPCM) to PCM. The engine adds no decoder. No format version change: the section was already reserved, and a container without audio is unchanged. A section that is not that (not 16 bit, more than 2 channels, rate out of range, unreadable header) fails the load with an error naming the file and the field; no rate is assumed or corrected.
- **Reading it (T1.1).** A new read-only stream bounded to a byte range of a file makes `WavStreamReader` read the section in place, without copy.
- **Source of the played position (O2, confirmed, with a correction of form).** The position is derived from the buffers the backend reports as consumed, not from a new sample-accurate backend capability. Correction: no optional backend interface is added (ADR-0056 is not extended), because `GetPendingBufferCount` already exists on every backend. `AudioService` records, for each streaming voice, the cumulative number of frames submitted after each buffer (a fixed ring, allocated once with the voice entry), and exposes the frames played as the cumulative count at `submitted - pending` buffers. The granularity is one submitted buffer: the video player submits small buffers (about 20 ms) so the clock is finer than a frame period. The value is 0 before the voice is started, never decreases, never exceeds what was submitted, is frozen while the voice is paused and while it starves, and on the null backend (where streaming is unsupported and no voice exists) the video keeps its current clock. Limits written for the feeder: fewer than 256 buffers queued per voice, and a buffer the backend drops (logged) shifts the count.
- **Clock and fallback (O3, confirmed).** While the audio plays, the frame shown follows the played position, converted to the time of `MdecVideoPlayer`'s own clock. Without audio, without streaming support, when the voice is refused, or after the audio has been fully played, the clock of ADR-0128 (the time given to `Advance`) is used, continued from the last audio-derived time. The video ends at its last frame: a longer track is cut (the voice is stopped), a shorter track lets the existing clock take over. No start offset between image and sound is added to the format; the sound starts with the first frame.
- **Owner and stop (O4, confirmed).** The voice is owned by the video player, not by a world or a screen. It is stopped by `Dispose`, `Restart`, the end of the video and a read failure, so no voice outlives its player. Both hosts (the Video element and `VideoSpriteComponent`) already dispose their player; a video kept alive across a world change by its screen or entity keeps its sound, and one that is disposed loses it.
- **Bus and volume (O5, confirmed).** The default bus of a sound (`Sfx`) and volume 1; no per-data volume in this decision. A later decision can add a field to the container or the hosts.
- **Feeding (T1.4).** The player reads the section through its own file stream, submits buffers of 20 ms (rate / 50 frames) and keeps 50 of them queued (1 s) from Advance, so under the 255 buffers the position ring supports. The time given to Advance is ignored while the voice paces the video; a host that stops calling Advance does not pause the voice. CasaUIAssetProvider and VideoSpriteComponent get the AudioService of the game (an option of the UI backend, the audio component of the game).
- **Additive.** A video without an audio section behaves exactly as before; the three existing video samples are unchanged.

## Consequences

- A video with a synthetic or converted audio track plays its sound and keeps its image on the heard position, so a late frame is skipped to catch the sound.
- Decoding of the image stays on the game thread; the audio is read on the game thread as music reads are (small buffers, a short queue filled before the voice is started).
- The position lags the audible output by at most the length of one submitted buffer on the software backend and by the backend's own buffer latency on MonoGame. This is not measured here: whether the alignment is audible has to be checked by listening.
- ADR-0128 stays accepted; only its "no sound" bullet is superseded by this one.
- Deferred: a per-video volume or bus field, a start offset, a sample-accurate position capability, interleaved STR streams, XA audio, a decoder for a raw ADPCM section.
- Not verified: a listening and looking check on a real device (see the sample of the plan, T1.6). Tests use a fake backend and the offline software mixer.
- The ADR number may change if `origin/main` gains ADRs before this branch is merged.

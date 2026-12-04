# ADR-0264: A video plays the sound of its container and follows its clock

- **Status**: Accepted
- **Date**: 2026-11-30
- **Source**: this chantier: `ai-agent/tasks/video-sound-tasks.md` (decisions D1 to D5, settled with the author on 2026-11-30, and proposals P1 to P9, approved by the author on 2026-11-30), branch `chantier/video-sound`. Completes ADR-0128, ADR-0130 and ADR-0132, which deferred the sound. Follows ADR-0055 and ADR-0056 (software mixer and optional backend capabilities) and MGUI's ADR-0039 (the host owns the sound of a video); MGUI's ADR-0040 records the accessor this decision needs.
- Renumbered from ADR-0161 on 2026-12-04 when origin/main was merged (its ADR-0161 is another decision)

## Context

- The `.mdecvideo` container has an optional audio section, a WAV file. ADR-0128 reserves it and validates it as a byte range only; the player paced on the frame rate and played no sound. ADR-0128, ADR-0130 and ADR-0132 list the sound as deferred.
- `IAudioBackend` exposes no playback position for a voice. The software mixer already publishes a count of consumed buffers per streaming voice, as a single `Volatile` 64-bit value that carries the voice generation with the count (ADR-0056).
- `MusicPlayer.Play(SoundAsset, ...)` was the only high-level entry for a stream, and it opens a whole file by asset id. `WavStreamReader` reads from position 0 of a stream and seeks in absolute positions. No stream class windowed a range of another stream.
- The software audio backend, the default (ADR-0055), accepts any positive sample rate and resamples. The MonoGame backend accepts 8 000 to 48 000 Hz and has no position for a stream.
- MGUI's ADR-0039 says the host owns decoding, pixels, sound and the clock of a video, and that a host that plays a sound stops it on `Ended` or `Skipped`. `MGVideo` kept its video in a private field, and `MGVideo.Skip()` does not tell the player.
- `CasaUIAssetProvider` had no audio reference. It is built from `CasaMonoGameBackendOptions`, which `UIRoot` fills when the audio service may not exist yet.
- The default buses are Master, Music, Sfx, Voice, Ui and Editor. A voice carries an owner, and clearing a world stops the voices the world owns.

## Decision

- **D5: the engine plays the audio section of the container.** The work is based on `main` after the reverb gain fix of ADR-0263 (D1).
- **D2: the caller chooses the bus**, and Music when it does not. A null or empty name means Music.
- **D3: the volume during the video belongs to the game that shows it.** The engine offers a volume and a fade on the sound of a video, generic; the game decides when to use them.
- **D4: when the sound cannot be the clock, the picture keeps the frame rate.** The sound still plays when it can, unsynchronised. This covers a container without audio section, no audio service or device, a voice the service refuses, a WAV that is invalid or not 16-bit PCM, and a backend without a position (MonoGame). Only the software backend gives the exact synchronisation.
- **An optional audio capability, `IAudioStreamPositionBackend`** (the model of ADR-0056): `TryGetPlayedFrames(voice, out long frames)` gives the source frames a streaming voice has pulled since it was created, at the rate of the stream. `SoftwareAudioBackend` implements it; the mixer counts the frames in `RenderStreaming` and publishes them once per block together with the generation, like the consumed buffers. `AudioService.TryGetPlayedFrames` returns false, with 0, when the backend lacks the capability (MonoGame, null), the handle is stale or the voice is not a stream. `IAudioBackend` is unchanged.
  - The count starts at 0, and stands still before the start, in pause and on an underrun.
  - It leads the audible position by about two frames (the interpolation window) and does not subtract the latency of the output device. It is carried by 32 bits and wraps after 2^32 frames, about 24.8 hours at 48 kHz.
- **`WindowedReadStream`**: a read-only, seekable view on `[offset, offset + length)` of another stream, where position 0 is the start of the range and `Length` is the range length. `WavStreamReader` reads it unchanged, so a WAV stored inside a container is streamed without being copied. The WAV is validated when the sound is created, not when the asset is loaded: a container whose audio section is not a WAV still loads.
- **The stream goes through `MusicPlayer`**, which keeps its stream worker, queue and track commands (`Stop`, `Pause`, `Resume`, `FadeVolume`). Additive members: `Play(WavStreamReader reader, string busName, object owner, bool start)`, `Start(track)`, `TryGetPlayedFrames(track, out long)` and `GetPlayedFrames(track)`. A track played from a reader is never looped, runs at the default voice parameters, and is owned by the player, which disposes the reader when the track ends or when no track could start. With `start: false` the voice is created and its queue filled, but it is started only by `Start`.
- **`MdecVideoPlayer`** gets a second constructor, `(GraphicsDevice, MdecVideoAsset, AudioService, string soundBus = null, object soundOwner = null, Action<MdecVideoPlayer> disposed = null)`; the old one stays. `IUIVideo` is unchanged.
  - **Set-up.** The constructor opens its own stream on the file, windows the audio section, reads it with `WavStreamReader` and creates the track without starting it. The first `Advance` of positive time starts it. Every silent case of D4 leaves the player silent without throwing; an invalid WAV is logged once per player.
  - **Clock.** While the track gives a position, frame `k` is shown while the played frames are in `[k, k + 1)` periods, computed in 128-bit integers with no rounding: `floor(frames * numerator / (rate * denominator))`. The time given to `Advance` then only decides when to look. The end test is exact too. The two-frame lead is not subtracted: it is 0.1 ms at 22 050 Hz.
  - **Fallback.** When the track is stale (a sound shorter than the picture, or stopped) or the backend has no position, the picture follows the time given to `Advance`, from the last position read.
  - **End.** The end of the picture, or a frame that cannot be read, stops the sound, whatever is left of it. Fading the end of a longer sound is the game's (D3).
  - **Commands.** `Restart` starts the sound again from the beginning, and `Dispose` stops it. New public members: `HasSound`, `IsSoundClock`, `SoundVolume` (get and set), `FadeSoundVolume(target, seconds)`, `StopSound()`, `PauseSound()` and `ResumeSound()`. While the sound is the clock, pausing it pauses the picture, because the played count stands still.
  - **No allocation** in `Advance`, with or without sound.
- **The hosts own the sound** (MGUI's ADR-0039).
  - **`MGVideo`.** `CasaMonoGameBackendOptions.AudioServiceResolver` (`Func<AudioService>`, additive) is filled by `UIRoot` with the service of the game and passed by `CasaRuntimeBackendServices` to `CasaUIAssetProvider`. The provider resolves it at each `TryCreateVideo`, not at construction, and gives the player the service, the Music bus (the XAML of `Video` has no bus) and itself as the owner of the voice. Without a resolver or a service, the player is silent, with no error.
  - **MGUI accessor.** MGUI gets `MGVideo.Video`, a read-only `IUIVideo` that is null when no video is resolved (MGUI's ADR-0040). A game reaches the player of an element with `mgVideo.Video as MdecVideoPlayer` to set a volume or a fade. The element still owns and disposes the video, and a source change creates a new one, so a host reads the property each time and never caches it. This is the only change to MGUI in this decision.
  - **`DataDrivenScreen`.** `SkipVideos` stops the sound of each video that `Skip()` skipped, and `Dispose` stops it before the element is disposed.
  - **`VideoSpriteComponent`.** A `SoundBus` property and an optional serialized field `sound_bus`, Music by default; the editor writes it only when it is not Music, and a value that is not a non-blank string fails the load with an `InvalidDataException`. The bus is not checked against the project mixer. The player is created with the service of the game and the world as the owner of the voice, so clearing the world stops the sound, as for the sound emitters. `Stop()` stops the sound. A scaled time of zero or less pauses the sound, once, and the first positive time resumes it. The component creates its player at the initialisation of the world but starts the sound only when the film is advanced after `Play()`.
- **Sample.** The clip shared by `Projects/VideoSample`, `VideoSpriteSample` and `VideoSpriteExitSample` keeps its images and gets a synthetic sound track: a soft tone and one louder burst at the start of each second, each higher than the last. The generator and the three data tests are updated. The synchronisation is judged by listening, by the author.
- **Additive.** Containers without an audio section, existing worlds, screens, cut-scenes and serialized data behave as before. The only changes to a public type are new members and a new constructor.

## Consequences

- A video with a sound track plays it, and on the software backend its picture cannot drift from it. A game can set the bus, the volume and a fade of the sound of a video without engine code.
- A paused sound pauses the picture while it is the clock. A world paused by its time scale pauses both.
- Risk, not handled: if the audio device stops consuming while the voice exists, the played count stands still and the picture stands still with it. A watchdog that falls back to the time given to `Advance` after a stall is possible and is not part of this decision.
- On the MonoGame backend, and without an audio service, the sound plays (when it can) or is silent, and the picture keeps its frame rate: there is no synchronisation there (D4).
- A collapsed `MGVideo` does not advance, as before, and its sound goes on until the video is released (open point O3 of the plan, to be confirmed by the author).
- The player owns a second file handle for the sound, kept until `StopSound` or `Dispose`.
- The MGUI pointer of the engine moves to a commit of MGUI's branch `chantier/video-accessor`. Until that branch is merged into `develop`, a checkout elsewhere cannot fetch it: merging the branch and updating the pointer are the author's (open point O4).
- Deferred: the sound of the video preview of the cut-scene editor (ADR-0142; open point O2), a stall watchdog, synchronisation on a backend without a position, interleaved STR and XA audio, looping a video, and decoding on another thread (ADR-0128).

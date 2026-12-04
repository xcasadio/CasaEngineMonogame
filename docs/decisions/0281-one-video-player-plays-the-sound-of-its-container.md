# ADR-0281: One video player plays the sound of its container, on a chosen bus, under the controls of its host

- **Status**: Accepted
- **Date**: 2026-12-04
- **Source**: this chantier: `docs/tasks/origin-main-integration-4-tasks.md` (decision D2, settled with the author on 2026-12-04; task T2.1), branch `chantier/integrate-origin-main-4`. Supersedes ADR-0162 (from origin/main) and ADR-0264 (from the local line), which decided the sound of a video twice, in two players that could not both stay. Amends ADR-0128 and ADR-0130, which deferred the sound.

## Context

- Two lines of the engine each made `MdecVideoPlayer` play the audio section of a `.mdecvideo`. ADR-0162 (origin/main) checks the WAV when the asset is loaded, opens the section with `BoundedReadStream`, plays it on one streaming voice (`AudioService.PlayStream`) on the `Sfx` bus, starts the voice in the constructor, and paces the picture on `AudioService.GetStreamPlayedFrames`, a count of whole buffers played that every streaming backend gives. ADR-0264 (local) plays it through `MusicPlayer` on a bus and with an owner the host chooses (`Music` by default), starts it at the first `Advance` of positive time, gives the host volume, fade, pause and resume, pauses it when the world's time scale is zero, and paces the picture on the exact count of frames the software mixer pulled (`IAudioStreamPositionBackend`), with the time of `Advance` as the clock on a backend without it.
- The two constructors cannot be merged as they are: origin `(device, asset, disposed, audio)`, local `(device, asset, audioService, soundBus, soundOwner, disposed)`.
- With the origin player, a world film created at load (`VideoSpriteComponent.InitializeWithWorld`) starts its sound before `Play()` is called, because the constructor starts the voice.

## Decision

- **One player, built on the origin player.** The audio section is checked when the asset is loaded, opened with `BoundedReadStream` and `WavStreamReader`, and played on one streaming voice of `AudioService.PlayStream`, fed in buffers of about 20 ms, about one second ahead. `WindowedReadStream` and the reader entry of `MusicPlayer` stay as general audio API; the video does not use them.
- **One constructor**: `MdecVideoPlayer(GraphicsDevice, MdecVideoAsset, Action<MdecVideoPlayer> disposed = null, AudioService audio = null, string soundBus = null, object soundOwner = null)`. A null or empty bus is `Music`; a null owner is the player itself. `VideoSpriteComponent` passes its `sound_bus` field and its world as the owner; `CasaUIAssetProvider` passes `Music` and itself. `CasaMonoGameBackendOptions.AudioService` gives the service to the MGUI host (the local `AudioServiceResolver` is not kept).
- **Start.** The constructor and `Restart` create the voice and queue the first buffers; the first `Advance` of positive time starts it. A host that does not advance the player is silent.
- **Clock.** While the voice is alive the picture follows its played position, never going back: the exact count of the backend when it has one (`AudioService.TryGetPlayedFrames`, the software backend), else the count of whole buffers played (`AudioService.GetStreamPlayedFrames`, the MonoGame backend). Once the track is fully played, and when the voice is stopped or gone, the time given to `Advance` takes over from the last position.
- **Controls of the host.** `SoundVolume` (get and set), `FadeSoundVolume`, `PauseSound`, `ResumeSound` and `StopSound`. A volume set while there is no voice applies to the voice of the next `Restart`. Pausing the sound pauses the picture, since the sound is the clock. `HasSound` tells that a voice could be created; `IsSoundClock` that the voice is alive. `VideoSpriteComponent.Stop()` stops the sound for good, and its `Update` pauses the sound while the elapsed time is zero (a world paused by its time scale) and resumes it at the first positive time. A disable of the component stops the sound (ADR-0257).
- **End and release.** The end of the picture, a frame that cannot be read or decoded, `Restart` and `Dispose` stop the voice. A track longer than the picture is cut.

## Consequences

- One set of constructors and one sound path; the hosts and the tests of both lines use it.
- A world film no longer sounds before it is played.
- On the MonoGame backend the picture follows the sound by steps of one buffer (about 20 ms) instead of keeping its frame rate; on the software backend it follows the exact count, which leads the audible position by about two frames of the sound and ignores the latency of the output device.
- The tests of the local resolver (a video created before the audio service exists) are removed: the option is a service, read when the provider is built.

## Alternatives considered

- **Keep the local player on `MusicPlayer`** (rejected by D2): the author chose the origin base.
- **Start the voice in the constructor, as ADR-0162 did**: rejected, a film created at load would sound before it is played.

# Audio architecture

> **Status:** Implemented
> **Verified against:** `4696b8f74`
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** How the engine audio runtime is built: `AudioService` and its voice pool on the game thread, the three backends, the lock-free software mixer rendered on an OpenAL audio thread, the streaming worker, the decoders, the bus graph and the PlayStation SPU emulation. What a sound actually sounds like is not covered: no agent listened to it.
> **Code:** `CasaEngine/Framework/Audio/` (`AudioService`, `IAudioBackend`, `Backends/`, `Software/SoftwareMixer`, `Output/OpenAl/`, `Streaming/`, `Decoding/`, `Mixing/`, `Effects/`, `Spatial/`, `Psx/`), `CasaEngine/Framework/Application/Components/AudioSystemComponent.cs`, `CasaEngine/Framework/Scene/Entities/Components/SoundEmitterComponent.cs`, `AudioListenerComponent.cs`, `CasaEngine/Framework/Assets/Loaders/AudioClipLoader.cs`, `SoundAssetLoader.cs`, `AudioMixerAssetLoader.cs`

The usage guide is [../engine/audio.md](../engine/audio.md); the mixer, the sound document and the profiler of the editor are in [../editor/audio-editor.md](../editor/audio-editor.md). The detailed behaviour of each feature (bus effects, variations, priorities, fades, spatial sound) is in [../engine/audio-system.md](../engine/audio-system.md) and is not repeated here. The review that lists the defects and duplicates cited below is [the review](../audits/retrodoc-review-audio.md).

## Solutions and projects

| Project | Solution | What it holds |
|---|---|---|
| `CasaEngine` | `CasaEngine.MonoGame.sln` | the whole runtime: `Framework/Audio/` (91 files), the asset loaders, `AudioSystemComponent`, `SoundEmitterComponent`, `AudioListenerComponent`, the cutscene sound actions |
| `CasaEngine.Demos` | `CasaEngine.MonoGame.sln` | `AudioDemo` (`Demos/AudioDemo.cs`, `AudioDemo.Hud.cs`, `AudioDemo.Stress.cs`) |
| `CasaEngine.Tests` | test project | `CasaEngine.Tests/Audio/` (108 files, namespaces `CasaEngine.Tests.Audio`, `.Output`, `.Psx`, `.Software`, `.Spatial`) |
| `CasaEngine.Editor` | `CasaEngine.Editor.MonoGame.sln` | the panels: `Controls/AudioMixerPanel.cs`, `AudioProfilerPanel.cs`, `SoundAssetInspectorPanel.cs`, `Runtime/EditorAudioPreviewPlayer.cs`, `Remote/EditorRemoteSoundCommands.cs` |
| `CasaEngine.EditorServices` | `CasaEngine.Editor.MonoGame.sln` | `Audio/` : `AudioMixerDocument`, `EditorAudioMixerAssetJsonWriter`, `AudioWaveformBuilder`, `SoundBusChoices`, `AudioMixerEffectCatalog`, `AudioMixerSolo` |

`Framework/Audio/` is split in folders: the root (service, backend contracts, `SoundAsset`, voice types), `Backends/` (4 files), `Software/` (7), `Output/` and `Output/OpenAl/` (2 + 7), `Decoding/` (4), `Streaming/` (8), `Mixing/` (12), `Effects/` (8), `Spatial/` (9), `Psx/` (7).

## Runtime and editor boundary

- The runtime (`CasaEngine`) reads `.sound` and `.audioMixer` files and plays them. It never writes them.
- Writing the `.audioMixer` file belongs to the tooling: `EditorAudioMixerAssetJsonWriter` in `CasaEngine.EditorServices`. The JSON keys are in `AudioMixerAssetKeys` (`Mixing/AudioMixerAssetJsonSerializer.cs`), documented as shared by the loader and the editor writer.
- `.sound` saving belongs to the tooling: `EditorAssetJsonSerializer.SaveSoundAsset` in `CasaEngine.EditorServices`; the runtime side is `SoundAsset.Load`.
- The editor plays its previews on the `Editor` bus of the same `AudioService` as the game (`EditorAudioPreviewPlayer`), and reads the meters of the software backend (`AudioProfilerModel`).
- Editor and tooling use the same runtime types: the editor links `CasaEngine`; nothing in `CasaEngine` references the editor projects.

## Dependencies

- `CasaEngine.csproj` references `MonoGame.Framework.DesktopGL`, `NVorbis` and `Newtonsoft.Json` among others. MonoGame audio types appear only in `Backends/MonoGameAudioBackend.cs` and `Backends/MonoGameAudioClip.cs` (the public `MonoGameAudioClip.SoundEffect` is the one MonoGame type of the public audio API).
- `AudioService`, `MusicPlayer`, `StereoVoiceMixer` and the components use no MonoGame type. `AudioService` is documented as free of any MonoGame type, `Game` included, so that it can be tested without a device.
- The software output calls the `openal` binary that MonoGame ships (`Output/OpenAl/OpenAlNative.cs`, `DllImport` with `Library = "openal"`). It does not use MonoGame's own audio objects.
- NVorbis is used by `Decoding/OggDecoder.cs` only.
- Dependents: `CasaEngine/Framework/Video/MdecVideoAsset.cs` (the video system) uses `MonoGameAudioBackend.MinStreamingSampleRate` for its frequency bounds, and the video player uses `AudioService.PlayStream`, `GetStreamPlayedFrames` and `TryGetPlayedFrames`; cutscene actions (`PlaySound`, `StopSound`, `PlayMusic`, `StopMusic`, `FadeMusic`) call `AudioService` and `MusicPlayer`; the editor panels listed above.
- Graph limits: the facts of this section come from reading the files and from `rg`, not from a CodeGraph query.
- Backend capabilities are detected by a type test on the backend, not by a flag: `AudioService`'s constructor casts it to `IAudioBusBackend`, `IAudioMeteringBackend`, `IAudioVoiceModulationBackend` and `IAudioStreamPositionBackend`; `TryCreatePsxSpu` tests `IPsxSpuHost`; `PlayClipStereo` uses `IStereoVoiceBackend`. Three places test a concrete backend type instead. The `AudioService` constructor picks the streaming mode of `MusicPlayer` with `_backend is SoftwareAudioBackend or MonoGameAudioBackend`, so a third real backend would be read inline on the game thread; `AudioProfilerModel.ReadStats` casts to `SoftwareAudioBackend`; `MdecVideoAsset` reads a constant of the MonoGame backend. See [the review](../audits/retrodoc-review-audio.md) (D8).

## Responsibilities

| Type (path under `CasaEngine/Framework/Audio/` unless noted) | Duty |
|---|---|
| `AudioService` | voice pool (`VoiceEntry`), ownership, bus routing, fades, priorities and voice stealing, exclusion groups, loop region of a resident sound, the three separate reasons a voice is paused (the service, a call to `Pause`, its owner), listener stack, spatial and Doppler modulation, game parameters, snapshots, SPU creation. Game thread only. |
| `IAudioBackend` and the capability interfaces (`IAudioBusBackend`, `IAudioMeteringBackend`, `IStereoVoiceBackend`, `IAudioVoiceModulationBackend`, `IAudioStreamPositionBackend`, `IPsxSpuHost`) | the platform boundary. The base contract is 2D (volume, pan, pitch) and has no MonoGame type. |
| `Backends/SoftwareAudioBackend` | voice table (`VoiceSlot`), commands to the mixer, event drain; owner of the `IAudioOutput` and of the SPU source. |
| `Backends/MonoGameAudioBackend` | pre-allocated `SoundEffectInstance` slots, `DynamicSoundEffectInstance` for streams, 8000 to 48000 Hz for streams. |
| `Backends/NullAudioBackend` | no device: every call has no effect, `IsAvailable` is false. |
| `Software/SoftwareMixer` | the render side: command application, voice mixing, bus graph, effects, limiter, clip, meters. No thread of its own, no device. |
| `Software/SpscRingBuffer`, `SampleChunkPool`, `MixerMessages` | the game-to-audio command ring, the audio-to-game event ring, pooled 4096-sample chunks, the message types. |
| `Software/PsxSpuSource` | hosts one `PsxSpu` inside the mixer. |
| `Output/IAudioOutput`, `Output/OpenAl/OpenAlAudioOutput` | the device: a thread named `CasaEngine Audio`, its own OpenAL device and context. `OpenAlCallbackFeeder` and `OpenAlRefillLoop` are the two filling modes. |
| `Streaming/MusicPlayer`, `StreamingWorker`, `WavStreamReader` | streamed tracks: header read, ring per track, loop-start seek. |
| `Streaming/StereoVoiceMixer` | mono clip to a stereo streaming voice with explicit left and right gains, for backends without `IStereoVoiceBackend`. |
| `Decoding/WavDecoder`, `AdpcmDecoder`, `OggDecoder`, `PcmConversion` | whole-file decoding to 16-bit PCM at load. |
| `PcmAudioClip`, `IAudioClip`, `IAudioClipSamples`, `AssetContentManagerAudioClipProvider` | the backend-neutral clip and the provider that resolves a clip by asset id. |
| `SoundAsset`, `SoundVariation`, `SoundPlaybackOverrides`, `AudioVoiceParameters` | the `.sound` data and the per-call parameters. |
| `Mixing/AudioMixer`, `AudioBus`, `AudioMixerSnapshot` | the logical bus graph owned by the game. Parent is fixed at creation. |
| `Mixing/AudioMixerAsset`, `AudioMixerAssetJsonSerializer`, `AudioMixerAssetValidator`, `AudioMixerAssetApplier`, `ProjectAudioMixer` | the `.audioMixer` asset and its application on the live mixer. |
| `Effects/` | `AudioEffect` base and five effects: biquad, compressor, reverb (Freeverb), limiter, ducking. |
| `Spatial/` | distance attenuation, Doppler, listener pose maths, game parameter registry and bindings. |
| `Psx/` | the SPU core, its reverb, its tables, the interpolators, the game-side port. |
| `Application/Components/AudioSystemComponent` | `GameComponent`: chooses and owns the backend, calls `Update`. |
| `SoundEmitterComponent`, `AudioListenerComponent`, `AudioScenePose` (`Scene/Entities/Components/`) | scene components that start a sound and push a listener pose. |

### PlayStation SPU emulation

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the sound processing unit: 24 ADPCM voices, ADSR envelopes, pitch counter and modulation, noise generator, reverb unit, Gaussian interpolation, register-write hosting). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S20.

`Psx/PsxSpu` is a register-level core written from the psx-spx description of the chip (its class comment cites the two psx-spx pages). It renders 44,100 Hz, 16-bit stereo, one frame at a time: noise and envelope advance once per output frame, the reverb one frame out of two (22,050 Hz, `PsxSpuReverb`). Choices the description leaves open are marked `AMBIGUOUS (psx-spx)` in the code. `PsxSpuHardwareTables` holds the ADPCM filter pairs, the 39-tap reverb FIR and the optional 512-entry Gaussian table; `PsxSpuInterpolation` gives the Gaussian interpolator when the table exists and an engine cubic otherwise. `Software/PsxSpuSource` hosts the core in the mixer and `Psx/PsxSpuPort` is the game-thread handle. User-level description: [../engine/psx-spu.md](../engine/psx-spu.md).

The class comment of `PsxSpu` still says "Not yet implemented: hosting by the software mixer (T4.4)" and "the ring between the game and audio threads is T4.4". The hosting exists (`PsxSpuSource`, `PsxSpuPort`, `IPsxSpuHost`). See [the review](../audits/retrodoc-review-audio.md) (D1).

## Entry points

- `AudioSystemComponent` constructor: builds `new AudioService(backend ?? CreateSelectedBackend(game))`, sets `Service.ClipProvider` to an `AssetContentManagerAudioClipProvider`, creates the `ProjectAudioMixer`, applies the project mute and limiter (`ProjectAudioSettings.Apply`), sets `UpdateOrder = (int)ComponentUpdateOrder.Audio` and adds itself to `game.Components`. `CasaEngineGame.Initialize` calls `ApplyProjectMixerAsset` after the loaders are registered (comment in the component).
- `AudioBackendSelection.Resolve(environmentValue, projectSetting)`: environment variable `CASAENGINE_AUDIO_BACKEND`, then the project setting `AudioBackend`, then `DefaultKind` (`Software`).
- Playing: `AudioService.PlayClip`, `PlaySound`, `PlaySoundAt`, `PlayStream`, `PlayClipStereo`, `MusicPlayer.Play`, `TryCreatePsxSpu`.
- Loading: `AssetLoaderRegistry` registers `AudioClipLoader` for `IAudioClip`, `SoundAssetLoader` for `SoundAsset` and `AudioMixerAssetLoader` for `AudioMixerAsset`.
- Scene: `SoundEmitterComponent.InitializeWithWorld`, `AudioListenerComponent.OnEnable`.

## Lifecycles

- **Backend.** Created once by `AudioSystemComponent.CreateSelectedBackend`. A software backend that is not available is disposed and the MonoGame backend is created; if that throws, a `NullAudioBackend` is used. The outcome is logged once as `Audio backend: <type> (source: ...)`.
- **Software backend and output.** `SoftwareAudioBackend` calls `output.TryOpen()`, then builds `SoftwareMixer(output.SampleRate, voiceCapacity, maxBlockFrames: output.BufferFrames)` and `output.Start(_mixer.Render)`. If opening or starting throws, the backend keeps `_mixer = null` and every call is a no-op. `Dispose` disposes the output, which stops and joins the audio thread (join timeout 5000 ms).
- **Voice.** `AudioService` takes a backend voice, stores a `VoiceEntry` (handle, bus, base parameters, owner, fade state, modulation state) and returns an `AudioVoiceHandle`. A handle carries a generation: a recycled slot makes the old handle stale. `Update` releases an entry whose backend state is `Stopped` (streaming voices are never released there: a silent stream may only be starving).
- **Owner.** `StopVoicesOwnedBy(owner)` stops the voices of an owner; a null owner survives world changes.
- **Music track.** `MusicPlayer.Play` opens the file and reads the header on the calling thread, creates a streaming voice, attaches a track (a ring channel on the worker in worker mode) and starts. `MusicPlayer.Update` moves ready buffers from the ring to the voice and releases a finished track.
- **SPU.** One `PsxSpu` per backend, created by `TryCreatePsxSpu`, detached by `PsxSpuPort.Dispose`.
- **Disposal.** `AudioSystemComponent.Dispose` disposes the service, then the clip provider (gives back the held clip handles).

## Update and render order

Game thread, once per frame, in the update order `ComponentUpdateOrder.Audio` of `AudioSystemComponent`: `AudioService.Update(elapsedSeconds)`:

1. `AdvanceBusFades`, `AdvanceListener` (velocity of each listener from the poses pushed this frame, active listener = top of the stack);
2. resync of buses, effects and sends to the backend when `Mixer.Version`, `EffectsVersion` or `SendsVersion` changed; send of the master limiter once;
3. for each voice: release if stopped, push modulation (`UpdateModulation`), advance its fade, or reapply gain on backends without the bus capability;
4. the SPU port is dropped if disposed;
5. `Music.Update`, then `StereoVoiceMixer.Update`.

**Suspension** (`AudioService.SetSuspended`, for the debug tools; called when `SimulationClock.IsPaused` changes, from `CasaEngineGame.Simulation.cs`). `VoiceEntry.IsSuspended` is a fourth reason of silence next to the system, caller and owner pauses, and every path that resumes a voice tests it. A voice started meanwhile starts already paused in the start command itself on the software backend (`IAudioPausedStartBackend`), so no block can be rendered in between. A backend without it (MonoGame) starts the voice, then pauses it. A fade ramped by the mixer is frozen (`FreezeVoiceVolume`, or a `SetBusGain` of the gain reached for a bus) and its ramp is asked again for the remaining time at the resume, since the mixer keeps ramping a paused voice. The SPU is not a voice: the command `SuspendPsxSpu` makes `RenderBlock` skip its `MixInto`; its register writes wait in their ring. `IsPlaying`, the exclusion groups and `PauseAllExceptBus` treat a voice silenced by the suspension alone as playing. While the clock is paused or slowed, `AudioSystemComponent` gives `Service.Update` the real time of the frame, so the preserved bus and a slowed game keep their fades at normal speed.

Audio thread, once per device request: `SoftwareMixer.Render` drains all queued commands (`ApplyCommand`), then mixes in blocks of at most `maxBlockFrames`. In `RenderBlock`:

1. rebuild the bus order if dirty (`RebuildBusOrder`), clear every bus buffer;
2. mix each active voice, by slot index, into the buffer of its bus (`RenderResident` or `RenderStreaming`);
3. mix the SPU source into its own bus (`_spu?.MixInto`);
4. `MixBuses`: buses in topological order (a bus after the ones that feed it); for each, insert effects in insertion order, then the bus gain (ramped over the block), then add into the parent buffer (Master writes to the output), and add post-fader sends into the return buffers;
5. count overs, run the Master limiter, hard clip to [-1, 1], measure the output, publish the meters.

Paths outside this order: voice fades are interpolated on the audio thread but their timeline is held on the game thread (`FadeVoice`); modulation and bus gains are published as last values, not queued; the streaming worker fills rings on its own thread; the SPU applies register writes at the start of each block (see Threading).

```mermaid
flowchart LR
  G[Game thread] -->|AudioService.Update| S[AudioService voices and buses]
  S -->|commands, SPSC ring| M[SoftwareMixer.Render]
  S -->|last-value publish| M
  M -->|events: VoiceEnded, BufferConsumed| S
  W[Streaming worker thread] -->|ring per track| P[MusicPlayer.Update]
  P -->|SubmitBuffer| S
  M -->|float stereo| O[OpenAlCallbackFeeder or OpenAlRefillLoop]
  O --> D[OpenAL Soft device]
```

## Data flows

- **Resident sound.** `.sound` file, `SoundAssetLoader` → `SoundAsset` → `AudioService.PlaySound` → `ClipProvider.GetClip(audioFileAssetId)` (`AssetContentManagerAudioClipProvider`, cached per id) → `AudioClipLoader` (`WavDecoder` or `OggDecoder` by extension, whole file) → `PcmAudioClip` → `IAudioBackend.Play` → `StartResident` command → `RenderResident` (4-point cubic Hermite resampling, constant-power pan for mono, balance for stereo) → bus buffer.
- **Streamed track.** `.sound` with `is_streaming` → `MusicPlayer.Play` → `OpenReader` (`WavStreamReader`; an Ogg file is refused) → `PlayStream` → backend streaming voice → `StreamingWorker` reads blocks into the ring → `MusicPlayer.Update` → `SubmitStreamBuffer` → `SubmitChunk` command (16-bit PCM copied into pooled chunks) → `RenderStreaming`. The mixer reports each consumed buffer with a `BufferConsumed` event and publishes the consumed count per slot as one 64-bit value (generation and count).
- **Bus graph.** `AudioMixer` (game side) → `AudioService.SyncBuses`, `SyncEffects`, `SyncSends` → `CreateBus`, effect and send commands → arrays inside `SoftwareMixer` (capacity 32 buses, 4 effects and 4 sends per bus).
- **Modulation.** Gain, spatial pan and speed ratio per voice are written by the game thread with `Volatile.Write` into `_modGain`, `_modPan`, `_modRate` of the mixer, each tagged with the voice generation. They are three separate writes, so the audio thread can read the new gain with the previous pan during one block. See [the review](../audits/retrodoc-review-audio.md) (D7).
- **Send level.** A send added or removed has no ramp (`SoftwareMixer.SetBusSend`); the effect on the sound is in [../engine/audio.md](../engine/audio.md), Limitations. See [the review](../audits/retrodoc-review-audio.md) (D6).
- **Meters.** `PublishMeters` writes a block record under a seqlock; `TryReadLevels` reads with a per-reader cursor. History: `SoftwareMixer.MeterHistoryBlocks`.
- **SPU.** Game thread register writes and RAM uploads → `PsxSpuPort` → register ring (16,384 entries) and staging buffer (1 MB) of `PsxSpuSource` → applied in order at the start of each audio block (uploads at most 256 KB per block) → `PsxSpu.Render` at 44,100 Hz → resampled with the mixer's cubic Hermite to the output rate → mixed into the SPU bus. ENDX and ENVX snapshots are published once per block.

## Memory and ownership

- The game thread owns `AudioService`, the voice table and the `MusicPlayer`; the audio thread owns the mixer voices, bus buffers and effect states.
- Pre-allocated: voice slots (64 by default, `DefaultVoiceCapacity`), bus buffers, effect states, both rings (command capacity 4096, event capacity 4096 by default), the SPU rings. The mixer's chunk pool starts at 256 chunks of 4096 samples and grows on the producer side up to 4096 chunks; a voice queues at most 128 chunks, beyond which a chunk is dropped and counted.
- Effect DSP state lives in `EffectDspState` created on the game thread (`AudioEffect.CreateAudioState`) and handed to the mixer with the command. When the command ring is full, `SoftwareMixer.TryAddEffect` builds the state before the enqueue attempt, and `SoftwareAudioBackend` retries the call in a loop, so each failed attempt creates and discards a state (a reverb has delay lines). See [the review](../audits/retrodoc-review-audio.md) (D5).
- Streaming: `StreamingWorker` owns each reader once `Acquire` has handed it over; channels are pooled and never removed from the array the worker walks. A reader given to `MusicPlayer.Play(WavStreamReader, ...)` is owned by the player from that call.
- `AssetContentManagerAudioClipProvider` holds an `AssetHandle<IAudioClip>` per clip id for the life of the game, given back in `Dispose` (ADR-0037).
- `SoundEmitterComponent` holds a counted handle on its `SoundAsset` and releases it in `ReleaseSoundAssetHandle`.
- A bus created from a `.audioMixer` asset stays alive after `AudioMixerAssetApplier.Release`, because `AudioMixer` has no bus removal.

## Threading

| Thread | Name | Runs |
|---|---|---|
| Game thread | main | `AudioService`, `MusicPlayer.Update`, backend calls (every public member of `SoftwareAudioBackend` is game-thread only), component callbacks |
| Output thread | `CasaEngine Audio` (`OpenAlAudioOutput`, `ThreadPriority.AboveNormal`, background) | opens and closes the device, watches the latency window and the connection (`ALC_CONNECTED`), runs the refill loop in queue mode |
| OpenAL Soft mixing thread | native | calls `OpenAlCallbackFeeder.Fill` in callback mode, which renders `SoftwareMixer.Render`. `Fill` never allocates, blocks, logs or calls AL; one render at a time, a call that finds the render taken gives silence |
| Streaming worker | `CasaEngine Audio Streaming` (`StreamingWorker`) | reads and loops the wav files into one ring per track |

Sharing rules, from the code: the commands and events go through `SpscRingBuffer` (one producer, one consumer, no lock); per-slot consumed and pulled counts and the modulation values are 64-bit values tagged by generation, read with `Volatile`; meters use a seqlock; the streaming worker has its own volatile counters and a lock only when `Acquire` grows the channel array.

The mixer has no thread: tests call `Render` directly (`OfflineAudioOutput` in the tests).

When the command ring is full, `SoftwareAudioBackend` retries a state-changing command with a bounded wait of up to `CommandRetryMilliseconds` (100) on the game thread (`RingWait`: a struct that spins). The volume update is the one command not retried. A dead output makes the wait stop at once. When the wait ends with the ring still full, the command is dropped: a throttled error is logged and the local state of the backend is left unchanged, so it keeps matching the mixer. A Stop that cannot be sent when a voice is released keeps its slot off the free list until it is resent, and a refused stream buffer is dropped with a throttled warning (class comment of `SoftwareAudioBackend`, `ReportRingFull`). See [the review](../audits/retrodoc-review-audio.md) (D12) and [../engine/audio.md](../engine/audio.md), Limitations.

The SPU: `PsxSpuSource` has a single producer (game thread) and a single consumer (audio thread). Register timing is therefore quantised to the audio block, not to the game frame.

Device loss in callback mode: the output thread reads `ALC_CONNECTED` on each pass; once lost it renders the mixer at device pace into a discarded buffer, so commands drain and voices end, and does not reopen the device.

## Events

- Audio thread to game thread: `MixerEventKind.VoiceEnded` (a resident non-looped voice reached its end) and `MixerEventKind.BufferConsumed` (a streaming voice finished a submitted buffer), through the event ring. `SoftwareAudioBackend` drains them in `GetState` and the other synchronous calls.
- There is no public .NET event. Completion is observed by polling: `IsAlive`, `IsPlaying`, `IsFading`, `GetPendingBufferCount`.
- Component events: `AudioListenerComponent` registers in `OnEnable`, removes itself in `OnDisable` and `Detach`; `SoundEmitterComponent` stops its voice in `OnDisable` and `Detach`.

## Serialization

- `.sound`: JSON read by `SoundAsset.Load`. Six keys are read with unchecked getters (`JsonHelper.GetSingle` is `Value<float>()` of Newtonsoft, with no type test), the other keys through `ReadNumber`, `ReadInteger`, `ReadText`, `ReadEnum`, which keep the default and warn. A value that cannot be converted (by Newtonsoft, or by `Guid.Parse` for an id key) throws in the first group and `SoundAssetLoader.LoadAsset` returns null with the file name; which values are converted is not established by a test. `SoundEmitterComponent.Load` reads six keys the same unchecked way. The keys and the effect are listed in [../engine/audio.md](../engine/audio.md), Limitations: see [the review](../audits/retrodoc-review-audio.md) (D2, D13).
- `.audioMixer`: `AudioMixerAssetJsonSerializer` (keys, `version`, `schema_version`, `CurrentVersion = 1`); validation by `AudioMixerAssetValidator`, application by `AudioMixerAssetApplier`. The validator does not see sends or duckings added by game code on a live bus; `AudioBus` itself refuses the cycle (`AudioMixer.Reaches`). See [the review](../audits/retrodoc-review-audio.md) (D9) and [../engine/audio.md](../engine/audio.md), Limitations.
- Project settings keys: `AudioBackend`, `AudioMixerAsset`, `IsAudioMuted`, `IsMasterLimiterEnabled` in `ProjectSettings` (`Framework/Configuration/Project/ProjectSettings.cs`).
- Formats are specified by the field tables of [../engine/audio-system.md](../engine/audio-system.md); there is no OpenSpec spec for audio under `openspec/specs/`.

## Asset pipeline

Catalog entry (`AssetInfos.json`) → `AssetContentManager.Acquire<T>` → loader by type: `AudioClipLoader` (`.wav`, `.ogg`, returns `PcmAudioClip` or null with a logged exception), `SoundAssetLoader`, `AudioMixerAssetLoader`. `AssetContentManagerAudioClipProvider.GetClip` caches only the success, so a clip that fails to load repeats the `Acquire` at each `PlaySound` (`AudioClipLoader.LoadAsset` logs without a throttle). See [the review](../audits/retrodoc-review-audio.md) (D4) and [../engine/audio.md](../engine/audio.md), Limitations. `SoundEffectLoader` is an obsolete loader (`[Obsolete]`, not registered in `AssetLoaderRegistry`), see the assets review.

## Errors

- Voice refusal is a normal outcome: `AudioVoiceHandle.None`, a throttled log, no exception (`IAudioBackend` contract).
- A device or backend that fails to start gives a silent no-op backend (`NullAudioBackend`, or a software backend with no mixer).
- Programming errors throw: `ArgumentNullException` and `ArgumentOutOfRange` in constructors; a send or ducking that closes a loop, an effect or a send beyond `AudioBus.MaxEffects` / `MaxSends` (4 each), or an effect already inserted on a bus, throws `InvalidOperationException` (`AudioBus.AddEffect`, `SetSend`, `AudioMixer.Reaches`). A bus past the 32nd does not throw: `SoftwareAudioBackend.TryCreateBus` logs one warning and returns false, and the extra bus is attached to Master.
- Intentional `NotSupportedException`: `WavDecoder` (unsupported format), `WavStreamReader` (not 16-bit PCM), `OggDecoder` (more than two channels), `BoundedReadStream` and `WindowedReadStream` (`SetLength`, `Write`). `OggDecoder` turns every other NVorbis exception into `InvalidDataException` with the file name.
- `MonoGameAudioBackend.Play` can leave its slot taken on an unexpected exception (only two exceptions release it); `CreateStreamingVoice` has a generic branch. See [the review](../audits/retrodoc-review-audio.md) (D3).
- Loaders catch all exceptions and log with the file name. Validator and applier of the mixer asset log and skip entries; only an unreadable or newer-version file is refused whole.
- The audio thread logs on failure (`OpenAlAudioOutput`) and the streaming worker logs (`StreamingWorker`); the real-time callback itself does not log.
- The render callback that throws is kept in `OpenAlCallbackFeeder.Failure`; the output thread rethrows, logs once and the output becomes unavailable.

## Extension points

- A new backend: implement `IAudioBackend` plus any of the capability interfaces; `AudioService` detects them by type test. `AudioBackendKind` has two values, `MonoGame` and `Software`; a third kind is not wired.
- A new output: `Output/IAudioOutput` (internal) is the seam between `SoftwareAudioBackend` and the device; the tests use `OfflineAudioOutput`.
- A new bus effect: derive from `AudioEffect` (`Process(ref EffectDspState, Span<float>, frameCount, sampleRate)` and `CreateAudioState`). The `.audioMixer` serializer knows four effect type names (`biquad`, `compressor`, `reverb`, `ducking`); the limiter is the Master limiter of `AudioService`.
- A new spatial law or parameter target: `Spatial/` (`AudioDistanceModel`, `AudioParameterTarget`).
- A new clip source: `IAudioClipProvider` (set on `AudioService.ClipProvider`).
- A new SPU table set: `PsxSpuHardwareTables` constructor; a different interpolator: `IPsxSpuInterpolator`.

## Performance constraints

- Hot paths are `SoftwareMixer.Render` and what it calls, `OpenAlCallbackFeeder.Fill`, `PsxSpuSource.MixInto`, `PsxSpu.Render`, `PsxSpuReverb.Process`: the code comments state and the review confirms no allocation, no LINQ, no closure and no lock there (AGENTS.md section 9.3). The review found none in those paths.
- `AudioService.Update` and the per-voice push are allocation free by design (pooled listener slots, `AudioLogThrottle`, thresholds `GainSendThreshold`, `PanSendThreshold`, `RateSendThreshold` so that a still sound sends nothing).
- Exceptions to the rules: the retry loop of D5 allocates DSP state on the game thread when the ring is full; the full-ring wait of D12 blocks the game thread for up to 100 ms (the review leaves open whether ADR-0055 intends it); `MusicPlayer.Play` reads the first queue synchronously on the calling thread.
- Costs that shape the design: a block is 10 ms at the device rate by default (`BufferFrames`); gains ramp linearly over one block; streaming keeps 24 buffers of 16 KiB per track (`DefaultQueuedBufferTarget`).
- No figure here comes from a measure of this session except the demo run recorded in section 12 of [../engine/audio-system.md](../engine/audio-system.md).

## Patterns in use

- **Ports and capabilities**: one narrow base interface and optional capability interfaces detected by type test (ADR-0056).
- **Lock-free single-producer single-consumer rings** for commands, events and chunk returns; generation-tagged slots so a stale handle is ignored.
- **Last-value publication** instead of queueing for volume, modulation, bus gain.
- **Seqlock** for meters.
- **Object and buffer pools**: voice slots, `SampleChunkPool`, listener slots, channels of the streaming worker.
- **Throttled logging**: `AudioLogThrottle`.
- **Graceful degradation**: software to MonoGame to null backend.
- **Duplicates listed by the review** ([the review](../audits/retrodoc-review-audio.md)):
  - X1: 4-point Catmull-Rom cubic written three times (`SoftwareMixer.Hermite`, `PsxSpuSource.Hermite`, `PsxCubicInterpolator.Interpolate`; the third works on integers).
  - X2: the attack and release envelope follower copied in `CompressorEffect`, `LimiterEffect`, `DuckingEffect`.
  - X3: bus-graph cycle detection in `AudioMixer.Reaches`, `AudioMixerAssetValidator` (graph by name) and `SoftwareMixer.ProducerReaches` (by index, used by the refusals of `TryAddEffect` and `SetBusSend`).
  - X4: `BoundedReadStream` and `WindowedReadStream` are two read-only range views; only the first has a production caller (the video player).
  - X5: `WavDecoder.Decode` and `WavStreamReader.ReadHeader` both walk the RIFF chunks; their acceptance rules differ on purpose.
  - X6: the Butterworth Q default copied in `AudioMixerEffectData.BiquadQ` because the constant of `BiquadFilterEffect` is private.
  - C1 (candidate): a mono clip resampled by `StereoVoiceMixer` (MonoGame path) and by `SoftwareMixer` (cubic); ADR-0056 wants two paths.

## Related ADRs

- [ADR-0001](../decisions/0001-audio-runtime-architecture-v1.md): runtime architecture of V1.
- [ADR-0002](../decisions/0002-audio-asset-format-and-editor-scope-v1.md): asset format and editor scope.
- [ADR-0039](../decisions/0039-software-stereo-voices.md): software stereo voices.
- [ADR-0040](../decisions/0040-project-audio-mute-setting.md): project mute.
- [ADR-0055](../decisions/0055-engine-owned-software-audio-mixer-with-thin-native-outputs.md): engine-owned mixer with native outputs.
- [ADR-0056](../decisions/0056-optional-audio-backend-capabilities-and-real-time-stereo-voices.md): optional backend capabilities.
- [ADR-0057](../decisions/0057-ogg-vorbis-resident-clips-and-adpcm-decoding.md): Ogg Vorbis resident clips and ADPCM.
- [ADR-0058](../decisions/0058-a-software-playstation-spu-hosted-by-the-software-audio-backend.md): the SPU hosted by the software backend.
- [ADR-0059](../decisions/0059-a-bus-graph-with-effects-mixed-by-the-software-audio-backend.md): the bus graph and effects.
- [ADR-0060](../decisions/0060-lock-free-bus-metering-and-a-read-only-audio-profiler-panel.md): lock-free metering.
- [ADR-0061](../decisions/0061-author-decisions-for-the-audio-game-layer-mixer-asset-and-psx-module.md): author decisions for the game layer and the PSX module.
- [ADR-0063](../decisions/0063-sound-variations-and-voice-priorities.md), [ADR-0064](../decisions/0064-listener-spatial-audio-doppler-and-game-parameters.md), [ADR-0067](../decisions/0067-a-project-mixer-asset-applied-to-the-live-mixer.md): variations and priorities, spatial audio, the mixer asset.
- [ADR-0073](../decisions/0073-the-default-music-queue-is-24-buffers-deep.md), [ADR-0074](../decisions/0074-a-streamed-music-track-loops-back-to-its-loop-start-sample.md): music queue depth, loop start.
- [ADR-0419](../decisions/0419-cutscenes-hold-named-sounds-and-resident-sounds-loop-a-region.md): the loop region of a resident sound, voices held in pause by their owner.
- [ADR-0084](../decisions/0084-the-software-spu-follows-published-captures.md), [ADR-0263](../decisions/0263-the-reverb-output-resampling-has-a-gain-of-two.md): SPU accuracy and reverb gain.
- [ADR-0133](../decisions/0133-the-openal-output-pulls-the-mix-with-a-small-device-buffer.md): the OpenAL output in callback mode.

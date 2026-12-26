# Audio

> **Status:** Implemented
> **Verified against:** `4696b8f74`
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** How to play sounds and music in a game: `.sound` assets, voices, streamed music, buses with effects, sends and ducking, spatial sound with a listener, project settings and the cutscene actions. Nothing in this guide was listened to: the sound itself is a manual check.
> **Code:** `CasaEngine/Framework/Audio/` (`AudioService`, `SoundAsset`, `MusicPlayer`, `Mixing/`, `Effects/`, `Spatial/`, `Backends/`), `CasaEngine/Framework/Application/Components/AudioSystemComponent.cs`, `CasaEngine/Framework/Scene/Entities/Components/SoundEmitterComponent.cs`, `AudioListenerComponent.cs`, `CasaEngine.Demos/Demos/AudioDemo.cs`

This page is the entry point of the audio documentation: what you configure and what you call. The details of each feature (every `.sound` key, fades, priorities, exclusion groups, the bus graph, the mixer asset, the played position of a stream) are in [audio-system.md](audio-system.md) and are linked, not copied, below. How it works inside: [../architecture/audio.md](../architecture/audio.md).

## Objective

Play short sounds, looped sounds and long music in a game, route them through named buses with a volume and effects, place sounds in space around a listener, and let the player or the project mute the game. The system has no dependency on a sound device in its logic: a machine without audio keeps running and every play call becomes a silent no-op (`IAudioBackend.IsAvailable`).

## Concepts

- **Sound asset** (`.sound`, `SoundAsset`): a JSON document that points to an audio file (`.wav` or `.ogg`) by catalog id and holds volume, pitch, loop, default bus, a streaming flag and optional variations, priority, exclusion group, spatial settings and parameter bindings. Keys: [audio-system.md](audio-system.md) section 3.
- **Voice**: one playing instance. `AudioService` returns an `AudioVoiceHandle`; the handle carries a generation, so a handle to a voice that ended is stale (`IsAlive` false) and every call on it is ignored.
- **Owner**: an object passed to the play call (usually the current world). `StopVoicesOwnedBy(owner)` stops its voices; a world clear does it. A null owner means the voice outlives world changes (UI, editor preview).
- **Streaming**: a `.sound` marked `is_streaming` is read by blocks and played through `MusicPlayer`. The same `.wav` can be used both ways. Other sounds are decoded whole at load and kept in memory.
- **Bus**: a named channel with a volume and a mute. Default buses under `Master`: `Music`, `Sfx`, `Voice`, `Ui`, and `Editor` (editor previews only) (`AudioBusNames`). A bus can hold up to 4 insert effects and 4 sends.
- **Backend**: the platform layer. `Software` (the engine's own mixer) is the default; `MonoGame` and a silent `Null` backend also exist. Effects, sends, ducking, the Master limiter, meters and the PlayStation SPU need the software backend.
- **Listener**: the point sounds are heard from. Without one nothing is spatialised.

## Features

- Resident sounds: one-shot, looped (whole, or from `loop_start_sample` after an attack that plays once), with volume, pitch (octaves, -1 to 1), pan, fades, pause and resume.
- Variations: a random file, volume factor and pitch offset per play; voice priorities with stealing; exclusion groups. See [audio-system.md](audio-system.md) sections 3 and 4.
- Streamed music: fade in, fade out, crossfade, loop point (`loop_start_sample`). See section 5 of the same page.
- Bus graph on the software backend: effects (biquad filter, compressor, reverb, limiter, ducking), sends, bus fades, snapshots, a Master limiter, level meters. Section 2 bis.
- A project mixer asset (`.audioMixer`) applied at startup. Section 2 ter.
- Spatial sound: distance models of OpenAL 1.1, a stereo pan from the listener, optional Doppler, game parameters bound to volume or pitch. Section 5 quater.
- Stereo voices with explicit left and right gains (`PlayClipStereo`). Section 5 bis.
- Scene components `SoundEmitterComponent` and `AudioListenerComponent`; cutscene actions `PlaySound`, `StopSound`, `PlayMusic`, `StopMusic`, `FadeMusic`.
- Project mute (`IsAudioMuted`) and a switch for the Master limiter.
- Formats read: WAV (PCM 8, 16, 24, 32 bit, float 32 bit, Microsoft ADPCM, IMA ADPCM) and Ogg Vorbis as resident clips; streamed music is 16-bit PCM WAV only. See Limitations.

### PlayStation SPU

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the sound processing unit: ADPCM voices, ADSR, pitch modulation, noise, reverb, register writes). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S20.

A game that ports PlayStation sound drivers can create a software SPU on the software backend and drive it with register writes: `AudioService.TryCreatePsxSpu`. Described in [psx-spu.md](psx-spu.md). There is no sequencer.

## Prerequisites

- The audio files and their `.sound` assets are in the asset catalog (`AssetInfos.json`); a `.sound` names its file by id (`audio_file_asset_id`), and every variation file must be catalogued too.
- `AssetLoaderRegistry` registers the loaders for `IAudioClip` (`AudioClipLoader`), `SoundAsset` and `AudioMixerAsset`. A game built on `CasaEngineGame` has them and an `AudioSystemComponent`.
- On the software backend, the engine opens its own OpenAL device through the `openal` library shipped by MonoGame. If the software backend is not available, the engine creates the MonoGame backend; if that constructor throws, it uses a silent backend (`AudioSystemComponent.CreateSelectedBackend`). The MonoGame backend itself turns silent at its first `NoAudioHardwareException`.

## Configuration

- **Backend choice**, once at startup, in this order (`AudioBackendSelection.Resolve`): the environment variable `CASAENGINE_AUDIO_BACKEND` (`Software` or `MonoGame`, case-insensitive; an unknown value is ignored with a warning), the project setting `AudioBackend`, then the default `Software`. One line `Audio backend: <type> (source: ...)` is logged.
- **Project settings** (`ProjectSettings`, the project `.json` file): `AudioBackend`, `AudioMixerAsset` (id or name of the `.audioMixer` asset; empty keeps the default buses), `IsAudioMuted` (mutes `Master`; written only when true), `IsMasterLimiterEnabled` (null or absent means on).
- **`.sound` and `.audioMixer` files**: formats in [audio-system.md](audio-system.md) sections 2 ter and 3. Example sound of the demo: `CasaEngine.Demos/Content/Audio/menu_click.sound`; example mixer, not enabled: `CasaEngine.Demos/Content/Audio/demo_mixer.audioMixer`; a looping stream with a loop point: `loop_point_demo.sound` (`"loop_start_sample": 44100`).
- **Device buffer**: an `alsoft.ini` ships next to each executable (see [audio-system.md](audio-system.md) section 1 bis).

## Required components

None for the code API. Scene components, both `SceneComponent`:

| Component | Use |
|---|---|
| `SoundEmitterComponent` (`Sound Emitter`) | plays a `.sound` from an entity: `SoundAssetId`, `PlayOnStart`, `IsLoopedOverride`, `BusName`, `VolumeOverride`, `PitchOverride`. A spatial asset plays at the world position of the component. It stops when the component is disabled or detached. |
| `AudioListenerComponent` (`Audio Listener`) | pushes its world pose as the listener while it is active in its world. With several, the last registered wins. |

The service itself is reached through `game.AudioSystemComponent.Service` (a `GameComponent` that owns the backend and calls `AudioService.Update` every frame).

## Visible lifecycle

1. Startup: the backend is chosen and logged; the project mute and limiter setting are applied; after the loaders are registered, the project mixer asset is applied.
2. Each frame: `AudioService.Update` advances fades, the listener, per-voice spatial modulation and the music tracks.
3. A voice that ends is released at the next `Update`; its handle becomes stale.
4. Leaving a world stops the voices that world owns. In the editor, Stop in play mode stops all voices except the `Editor` bus.
5. Shutdown: the service is disposed and the held clips are given back.

### Suspension by a debug tool

`AudioService` can silence a whole game for a debug tool (pause and frame step), with a reason of its own (`SetSuspended`, internal to the engine). The simulation clock calls it: a paused game is silent, after a step too ([debug-tools.md](debug-tools.md)). The `Editor` bus is preserved under the editor only.

- Every voice, the music and the PlayStation SPU are silent, including a sound started while suspended. The voices of one preserved bus (the `Editor` bus, for the previews) keep playing and keep their fades.
- Voice and bus fades do not advance: a fade continues for its remaining time at the resume.
- The pauses of the game are kept apart: a voice paused with `Pause`, `PauseAllExceptBus` or by its owner is still paused after the resume.
- The game does not see the suspension: `IsPlaying` stays true for a voice that only the suspension silences.
- Limits: the tail of a bus effect already sounding (a reverb, say) decays instead of stopping. With the MonoGame backend a sound started while suspended is started then paused, so a few milliseconds may be heard: not checked by ear.

## C# usage

Namespaces: `CasaEngine.Framework.Audio`, `.Audio.Mixing`, `.Audio.Effects`, `.Audio.Spatial`, `.Audio.Streaming`. The snippets below are shortened from `CasaEngine.Demos/Demos/AudioDemo.cs`, `AudioDemo.Stress.cs` and from the signatures read in the code.

```csharp
var service = game.AudioSystemComponent.Service;

// Play a sound once, owned by the current world (AudioDemo: PlaySound(_clickSound, CurrentWorld)).
AudioVoiceHandle voice = service.PlaySound(asset, game.GameManager.CurrentWorld);
// Refused (no voice, broken asset, streaming asset): voice.IsValid is false, nothing is thrown.

// Fade out and release (AudioDemo: StopWithFade(_loopingVoice, 1f)).
service.StopWithFade(voice, 1f);

// A sound at a position, heard from the listener (AudioDemo: PlaySoundAt(_spatialLoop, position, SoundPlaybackOverrides.None, world)).
service.PlaySoundAt(spatialAsset, new System.Numerics.Vector3(2f, 0f, 0f), SoundPlaybackOverrides.None, world);

// Music (AudioDemo.Stress: Music.Play(_music, fadeIn, world)).
MusicTrackHandle track = service.Music.Play(themeAsset, 1f, world);
service.Music.Stop(track, 2f);
```

Buses, effects and sends (from `AudioDemo.cs` and `AudioDemo.Stress.cs`):

```csharp
var mixer = service.Mixer;
mixer.GetBus(AudioBusNames.Music).Volume = 0.5f;
mixer.GetBus(AudioBusNames.Sfx).IsMuted = true;

var reverbBus = mixer.CreateBus("DemoReverb", AudioBusNames.Master);
reverbBus.AddEffect(new ReverbEffect(0.8f));
mixer.GetBus(AudioBusNames.Sfx).SetSend(reverbBus, 0.5f);          // 0 removes the send
mixer.GetBus(AudioBusNames.Music).AddEffect(new DuckingEffect(mixer.GetBus(AudioBusNames.Sfx)));
```

Listener and game parameter (from `AudioDemo.cs`):

```csharp
service.SetListener(owner, AudioListenerPose.Create(position, forward, up)); // or AudioListenerComponent
int intensity = service.GetGameParameterIndex("demo_intensity");           // once
service.SetGameParameter(intensity, 0.5f);                                   // per change, no allocation
```

Mute from code: `game.AudioSystemComponent.IsMuted = true` (mutes `Master` and mirrors the value in the project settings; it does not write the project file).

## Verified examples

- `AudioDemo` of `CasaEngine.Demos` ("Audio demo"): one-shot, loop, fade, stereo beep, music, crossfade, loop point, reverb send, low-pass, ducking, variations, priorities, spatial orbit, Doppler, game parameter, stress mode, bus volumes and mutes. Key table: [audio-system.md](audio-system.md) section 11.
- Run this session: the demo output was copied to a temporary folder and started there with `CASAENGINE_START_DEMO="Audio demo"` and a screenshot path. The capture below shows the demo screen: the HUD says the audio device is available, the backend is `SoftwareAudioBackend`, output 48000 Hz, 0 voices; the log of the run has `Audio backend: SoftwareAudioBackend (source: default)` and the line `OpenAL audio output: mode=callback, sample rate=48000 Hz, device latency=22.0 ms, lead=0.0 ms`. The stress mode was run once for 60 s with `CASAENGINE_AUDIO_BACKEND=Software CASAENGINE_AUDIO_STRESS_SECONDS=60`: the log ends with `Audio stress done: backend=SoftwareAudioBackend seconds=60 underruns=0 gc=119`. No key was pressed in the first run; what the demo sounds like was not heard.
- Tests: `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build --filter "FullyQualifiedName~CasaEngine.Tests.Audio"`: 1490 passed, 0 failed (namespaces `CasaEngine.Tests.Audio`, `.Output`, `.Psx`, `.Software`, `.Spatial`). They render the software mixer offline, sample by sample, and check the same contract on a fake backend and on the software backend. They do not cover the device output.

![The audio demo screen: backend, bus volumes and the list of keys](../images/engine/audio-engine-demo-hud.png)

The capture shows the HUD of the demo, not any sound. The key names in the HUD come from the keyboard layout of the machine (it shows `A` for the loop point and `Comma` for the Master mute, where the input mapping file lists the keys `Q` and `M`).

## Editor integration

- Sound: right-click a folder in the Content Browser, **Create Sound**; double-click the `.sound` to open its document (waveform, Play and Stop preview) with the parameters in the Inspector.
- Mixer: **Create Audio Mixer** in the same folder menu creates an `.audioMixer` asset (handler `CreateAudioMixerAssetInFolder`); the Audio Mixer panel edits it.
- Profiler: **Windows > Audio** shows the bus levels (software backend only).
- Remote control: the `sound.create`, `sound.get`, `sound.save` and `sound.set_property` commands.
- Guides: [../editor/audio-editor.md](../editor/audio-editor.md), [../editor/audio-mixer-panel.md](../editor/audio-mixer-panel.md), [../editor/audio-profiler-panel.md](../editor/audio-profiler-panel.md). Tutorial: [../tutorials/sound-and-mixer.md](../tutorials/sound-and-mixer.md).

## Constraints

- Call `AudioService` and `MusicPlayer` from the game thread only.
- Volume is linear in [0, 1]; pitch is in octaves in [-1, 1] and applied as 2^pitch; positions are in world units, and the speed of sound is in world units per second (default 343.3: set `AudioService.SpeedOfSound` to the scale of the game).
- A bus has a fixed parent chosen at creation; a bus cannot be removed, renamed or re-parented at run time. At most 32 buses on the software backend (Master included), 4 effects and 4 sends per bus.
- A send or a ducking that would close a loop is refused with `InvalidOperationException`.
- 64 voices by default on a backend. A refused play is a normal outcome (`AudioVoiceHandle.None`).
- A streamed track must be a 16-bit PCM WAV file; a `.sound` marked streaming cannot be played with `PlaySound` (use `MusicPlayer.Play`), and a non-streaming `.sound` cannot be played with `MusicPlayer.Play`.
- The streamed track queues 24 buffers of 16 KiB; `MusicPlayer.Play` opens the file and fills the first queue on the calling thread.
- Effects, sends, ducking, the Master limiter, meters and the SPU: software backend only.

## Limitations

Defects found by [the review](../audits/retrodoc-review-audio.md) that touch documented behaviour:

- A `.sound` with a wrongly typed value in one of six keys (`audio_file_asset_id`, `volume`, `pitch`, `is_looped`, `bus_name`, `is_streaming`) is lost whole when the value cannot be converted: `SoundAsset.Load` reads them without a type check, `SoundAssetLoader` catches the exception, logs the file name and returns null. The other keys keep their default with a warning. `SoundEmitterComponent.Load` reads six keys the same way (`sound_asset_id`, `play_on_start`, `bus_name`, `volume_override`, `pitch_override`, `is_looped_override`) (D2, D13). A wrongly typed value is a value that cannot be converted: the read goes through `Value<T>()` of Newtonsoft with no type test, or through `Guid.Parse` for the two id keys (`audio_file_asset_id`, `sound_asset_id`), and no test of the repository settles which values Newtonsoft converts.
- A clip that fails to load is requested again on every `PlaySound` of that sound; the clip provider caches only successes. The log line is throttled, the call is not (D4).
- A bus send added or removed changes level at once, with no ramp; a level change of an existing send is ramped (D6).
- With the MonoGame backend, an unexpected exception while a voice starts leaves its slot taken (only two exceptions release it) (D3).
- When the audio thread is late and the command ring is full, a state-changing call on the game thread can wait up to 100 ms (`CommandRetryMilliseconds`); when the wait ends with the ring still full, the command is dropped, a throttled error is logged and the local state is left unchanged, so a Play, a Stop or a setting has no effect. A Stop that cannot be sent when a voice is released keeps its slot off the free list until it is resent, and a stream buffer that is refused is dropped with a throttled warning. The volume update is not retried (D12). Adding an effect in that state builds and drops the DSP state at each retry (D5).
- Gain, pan and rate of a voice are published in three separate writes; the audio thread can read the new gain with the previous pan for one block (D7, left as a question by the review).
- The streaming mode of `MusicPlayer` is chosen by testing two concrete backend types; a third backend would be read on the game thread (D8).
- The `.audioMixer` validator does not see sends or duckings added by game code on a live bus (D9).

Other limits (from the code and from [audio-system.md](audio-system.md) section 9):

- No MP3, FLAC or Opus. Ogg Vorbis plays as a resident clip only: a streaming `.sound` that is an Ogg file is refused (open question O11 in the code).
- The MonoGame backend streams between 8000 and 48000 Hz only.
- No automatic recovery after a device is unplugged.
- One listener at a time; no directional cone, no HRTF; music tracks and cutscene sounds are not spatialised.
- No virtual voices; a stolen voice is lost.
- The bus volumes of the player are not saved.
- A cutscene has no action that stops a single sound.

Not checked: the sound itself (levels, clicks, balance, reverb tone, latency by ear), the behaviour on another machine or device, and the behaviour of the MonoGame backend in a run. `manual check missing`.

## Performance

- The mixing and the SPU allocate nothing (code comments; the review found no allocation in them). Streaming of a track costs about 384 KiB of queue, a 768 KiB ring on the worker and a synchronous 384 KiB read in `Play` ([audio-system.md](audio-system.md) section 5).
- The effective gain of a bus is recomputed only when a volume or a mute changes ([audio-system.md](audio-system.md) section 2).
- Setting a game parameter by index does not allocate; by name, the name is registered once.
- Spatial and bound parameters send a new value to the backend only above small thresholds.
- Rule: do not create effects or buses per frame; `AddEffect` on a full ring allocates (D5).
- The stress mode of the demo (key G, or `CASAENGINE_AUDIO_STRESS_SECONDS`) is the engine's own load test; one 60 s run on this machine counted 0 underruns.

## Common errors

- Playing a streaming `.sound` with `PlaySound`, or a resident one with `MusicPlayer.Play`: the call returns an invalid handle and logs a warning that names the asset.
- Playing an Ogg file as music: refused with a message naming the asset (`MusicPlayer`, "Ogg streaming is not supported yet").
- Spatial sound with no listener: it plays unspatialised. A spatial asset played with `PlaySound` (no position) also plays unspatialised.
- Waiting for effects on the MonoGame backend: effects, sends and ducking are absent and one throttled line says so; `MasterLimiter` logs that it is absent.
- A speed of sound left at 343.3 in a world measured in pixels: Doppler saturates.
- Adding a fifth effect (`AudioBus.AddEffect`) or a fifth send (`AudioBus.SetSend`) to a bus: `InvalidOperationException` (`AudioBus.MaxEffects`, `MaxSends`). Creating a bus past the 32nd on the software backend does not throw: one warning is logged and the extra bus is attached to `Master` (`SoftwareAudioBackend.TryCreateBus`).
- A `.audioMixer` with a newer `version`: refused, the default mixer stays (logged).

## Links

- Architecture: [../architecture/audio.md](../architecture/audio.md).
- Feature reference: [audio-system.md](audio-system.md); not built: [audio-system-design-notes.md](audio-system-design-notes.md); SPU: [psx-spu.md](psx-spu.md).
- Editor and tutorial: [../editor/audio-editor.md](../editor/audio-editor.md), [../editor/audio-mixer-panel.md](../editor/audio-mixer-panel.md), [../editor/audio-profiler-panel.md](../editor/audio-profiler-panel.md), [../tutorials/sound-and-mixer.md](../tutorials/sound-and-mixer.md).
- Video uses the audio streams: [video.md](video.md).
- ADR: [ADR-0055](../decisions/0055-engine-owned-software-audio-mixer-with-thin-native-outputs.md), [ADR-0059](../decisions/0059-a-bus-graph-with-effects-mixed-by-the-software-audio-backend.md), [ADR-0063](../decisions/0063-sound-variations-and-voice-priorities.md), [ADR-0064](../decisions/0064-listener-spatial-audio-doppler-and-game-parameters.md), [ADR-0067](../decisions/0067-a-project-mixer-asset-applied-to-the-live-mixer.md).

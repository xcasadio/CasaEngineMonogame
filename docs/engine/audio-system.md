# CasaEngine audio system — V1

> **Status:** Partial
> **Verified against:** `4696b8f74`; link to the sounds per surface of animation events against `05448a848`; the release of unused sounds against `7c8fb2396` + this change
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** The engine audio runtime: sound assets, voices, streamed music, mixing buses with effects, spatial sound, the software mixer backend and the audio demo. What is not built (persisted player volumes, a PSX sequencer) is in the design notes.
> **Code:** `CasaEngine/Framework/Audio/` (`AudioService`, `SoundAsset`, `MusicPlayer`, `SoftwareAudioBackend`, `AudioMixer`), `AudioSystemComponent`, `SoundEmitterComponent`, `AudioListenerComponent`

Short sounds, streamed music and mixing buses. The architecture decisions are fixed in
[analysis-audio-system.md](../audits/analysis-audio-system.md) (§3).
Decisions: see [ADR-0001](../decisions/0001-audio-runtime-architecture-v1.md), [ADR-0002](../decisions/0002-audio-asset-format-and-editor-scope-v1.md), [ADR-0039](../decisions/0039-software-stereo-voices.md), [ADR-0040](../decisions/0040-project-audio-mute-setting.md) and [ADR-0055](../decisions/0055-engine-owned-software-audio-mixer-with-thin-native-outputs.md) (the engine software mixer, §1 bis).
Bus graph, effects, sends, ducking, fades and snapshots of the software backend: §2 bis ([ADR-0059](../decisions/0059-a-bus-graph-with-effects-mixed-by-the-software-audio-backend.md)).
Random variations and voice priorities: §3 and §4 ([ADR-0063](../decisions/0063-sound-variations-and-voice-priorities.md)).
Listener, 2D and 3D sounds, Doppler and game parameters: §5 quater ([ADR-0064](../decisions/0064-listener-spatial-audio-doppler-and-game-parameters.md)).
Project mixer asset `.audioMixer`: §2 ter ([ADR-0067](../decisions/0067-a-project-mixer-asset-applied-to-the-live-mixer.md)); editor mixing panel: [audio-mixer-panel.md](../editor/audio-mixer-panel.md).
What is not built (persistence of the player's volumes, PSX sequencer): [audio-system-design-notes.md](audio-system-design-notes.md).
Entry point of the audio documentation, for people who make a game: [audio.md](audio.md); how it is built: [../architecture/audio.md](../architecture/audio.md).

---

## 1. Overview

```text
SoundAsset (.sound)          JSON asset: audio file + volume + pitch + loop + bus + streaming
                             + random variations + priority + spatial mode + bindings
        ↓
AudioService                 voice pool, routing to the buses, fades, ownership (owner),
                             variation draw, voice stealing by priority,
                             listener, spatial voices, Doppler, game parameters
   ├─ AudioMixer             tree of named buses, effective gain
   ├─ MusicPlayer            streamed tracks, fade in/out, crossfade
   └─ IAudioBackend          platform boundary
              ├─ SoftwareAudioBackend   engine C# mixer + thin native output (§1 bis)
              ├─ MonoGameAudioBackend   OpenAL, SoundEffect + DynamicSoundEffectInstance
              ├─ NullAudioBackend       no device: everything is silent
              └─ FakeAudioBackend       tests (in CasaEngine.Tests)
        ↑
AudioSystemComponent         GameComponent: chooses and owns the backend, calls Update
```

`.wav` and `.ogg` files are loaded by `AudioClipLoader` into a `PcmAudioClip`: interleaved 16-bit PCM,
mono or stereo, with no MonoGame type, readable by both backends (§1 bis).
Formats read (ADR-0057): WAV in 8/16/24/32-bit integer PCM, 32-bit float, Microsoft ADPCM and
IMA/DVI; Ogg Vorbis (NVorbis 0.10.4, the version MonoGame already ships). Decoding is
complete, at load time.

Entry point from the game: `game.AudioSystemComponent.Service`.

`AudioService` contains **no MonoGame type and no `Game`**: this is what makes buses, voices,
fades and streaming testable, since an OpenAL device cannot be opened in CI.

---

## 1 bis. The engine software mixer (ADR-0055)

The engine mixes its own audio, in C#; a minimal native output sends the stream to the sound card.
OpenAL Soft asks for the mix at the moment it needs it (ADR-0133): the engine keeps no lead. The
backend implements the same `IAudioBackend` contract as the others, and the game uses the same
`AudioService` API.

```text
game thread                                 OpenAL Soft mixing thread (WASAPI)
AudioService ─▶ SoftwareAudioBackend         callback of the callback buffer, about every 10 ms
                 voice table, states            │ OpenAlCallbackFeeder.Fill
                 │ commands (lock-free ring)     ▼
                 └──────────────▶ SoftwareMixer.Render ─▶ writes into OpenAL Soft's memory
                 ◀────────────── voice ends, consumed streaming buffers
"CasaEngine Audio" thread: opening, closing, latency, device loss
```

- **Backend choice**, once at startup, in this order:
  1. the environment variable `CASAENGINE_AUDIO_BACKEND` (`Software` or `MonoGame`), valid for
     every host, the editor included;
  2. otherwise the project setting `AudioBackend` (absent = not set);
  3. otherwise the default, `AudioBackendSelection.DefaultKind`: **`Software`**. To use the
     MonoGame backend: `CASAENGINE_AUDIO_BACKEND=MonoGame` (every host) or
     `"AudioBackend": "MonoGame"` in the project file.

  The line `Audio backend: <type> (source: environment|project|default)` is logged at
  startup. If the software output does not open, the engine falls back to the MonoGame backend
  (`(fallback from Software)`). The editor creates its runtime without a project: it follows the variable or the
  default, never the setting of the project opened afterwards.
- **Output**: OpenAL Soft shipped by MonoGame (`openal`), linked directly. The engine opens **its
  own** device and context, made current on the audio thread only
  (`ALC_EXT_thread_local_context`), and never touches MonoGame's global context. The stream
  is stereo, 32-bit float, played without spatialisation (`AL_SOFT_direct_channels`) at the
  device rate. **Callback mode** (ADR-0133): with the `AL_SOFT_callback_buffer` extension, the
  source plays a single callback buffer; OpenAL Soft calls the mixer when it needs
  samples, and nothing is queued (0 ms lead). The binding goes through delegates
  kept in a field, with no `unsafe` code. Without the extension, the output falls back to the queue of ADR-0055
  (4 buffers of 10 ms, 40 ms lead) and logs a warning. **Device buffer**:
  the engine ships an `alsoft.ini` next to each executable (`period_size = 480`, `periods = 2`),
  which OpenAL Soft reads after `%AppData%\alsoft.ini` and before the file named by `ALSOFT_CONF`;
  for another setting, name your own file with `ALSOFT_CONF`. Windows grants the
  final size in shared mode. With this backend, MonoGame audio is never initialised.
- **Semantics**: linear volume [0, 1]; pitch in octaves (±1), applied as 2^pitch; looping
  of the whole clip. A mono clip is panned with **constant power** (−3 dB at the centre), a stereo
  clip by **balance**; a stereo voice (music, `PlayClipStereo`) is rendered exactly,
  left to left and right to right. This is an audible change from the MonoGame backend,
  which rotates the OpenAL position of the source. A spatial sound (§5 quater) replaces the pan
  of the voice with its spatial pan, with the same law.
- **Mixing**: 32-bit float, cubic resampling (4-point Hermite), linear ramp
  of the gains over a block when the volume or pan changes (no click), hard clip at the output.
  Any positive clip or stream rate is accepted (no 8–48 kHz bounds). Rendering makes
  no allocation.
- **Tests**: the mixer renders offline, sample by sample, without a sound card; a
  conformance suite checks the same contract on the fake backend and on the software backend. Real-time
  behaviour is measured with the stress mode of the demo (§11).

---

## 2. Mixing buses

The engine "channels" are **named buses**, created by default under `Master`:

| Bus | Use |
|---|---|
| `Master` | root: its volume and its mute apply to everything |
| `Music` | music and ambiences (streamed) |
| `Sfx` | gameplay sound effects |
| `Voice` | dialogue and voices |
| `Ui` | interface feedback |
| `Editor` | **editor only**: asset preview, isolated from the game buses |

The volume sent to the device is `voice volume × effective gain of the bus`, the effective gain
being the product of the volumes up to `Master` (0 if an ancestor is muted). Gains are
recomputed only when a volume or a mute changes, never per frame.

```csharp
var mixer = game.AudioSystemComponent.Mixer;
mixer.GetBus(AudioBusNames.Music).Volume = 0.5f;
mixer.GetBus(AudioBusNames.Sfx).IsMuted = true;
```

The parent of a bus is fixed at creation and never changes: the tree cannot contain a
cycle. The default buses are fixed in the engine; a project can add some above them.

---

## 2 bis. Bus graph, effects and fades under the software backend (ADR-0059)

With the software backend (capability `IAudioBusBackend`), the buses become a real graph mixed on
the audio thread: each voice (stereo voices and streamed music included) is
mixed into the buffer of its bus, then each bus applies its effects, its own gain, its sends,
and adds itself to its parent, up to `Master`. `AudioService` no longer multiplies the bus gain into the
volume of each voice. The other backends (MonoGame, test fakes) keep exactly the
behaviour of §2; effects, sends and ducking are absent there, with a throttled log line.

```csharp
var mixer = game.AudioSystemComponent.Mixer;
var service = game.AudioSystemComponent.Service;
var music = mixer.GetBus(AudioBusNames.Music);
var sfx = mixer.GetBus(AudioBusNames.Sfx);

music.AddEffect(new BiquadFilterEffect(BiquadFilterType.LowPass, 800f)); // at most 4 effects per bus
music.AddEffect(new DuckingEffect(source: mixer.GetBus(AudioBusNames.Voice), depthDb: 12f));

var reverbBus = mixer.CreateBus("Reverb", AudioBusNames.Master);
reverbBus.AddEffect(new ReverbEffect(roomSize: 0.8f));
sfx.SetSend(reverbBus, 0.4f);                       // post-fader send; 0 removes it

service.FadeBus(AudioBusNames.Music, 0.2f, 1.5f);   // bus fade of explicit duration
var calm = service.CaptureSnapshot();
// ... changes of volumes and effects ...
service.ApplySnapshot(calm, 0.5f);                  // ramp back
service.MasterLimiter.CeilingDb = -1f;              // active by default
```

- **Mix order**: a bus is mixed after all the ones that feed it (its children, the buses that send to it,
  the source of a ducking). Inside the buffer of a bus: insert effects in the order they were added,
  then own gain, then sends and parent. After `Master`: the limiter, then the
  hard clip kept as a last resort.
- **Gains**: the own gain of a bus (`muted ? 0 : volume`) is published as a last value, never
  lost, and ramped over one audio block (10 ms). At most 32 buses; beyond that, a warning and the bus
  is mixed directly into `Master`, without its own gain or that of its parents.
- **Fades**: `FadeVoice`, the fades of `MusicPlayer` and `FadeBus` become ramps
  interpolated per sample on the audio thread, starting at the next block. The public contract
  does not change: `GetVoiceVolume`, `IsFading`, the end of `StopWithFade` and the crossfades
  follow a timeline kept on the game thread, within one block of the sound. A voice that fades to a
  stop is released by that timeline, but the mixer ends it with its ramp (`ReleaseAfterRamp`): the
  whole fade is heard, even one shorter than a frame. Muting a bus
  during a fade takes effect at the next `Update`.
- **Effects** (`CasaEngine.Framework.Audio.Effects`): `BiquadFilterEffect` (low-pass, high-pass,
  band-pass, peak, shelves; W3C Audio EQ Cookbook), `CompressorEffect` (Giannoulis,
  Massberg and Reiss, 2012), `ReverbEffect` (Freeverb, after J. O. Smith, CCRMA), `LimiterEffect`,
  `DuckingEffect`. Parameters can be changed at any time from the game thread; they are read
  at the next block, without smoothing.
- **Sends**: at most 4 per bus, level in [0, 1], taken after the effects and own gain of the bus
  (not that of its ancestors). A send or a ducking that would close a loop is refused
  (`InvalidOperationException`). A send added or removed changes level at once, without a ramp; only a level change of an
  existing send is ramped (`SoftwareMixer.SetBusSend`; D6 of [the review](../audits/retrodoc-review-audio.md)).
- **Ducking**: `DuckingEffect`, inserted on the bus to attenuate, follows the level of the source bus in the
  same block and reduces the target bus by `DepthDb` above `ThresholdDb`, with attack and
  release.
- **Master limiter**: `AudioService.MasterLimiter`, active by default at −1 dBFS;
  `IsEnabled = false` turns it off. Any sound above the ceiling is reduced instead of clipped.
  A project can turn it off with the setting `IsMasterLimiterEnabled: false` of its project file
  (no interface, like `IsAudioMuted`), applied at startup and, in the editor, at each
  project open; without this setting the limiter is active (ADR-0062).
- **Snapshots**: `CaptureSnapshot` keeps the own volume of each bus and the parameters of the inserted
  effects; `ApplySnapshot` restores the volumes through `FadeBus` and the parameters at once.
  The `Editor` bus, the bus mutes (so the project mute of `Master`) and the limiter are never
  touched.
- **Level metering** (capability `IAudioMeteringBackend`, ADR-0060): the audio thread publishes, for
  each block, the peak per channel and the RMS value of each bus (after its effects and gain)
  and of the output, and counts the samples beyond full scale before the limiter. Each
  reader keeps its cursor (`AudioMeterCursor`); the history keeps 64 blocks
  (`SoftwareMixer.MeterHistoryBlocks`), so no peak is lost for a reader that reads at least every
  80 ms as long as a block lasts 1.25 ms or more (ADR-0060), and a slower reader knows the number of
  missed blocks (`AudioMeterRead.MissedBlockCount`); nothing is locked or allocated.

```csharp
var cursor = default(AudioMeterCursor);        // one per reader
Span<AudioLevel> buses = stackalloc AudioLevel[32];
if (service.TryGetMeterBusIndex(AudioBusNames.Music, out var music)
    && service.TryReadLevels(ref cursor, buses, out var output, out var read))
{
    var musicPeak = buses[music].Peak;          // linear, 1 = full scale
    var overs = output.Overs;
}
```

  The editor "Audio" panel (Windows > Audio) displays these levels:
  [audio-profiler-panel.md](../editor/audio-profiler-panel.md).

---

## 2 ter. The `.audioMixer` mixer asset (ADR-0067)

A project can describe its buses in **one** `.audioMixer` asset, designated by the optional project
setting `AudioMixerAsset` (id of the asset, recommended, or its name; empty = the engine default mixer). The asset is the only
source of truth: it is applied to the live mixer, never the other way round.

```json
{
  "id": "…",
  "name": "demo_mixer",
  "type": "AudioMixerAsset",
  "version": 1,
  "schema_version": 1,
  "buses": [
    { "name": "Music", "parent": "Master", "volume": 1.0, "effects": [], "sends": [] },
    { "name": "Sfx", "parent": "Master", "volume": 1.0, "effects": [],
      "sends": [ { "target": "DemoMixerReverb", "level": 0.3 } ] },
    { "name": "DemoMixerReverb", "parent": "Master", "volume": 1.0,
      "effects": [ { "type": "reverb", "room_size": 0.5, "damping": 0.5, "wet": 1.0, "dry": 0.0, "stereo_separation": 1.0 } ],
      "sends": [] }
  ]
}
```

- **Content**: buses (name, parent, volume), inserted effects (`biquad`: `filter`, `frequency_hz`, `q`,
  `gain_db`; `compressor`: `threshold_db`, `ratio`, `knee_db`, `attack_seconds`, `release_seconds`,
  `makeup_gain_db`; `reverb`: `room_size`, `damping`, `wet`, `dry`, `stereo_separation`;
  `ducking`: `source`, `depth_db`, `threshold_db`, `attack_seconds`, `release_seconds`) and sends
  (`target`, `level`). The **Master** bus is not in it (its mute belongs to the project, §5 ter), nor
  Editor, nor the mutes, nor the limiter, nor snapshots.
- **Version**: `version` absent = 1; a newer or zero version is refused (the project keeps
  the default mixer, with a warning). The keys are in the runtime, the writing is in the
  editor.
- **Tolerant validation, entry by entry**: empty, reserved (Master, Editor) or duplicate name;
  unknown or cyclic parent (the bus and its descendants are ignored); invalid effect, send
  or ducking; more than 4 effects or 4 sends; beyond the bus capacity of the software backend (32,
  Master included, so at most 26 asset buses). Each discarded entry is logged with the name of the
  asset and of the bus; only an unreadable file or one of a newer version is refused whole.
  No exception reaches the game startup. The graph used to detect cycles holds the parents of the live
  buses, but not the sends and duckings that game code put on a live bus: a cycle through those passes the validator
  (the bus itself refuses it, `AudioBus`, `AudioMixer.Reaches`; D9 of [the review](../audits/retrodoc-review-audio.md)).
- **Application** (`AudioMixerAssetApplier`, idempotent): at startup, right after the registration of the
  asset loaders, then in the editor at each project open. Two passes: creation of the buses (parents first) and
  volumes, then effects and sends. It never removes, renames or re-parents a bus (the engine cannot), and touches neither Master, nor
  Editor, nor the mutes, nor the limiter, nor the effects and sends set by the game. A changed effect
  parameter is modified in place; a change of type or of ducking source replaces the effect. The volumes of
  the asset are starting values: the game can rewrite them.

```csharp
var applier = new AudioMixerAssetApplier(audioService);
applier.Apply(mixerAsset);   // asset -> live mixer
applier.Release();           // original volumes, effects and sends removed
```

Shipped example, **not enabled**: `CasaEngine.Demos/Content/Audio/demo_mixer.audioMixer`. To try it,
add to the root of `CasaEngine.Demos/Content/DemosGame.json` the line
`"AudioMixerAsset": "23ddf15f-ea55-4c8b-9077-9b033f10b0f9"`.

---

## 3. The `.sound` asset

A `.sound` references its audio file by catalog id, as a `.texture`
references its `.png`.

```json
{
  "id": "b41f0a6c-2d58-4a19-9f73-0c5e8a91d2b4",
  "name": "menu_click",
  "audio_file_asset_id": "3f8c1b52-9a47-4c6e-a0d5-1e7b24c9f018",
  "volume": 1.0,
  "pitch": 0.0,
  "is_looped": false,
  "bus_name": "Sfx",
  "is_streaming": false
}
```

| Field | Meaning |
|---|---|
| `audio_file_asset_id` | id of the `.wav` in `AssetInfos.json` |
| `volume` | 0..1, before the gain of the bus |
| `pitch` | -1..1 (one octave below / above) |
| `is_looped` | loop |
| `bus_name` | default bus, overridable at the call |
| `is_streaming` | `true` = decoded on the fly (music), `false` = loaded in memory (SFX) |

Streaming is **authored**, not deduced from the extension: the same `.wav` can serve both.
Any absent field takes its default value, so an incomplete document loads instead of
failing.

**Random variations, priority, spatialisation, bindings and loop point** (ADR-0063, ADR-0064, ADR-0074), additive fields: each key is written only if
its value differs from its default, so a `.sound` that does not use them keeps exactly the keys
above.

```json
{
  "id": "…",
  "name": "footstep",
  "audio_file_asset_id": "…",
  "volume": 0.8,
  "pitch": 0.0,
  "is_looped": false,
  "bus_name": "Sfx",
  "is_streaming": false,
  "priority": 20,
  "variation_audio_file_asset_ids": [ "…", "…" ],
  "variation_volume_min": 0.7,
  "variation_pitch_min": -0.1,
  "variation_pitch_max": 0.1
}
```

| Field | Default | Meaning |
|---|---|---|
| `variation_audio_file_asset_ids` | none | files drawn in addition to `audio_file_asset_id`; each must be catalogued in `AssetInfos.json` |
| `variation_volume_min` / `variation_volume_max` | 1 / 1 | volume factor drawn in [min, max], clamped to [0, 1]: a variation can only attenuate |
| `variation_pitch_min` / `variation_pitch_max` | 0 / 0 | pitch offset in octaves drawn in [min, max], clamped to [-1, 1] |
| `priority` | 0 | voice-stealing priority, 0..100; 0 = none (§4) |
| `exclusion_group` | empty | group of sounds that do not overlap: starting a sound of the group stops the voices of that group, whatever the asset (ADR-0083). Case ignored, no effect on a stream |
| `exclusion_fade_seconds` | 0 | fade that the incoming sound gives to the voices it stops, 10 s at most; 0 = hard stop. The stop is also hard if the backend is full or if the voice is paused. Under the MonoGame fallback, the fade advances per frame |
| `spatial_mode` | `None` | `None`, `Spatial2D` or `Spatial3D` (§5 quater) |
| `distance_model` | `InverseDistanceClamped` | distance model of OpenAL 1.1 (§5 quater) |
| `reference_distance` / `max_distance` / `rolloff_factor` | 1 / unlimited / 1 | settings of the model, in world units |
| `doppler_factor` | 0 | 0 = Doppler off |
| `parameter_bindings` | none | bindings of game parameters to volume or pitch (§5 quater), at most eight |
| `loop_start_sample` | 0 | integer, in frames (one sample per channel) from the first audio byte: the frame a looped sound returns to at the end of its data; 0 = the start of the file |

The ranges are **relative** to the played value: the factor multiplies the volume, the offset
is added to the pitch. The draw is uniform; an inverted range is sorted at the draw, a
degenerate range (min = max) draws nothing. The file is drawn uniformly among the main file and
the non-empty variations, without anti-repetition (the same file can come out twice in a row).

**Loading is tolerant for most keys, not all.** The keys `priority`, `exclusion_group`, `exclusion_fade_seconds`,
the variation ranges, the spatial settings and the bindings are read by checking the type: an unexpected value (text,
`null`, object) keeps the default with a warning that names the asset and the key; a list entry that is not a
GUID is ignored in the same way. Six keys are read without a type check: `audio_file_asset_id`, `volume`, `pitch`, `is_looped`,
`bus_name` and `is_streaming` (`SoundAsset.Load`). The read goes through `Value<T>()` of Newtonsoft with no type test, so a value that cannot be converted throws, from Newtonsoft or, for `audio_file_asset_id`, from the `Guid.Parse` of `JsonHelper.GetGuid` (which values Newtonsoft converts is not established by any test of the repository); `SoundAssetLoader` catches the exception, logs the file
name and returns null: the whole sound is lost (D2 of [the review](../audits/retrodoc-review-audio.md)). `SoundEmitterComponent.Load` reads six keys the same way: `sound_asset_id`, `play_on_start`,
`bus_name`, `volume_override`, `pitch_override` and `is_looped_override` (D2 and D13 of the review). An asset marked streaming is refused by `PlaySound` (throttled log, `AudioVoiceHandle.None`): it is played by
`MusicPlayer.Play` (§5), which applies neither variations, nor priority, nor exclusion group.

**Loop point** (`loop_start_sample`, ADR-0074, [ADR-0419](../decisions/0419-cutscenes-hold-named-sounds-and-resident-sounds-loop-a-region.md)). `SoundAsset.LoopStartSample` is a `long`, read as an exact JSON integer
(not through a float: 16 777 217 stays 16 777 217); a negative value becomes 0; a token of another
type (text, decimal number, boolean) keeps 0 with a warning that names the asset and the key. The key is written
only at a non-zero value, right after `is_streaming`. It is used only by a looped sound. The file plays once from its beginning, then loops from this frame to the end of its
data: an attack followed by a loop is one short file. A streamed sound seeks (§5); a resident one gives the region to the
voice (`AudioService.PlaySound`), and the software backend loops it to the sample. A start at or past the end of the file played, which a
short variation can cause, warns (throttled log) and loops the whole file. The MonoGame fallback backend ignores the region of a
resident sound and loops the whole file. The engine does not fade the seam: the last and first frames of the region must join.
A looped resident `.sound` that already had this key ignored it before ADR-0419, and now follows it.
In the inspector, it is the row **Loop start**.

In the editor: right-click a folder → **Create Sound**, then double-click to open
the document (ADR-0307): the tab shows the waveform of the main file and the Play and Stop buttons (preview);
the parameters are in the Inspector as long as the tab is the active document (file, variation files, volume,
pitch, variation ranges, priority, exclusion group, loop, bus, spatial mode, model and distances, Doppler,
number of bindings, streaming, with Save and Reload). The list
of buses offers the four engine buses, then the other buses of the project mixer asset (§2 ter);
a bus of the `.sound` absent from both shows as "(unknown bus)" and cannot be selected. The waveform
of the tab draws the main audio file (decoded once at open and at file
change, up to 64 MB of file).

---

## 4. Playing a sound

```csharp
var audio = game.AudioSystemComponent.Service;
var asset = game.AssetContentManager.Load<SoundAsset>(soundAssetId);

// One-shot, with the settings of the asset, attached to the current world.
var voice = audio.PlaySound(asset, world);

// With overrides: any field left null keeps the value of the asset.
audio.PlaySound(asset, new SoundPlaybackOverrides(volume: 0.5f, isLooped: true), world);

// Fade out, then release.
audio.StopWithFade(voice, 1f);
```

`PlaySound` returns `AudioVoiceHandle.None` when the asset is broken, the file not found or
the backend saturated: it is a throttled log, never an exception. **Gameplay code does not have to
guard against a broken sound asset.** A clip that fails to load is not cached: each `PlaySound` of that sound asks the
clip provider again, which repeats the `Acquire` and the logged exception (the log line of the provider is throttled, the call is not;
D4 of [the review](../audits/retrodoc-review-audio.md)).

The `owner` parameter carries the lifetime: a voice belonging to a world is stopped by
`World.Clear()`, a voice without an owner (UI, editor preview) survives world changes.

**Composition with variations.** The overrides replace the values of the asset, then the
variation draw applies on top (volume factor, pitch offset), and the result
is clamped (volume in [0, 1], pitch in [-1, 1]). One draw per playback: a looped voice
keeps its own. The random source is `AudioService.VariationRandom` (`Random.Shared` by default,
game thread only), replaceable for a test or a deterministic replay. If the drawn file does not
load, nothing plays (throttled log), with no fallback to another file. Each drawn file
is loaded and decoded at its first playback, on the game thread, then stays in memory while it is used.

**When a sound is freed** ([ADR-0634](../decisions/0634-sounds-a-whole-world-did-not-use-are-freed.md)). At the start of a
world change, the engine's clip provider gives back every sound that was not asked for (played or preloaded) since the
previous change and that no voice plays, paused voices included. So a sound stays through the world that last used it
and the next one, and a sound two worlds in a row use is read once. A freed sound is read again at its next use. Streamed
music is not concerned. Do not keep an `IAudioClip` of `ClipProvider` across worlds: ask for it again, or take your own
handle with `AssetContentManager.Acquire<IAudioClip>`.

**Priorities and voice stealing.** When all the voices of the backend are taken, a sound without priority
is refused. A sound of priority `p > 0` (that of the asset, or
`SoundPlaybackOverrides.Priority`, where 0 removes the priority) first frees a voice that has already
ended but has not been recycled yet; otherwise it cuts the voice of lowest priority
strictly below `p`, the oldest on a tie, and takes its place. A voice without
priority, a streamed voice (music) and a stereo voice of the backend are never stolen;
`PlayClip`, `PlayClipStereo` and `PlayStream` always play without priority. A paused or
fading voice can be stolen; its handle becomes stale (`IsAlive` false), and a looping emitter of
low priority sees it through `IsPlaying`. `AudioService.StolenVoiceCount` counts the steals; if the
backend still refuses the new voice after a steal (degraded case), it is a refusal and the
victim stays lost. There are no virtual voices.

```csharp
// This sound can take the place of a voice of lower priority.
audio.PlaySound(asset, new SoundPlaybackOverrides(volume: 0.5f) { Priority = 30 }, world);
```

---

## 5. Streamed music

```csharp
var music = game.AudioSystemComponent.Service.Music;

var track = music.Play(themeAsset, fadeInSeconds: 1f, world);
music.Stop(track, fadeOutSeconds: 2f);

// Two tracks play at the same time during the transition.
var next = music.Crossfade(track, battleThemeAsset, durationSeconds: 2f, world);
```

The file is read by blocks and never loaded entirely. The loop **puts the reader back at the loop point of
the sound** (`loop_start_sample`, §3; 0 by default, the start of the file); it does not go through
`IsLooped`, which MonoGame refuses on a dynamic voice. The first pass plays the whole file, the
following ones restart from the loop point. A read always stops at the end of the data: each seam therefore
submits a buffer shorter than the others (the remaining looped region), with no padding across
the seam. The loop point is checked once in `Play`: at the end of the data or beyond, a
warning (subject to the single delay of the player) and the loop returns to 0. A track is
dropped only once its buffer queue is empty, never on a passing starvation.

**Streamed Ogg (ADR-0549).** A streamed file is a 16-bit PCM WAV or an Ogg Vorbis file, told apart by its content, not
by its extension. Both play through the same code: loop, loop start, fades, crossfade, pause and position behave alike.
The stream the clip provider gives must be seekable. The samples are decoded on the streaming thread; `Play` opens the file
and decodes the first queue on the calling thread.

**Warm-up.** The first use of the decoder is slow while the .NET runtime compiles it. When a game has sound (a real backend
with a device, project not muted), `AudioSystemComponent` starts, once per process, a background thread that decodes a
tiny Ogg file embedded in the engine. It takes about 0.7 s, blocks nothing and nothing waits for it; a music started before
it ends plays as usual, only later to start. A game unmuted after startup is not warmed up.

Cost of `Play` for an Ogg file of quality 10, measured in Release on one Windows machine, each in a new process, with the
demo music (22 050 Hz and resampled to 44 100 Hz), through the test backend:

| | first `Play` | next calls |
|---|---|---|
| without the warm-up | about 40 ms | about 10 ms |
| after the warm-up | 6.0 to 8.8 ms (16 runs, 2 above 8 ms) | 2.6 to 3.8 ms |

A WAV takes 2 ms on its first call.

**Damaged files.** A damaged Ogg file plays up to the damaged passage and logs one warning: the decoder takes the passage
for the end of the file. A music that does not loop stops there; a looped one goes back to its loop start, or to the start
of the file when the loop start is past the damage. A truncated file only looks shorter and logs nothing. A file with no
readable sound before the damage does not play.

### Encoding music as Ogg (for converter authors)

The engine has no encoder: the converter of a game writes the `.ogg` and its `.sound`.

- **File**: Ogg Vorbis, one stream, mono or stereo. Keep the sample rate of the WAV; from 8 000 to 48 000 Hz it works with
  both backends.
- **Length**: exactly the same number of frames as the WAV, or the loop lands beside its point.
- **`.sound`**: `is_streaming: true`, and `loop_start_sample` in frames, the same as for the WAV.
- **Quality**: 10, the highest.
- **Command**: `ffmpeg -i music.wav -map_metadata -1 -c:a libvorbis -q:a 10 music.ogg`
- **Check**: decode with `ffmpeg -i music.ogg -c:a pcm_s16le check.wav`, compare the number of frames with the WAV, then
  listen to the loop.

Use ffmpeg with `libvorbis`: the C# encoder tried (OggVorbisEncoder 1.2.2) shifts the sound by 512 or 1 024 frames and
degrades it from quality 8 up.

**Queue depth (ADR-0073).** `MusicPlayer.DefaultQueuedBufferTarget` is 24 buffers of 16 KiB, about
2.2 s of lead at 44.1 kHz stereo 16-bit (about 4.5 s at 22.05 kHz). At a loop seam, the short buffer reduces
this margin. Cost per track played: 384 KiB of queue, a 768 KiB ring on the worker side and a synchronous
384 KiB read in `Play`; the software mixer accepts 64 buffers per
voice. `GetPosition` can be ahead of the sound heard by about 2.2 s. The software stereo voice (§5 bis) keeps its own
queue, of 3 buffers of about 20 ms.

> **Unverified:** the measurements quoted by ADR-0073 (a margin of 2045 ms at the worst measured seam, 81 frames, track 13 of
> the extracted game tracks, against 96 ms with 3 buffers; worst game-thread stall of 351.5 ms, O-E19-63) come
> from a measurement campaign outside the repository; the code does not reproduce them. Open question for the author: is the
> campaign data to be added to the repository or to the ADR?

**Reading off the game thread (ADR-0056).** With a real backend (software or MonoGame), `Play`
opens the file, reads the header and fills the first queue synchronously, then a thread
"CasaEngine Audio Streaming" reads and loops the file into one ring per track; `Update` only
passes the ready buffers to the voice. The fake backends of the tests keep inline
reading. In worker mode, `GetPosition` gives the position of the last buffer passed on. The mode is chosen by a test on the two concrete backend types
(`AudioService` constructor); a third real backend would be read inline on the game thread (D8 of [the review](../audits/retrodoc-review-audio.md)).

**Slow disk.** Up to about 6 s of delay nothing is heard (the queue and the ring of the worker are full). Beyond that the
music goes silent without freezing the game, then resumes exactly where it stopped. `MusicPlayer.UnderrunCount` counts the
silences (shown in the editor's Audio panel) and each track logs one warning. All musics share one reading thread, so a
blocked file delays the others.

**Played position of a streamed voice (ADR-0162).** `AudioService.GetStreamPlayedFrames(voice)` gives the cumulative number of frames (one per channel) that the backend has finished playing on a voice created by `PlayStream`. It is deduced from `GetPendingBufferCount`: the service keeps, per voice, a ring (allocated once, `StreamPositionHistoryCapacity` = 256 entries) of the total submitted after each buffer, and the position is the total at rank `submitted - pending`. It is 0 as long as no buffer is consumed (a voice not started included), never goes back, never exceeds what was submitted, stays frozen in pause or in starvation, and is 0 for a resident voice, a stale handle or `None`. Granularity: one submitted buffer; on the software backend a buffer counts as consumed about two output frames before it is audible; on MonoGame the latency of the backend is added. Fewer than 256 buffers queued per voice; a buffer dropped by the backend (logged) shifts the count. It is used by the video ([video.md §3.1](video.md)); `MusicPlayer.GetPosition` measures something else: how far the decoder has read in the file.

**Exact played position of a streaming voice (ADR-0264, kept by ADR-0281).** The video player paces its picture on it when the backend has it, else on `GetStreamPlayedFrames` above.
`IAudioStreamPositionBackend` is an optional backend capability, detected by a type test like the other ones (ADR-0056); `IAudioBackend` is unchanged.
Its `TryGetPlayedFrames(voice, out long frames)` gives the source frames a streaming voice has pulled from its queue since it was created, at the rate of the stream, whatever the pitch and the output rate.

```csharp
var service = game.AudioSystemComponent.Service;

if (service.TryGetPlayedFrames(voice, out var frames))
{
    var seconds = frames / (double)sampleRate;
}
```

- **Who has it.** `SoftwareAudioBackend` does. `MonoGameAudioBackend` and `NullAudioBackend` do not: `AudioService.TryGetPlayedFrames` returns false, with 0, for them, and also for a stale handle and for a voice that is not a stream. `FakeAudioBackend` (tests) has it, with `ReportsPlayedFrames` to turn it off and `AdvancePlayedFrames(voice, frames)` to drive the position.
- **How the mixer counts.** `SoftwareMixer` counts the frames pulled in `RenderStreaming` and publishes the count once per block, together with the voice generation, in one `Volatile` store, like the consumed buffers. The game thread reads it without a lock and without allocating (`GetPulledFrameCount`).
- **What the count means.** It is 0 until the voice is started, and stays 0 (still a valid position) until the audio thread has applied the creation of the voice. It stands still in pause and on an underrun, and counts again when the voice is fed. At the rate of the output, `N` rendered frames give `N + 2` counted frames, because the 4-frame interpolation window pulls 3 frames on the first render: the count leads the audible position by about two frames of the stream, and it ignores the latency of the output device (see section 9).
- **Wrap.** The count is carried by 32 bits and wraps after 2^32 frames, about 24.8 hours at 48 kHz.
- **A stopped voice.** The position does not require the mixer to still hold the voice: a stopped stream that is still held reports its last count. A released handle gives false.

**Playing a reader (ADR-0264).** `MusicPlayer.Play(SoundAsset, ...)` opens a whole file by asset id. For a sound that is not an asset, for example a WAV stored inside another file, the caller opens a `WavStreamReader` and gives it to `MusicPlayer.Play(WavStreamReader reader, string busName, object owner, bool start)`:

```csharp
var window = new WindowedReadStream(fileStream, offset, length);   // [offset, offset + length) of the file
var reader = new WavStreamReader(window, ownsStream: true);
var track = music.Play(reader, "Music", owner, start: false);

music.Start(track);                          // starts a track created with start: false
music.TryGetPlayedFrames(track, out var f);  // false: no position; true with 0 before the start
```

- **`WindowedReadStream`** is a read-only, seekable view on a range of a readable and seekable stream. Its position 0 is the start of the range and its `Length` the length of the range; a seek before 0 throws `IOException`, a position past the end is allowed and reads return 0; the inner position is restored before each read, so it does not matter where the inner stream was left; `Read(Span<byte>)` does not allocate. It disposes the inner stream with itself by default. `WavStreamReader` reads it unchanged. It has no production caller in the repository: the video code uses the similar `BoundedReadStream` (X4 of [the review](../audits/retrodoc-review-audio.md)).
- **The track** is never looped, runs at the default voice parameters, and has every command of a track (`Stop`, `Pause`, `Resume`, `FadeVolume`). With `start: false` the voice is created and its queue filled, but it is silent and still until `Start`. `Start` does nothing for a track already started or a stale handle, and does not resume a paused track.
- **Ownership.** The player owns the reader from the call on, and disposes it when the track ends and when no track could start (voice refused, player disposed). `Play` returns `MusicTrackHandle.None` then. The owner given is the one of the voice, so `AudioService.StopVoicesOwnedBy(owner)` stops it and the track is dropped at the next `Update`.
- **End of a track.** A track that plays to its end is released by `MusicPlayer.Update`: the voice is stopped and the handle is stale, so `TryGetPlayedFrames` returns false. A caller that needs the position after the end keeps its last value.
- **Not used by the video player**, which plays its sound on a streaming voice of its own (ADR-0281, [video.md](video.md#31-sound)).

---

## 5 bis. Software stereo voices

A mono voice can only carry one (volume, pan) pair: on DesktopGL, the pan of a mono source
only rotates its OpenAL position, which never gives chosen left/right gains. A
caller that needs the exact left and right gains of each voice cannot use it: a **software stereo voice** plays a mono clip on a stereo streaming voice that the engine feeds
itself, each output frame being `left = sound × leftGain`, `right = sound × rightGain`.

```csharp
var voice = audio.PlayClipStereo(clip, AudioBusNames.Sfx, AudioVoiceParameters.Default, leftGain: 0.8f, rightGain: 0.2f);
audio.SetVoiceStereoGains(voice, leftGain: 0.5f, rightGain: 0.5f); // live remix
audio.GetVoiceStereoGains(voice, out var left, out var right);
```

`parameters.Volume` and `IsLooped` apply normally (bus included); `Pan` and `Pitch` are
**ignored**, the explicit gains taking their place. The returned voice is an ordinary voice
for everything else: `Stop`, `StopVoicesOwnedBy`, `StopAll`, `Pause`, `Resume`, `FadeVoice`.

A clip can be played in stereo only if it exposes its 16-bit mono samples
(`IAudioClipSamples`, carried by `PcmAudioClip` for a mono clip); otherwise `PlayClipStereo` returns
`AudioVoiceHandle.None`.

**Under the software backend (ADR-0056)**, a mono `PcmAudioClip` is played by the capability
`IStereoVoiceBackend`: a resident voice whose left and right gains are applied at
mixing, at the next block, at any rate, with the cubic resampling of the mixer. The
limits below then no longer apply; they remain those of the other backends and of clips that
are not a `PcmAudioClip`. Two paths resample a mono clip (`StereoVoiceMixer` on the MonoGame path, `SoftwareMixer` with its cubic):
ADR-0056 wants both (C1 of [the review](../audits/retrodoc-review-audio.md)).

**Loop region and speed (ADR-0056).** `AudioVoiceParameters.WithLoopRegion(start, end)` makes a resident or
stereo voice loop on `[start, end[` (in frames of the clip, after an optional
intro); `WithRateMultiplier(r)` (]0, 16]) multiplies the speed, beyond the octave of the pitch.
All the `With*` methods keep them. The MonoGame backend ignores the region (loop of the
whole clip) and folds the multiplier into its pitch bounded to ±1 octave.

Limits of the historical path (see [ADR-0039](../decisions/0039-software-stereo-voices.md)):

- A gain change reaches only the buffers not yet submitted: up to ~60 ms of latency at
  the default queue depth, against an immediate change under the software backend.
- MonoGame refuses a streaming voice outside 8,000-48,000 Hz: a clip outside this range
  is resampled by the engine (integer factor, linear interpolation below, block averaging
  above), a declared approximation.
- The loop takes the whole clip again, with no loop points.
- The mono PCM of each loaded clip is kept twice (in the `SoundEffect` and for the stereo
  voice).

---

## 5 ter. Project mute

The mute is a **project setting**, not a local user setting (ADR-0040): the key
`IsAudioMuted` of the project `.json` file mutes the `Master` bus. Absent, it is `false`;
it is written to the file only if it is `true`, so a non-muted project keeps a bit-for-bit identical
file.

Applied at startup (the runtime loads the project before creating `AudioSystemComponent`) and, on the
editor side, at each project open — muting `Master` therefore also cuts the editor previews,
since the `Editor` bus descends from it. Access in game:

```csharp
game.AudioSystemComponent.IsMuted = true; // mutes Master and mirrors it into the project settings
```

No user interface: the setting is edited in the project file. Other audio settings of the project:
`AudioBackend` (§1 bis), `IsMasterLimiterEnabled` (§2 bis) and `AudioMixerAsset` (§2 ter).

---

## 5 quater. Listener, spatialisation, Doppler and game parameters (ADR-0064)

**Listener.** The listening point comes from an `AudioListenerComponent` (scene component, "Audio
Listener" in "Add Component") that pushes its world pose into `AudioService` each time it
changes; its entity is always updated (policy `DynamicDefault`). Code can also call
`AudioService.SetListener(source, pose)` and `RemoveListener(source)`. The last registered listener
wins; a second listener is reported once in the log; when it disappears (detach,
entity disabled), the previous one takes over. **Without a listener, nothing is spatialised**: sounds play without
spatialisation. This is a per-frame state: a spatial sound started before the listener arrives is
spatialised from the `Update` that follows.

**Spatial mode per asset** (`spatial_mode`, §3): `None` (default), `Spatial2D` (distances, directions
and velocities projected on the X/Y plane, Z ignored: a pixel world, +Y up) or `Spatial3D`.
Only `PlaySoundAt(asset, position, overrides, owner)` and `SetVoicePosition(voice, position)`
spatialise; a spatial asset played by `PlaySound` without a position, by a cutscene or by the
inspector preview plays as a non-spatial sound. Positions are
`System.Numerics.Vector3`, in **world units**: the specification fixes no unit, the distances
of the asset are set in those of the game.

**Attenuation.** The distance models of the OpenAL 1.1 specification
(<https://www.openal.org/documentation/openal-1.1-specification.pdf>, §3.4.1 to §3.4.6), formulas
applied to the letter, no code taken: `InverseDistance`, `InverseDistanceClamped` (default, the one
of the specification), `LinearDistance`, `LinearDistanceClamped`, `ExponentDistance`,
`ExponentDistanceClamped`, `None`. Per-asset settings: `reference_distance` (default 1),
`max_distance` (default unlimited), `rolloff_factor` (default 1). Engine additions: the gain is
clamped to [0, 1] (a volume never exceeds 1); a formula that cannot be evaluated (division by zero,
negative or zero denominator of the inverse model, reference equal to the maximum in linear) does not attenuate.

**Spatial pan.** Dot product of the direction of the source with the right vector of the listener
(sine of the azimuth, with no front/back distinction); the specification does not define
panning, it is an engine choice. It replaces the own pan of the voice as long as the voice is
spatial and a listener is active (`SetVoicePan` then has no audible effect; without a listener, the own
pan applies again).

**Doppler** (off by default): `doppler_factor` of the asset (0 = off), formula of the
specification (§3.5.2); speed of sound `AudioService.SpeedOfSound`, default 343.3 **world units per
second** (the value of the specification, meant for metres): to be set to the scale of the game
(in a pixel world, ordinary velocities approach 343.3 and saturate the effect). Velocities
are derived from the poses pushed from one frame to the next (zero when the pose was not pushed in
the frame). Engine addition: the ratio is clamped to [0.25, 4]. There is no teleport detection:
a position jump gives an extreme, clamped ratio for one frame.

**Game parameters.** A binding of the `.sound` links a named parameter to the volume or the pitch:

```json
"parameter_bindings": [
  { "parameter": "intensity", "target": "Volume", "input_min": 0.0, "input_max": 1.0, "output_min": 0.3, "output_max": 1.0 },
  { "parameter": "intensity", "target": "Pitch",  "input_min": 0.0, "input_max": 1.0, "output_min": -0.3, "output_max": 0.3 }
]
```

The input is clamped to its range, the output is linearly interpolated (a degenerate input range
makes a step); a `Volume` output is a factor in [0, 1], a `Pitch` output octaves
in [-1, 1]; the volume bindings multiply, the pitch ones add and the sum is
clamped to one octave. A parameter never written is neutral. At most eight bindings per sound.

```csharp
var intensity = audio.GetGameParameterIndex("intensity"); // once
audio.SetGameParameter(intensity, 0.8f);                   // at each change, no allocation
```

Registry of 64 parameters; `SetGameParameter(string, float)` creates the name only once. The music
tracks (`MusicPlayer`) receive the bindings of their asset, not the spatialisation. The bound volume and
pitch are part of the starting values of the voice: a bound sound or track never plays its first
block at full volume.

**Composition.** Distance gain × factors of the volume bindings, spatial pan, and speed ratio
(Doppler × `2^sum` of the pitch bindings) form a per-voice modulation, orthogonal to the volume of
the voice, to its fades and to the buses. Under the software backend it goes through a last-value channel
to the audio thread (capability `IAudioVoiceModulationBackend`, no queue, no wait); the gain, the pan and the rate
are three separate writes, so the audio thread can read the new gain with the previous pan for one block (D7 of
[the review](../audits/retrodoc-review-audio.md), an open question). Under the
MonoGame backend, it is folded into the volume and the parameters sent, and the total pitch stays
bounded to ±1 octave. Only changes beyond small thresholds are sent. `SetVoicePitch` and
`GetVoicePitch` set the base pitch of a voice.

**Components.** The pose of a listener or an emitter is read from the world matrix without scale of the
component (`WorldMatrixNoScale`), which composes the rotations of the parents. A component placed at the entity level
(no parent) keeps its own matrix, like the editor gizmo; in a child entity, the root of the parent entity is applied
once. The scale of the parents is ignored, so under a scaled parent a sound is heard elsewhere than the object is drawn
([ADR-0432](../decisions/0432-world-pose-follows-the-matrices.md)). An emitter follows its entity only if the entity is updated (tick policy).

---

## 6. Entity component

`SoundEmitterComponent` puts a sound on an entity. It is a **scene component** (ADR-0064): it has
a transform, can be the root or a child of a scene component, and the editor edits it with the Transform section.
It appears automatically in "Add Component". An emitter saved in the old
form (no transform or children) still loads, with an identity transform.

| Property | Meaning |
|---|---|
| `SoundAssetId` | `.sound` asset to play |
| `PlayOnStart` | plays as soon as it enters the world |
| `IsLoopedOverride` | `null` keeps the value of the asset |
| `BusName` | empty keeps the bus of the asset |
| `VolumeOverride` | multiplies the volume of the asset |
| `PitchOverride` | added to the pitch of the asset |

An asset marked streaming goes to the `MusicPlayer`, the others become a normal voice.
Detaching the component cuts the sound.

The overrides of the component compose with the variations of the asset (§4): `VolumeOverride` and
`PitchOverride` give the base value, the draw applies on top. The component plays with the
priority of the asset. If the asset has a spatial mode, the emitter plays at its world position
(`PlaySoundAt`) and follows it when it changes (§5 quater); otherwise it plays as a non-spatial sound.

**Animation event sounds** ([ADR-0444](../decisions/0444-an-animation-event-can-play-a-sound.md)).
An event of a `.skeletonAnim` can carry a `sound` that `SkinnedMeshComponent` plays itself, on a
bone or at the root of the entity, with follow and a group per component: see
[skinned-mesh-animation.md](skinned-mesh-animation.md). The volume of the event multiplies the one
of the asset, then the draw applies; the voice belongs to the world. The service is the one of the
effect host of the world's cutscene director when a host is set (as for the sound actions of a
play), otherwise the one of the world's game. An event sound can name another `.sound` per surface
tag of the ground under the entity (ADR-0545, ADR-0546): see
[skinned-mesh-animation.md](skinned-mesh-animation.md#sounds-per-surface).

**Preloading.** `AudioService.PreloadSound(asset)` loads at once, through the clip provider, the
main file and the variations of the asset, so that the first play reads no file. It returns the
number of files loaded; without a provider, for a streamed sound or after `Dispose`, it loads
nothing. A preload counts as a use for one world change, see above. The skinned mesh component calls it for the sounds of its events, on the service of its
world's game and again on any other service its events are played on.

---

## 7. Cutscenes

Five actions are available:

| Action | Blocking? | Fields |
|---|---|---|
| `PlaySound` | no | `sound_asset_id`, `volume`, `bus_name`, `entity`, `bone`, `follow`, `lifetime`, `name` |
| `StopSound` | no | `name`, `fade_out_seconds` |
| `PlayMusic` | no | `sound_asset_id`, `fade_in_seconds`, `crossfade`, `lifetime` |
| `StopMusic` | no | `fade_out_seconds` |
| `FadeMusic` | **yes** | `target_volume`, `duration_seconds` |

The first four are non-blocking: a cutscene usually wants a sound **on top of** an
action, not instead of it. `FadeMusic` waits for the end of the ramp, because the next action
must start on the new level; it brings the volume of the `Music` bus to `target_volume` (clamped to [0, 1]) over
`duration_seconds`, it does not act track by track. `StopMusic` calls `MusicPlayer.StopAll(fade_out_seconds)`;
`PlayMusic` with `crossfade` first stops the current tracks with the fade of `fade_in_seconds`.

`PlaySound` composes with the variations of the asset like the emitter (§6): `volume` multiplies the
volume of the asset, then the draw applies; the sound plays with the priority of the asset.

**Lifetime** (`lifetime`, [ADR-0161](../decisions/0161-a-cutscene-sound-or-music-can-outlive-its-world.md)).
By default (`"World"`, key absent from the file) the voice belongs to the current world: `ChangeWorld`
clears that world and `StopVoicesOwnedBy` stops it. With `"lifetime": "Game"`, the voice has no
owner (null `owner` of `PlaySound` and of `MusicPlayer.Play`) and survives the change of
world. A `Game` voice is stopped by `StopMusic` (which cuts every track, like a
`PlayMusic` with `crossfade`), by its exclusion group (ADR-0083), by the end of a
play-in-editor session or by the release of the audio service. **Limits**: `StopSound`
stops held sounds only (below), so a looped `Game` sound stops only through its exclusion group; only the
sounds of the two actions are concerned (not `SoundEmitterComponent` nor UI screens). Example:
`Projects/CutsceneAudioLifetimeSample` (tested data; listening was not verified).

**Held sounds** (`name`, ADR-0419). A `PlaySound` with a `name` belongs to its play: it stops with a `StopSound` of that name, at
the end of the play, or when its entity leaves the world, always with a fade of at least 10 ms unless the voice is paused. It pauses while the
time of its play is stopped. That pause is a mark of its own in `AudioService`, apart from `Pause` and from `PauseAllExceptBus`:
the voice plays only when none of the three holds it (a call to `Resume` still overrides `PauseAllExceptBus`, as before). The rules are in
[the cutscene reference](cutscene_commandes_sequentielles_async_coroutine.md#held-sounds-playsound-with-a-name-and-stopsound-adr-0419).

---

## 8. Play-in-editor

The editor and the game share the same process and the same device. The rule:

- **Stop** cuts every voice of the game, including those no world owns;
- **Pause** pauses these voices (a `TimeScale` at zero freezes the simulation, not the audio
  hardware) and **Resume** restarts only what the session pause had stopped;
- the **`Editor`** bus is spared in both cases: an asset preview survives the Stop and stays
  audible during a session;
- the preview of the sound inspector plays **without priority**: it never steals a voice of the game,
  and it is refused when all the voices are taken. It draws the variations at each press.
  The `Editor` bus stays out of the exclusion groups: a preview stops no voice of the game, and a game sound does not stop a preview;
- only one preview plays at a time in the whole editor (`EditorAudioPreviewPlayer`, carried by
  `HostedEditorGameAdapter.AudioPreview`): starting that of a tab (`.sound`, `wav`, `ogg`) stops that of another tab,
  whose status line says so; Stop and closing a tab stop only their own preview, losing focus stops nothing;

---

## 9. Known limits (V1)

Defects found by [the review](../audits/retrodoc-review-audio.md) that touch the behaviour described in this page are in the sections that describe it: D2 (§3), D4 (§4), D8 (§5), D6 and D9 (§2 bis, §2 ter), D7 (§5 quater), C1 (§5 bis). The others are here.

- **No MP3, FLAC or Opus.** These would be new dependencies (open question O13 of the
  plan). `.mp3` is not advertised as playable in the Content Browser. Convert to `.wav` or
  `.ogg`.
- **Streaming: 16-bit PCM WAV or Ogg Vorbis.** 16-bit PCM is the format of the contract `IAudioBackend.SubmitBuffer`; the
  Ogg reader converts to it (§5). No other format is streamed.
- **Resident clips**: 8/16/24/32-bit integer PCM WAV, 32-bit float (`WAVE_FORMAT_EXTENSIBLE`
  included), Microsoft ADPCM (tag 2) and IMA/DVI (tag 0x11), Ogg Vorbis; mono or stereo.
  ADPCM in `WAVE_FORMAT_EXTENSIBLE` and the other tags (MP3 in a WAV, a-law…) are
  refused with a logged error.
- **MonoGame backend: streaming between 8,000 and 48,000 Hz.** Limit of `DynamicSoundEffectInstance`
  (`MonoGameAudioBackend.MinStreamingSampleRate` / `MaxStreamingSampleRate`): a track outside the range
  is refused with a throttled log, without an exception or a lost voice. The software backend has no such
  limit. On the historical path (§5 bis), stereo voices still resample by an integer
  factor. With this backend, an exception other than `InstancePlayLimitException` and `NoAudioHardwareException` raised while a
  voice starts leaves its slot taken and reaches the caller (D3 of [the review](../audits/retrodoc-review-audio.md)).
- **Spatialisation** (§5 quater): one listening point only; no directional cone, listener
  gain, minimum or maximum gain per source, or HRTF; music tracks and cutscene sounds are not
  spatialised; no teleport detection for the Doppler; the spatial mode
  comes from the asset alone (no override by the emitter); the parameter bindings are not
  edited in the inspector (the `.sound` file only).
- **Device unplugged**: the sound stops until the game is restarted (no automatic recovery,
  status quo decided: D27 of [audio-modern-tasks.md](../tasks/audio-modern-tasks.md)).
  If the audio thread dies, the software backend becomes silent without making the game wait.
- **Voice limit.** 64 by default on the backend. Beyond that, the voice is refused with a throttled log,
  never an exception, except for a sound of explicitly higher priority than a running
  voice, which steals it (§4). Voices without priority and streamed voices are never stolen; no virtual
  voices (a stolen voice is lost, it does not resume); no delay or sequence of
  sounds.
- **Loop point** (§3, §5): one point only, the start of the loop; no end point (the loop starts from the
  end of the data), no seam fade from the engine (it is baked into the file). For a stream, a looped region shorter than a buffer makes short buffers be submitted, so
  a queue that is shallower in duration (the extreme case, a point on the last frame, submits buffers of one frame).
- **Variations**: no anti-repetition of the drawn file; a variation file is loaded at its
  first playback, on the game thread (a hitch is possible for a big file), and stays in
  memory afterwards.
- **Effects, sends, ducking and limiter: software backend only** (§2 bis). Under the MonoGame
  backend, the output is only clipped.
- **Mixer asset** (§2 ter): a bus cannot be removed, renamed or re-parented live;
  after a project change in the editor, the buses of the previous project stay alive (put back to
  their original volume, without effect or send) until restart. The mutes are not in the
  asset. Drawing a big Ogg decodes the whole file, even when its sound is streamed.
- **Software backend latency** (ADR-0133): in callback mode, the device buffer that
  Windows grants, plus the wait for the next OpenAL Soft call (about 10 ms). The latency of
  Windows and of the hardware after OpenAL Soft is not measured. At the end of a
  500 ms window after the start (`OpenAlLatencyWindow.WindowMilliseconds`), the output logs one line
  `OpenAL audio output: mode=…, sample rate=…, device latency=…, lead=…` (and the threshold of the
  underruns in callback mode).

  > **Unverified:** the measurement made on the author's PC, at 48 kHz: 22 ms of buffer (60 ms without the engine's `alsoft.ini`),
  > so about 22 to 32 ms between the request of a sound and its output from OpenAL Soft. This is a result
  > of a measurement on one machine, which the code does not reproduce. In this session, the demo run on a temporary copy
  > logged `mode=callback, sample rate=48000 Hz, device latency=22.0 ms, lead=0.0 ms`: that confirms the 22 ms buffer
  > on the machine used here only. The figure without `alsoft.ini` and the 22 to 32 ms were not checked. Open question for the author: which machine
  > is meant, and is the figure without `alsoft.ini` to be measured again?
- **Underruns in callback mode**: an estimate, not a count by the device. A call
  of OpenAL Soft that arrives later than the threshold after the previous one is counted; the threshold is the
  larger of the largest device latency read during the window and
  twice the duration of the largest request. A garbage-collector pause must fit in the
  device buffer.

  > **Unverified:** the result of two 60 s passes of the stress mode (garbage collector forced every 500 ms):
  > 1 estimated cut in the first second of the first one, 0 afterwards, and the author's choice to keep the 22 ms
  > buffer. Measurement on one machine, which the code does not reproduce. In this session, one 60 s pass
  > (`CASAENGINE_START_DEMO="Audio demo" CASAENGINE_AUDIO_BACKEND=Software CASAENGINE_AUDIO_STRESS_SECONDS=60`) logged
  > `Audio stress done: backend=SoftwareAudioBackend seconds=60 underruns=0 gc=119`. One run does not confirm or refute the
  > earlier figures. Open question for the author: is a second pass wanted, and is the earlier result to be kept as a reference?
- **Loss of the device in callback mode**: OpenAL Soft no longer calls the callback. The
  "CasaEngine Audio" thread reads `ALC_CONNECTED` at each pass; once the device is lost, it
  logs a line and renders the mixer itself at the device pace, into a discarded buffer:
  the commands of the game are drained, the voices advance and end, the output stays available.
  No reopening. This thread wakes at the pace of the Windows timer:
  a game call that finds the command ring full would wait up to that delay.

  > **Unverified:** the value "about 15.6 ms" of this timer: it depends on the timer resolution of
  > Windows (the code only does a `Thread.Sleep` in `OpenAlAudioOutput`, with a delay computed as a quarter of the buffer duration).
  > Open question for the author: is the value to be measured on the target machine?
- **Full command ring.** On the software backend, a state-changing call that finds the ring full retries with a bounded wait of up to 100 ms
  (`SoftwareAudioBackend.CommandRetryMilliseconds`, `RingWait`) on the game thread. When the wait ends with the ring still full, the command is dropped:
  a throttled error is logged ("the mixer command ring stayed full, a command was dropped") and the local state is left unchanged, so the call has no effect.
  A Stop that cannot be sent when a voice is released keeps its slot off the free list until it is resent; a refused stream buffer is dropped with a throttled
  warning; the volume update is not retried. Adding a bus effect in that state builds and drops the DSP state at each
  retry (D12 and D5 of [the review](../audits/retrodoc-review-audio.md); whether the wait is intended by ADR-0055 is left to the author).
- **Played position of a streaming voice** (ADR-0264, section 5): the software backend only; the MonoGame backend has none. The count leads the audible position by about two frames of the stream and ignores the output latency, and it wraps after 2^32 frames. A device that stops consuming freezes it.
- **No persistence of the user volumes.** The bus settings are not saved.
- **The output to the sound card is not covered by the automatic tests.** The software mixer
  is, sample by sample, offline; the OpenAL output goes through the stress mode of the demo.

---

## 10. Planned evolutions

The evolutions that are not built (persistence of the player's volumes, SEQ/VAB sequencer and XA of the
PSX module) are in [audio-system-design-notes.md](audio-system-design-notes.md).

---

## 11. Demo

`AudioDemo` in `CasaEngine.Demos`:

| Key | Effect |
|---|---|
| `Space` | plays the SFX once |
| `L` | loops the SFX / stops it |
| `U` | fade out of the looped SFX (1 s) |
| `S` | stops everything |
| `B` | mono beep on a software stereo voice: left only, then right only, then both (one step per press) |
| `P` | starts the music (fade in 1 s) / fades it out (2 s) |
| `C` | crossfade to the other track (2 s) |
| `F` | plays the music and the loop point from their WAV or their Ogg Vorbis file (same frames, quality 10); a playing music crossfades to the other file, a playing loop point restarts. The panel shows `Files: WAV` or `Files: Ogg Vorbis` |
| `Q` | loop point (E19.L-a): plays / stops `loop_point_demo.sound`, a 3 s stream at 44.1 kHz whose loop restarts at 1 s (`loop_start_sample` 44 100). To hear: a 440 Hz tone once, then 660 Hz beeps every 0.5 s without end, with no gap or click at the seam; the displayed position goes back from about 3 s to 1 s (it is ahead of the sound by about 2 s, the depth of the queue). The WAV (`CasaEngine.Demos/Content/Audio/loop_point_demo.wav`, 529,260 bytes) is versioned with the demo |
| `PageUp` / `PageDown` | volume of the `Music` bus |
| `Up` / `Down` | volume of the `Master` bus |
| `Left` / `Right` | volume of the `Sfx` bus |
| `M` / `N` | mutes `Master` / `Sfx` |
| `R` | Reverb: send from `Sfx` to a `DemoReverb` return bus (child of Master, `ReverbEffect`), level 0.5, on or off (software backend only) |
| `T` | Low-pass filter at 600 Hz (`BiquadFilterEffect`) inserted on the `Music` bus, on or off (software backend only) |
| `D` | Ducking (`DuckingEffect`) of `Music` by `Sfx`, on or off: start the music (`P`) then a sound (`Space` or `L`) to hear the music go down (software backend only) |
| `G` | stress mode: looped SFX and music, massive allocations and a garbage collector forced every 500 ms, with a reverb send and the Master limiter active; stopped by a second press |
| `V` | plays `menu_click_varied.sound`: volume drawn in [0.6; 1], pitch in [-0.15; 0.15] octave |
| `J` | fills every free voice with loops of the click at low volume, priority 1 (`S` stops them) |
| `H` | plays the click with priority 10: after `J`, it steals a priority-1 loop; `Space` (no priority) is refused |
| `O` | 3D spatial sound (loop of the click) orbiting around the listener placed at the origin: the pan goes from right to left, the volume follows the distance (radius from 2 to 12 units over 8 s); second press: stop |
| `K` | Doppler on or off on this sound (`SpeedOfSound` at 16 units/s for the demo: only the variation of the radius makes it audible); the voice is restarted |
| `I` | game parameter `demo_intensity` at 0, 0.5 then 1, bound to the volume (0.3 to 1) and the pitch (−0.3 to +0.3 octave) of the spatial sound |

The keys above are the names of the entries of the input mapping (`CasaEngine.Demos/Content/demos-input.buttonsMapping`, for example `Audio.MuteMaster` is bound to `M`). The HUD prints the key
names according to the keyboard layout of the machine: in the capture of this session, which shows the HUD, the loop point shows as `A` and the Master mute as `Comma`.

The data offset 60 of the WAV `loop_point_demo.wav` is confirmed: the `data` tag is at byte 52 and the data start at byte 60 (header read with a hexadecimal dump; size 529,200 bytes of data, 3 s of 16-bit stereo at 44.1 kHz).

> **Unverified:** the generation of that WAV by the script `docs/plan-e19-loop-annexe/la-1008/gen_loop_point_demo.py` "of the parent repository" (D-E19-107): the script is not in this repository (`ls docs/plan-e19-loop-annexe` finds no folder, and `fd "gen_loop_point_demo" .` finds no file).
> Open question for the author: is the script to be added to the repository, or is the WAV the only source?

The screen shows the active backend and the number of voices (active, refused, stolen); with the
software backend, also the lead, the output rate and the underrun counter.

Stress mode without a keyboard, from `CasaEngine.Demos/bin/Debug/net9.0-windows/`:

```bash
CASAENGINE_START_DEMO="Audio demo" CASAENGINE_AUDIO_BACKEND=Software CASAENGINE_AUDIO_STRESS_SECONDS=60 ./CasaEngine.Demos.exe
```

The game closes by itself; `log.txt` contains a line `Audio stress: backend=… elapsed=… underruns=…`
per second, then `Audio stress done: backend=… seconds=60 underruns=… gc=…`.

---

## 12. Verification notes

- Code read this session against this page: `AudioService` (constructor, `Update`, constants), `AudioSystemComponent`, `AudioBackendSelection`, `IAudioBackend`, `SoftwareAudioBackend`, `SoftwareMixer` (constants, `Render`, `RenderBlock`, `MixBuses`), `OpenAlAudioOutput`, `OpenAlCallbackFeeder`, `StreamingWorker`, `MusicPlayer`, `SoundAsset`, `SoundEmitterComponent`, `AudioListenerComponent`, `ProjectAudioSettings`, the effect constructors. The `.sound` key tables, the bindings, the cutscene actions and the editor sections were not re-read line by line.
- Build: no code file changed since the builds of both solutions at `8ae432136` (`git diff --stat 8ae432136 HEAD` outside the documentation folders is empty).
- Tests: `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build --filter "FullyQualifiedName~CasaEngine.Tests.Audio"`: 1490 passed, 0 failed.
- Demo: the audio demo was started from a temporary copy of its output folder, once with a screenshot ([the capture](../images/engine/audio-engine-demo-hud.png)) and once in stress mode for 60 s.
- Manual check missing: what any of this sounds like (levels, clicks, balance, reverb tone, fades, loop seam) and the MonoGame backend in a run.

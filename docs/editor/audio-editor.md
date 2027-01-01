# Audio editor

> **Status:** Implemented
> **Verified against:** `60a9022ff`
> **Verification:** code, editor, manual check missing
> **Summary:** The three audio tools of the editor: the document of a `.sound` asset (Sound Inspector, preview, waveform strip), the document of a `.audioMixer` asset (mixer) and the read-only "Audio" panel (profiler). This page covers the sound document in full and the access, saving, undo and remote commands of the three; the mixer and the profiler have their own pages.
> **Code:** `CasaEngine.Editor/Controls/SoundAssetInspectorPanel.cs`, `AudioEnvelopeControl.cs`, `AudioMixerPanel.cs`, `AudioProfilerPanel.cs`; `CasaEngine.Editor/Inspector/SoundBusValueEditor.cs`; `CasaEngine.Editor/Runtime/EditorAudioPreviewPlayer.cs`; `CasaEngine.Editor/Remote/EditorRemoteSoundCommands.cs`; `CasaEngine.EditorServices/Audio/` (`SoundBusChoices`, `AudioWaveformBuilder`, `AudioMixerDocument`); `CasaEngine.Editor/GameEditor.cs` (`TryOpenSoundAsset`, `TryOpenAudioMixerAsset`, `OpenAudioProfilerPanel`)

Not verified for lack of listening: that the sounds heard through **Play** and through the mixer match what the panels show. No agent can hear them; this page describes what the panels display, not what comes out of the speakers.

## Objective

Author the audio content of a project without writing code:

- a **sound** (`.sound`): which audio file plays, how loud, at which pitch, on which bus, whether it loops or streams, how it is spatialised, with a preview button;
- a **mixer** (`.audioMixer`): the bus tree of the project, with volumes, effects, sends and ducking, heard live in the editor;
- a **profiler** (the "Audio" panel): the state of the audio backend and a level meter per bus.

The runtime side is in [audio.md](../engine/audio.md); the mixer asset and the buses are explained there, this page only says how to edit them. How the system is built is in [the architecture page](../architecture/audio.md).

## Prerequisites

- An open project. The sound document needs the project's asset catalog: its Audio file selector lists the `.wav` and `.ogg` assets of the catalog (`SoundAssetInspectorPanel.CreateAudioFileEditor`).
- The preview and the live mixer need the editor's audio service. Without it, Play answers "No audio service available for the preview." in the status line of the Inspector.
- A mixer document is heard only if it is the **project mixer**: the project file names it in the setting `AudioMixerAsset` (there is no settings screen for it). The mixer panel says which case applies, see [audio-mixer-panel.md](audio-mixer-panel.md).
- Effects, sends and ducking need the software audio backend, the default one (`Audio backend: SoftwareAudioBackend (source: default)` in the log of the replay).

## Access

| Tool | How to open it |
|---|---|
| Sound document | In the Content Browser, double-click a `.sound` file; or right-click a folder and choose **Create Sound** (a file `NewSound.sound` is created, catalogued and opened). |
| Mixer document | Double-click a `.audioMixer` file; or right-click a folder and choose **Create Audio Mixer** (`NewAudioMixer.audioMixer`, the four engine buses under Master). |
| "Audio" panel | **Windows > Audio**. The panel docks as a tab in the Content Browser and Logs group, or comes to the front if it is already docked. |

One document tab exists per asset: opening an asset that is already open brings its tab to the front. Opening a **modified** sound again keeps its unsaved changes and logs "Unsaved changes kept for <file>" (`GameEditor.TryOpenSoundAsset`); the mixer is not re-read either, its panel is kept.

The remote control opens a sound (`asset.open`, `sound.get`) but has no command for a mixer document: `asset.open` accepts material, particle, UI screen, sound and entity assets, and the `Remote` folder names no `.audioMixer` command.

## Interface

### Sound document

The tab named after the sound holds (top to bottom) the **Play** and **Stop** buttons, a strip that draws the waveform of the main audio file, and a line under it: duration, sample rate and mono or stereo (for example `1.81 s, 22050 Hz, mono`), or the reason why there is no drawing.

The drawing is computed when the sound is opened or its file changes, on the editor thread. An `.ogg` is read block by block with the decoder that streams music, so a long music is drawn without holding its samples in memory (five minutes of stereo: about 1 MB allocated); a `.wav` is decoded whole, then released. A file over 64 MB is not drawn. A damaged `.ogg` is drawn up to the point where the decoder stops, as the game plays it, and the log warns once; one that gives no sound at all is "Audio file unreadable" (`AudioWaveformBuilder`; `AudioWaveformBuilderTests`).

The parameters are in the editor's **Inspector** while the tab is the active document: the sound name, its file path, a status line, **Save** and **Reload**, a **Search** box and the rows below.

![The sound document of theme: Play and Stop, waveform strip, Inspector with Audio and Mix](../images/editor/audio-sound-document.png)

The screenshot shows the document of `theme` in a copy of `Projects/CutsceneAudioLifetimeSample`. The Inspector status line reads "Open a .sound asset from the Content Browser." although a sound is loaded; see the limitations.

### Mixer document

See [audio-mixer-panel.md](audio-mixer-panel.md): header, banners, **Save**, **Reload**, **Apply to live mixer**, the "Output level (last 10 s)" band, the bus strips (columns Bus, Volume, Level (dBFS), buttons M and S), the **Add bus** row, and the "Effects and sends of <bus>" detail.

![The mixer document NewAudioMixer: banner, toolbar, level band, bus strips, Add bus row, hint to click a bus name](../images/editor/audio-mixer-document.png)

### "Audio" panel

See [audio-profiler-panel.md](audio-profiler-panel.md): five statistics lines, then one meter row per bus and one for the output, with the columns Peak, Hold, RMS and Overs.

![The Audio panel, maximised: statistics lines and the meters of Master, Music, Sfx, Voice, Ui, Editor and Output](../images/editor/audio-profiler-panel.png)

## Panels

| Panel (tab title) | Content | Panel id |
|---|---|---|
| the sound name (a " *" suffix when modified) | Play and Stop, the waveform strip | `panel_sound_asset_<asset id>` |
| Inspector | the parameters of the active sound document | `panel_inspector` |
| the mixer name (a " *" suffix when modified) | the mixer document; the Inspector shows "No inspector is available for the active editor." | `panel_audio_mixer_asset_<asset id>` |
| Audio | statistics and meters, read only | `panel_audio_profiler` |

Panel ids come from `EditorPanelIds`; a remote `panel.list` of the replay returned the sound panel (`kind` `sound`) and `panel_audio_profiler` (title `Audio`).

## Actions

Sound document:

- **Play**: previews the sound on the Editor bus with priority 0, so a game voice is never stolen; a streaming sound, WAV or Ogg Vorbis, plays through the music player instead. The status line says "Previewing", "Previewing (streamed)", or why it failed ("The sound could not be played.", "The stream could not be started."). A looped sound plays until **Stop**.
- **Stop**: stops the preview of this tab only.
- **Save**, **Reload**: see Saving.
- **Search**: filters the Inspector rows.
- **File** (Audio file group): a selector limited to `.wav` and `.ogg` assets (the capture shows a folder button and a back arrow next to the asset name; the arrow is the reset button of the row, shown on Volume at 0.5 and absent on Pitch at its default, not part of the selector).
- **Add variation file**: adds an empty "Variation n" group; **Remove** inside the group deletes it.

There is one preview for the whole editor: starting a preview in one tab stops the one playing in another tab, and the first tab's status line reads "Stopped: another preview started." Closing a tab stops its own preview.

Mixer and profiler actions are listed in their pages.

### Remote commands

The sound commands are `sound.create`, `sound.get`, `sound.set_property` and `sound.save` (`EditorRemoteSoundCommands`), reachable through `casa-editor` or the MCP server; see [editor-remote-control.md](editor-remote-control.md).

- `sound.create`: `name`, `folder`; creates `<folder>/<name>.sound` with default settings and adds it to the catalog.
- `sound.get`: opens the sound in its panel and returns its settings with the `.sound` key names, `modified`, and the list `keys`.
- `sound.set_property`: `asset`, `property` (one of the keys), `value`. Values are checked: numbers must be finite and inside the Inspector range, enums are names (case-insensitive), audio files are `.wav` or `.ogg` assets of the catalog, `bus_name` must be a bus the Inspector lists, text is at most 4096 characters.
- `sound.save`: saves the open sound.

Three are refused in play mode: `sound.create`, `sound.set_property` and `sound.save`. `sound.get` is not: it answers and opens the sound's panel (D11 of [the review](../audits/retrodoc-review-audio.md)). Replay: `sound.set_property` refused `max_distance` 200000 (`'max_distance' must be within [0, 100000].`) and `bus_name` `Nope` (`'Nope' is not a bus the sound inspector lists.`), and accepted `volume` 0.8 and `bus_name` `Sfx`; `sound.save` returned `saved: true`; `sound.create` returned the new asset id and file.

## Editable properties

Properties of the sound document, by the labels of the Inspector. A reset button puts a row back to the value of a new sound.

| Category / group | Row | Range, step | New sound |
|---|---|---|---|
| Audio / Audio file | File | `.wav` or `.ogg` asset | none |
| Audio / Variations | Variation n > File, Remove; Add variation file | assets as above | no variation |
| Mix | Volume | 0 to 1, step 0.05 | 1 |
| Mix | Pitch | -1 to 1, step 0.05 (octaves) | 0 |
| Mix / Volume variation | Min, Max | 0 to 1, step 0.05 | 1, 1 |
| Mix / Pitch variation | Min, Max | -1 to 1, step 0.05 | 0, 0 |
| Mix | Priority | 0 to 100, step 1 (help: "Priority 0 = none: never stolen, never steals.") | 0 |
| Mix | Exclusion group | text (help: "A sound stops the voices of its group when it starts. Empty = no group.") | empty |
| Mix | Exclusion fade | 0 to 10, step 0.01 | 0 |
| Playback | Looped | check box | off |
| Playback | Loop start | samples, from 0; enabled only when Looped is on | 0 |
| Playback | Streaming | check box ("Decoded on the fly, for music.") | off |
| Playback | Bus | drop-down: Sfx, Music, Voice, Ui, then the buses of the project mixer asset | Sfx |
| Spatial | Spatial | None, Spatial2D, Spatial3D | None |
| Spatial | Distance model | None, InverseDistance, InverseDistanceClamped, LinearDistance, LinearDistanceClamped, ExponentDistance, ExponentDistanceClamped | InverseDistanceClamped |
| Spatial | Reference distance | 0 to 100000, step 1 | 1 |
| Spatial | No limit, Max distance | check box; 0 to 100000, step 1, enabled only when No limit is off | No limit on |
| Spatial | Rolloff | 0 to 10, step 0.1 | 1 |
| Spatial | Doppler factor | 0 to 10, step 0.1 (help: "Doppler 0 = off.") | 0 |

Behaviour of a few rows:

- A number is rounded to two decimals before it is stored, except Volume and Pitch (`CreateNumber` in `SoundAssetInspectorPanel`).
- The Variations, Priority and Exclusion rows are ignored for a streaming sound ("Variations, priority and exclusion group are ignored for a streaming asset.").
- Bus: a bus name that neither the engine nor the project mixer asset has is listed last in orange as "<name> (unknown bus)"; choosing it is refused and the row shows the real bus again. The list is read again from the project mixer asset on disk each time the Inspector is rebuilt, and after the mixer is saved.
- Unchecking **No limit** gives Max distance the value 100000, the top of its range.
- **Loop start** is the sample of the file a looped sound goes back to; what comes before it plays once. The line under it gives that instant in seconds, from the main audio file, or says that it is past the end of the file, in which case the whole file loops. **Play** in the tab plays the loop as the game does. Remote name: `loop_start_sample`.
- The line "Parameter bindings: n (edit the .sound file)" is text only: parameter bindings have no row in the Inspector.

## Workflow

1. Right-click a folder in the Content Browser, **Create Sound**. The new tab opens.
2. In the Inspector, pick the **File** of the Audio file group (the audio file must already be an asset of the catalog).
3. Click **Play** in the tab to preview, adjust Volume, Pitch or Bus, click **Stop**.
4. Click **Save** (or File > Save).
5. To change the buses, edit the project mixer, the `.audioMixer` asset that the project file names in the setting `AudioMixerAsset`, and **Save**: the Bus drop-down of the sounds lists its buses. Only that mixer feeds the list (`SoundBusChoices.TryLoadProjectMixer`); a mixer created with **Create Audio Mixer** that the setting does not name adds nothing to it (the mixer panel shows "This asset is not the project mixer").

Steps 1 to 4 were replayed through other means: the sound was opened with `asset.open`, a property was changed with `sound.set_property` and the file was saved with `sound.save`; the clicks on **Play**, **Stop**, the Content Browser items and the Inspector rows were not replayed. The mixer was created and edited by mouse clicks (a Win32 script outside the repository), see Screenshots.

## Shortcuts

| Shortcut | Action | Source |
|---|---|---|
| Ctrl+S | same as File > Save (project and every modified document) | `GameEditor.cs` (the `Keys.S` branch of the shortcut handling) |
| Ctrl+Z | undo in the history of the active document | same, `Keys.Z` |
| Ctrl+Shift+Z, Ctrl+Y | redo | same, `Keys.Z` with shift, `Keys.Y` |

No shortcut is specific to the audio tools.

## Saving

- **Save** in the Inspector of a sound writes the `.sound` file through `EditorAssetWriterService`. Six keys are always written (`audio_file_asset_id`, `volume`, `pitch`, `is_looped`, `bus_name`, `is_streaming`, after the base keys); the others are written only when they differ from the default. In the replay, the saved `theme.sound` held `id`, `name` and those six keys, and none of the spatial keys.
- **Save** in the mixer writes the `.audioMixer` file; **Apply to live mixer** only applies the asset to the running mixer.
- **File > Save** and Ctrl+S save the project and every modified document, sounds and mixers included (`SaveCurrentProject` calls `SaveDirtySoundInspectors` and `SaveDirtyAudioMixers`). During a play session they refuse and log a warning.
- Closing a modified tab, quitting, or opening another project asks "Save changes to '<title>' before closing?" (title "Close Sound" or "Close Audio Mixer"), see [editor-message-boxes.md](editor-message-boxes.md).
- **Reload** of a sound re-reads the file and replaces the document. With unsaved changes it first asks (**Discard changes** or **Cancel**); accepting drops the changes and the history of the tab. **Reload** of a mixer is disabled while the document has unsaved changes.
- The "Audio" panel saves nothing.

## Undo and redo

- Every Inspector change of a sound is one entry of the editor history of the tab (`DocumentInspectorHistory`); a change that leaves the sound as it was records nothing. The Edit menu entry is "Set <row label>" (`DocumentInspectorHistory` adds "Set" unless the label starts with "Add ", "Remove " or "Set "); a remote change takes the default label "Sound property": the replay showed "Undo Set Sound property" after a remote change, and after undoing it the volume read 0.8 again with the document no longer modified.
- Mixer edits are history entries too, one per user intent; the replay showed "Undo Add effect to 'Sfx'" and the undo removed the effect and cleaned the document. Mute and solo are not undoable.
- During a play session the editor history is suspended: a sound changed then only marks the tab modified and leaves no undo entry (`DocumentInspectorHistory`, the history is not recorded while suspended); `sound.create`, `sound.set_property` and `sound.save` refuse in play mode, while `sound.get` answers and opens the panel (D11 of [the review](../audits/retrodoc-review-audio.md)). The mixer disables its faders and edit controls instead.
- Remote `history.undo` takes a context for a material, particle, UI screen or entity asset: for the sound the call answered `not_found` ("No open material, particle, UI screen or entity asset panel for asset ..."). A sound or mixer undo is done from the editor (Edit menu, Ctrl+Z). This is D14 of [the review](../audits/retrodoc-review-audio.md).

## Limitations

- Remote `sound.set_property` answers `undoable: false`, since no remote command undoes it, but the change goes through `SoundAssetInspectorPanel.ApplyChange` into the editor history, and the replay showed a working undo (`EditorRemoteSoundCommands.cs`, `SoundAssetInspectorPanel.cs`). Remote `history.undo` does not reach a sound and answers `not_found` (`EditorRemoteEditCommands.StepHistory`). This is D14 of [the review](../audits/retrodoc-review-audio.md).
- The status line of the Inspector keeps its start text "Open a .sound asset from the Content Browser." after a sound is loaded, until an action sets it: `LoadAsset` does not call `SetStatus` (`SoundAssetInspectorPanel`; D15 of [the review](../audits/retrodoc-review-audio.md)).
- `sound.set_property` cannot give a sound its unlimited distance back: the `max_distance` key stops at 100000 and no `max_distance_unlimited` key exists, while `sound.get` reports that state. The Inspector does it with the **No limit** check box. This is D10 of [the review](../audits/retrodoc-review-audio.md).
- `sound.get` is declared read only but opens the sound in its panel (D11 of [the review](../audits/retrodoc-review-audio.md)). It also omits `max_distance` from its answer when the distance is unlimited.
- A `.sound` file whose `volume`, `pitch`, `is_looped`, `bus_name`, `is_streaming` or `audio_file_asset_id` has the wrong JSON type does not load: the exception is caught, the log reads "Cannot load sound asset '<path>'" and the document does not open (`SoundAssetInspectorPanel.TryLoadAsset`; D2 of [the review](../audits/retrodoc-review-audio.md)).
- The "Audio" panel reads its statistics on the concrete software backend type, so the lines about voice capacity, output and drops exist only there (D8 of [the review](../audits/retrodoc-review-audio.md)); the meters exist only under a backend that measures levels.
- The mixer validator does not see sends and duckings that the game created on live buses, so a loop through them is not reported in the problems list (D9 of [the review](../audits/retrodoc-review-audio.md)). A send added or removed in the mixer changes level in one step, with no ramp (D6 of [the review](../audits/retrodoc-review-audio.md)); whether it is audible as a click was not listened to.
- The Inspector has no row for parameter bindings; they are edited in the `.sound` file.
- The rows of the loop start were checked by tests only: neither the editor nor the loop was seen or heard for this page.
- The preview of a streaming sound is a copy that keeps volume, pitch, loop and loop start but routes to the Editor bus; the spatial settings, variations, priority and exclusion group are not previewed.
- The waveform draws the main audio file only, not the variations.
- Not verified: the sound of any preview, of the mixer and of the effects; the clicks on **Play** and **Stop**; the live mixer banner "Live: changes are applied to the mixer" and the play-session lock banner (read from `AudioMixerPanel` only, the replay mixer was not the project mixer, and `play.start` was not run).

## Screenshots

Taken on a temporary copy of `Projects/CutsceneAudioLifetimeSample`; each row is in [../images/README.md](../images/README.md).

- `audio-sound-document.png`: the sound document of `theme` (Play, Stop, waveform strip `1.81 s, 22050 Hz, mono`, Inspector with Audio and Mix groups). The status line text is the start text, see the limitations.
- `audio-sound-modified.png`: the same after `volume` 0.8: the tab reads `theme *` and the Volume row 0.8.
- `audio-mixer-document.png`: the mixer `NewAudioMixer`, not the project mixer (banner "This asset is not the project mixer: changes are saved but not heard."), strips of Master, Music, Sfx, Voice, Ui and Editor; Master and Editor are read only.
- `audio-mixer-effect.png`: after **Add effect** on Sfx: tab `NewAudioMixer *`, "Modified Audio\NewAudioMixer.audioMixer", Biquad filter 1 with Filter type Low-pass, Frequency (Hz) 1000, Q 0.7071068, Gain (dB) 0; Reload is disabled.
- `audio-profiler-panel.png`: the Audio panel maximised, all meters at -inf (nothing was playing).

The "Audio" panel could not be opened by `--activate-panel` or by a remote command (the panel is not in the default layout), so it was opened by a click on Windows > Audio sent by a script. The mixer document could not be opened remotely either; it was created by the Content Browser menu. These two captures are not replayable by `casa-editor` alone.

Not taken, to take by hand: the mixer document with the live banner (`AudioMixerAsset` set in the project file) and the meters moving while a sound plays, the Audio panel with the meters moving, and the sound Inspector scrolled to the Playback and Spatial groups.

## Links

- Engine guide: [audio.md](../engine/audio.md); the older reference [audio-system.md](../engine/audio-system.md).
- Tool pages: [audio-mixer-panel.md](audio-mixer-panel.md), [audio-profiler-panel.md](audio-profiler-panel.md).
- Tutorial: [sound-and-mixer.md](../tutorials/sound-and-mixer.md).
- Remote control: [editor-remote-control.md](editor-remote-control.md); messages on close: [editor-message-boxes.md](editor-message-boxes.md).
- Decisions: [ADR-0060](../decisions/0060-lock-free-bus-metering-and-a-read-only-audio-profiler-panel.md) (profiler), [ADR-0067](../decisions/0067-a-project-mixer-asset-applied-to-the-live-mixer.md) (project mixer), [ADR-0093](../decisions/0093-editor-remote-control-covers-assets-panels-and-automation.md) (remote control), [ADR-0315](../decisions/0315-every-inspector-view-uses-the-inspector-control-and-the-editor-history.md) (inspector and history), [ADR-0307](../decisions/0307-a-viewable-asset-opens-in-the-standard-viewport-with-its-details-in-the-inspector.md) (viewer layout).
- Review: [retrodoc-review-audio.md](../audits/retrodoc-review-audio.md).

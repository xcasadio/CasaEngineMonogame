# Audio profiler panel

> **Status:** Implemented
> **Verified against:** `60a9022ff`
> **Verification:** code, editor, manual check missing
> **Summary:** A read-only "Audio" tool panel showing the audio backend statistics and one level meter per mixing bus, while editing and in play-in-editor.
> **Code:** `CasaEngine.Editor/Controls/AudioProfilerPanel.cs`, `AudioMeterControl.cs`, `AudioProfilerModel.cs`

A read-only "Audio" tool panel that shows the audio backend's statistics and one level meter per mixing bus, while
editing and in play-in-editor. Decision: [ADR-0060](../decisions/0060-lock-free-bus-metering-and-a-read-only-audio-profiler-panel.md).

## Opening it

**Windows > Audio** docks the panel as a tab in the group of the Content Browser and the Logs, or brings its tab to the
front when it is already docked or floating. The default layout does not contain it, so a layout saved without it opens
without it.

## What it shows

- The backend in use (and whether its output device is running), active and refused voices, and the music underruns: how many times a streamed music fell silent because its file was read too slowly (`MusicPlayer.UnderrunCount`, under every backend; each music also logs one warning). On the replay the five lines read "Backend: SoftwareAudioBackend (output running)", "Voices: 0 active of 64, 0 refused, 0 music underruns", "Output: 48000 Hz, lead 0 ms, 0 underruns", "Dropped: 0 stream chunks, 0 events", "Meters: output overs 0, missed blocks 0"; without an audio service the panel reads "Audio service: not available". The underrun count of the output line is an estimate ([ADR-0133](../decisions/0133-the-openal-output-pulls-the-mix-with-a-small-device-buffer.md)): a call of the audio callback that came later than its threshold, counted after the first 500 ms.
- Under the software backend: voice capacity, output rate, lead, underruns, dropped streaming chunks and events.
- One meter per bus of the mixer, indented by depth, then the output:
  - peak bar (green, yellow above −12 dBFS, red above −3 dBFS, on a −60..0 dBFS scale), RMS bar and a peak-hold marker;
  - peak, hold and RMS in dBFS ("-inf" below −90 dBFS);
  - for the output, the number of samples that went beyond full scale before the Master limiter (the "overs"), with a
    lamp that stays lit for the hold time.
- A bus the backend cannot hold (beyond its 32 buses) shows "n/a".
- On a backend that does not measure levels (MonoGame backend): "Metering unavailable" and the common statistics only.

The panel changes nothing in the mix: it does not edit volumes, mutes or effects.

## Behaviour

- Levels are read on every editor update while the panel is docked, so every audio block is seen (none is skipped
  between two reads, ADR-0060); reading allocates nothing.
- Peak hold lasts 1.5 s, then the marker falls at 20 dB/s; the bars rise at once and fall at 20 dB/s. These are panel
  choices, not a metering standard.
- Texts are rebuilt at most four times per second, and only when a displayed value changed.

## Limits

- Meters exist only under the software backend.
- The statistics are read on the concrete `SoftwareAudioBackend` type, not through the optional-capability interfaces, so the voice capacity, output, lead, underrun and drop lines exist only under that backend (D8 of [the review](../audits/retrodoc-review-audio.md)).
- Not verified: the meters with a sound playing (the replay showed -inf on every row, nothing was playing), and the colours and bars of the meters in motion; the "n/a" label of a bus without a meter and the "Metering unavailable" line (read in the code only, the replay backend was the software one).
- The panel cannot be opened by `--activate-panel` or by a remote command when it is not in the layout: it was opened with Windows > Audio. The Windows menu also holds Editor Preferences, Save Layout, Load Layout and Reset Layout (`GameEditor.BuildMenuBar`). The tool as a whole is described in [audio-editor.md](audio-editor.md).
- Editing the mixer (faders, mute, solo, the `.audioMixer` asset) is not part of this panel: see [audio-mixer-panel.md](audio-mixer-panel.md).

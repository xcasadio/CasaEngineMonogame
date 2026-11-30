# Documentation restructure: verification against the code, t4-7

Verified against `c88976c1`. Counts are approximate: a "claim" is a type, member, key, default, number, behaviour or demo key looked up in the code.

| Document | Status | Confirmed | Corrected | Moved to design notes | Unverified |
|---|---|---|---|---|---|
| audio-system.md | Partial | about 190 | 3 | 1 section (3 items) | 5 passages |
| audio-system-design-notes.md (new) | Design only | n/a | n/a | n/a | 0 |
| psx-spu.md | Implemented | about 45 | 0 | 0 | 3 passages |

## audio-system.md

- Corrected: "an asset marked streaming ignores variations and priority" -> `AudioService.PlaySound` refuses a streaming asset (throttled log, `AudioVoiceHandle.None`); it plays through `MusicPlayer.Play`, which applies no variation, priority or exclusion group (`AudioService.PlaySoundCore`, `MusicPlayer.Play`).
- Corrected: metering "no peak lost if read at least every 80 ms" -> the history is 64 blocks (`SoftwareMixer.MeterHistoryBlocks`), 80 ms holds while a block lasts 1.25 ms or more (ADR-0060), and a slower reader gets `AudioMeterRead.MissedBlockCount`.
- Corrected (completed): the `FadeMusic` cutscene action fades the `Music` bus volume (target clamped to [0, 1]), not individual tracks; `StopMusic` calls `MusicPlayer.StopAll`; `PlayMusic` with `crossfade` first stops the running tracks with the fade-in duration (`CutsceneActionCoroutineFactory`: `FadeMusicBusInstruction`, `PlayMusic`).
- Confirmed, among others: backend selection order and log line (`AudioBackendSelection`, `AudioSystemComponent.CreateSelectedBackend`), `alsoft.ini` (`period_size = 480`, `periods = 2`) copied by `CasaEngine.csproj`, callback buffer and 4 x 10 ms queue fallback (`OpenAlAudioOutput`), mixer capacities (64 voices, 32 buses, 4 effects, 4 sends, 128 chunks of 8 KB = 64 music buffers, 64 game parameters), `.sound` keys, defaults and write-only-when-not-default rule (`SoundAsset`, `EditorAssetJsonSerializer.SaveSoundAsset`), `.audioMixer` keys, version rule and applier, project settings keys (`ProjectSettingsHelper`), music queue (24 buffers of 16 KiB), listener/emitter components, demo keys (`demos-input.buttonsMapping`), demo constants.
- Moved: section 10 "Évolutions prévues" (Ogg streaming, persisted player volumes, PSX sequencer and XA) -> `audio-system-design-notes.md`; one line left in the main document. The third item of the old list (background producer for streaming) is built (`StreamingWorker`, thread "CasaEngine Audio Streaming") and was dropped as done.
- Unverified: latency measurement (22 ms buffer, 60 ms without `alsoft.ini`, 22 to 32 ms), because it is a result measured on the author's machine.
- Unverified: stress run results (1 estimated underrun in the first second of the first run, 0 after), same reason.
- Unverified: "about 15.6 ms" wake-up of the audio thread, because it depends on the Windows timer resolution; the code only calls `Thread.Sleep`.
- Unverified: ADR-0073 queue measurements (2045 ms, 96 ms, 351.5 ms, track 13 of the Alundra extraction), because they come from a campaign outside the repository.
- Unverified: the loop demo WAV data offset 60 and its generation by `gen_loop_point_demo.py` "of the parent repository": the script is not in this repository (the WAV exists, 529,260 bytes).
- History removed: the "first slice S1 of the modern audio programme" sentence, the "since the author's listening test of 2026-10-05" default-backend justification, the sentence about rolling back the spatial slice making saved entities unreadable (the older-engine unreadability is recorded in ADR-0064), "as before" / "like before" phrasings, and the S1 to S6 roadmap paragraph of section 10. Also reworded "T2.6 on hold" to the recorded decision D27 (no automatic recovery after a device unplug).

## audio-system-design-notes.md

- New file, `Status: Design only`: the Ogg streaming item (still refused by `MusicPlayer`, decision D28), the player-volume persistence item (no store in the code), and the SEQ/VAB sequencer and XA item (ADR-0061: not built).

## psx-spu.md

- Corrected: nothing; every checked claim matches the code (`PsxSpu`, `PsxSpuPort`, `PsxSpuHardwareTables`, `PsxSpuDefaultReverbFir`, `PsxSpuInterpolation`, `PsxSpuSource` constants: ring 16,384, staging 1 MB, pieces 64 KB, 256 KB per block; `AudioService.TryCreatePsxSpu` throttled "SPU unavailable" log, 5 s; demo stress mode with four voices).
- Unverified: "with a Gaussian table supplied, all 27 comparable captures and all 39 tables match": the comparison runs outside the repository (ADR-0084), the engine ships no capture.
- Unverified: direction of the 8-frame `flag_end_mute` gap: the document says the capture goes silent earlier than the engine, ADR-0084 only says a muted voice "stops 8 frames after `flag_end_mute`".
- Unverified: "the reverb may come out about half as loud as on the console": the code confirms the missing gain compensation (`PsxSpuReverb`), no console reference in the repository gives the level.
- History removed: none (the document had none).

## Decisions without ADR

None. Every removed passage that carried a decision is recorded in an ADR (default backend and selection order: ADR-0055; older-engine unreadability of new emitters: ADR-0064; no SEQ/VAB sequencer for now: ADR-0061; no automatic recovery after a device unplug: ADR-0061 and ADR-0056).

## Index lines

- [audio-system.md](../engine/audio-system.md) — The engine audio runtime: sound assets, voices, streamed music, mixing buses and effects, spatial sound, software mixer backend and the audio demo.
- [audio-system-design-notes.md](../engine/audio-system-design-notes.md) — Planned audio features not built yet: Ogg streaming, persisted player volumes, a PSX sequencer and XA.
- [psx-spu.md](../engine/psx-spu.md) — Software PlayStation SPU hosted by the software audio backend: emulated features, tables, usage, threading bounds and accuracy limits.

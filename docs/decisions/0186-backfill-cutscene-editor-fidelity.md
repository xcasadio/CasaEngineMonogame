# ADR-0186: Cutscene editor preview fidelity (fades, input, sound), decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-11-18, executed and closed 2026-11-19)
- **Source**: `docs/tasks/archive/cutscene-editor-fidelity-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/cutscene-editor-fidelity-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-02.md`

## Context

The plan (slice G of the cutscene editor) brought the cutscene preview closer to the game on three points: drawn screen fades, simulated player input and sound audible on demand. It was closed on 2026-11-19 with the author's acceptance test accepted; the plan summary does not state whether it was merged (the triage report indicates merged into `main` and pushed). Its other decisions are recorded in ADR-0142. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E1**: T1.1: API added to `CutscenePreviewEffectHost`: optional constructor `CutscenePreviewEffectHost(AudioService editorAudio = null)`, `IsSoundOn`, `IsNormalPlayStep`, `EditorAudio`, `EditorAudioLent`, `NormalPlayStepCount`, `OtherStepCount`, `LastStepWasNormalPlay`, `ArmedInput`, `ArmedInputNames`, `ArmedNextCutscene`, `ArmedVersion`, `Disarm()`, `TrySimulateInput(name, out next)`, `TakeMixerSnapshot()`, `RestoreEditorAudio(owner)`, `Dispose()`; `Audio` never returns `null` any more; `Reset()` puts the same `ScreenEffects` instance back in its first state (black, alpha 255, default blend, layer under the interface, inactive); arming takes place before the check that avoids recording a request twice; step count (two counters).
- **E2**: T2.1: `CutsceneScreenFadeOverlay` (`CasaEngine.Editor/Runtime/Overlays/`, an `IPostUIOverlay` overlay bound to a `ScreenEffectService`, stretched over `graphicsDevice.Viewport` because the bound target can be an intermediate one when shadows are active); `WorldViewportPanel.SetPostUiOverlay` (internal, registered when the view is created or immediately, removed on release); the document sets the overlay on the viewport of its preview.
- **E3**: T2.2: the session receives `editorRuntime.AudioSystemComponent?.Service` when it is created; API `SetSound(bool)`, `IsSoundOn`, `SimulateInput(name)`, `EndedByInput`, `SimulatedInput`, `SimulatedNextCutscene`, `ArmedInputNames`, `ArmedInputVersion`, `ArmedNextCutscene`; `IsNormalPlayStep` equals "transport mode is `Running`" just before `_transport.Advance` and is false just after; order of `Launch`: `Stop()`, `TakeMixerSnapshot()`, `_host.Reset()`, then the rest; the session's `Stop()` does the "make clean" itself; `Status` counts `EndedByInput` like the end by world change; the host is released after the cleanup and before the world driver.
- **E4**: T2.3: `SimulatePreviewInput(name)` on the document (false without preview, without playback, while seeking or for a name that is not armed); the button row is rebuilt only from `Update` when `ArmedInputVersion` changes, never from the click; if the next cutscene is empty, the text says `no cutscene` (local choice not foreseen by the plan).
- **E5**: T2.4: `SetPreviewSound(bool)` on the document (false without preview, without asset or with the document released); `GameEditor.SilenceInactiveCutscenePreviews`, called on `EditorContextService.ActiveDocumentChanged`, puts `SetPreviewSound(false)` back on every cutscene document that is not the new active document, so the button goes back to `Sound: off` (local choice not foreseen by the plan).
- **E6**: T2.5: `EditorAutomationOptions.CutscenePreviewSound` and `CutscenePreviewInput` (counted in `HasAutomation`; a name that starts with `--` is not taken for a name, local choice); `--cutscene-preview-input` is the last step of the transport, ignored together with `--cutscene-preview-stop`; diagnostics added: `IsPreviewPlayActive`, `PreviewArmedInputCount`, `PreviewStepCount`, `HasEditorAudio`, `IsEditorMasterMuted`, `EditorAudioLent`.

## Consequences

- The preview host and session API listed above is fixed, including the rule that `Audio` is never `null` and that `Reset()` reuses the same `ScreenEffects` instance.
- The fade overlay is attached to the preview viewport through `WorldViewportPanel.SetPostUiOverlay`, and the editor sound is silenced on inactive cutscene documents.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/cutscene-editor-fidelity-tasks.md`.

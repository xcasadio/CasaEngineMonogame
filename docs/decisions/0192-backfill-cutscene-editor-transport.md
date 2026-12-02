# ADR-0192: Cutscene editor pause, step and playhead seek, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-11-18, closed 2026-11-19)
- **Source**: `docs/tasks/archive/cutscene-editor-transport-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/cutscene-editor-transport-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-03.md`

## Context

The plan (slice D of the cutscene editor) made the playhead usable: pause, one-frame step, click and drag in the timeline to go to an instant (by replay), `Stop` that puts the preview back at the start, and end of playback that leaves the playhead at the end. It was closed on 2026-11-19 with the author's acceptance test accepted, after a phase 4 of corrections on 2026-11-18; the plan summary says it was not merged at the date of the verified state (2026-11-18) and that the triage report indicates merged into `main` and pushed. Its other decisions are recorded in ADR-0138 and ADR-0139. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **P19**: (Phase 4) Automation: `--cutscene-edit-after-transport` (edits applied after the transport steps), `--cutscene-preview-step` accepts a negative integer (frames backwards), `--cutscene-preview-resume` (resumes playback if the state is "Paused", ignored if `--cutscene-preview-stop` is given); diagnostics of the number of restarts. Not cited by ADR-0139 (P16 to P18).
- **E1**: APIs introduced (exact names): `CutscenePreviewTransport` (`Start`, `Pause`, `Resume`, `Seek(target, current time)`, `StepFrames`, `Advance`, pure function `GetStatus`), `ICutscenePreviewStepper`, `CutscenePreviewTransportMode` (`Running`, `Paused`, `Seeking`), `CutscenePreviewStatus`, `CutscenePlayTimings.Continue(copyToOriginal)`, `PreviewWorldDriver.Tick(float)`, session: `Pause`, `Resume`, `StepFrames`, `Seek(asset, seconds)`, `Rewind`, `TransportMode`, `SeekTargetSeconds`, `Status`, `PendingFrameSteps`, `LaunchCount`; document: `SeekPreview(double)`, `TogglePreviewPlayback()`, `StepPreviewFrames(int)`, `StepPreviewBack()`, `StopPreview()`, `HasPreview`, `PreviewStatus`, `PreviewPendingFrameSteps`; `WorldViewportPanel.SetWorldOverrideKeepingCamera` (internal); `TimelineControl(window, verticalScroll, preciseHitTest, trackRowHeight, rulerDragScrub)`, `RulerDragScrubEnabled`, `GetTimeAtX`, internal accessor `TimelineControl.Ruler`; panel: `LastSeekRequestSeconds`, `LastSeekRequestAccepted`; `EditorAutomationOptions.CutscenePreviewSeekSeconds`, `CutscenePreviewStepFrames`, `CutscenePreviewStop`.
- **E2**: Transport constants: fixed step `(float)(1/FramesPerSecond)`, arrival tolerance of half a step, default budget 8 ms with an injectable clock (`Stopwatch.GetTimestamp`); `Advance` while paused abandons the requested frame steps when no playback is running; `Resume` only from `Paused`.
- **E3**: Session details: `Rewind` sets the state to `Stopped` even without `Ended` (playback already finished) and resets the effect host, `EndedByWorldChange` and `FailureReason`; `SetWorld` invalidates the kept measurements; the session keeps the asset of the last restart and the mark of the starting state; `ElapsedFrames` removes what the zero-duration update added (0 if the playback ended during it); `Resume` and `StepFrames` return a "world rebuilt" boolean.
- **E4**: Option parsing: an unreadable or negative value in the list of `--cutscene-preview-seek` cancels the whole option; a non-positive or non-integer step (except the negative accepted in phase 4) is ignored (no notion of option error exists elsewhere); `HasAutomation` compares the number of steps to `!= 0`.

## Consequences

- The names of the transport, session, document, control and automation-option APIs listed in E1 are fixed, together with the transport constants of E2.
- Invalid values of the seek and step options are ignored or cancel the option, as E4 states, with no option-error notion.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/cutscene-editor-transport-tasks.md`.

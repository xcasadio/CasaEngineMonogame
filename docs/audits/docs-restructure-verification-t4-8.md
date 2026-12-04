# Documentation restructure: verification against the code, t4-8

| Document | Status | Confirmed | Corrected | Moved to design notes | Unverified |
|---|---|---|---|---|---|
| data-driven-screens.md | Implemented | Envelope fields, action types and validation errors, FirstScreenName flow, startup cutscene key, AnyKey, repeat defaults, tests and samples | 2 wording fixes | 0 | The "measured" / "not run" statements of the Limits section (one block note) |
| asset-handles-and-bitmap-fonts.md | Partial | AssetContentManager API, collection at world change, Detach cascade, UIFontRegistry | 0 | Next steps (3 items) | 0 |
| save-games.md | Implemented | Formats, limits, slot-name regex, statuses, storage, demo | 0 | 0 | 0 |
| component-persistence.md | Implemented | Load order, UnresolvedComponent, supported types, sample | 1 added detail (case-insensitive type lookup) | 0 | 0 |
| demos-main-menu.md | Implemented | Env variables, input mapping, themes, controls | Theme table (3 missing demos, exact titles) | 0 | 0 |
| demos-check-notes.md | Implemented | Keys, env variables, defaults, file paths | R key behaviour (also restarts) | 0 | 0 |
| casaengine-mgui-backend.md | Implemented | Types, tests, runtime/editor bootstrap, MGUI doc sections | 0 | 0 | Manual visual validation pending |
| casaengine-mgui-backend-extensibility.md | Partial | Layers, Apos factory, clip executors, descriptor, overlay stage | View registration claim, NvgSharp "package reference" | Vector overlay sample and acceptance item | 0 |

## data-driven-screens.md

- Corrected: "now opens that screen" and "gains nine optional fields" reworded to current-state sentences (`GameManager.OpenFirstScreen`, `UIScreenAsset.LoadCommandFields`).
- Unverified: all Launcher / headless-desktop measurements (frame counts, pixel values, timings) and "has not been run" remarks: a run cannot be repeated from the code. One note at the top of Limits states it.
- Unverified (not re-checked): the details of the Video element and of the cutscene Ended-state semantics were checked only for existence of the code (`DataDrivenScreen.SkipVideos`, `CutsceneDirector.Ended`), not line by line.
- History removed: "This predates the actions above and is unchanged."

## asset-handles-and-bitmap-fonts.md

- Moved: "Next steps" to `asset-handles-and-bitmap-fonts-design-notes.md`.
- Corrected: "any more" wording; game-lifetime limit now points to the design notes.
- History removed: none beyond the above.

## save-games.md

- Confirmed against `CasaEngine/Framework/SaveGames`; header added only.

## component-persistence.md

- Corrected: type lookup is case-insensitive (`ElementFactory.FindTypeByName`).

## demos-main-menu.md

- Corrected: theme table lacked `Rigid-part character`, `Colour pipeline demo`, `PBR material demo`; titles now exact (`DemosGame.LoadContentPrivate`).
- History removed: "no longer use them".

## demos-check-notes.md

- Corrected: R (`Cutscene.Reset`) puts the actor back and restarts the cutscene (`CutsceneMoveToDemo.PlayFromStart`).
- History removed: "These notes replace the .md files that used to sit beside the demos."

## casaengine-mgui-backend.md

- Unverified: manual visual validation of `UIOverlayDemo`, `WorldSpaceUIDemo`, editor launch.
- History removed: "before" byte counts, "now", "removed" narrative reduced; "Validation executed" renamed "Build and test commands".
- Unverified (numbers): the allocation byte counts (1112, 112, 304) were not re-measured.

## casaengine-mgui-backend-extensibility.md

- Corrected: runtime does not own view registration (`RegisterView` only checks its argument, ADR-0097); NvgSharp is a project reference, not a package reference (`CasaEngine.Editor.csproj`).
- Moved: vector overlay sample and the matching acceptance checkpoint to `casaengine-mgui-backend-extensibility-design-notes.md` (no focus overlay type exists; the canvas contract was removed).

## Decisions without ADR

None found in the removed passages.

## Index lines

- [asset-handles-and-bitmap-fonts-design-notes.md](../engine/asset-handles-and-bitmap-fonts-design-notes.md) — Planned follow-ups of the counted asset handles: per-map freeing of audio and environment assets, persistent UI root, async loading.
- [casaengine-mgui-backend-extensibility-design-notes.md](../engine/casaengine-mgui-backend-extensibility-design-notes.md) — Unbuilt validation and acceptance items of the extensible UI backend (editor vector overlay sample).

## Second pass: data-driven-screens.md

Verified against `f79f87a5`. Read line by line: the Video element and `PlayVideo` sections, the cutscene `Ended` semantics, the screen action types and their JSON reading (`UIScreenAsset`, `PrepareAction`, `CheckFade`, `CheckWaits`), the Limits bullets, and the startup-cutscene code path.

### Corrections

- Corrected: `Verified against` `20aedb99` -> `f79f87a5`.
- Corrected: "A collapsed `Video`, or one with no visible area (zero size, or fully clipped)" -> a collapsed `Video` does not advance (`MGVideo.UpdateSelf`, MGUI test `ACollapsedVideo_DoesNotAdvance_AndResumesWhenVisibleAgain`); `MGElement.Update` returns early only when the clipped visible bounds are zero in both width and height, so "zero size" alone was too broad. The endless wait is `WaitForVideosInstruction` (`IsAnyVideoPlaying`, no timeout).
- Corrected: "videos are disposed when the screen is hidden" -> when a command of the screen closed it, disposal waits for the end of that command (`DataDrivenScreen.Hide`, `_wasHiddenByItsCommand`).
- Corrected: `Failed` "when an action reported a failure (`OpenScreen`, `ChangeWorld`, `NavigateTo`)" -> also `PlayVideo`, `MoveTo`, the sprite actions, `ExitOnInput` and an endless `Repeat` lap with no frame, all through `FailPlay` / `MarkRuntimeFailure` (`CutsceneActionCoroutineFactory`).
- Corrected: Known limit "an exception thrown by an action, for example `MoveTo` on a missing entity or a timeout, leaves the director `Playing`" -> contradicted by the code: `MoveTo` on a missing entity (`TryStartMoveTo`) and its timeout (`HasTimedOut`) call `FailPlay`, so they end `Failed`. The limit now says a reported failure does not throw. The remaining thrown case stays the `OpenScreen` bullet (a screen that cannot be built).
- Corrected: the blanket `> **Unverified:**` at the top of "Limits" removed, replaced by 19 precise notes (see below).

### Confirmed (checked in code or tests, no change)

Video tag attributes and `Stretch` default (`Controls.cs` `Video`, `MGVideo`); unresolved source warns once per name (`CasaUIAssetProvider.TryCreateVideo`, `WarnOnce`); `IUIVideoCreationScope` disposal on a failed load; `CheckVideos` refusal; skip wiring only with a mapping, only the top screen, Submit/Cancel not repeats, suspended navigation ignored (`UIRoot.SkipVideosOfTopScreen`, `UINavigationInput.Fire`, `IsSuspended`); `PlayVideo` open/wait/remove/fail/leave-stack/stop semantics (`PlayVideoScreen`, `GameManager.OpenVideoScreenFromCutscene`, `IsAnyVideoPlaying`, `_hasLeftTheStack`); `Ended` states, at-most-once, handler re-entrancy, `World.Clear` -> `Stopped` (`CutsceneDirector`, `WorldRuntimeSystems.Clear`); startup cutscene key, reload, invalid-cutscene log (`World.StartStartupCutscene`); `WaitFrames`, `FadeScreenFrames`, `StartFadeFrames` semantics; screen action types and names, fade field validation, `wait_fade` ordering rule, `on_open_command` restriction. Limits bullets settled by code or a test lost their doubt: editor has no actions panel; `FirstScreenName` once; marker on the third `Update` and no focus before a key (`WithADefaultFocus_AMarkerShows_OnTheThirdUpdateAfterTheLoad`, `WithoutADefaultFocus_NoFocusArrivesBeforeTheFirstKey_AndTheMarkerWaitsForIt`); wrap behaviours (`AWrap_*` tests); modal pushed over a wait (`AModalPushedOverAWait_...`); held input through a wait and at creation; mouse not blocked in a wait (`IsSuspended` gates only the mapping's reading); MGUI close button not handled (no `WindowClosed` use in `CasaEngine/Framework/UI`); exit effect hidden (`CloseWindow`); keyboard captured by a focused element (`UIRoot.IsKeyboardCaptured`); inactive window ignores keys (`MonoGameWindowInputSource.GetKeyboardState`); fallback keys, no Ctrl+Tab or Apps under a mapping (`UINavigationInput.FallbackKeys`); mistyped `FontFamily` silent (`MGTextBlock.TrySetFont` returns false); `k` is at least 1 and a small window shows the centre (`VirtualResolutionLayout.Compute`); drag reset (`ApplyDesignScale`); `ScaleUI` only in `DataDrivenScreen`.

### Unverified left

- Limits, `BelowUI` two quads: Launcher counts (2 then 1); code shows the cause (`ScreenEffectComponent.Update`), no test counts quads.
- Limits, `play_sound` in `on_open_command`: 389 and 404 ms Launcher measurements; audible timing never measured.
- Limits, `SuppressDraw`: Launcher measurement; `BeginDraw` case from MonoGame IL, outside the repository.
- Limits, focused control during a wait: read from code only, never run.
- Limits, real gamepad (wait; general): hardware, cannot be settled here; injected-state tests named in the note.
- Limits, first `Desktop.Update` without a mapping; focus returning to the popup's opener; first key without `default_focus` (direction case); screen without button or `default_focus` with a `TextBox`; click on a screen under another (raise and focus move); `ComboBox` under a modal; `open_screen` first-draw frame; `open_screen` + `close_screen` frame; `move_command` lost with mouse; held A repeating Submit without a mapping: headless-desktop or Launcher observations with no test found by name.
- Limits, stick threshold: `GamePadState.IsButtonDown` is MonoGame, outside the repository.
- Limits, tooltips and nested windows under `ScaleUI`; screen editor preview showing the default font: never run.
- Wait section (headless-desktop key measurement), Fades (four Launcher runs, popup values 250 and 245, 960x540 sample without camera), Subtractive images ((96, 64, 16) pixel result), Pixel screens (three PixelUiSample observations): Launcher measurements, not repeated, each with its own note.

### Not read

- MGUI internals beyond `MGVideo`, `Video` XAML, `MGElement.Update` fast path, `MGWindow` close properties and `MGTextBlock.TrySetFont` (MGUI ADR-0024 blend behaviour, auto-focus and input-mode logic were not read).
- `ScreenStack.Update` (the one-frame gap claims) and the whole of `DataDrivenScreen` focus and marker code beyond the parts quoted above.
- Test bodies: only test names were matched to claims, none was run in this pass.
- `Parallel` unwinding ("keeps waiting for the branch") was taken from the `CutsceneDirector` comments and `Parallel` loop, not exercised.
- Sections not named in the brief (Errors list entries beyond fade, waits and video; ADR numbers other than file existence) were only spot-checked.

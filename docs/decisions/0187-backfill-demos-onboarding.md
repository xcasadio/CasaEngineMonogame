# ADR-0187: Demos readable by a new user, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-11-14)
- **Source**: `docs/tasks/archive/demos-onboarding-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/demos-onboarding-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-04.md`

## Context

The plan made `CasaEngine.Demos` the entry point of a new user (sheets, help panel, "Getting started" path, editor world, interactivity, missing demos). It was written, approved and finished on 2026-11-14; all tasks T0.1 to T6.2 are done. The summary does not state the merge (the triage report notes a local merge into `main` on 2026-11-14, push left to the author). Other decisions of the plan are recorded in ADR-0090 and ADR-0044. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **D4**: Editor-to-game flow: a `.world` in `CasaEngine.Demos/Content/`, loaded by a demo of the menu; the sheet says how to open it in the editor.
- **E1**: APIs introduced in T1.1 and T1.2: `Demo.Controls`, `Demo.Highlights`, `Demo.DocumentationPath` (default values empty), type `DemoControl` (keyboard, effect, gamepad), `DemoSheetText`, `lblControls`, `lblHighlights`, `lblDocumentation` in `main-menu.xaml` (for the exact names).
- **E2**: Deviation in T1.3: `demo-hint.xaml` is kept as a reminder line ("F1 / Start: help, Esc / Select: back to the menu", 440 px) instead of being replaced; panel `demo-help.xaml` / `DemoHelpOverlay` at the bottom right; variable `CASAENGINE_DEMO_SHOW_HELP` keeps the panel in a capture.
- **E7**: T3.1: additive extension point `Demo.CreateWorld` (default `new World()`), in `CasaEngine.Demos` only; the demo keeps `CreateCamera` because `DemoCycleAutomation.OnWorldLoaded` controls the camera in a view; the editor automation creates no world, entity or component.
- **E15**: T6.1, chosen path: asset `Content/demos-input.buttonsMapping` (94 actions `Groupe.Nom`, registered in `AssetInfos.json`), loaded by `AssetContentManager.LoadCopy<ButtonsMapping>`, `InputMapping` added to `game.InputComponent.InputMappingManager`; API `DemoInput` (`Load`, `IsDown`, `WasPressed`, `Describe`, `IsBoundDown`), `DemoControl.ForActions`, `DemoBindingText`; `DemoKeyboard.cs` removed. Limits: one action = one key and one alternative, no combination; an unknown name throws an exception (the configuration file is covered by ADR-0090; for the exact names).
- **E17**: T6.2: `CASAENGINE_CAPTURE_SCREENSHOT_PATH` writes a JPEG when the path ends with `.jpg` or `.jpeg` (`Texture2D.SaveAsJpeg`), a PNG otherwise; capture of the menu `github/demos_main_menu.jpg`.
- **E19**: Follow-up, A2 fixed: `PlayerInputDemo` opens the door per device; keyboard closed, only the gamepad button is read by `DemoInput.IsButtonDown` (new).
- **E21**: Follow-up, "Frozen frame": `Demo.ReadsItsOwnImage` (additive), overridden by `FrozenFrameDemo` (no reminder and no panel); `CaptureCount` counted from the value read in `Initialize`.

## Consequences

- The `Demo` contract is extended additively (`Controls`, `Highlights`, `DocumentationPath`, `CreateWorld`, `ReadsItsOwnImage`), with the new input path replacing `DemoKeyboard.cs` by `DemoInput` over `Content/demos-input.buttonsMapping`.
- The input path is limited to one action = one key and one alternative, and an unknown action name throws an exception.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/demos-onboarding-tasks.md`.

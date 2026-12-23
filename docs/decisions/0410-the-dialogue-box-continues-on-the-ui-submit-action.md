# ADR-0410: The dialogue box continues on the UI submit action

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: this chantier: [openspec/changes/add-dialogue-continue-and-code-screen-ui-scale](../../openspec/changes/add-dialogue-continue-and-code-screen-ui-scale/design.md), branch `chantier/dialogue-continue-and-ui-scale` (O1 to O9 of `design.md` approved by the author with their recommendations on 2026-12-23), design decisions 1 to 4. Accepted by the author on 2026-12-23 after the demo captures ("recette ok echelle ui").

## Context

- `DialogueScreen` is modal (`IsModal`, layer `Modal`). A modal view becomes the input target, and a target with no input of its own dispatches nothing, even with a fallback input (`InputRouter.TryDispatchContext`, tested in `InputRouterTests`): while the box is shown, the game reads no key.
- The box had no input of its own: `CompleteReveal`, `Close` and `RevealCompleted` were driven by the game, which therefore had to read the devices (the engine demo did).
- With a project UI input mapping (ADR-0080), `UINavigationInput` already reads a `Submit` action and calls a hook, `SubmitOrCancelPressed`, before the desktop; `UIRoot` uses it to skip the videos of the top screen. Without a mapping, MGUI reads its own tables and keeps `Submit` for its navigation.
- A suspended navigation fires no edge, so the hook is not called while the box animates (ADR-0395).

How modern engines do it:

- Yarn Spinner for Unity, [Line Presenter](https://docs.yarnspinner.dev/components/dialogue-view/line-presenter): a first request "will send a signal to all Line Presenters that it should finish displaying its content quickly" and "will not end the current line"; the next one calls `RequestNextLine` on the Dialogue Runner.
- Unity UI, [Standalone Input Module](https://docs.unity3d.com/Packages/com.unity.ugui@1.0/manual/script-StandaloneInputModule.html): a named Submit button sends "a submit or cancel event to the selected object".
- Common: the dialogue view consumes a UI confirm action; the first press finishes the reveal, the next one asks the runner for what follows.

## Decision

- `UINavigationInput` gets a second hook, `SubmitOrCancelActionPressed` (`Func<InputAction, bool>`), called after `SubmitOrCancelPressed` with the action; the first one is kept (O6 (a)).
- `UIRoot` sets that hook: the videos of the top screen first, as before, then, for `Submit`, the screen at the top of the highest layer (the last pushed of the highest `UILayer`) when it implements the optional public interface `IUIScreenSubmitHandler` (`bool HandleSubmit()`). `ScreenStack.Top` is the last pushed whatever its layer: the demos push their HUD help panel after a modal box, which must still get the press.
- `DialogueScreen` implements it, governed by `ContinueOnSubmit` (true by default, O1 (a)). It consumes the press only when it is the top screen, shows no choice and does not animate (O9 (a)): a press while typing shows the whole line; on a whole line it raises `ContinueRequested` when the event has a subscriber, and closes itself (`Close`, with its animation) otherwise. One press does one thing.
- `DialogueScreen.Closed` is raised each time the box asks to close: at the end of its closing animation, at once without one, or when its window is closed. The action given to the constructor stays.
- `DialogueScreenYarnBinding.ContinueWith(screen, runner)` subscribes `ContinueRequested` to `YarnDialogueRunner.Continue` and closes the box when the dialogue is over (O5 (a)); `DialogueScreen` does not depend on Yarn.
- Without a UI input mapping nothing changes: the box does not advance by itself and the game drives it as before (O3 (a)). A non-modal box is out of scope (O2).

## Consequences

- A game advances, completes and closes the box without reading the devices, the box staying modal.
- A game must bind in the UI mapping the keys it wants to continue with; a game that already drove the box from the same keys of a UI mapping would act twice per press, which no existing screen does (checks of task 1.1), and can turn `ContinueOnSubmit` off.
- Choices keep the existing navigation: `Submit` presses the focused choice.

See also: ADR-0080, ADR-0391, ADR-0394, ADR-0395, ADR-0411.

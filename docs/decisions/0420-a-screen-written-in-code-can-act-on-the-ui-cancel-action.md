# ADR-0420: A screen written in code can act on the UI cancel action

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: this chantier: [openspec/changes/archive/2026-12-31-add-code-screen-cancel-handler](../../openspec/changes/archive/2026-12-31-add-code-screen-cancel-handler/design.md), branch `chantier/code-screen-cancel` (O1 to O9 of `design.md` approved by the author with their recommendations on 2026-12-23), design decisions 1 to 9.

## Context

- With a project UI input mapping (ADR-0080), `UINavigationInput` sends a press of `Cancel` to the MGUI desktop, which gives it to the focused element only (an open combo box consumes it to close, a button does not). When nothing consumed it and no focused text box keeps the key, it calls `CancelNotHandled`.
- `UIRoot` linked that hook to the top screen of the stack only when it is a `DataDrivenScreen`, which then keeps its `cancel_command`. A screen written in code (derived from `XamlUIScreenBase`, or any `IUIScreen`) was never told, although it can already act on `Submit` (`IUIScreenSubmitHandler`, ADR-0446) and declare its navigation policy (ADR-0449).
- Before the desktop, a press of `Submit` or `Cancel` first skips the skippable videos of a data-driven top screen (`UIRoot.SkipVideosOfTopScreen`).
- `Cancel` fires on its press edge only and never repeats; while the last pushed screen suspends the navigation, no edge fires.
- `DialogueScreen` has no handling of `Cancel` and is modal.

How modern engines do it (pages read on 2026-12-23):

- Unity UI, [Standalone Input Module](https://docs.unity3d.com/Packages/com.unity.ugui@1.0/manual/script-StandaloneInputModule.html): "Send a submit or cancel event to the selected object if a submit or cancel button is pressed." [ICancelHandler](https://docs.unity3d.com/Packages/com.unity.ugui@1.0/api/UnityEngine.EventSystems.ICancelHandler.html): "Interface to implement if you wish to receive OnCancel callbacks."
- Godot, [Using InputEvent](https://docs.godotengine.org/en/stable/tutorials/inputs/inputevent.html): the input first goes to the GUI ("it will try to feed the input to the GUI, and see if any control can receive it"); "If so far no one consumed the event, the Node._unhandled_input() callback will be called".
- Unreal Common UI, [Quickstart](https://dev.epicgames.com/documentation/en-us/unreal-engine/common-ui-quickstart-guide-for-unreal-engine): "the designated Back button is universally used for navigating backward from your current menu to a previous one"; [UCommonActivatableWidget](https://dev.epicgames.com/documentation/en-us/unreal-engine/API/Plugins/CommonUI/UCommonActivatableWidget): a back handler widget "is automatically deactivated (but not destroyed) when it receives a back action".
- Common: cancel is a named UI action; a screen or widget that wants to act on it declares it; a control that consumes it first (open list, text field) comes before the screen.

## Decision

- An optional public interface `IUIScreenCancelHandler` (`bool HandleCancel()`) in `CasaEngine/Framework/UI/`, the counterpart of `IUIScreenSubmitHandler` (O2 (a)). No engine screen implements it.
- Order: the focused element first (MGUI desktop, unchanged), then the screen; the call is made from `CancelNotHandled`, so the text box guard applies as is (O1 (a)).
- Target: the screen returned by `UIRoot.TopOfHighestLayer`, the last pushed of the highest `UILayer`, as for `Submit` (O3 (a)).
- The data-driven path is unchanged and exclusive: when `ScreenStack.Top` is a `DataDrivenScreen` it gets `ReportCancel()` as before and no screen written in code is called (O4 (a)). `UIRoot.ReportCancelToTopScreen(ScreenStack)` becomes an internal static method that a test runs.
- The video skip stays the first step of a press; a press that skips a video reaches no screen.
- `DialogueScreen` does not implement the interface and ignores `Cancel`; at the top of the `Modal` layer it is the target, so a menu of a lower layer gets nothing while it is shown (O5 (a)).
- What `HandleCancel` returns sends the press to no other screen: one target per press (O6 (a)).
- Without a UI input mapping, a screen written in code gets nothing on this path; this is documented (O7 (a)).
- The engine demo shows the action with the gamepad B button and changes no shared mapping; Escape and Back stay bound to both `Cancel` and the demo host's own back action (O8 (a)).
- A screen that must not act during its own animations checks them itself, or suspends its navigation, as for `HandleSubmit` (O9 (a)).
- The added code allocates nothing per press.

## Consequences

- A menu written in code closes, leaves a sub-selection or drops a held slot on `Cancel` without reading the devices.
- Two target rules coexist: `ScreenStack.Top` for a data-driven screen, the highest layer for a screen written in code. In a mixed case (a code menu in `Menu`, a data-driven screen in `HUD` pushed after it) the data-driven screen keeps the cancel.
- A screen may remove itself or push another one inside `HandleCancel`; the uncovered screen gets nothing until the key is released and pressed again.
- In the engine demos, Escape and Back also trigger the host's back action, read from the devices; the demo shows the gamepad B button.
- The MGUI focus path still allocates a closure per key action when an element has the focus; out of scope here.

See also: ADR-0080, ADR-0446, ADR-0449.

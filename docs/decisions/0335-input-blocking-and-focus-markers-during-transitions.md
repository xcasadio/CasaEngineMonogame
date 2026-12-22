# ADR-0335: A waiting screen blocks its input and may hide its focus markers

- **Status**: Accepted
- **Date**: 2026-12-22
- **Source**: this chantier: [ui-transitions-and-input-actions-tasks.md](../tasks/ui-transitions-and-input-actions-tasks.md), points P2.1 and P2.2 (author approval of the plan's recommendations, 2026-12-22). Amends ADR-0082.

## Context

Facts of the code at `521052afc`:

- A command that waits for a fade suspends the navigation: `DataDrivenScreen.IsCommandSuspended`, read by `ScreenStack.IsNavigationSuspended` for the screen at the top only, and copied every frame into `UINavigationInput.IsSuspended` and `MGDesktop.IsNavigationInputSuspended` by `UIRoot.RunFrame` (ADR-0081). A click or a command that arrives during the wait is dropped (`DataDrivenScreen.Remember`), and an input held through the wait fires nothing until it is released (`UINavigationInput.Update`).
- The focus markers of `focus_markers` (ADR-0082) follow the focus every frame and do not look at the suspension (`DataDrivenScreen.ShowFocusMarkers`): during an opening fade or animation, the marker of the focused choice is already visible, which tells the player a choice can be made while the input is blocked.

How modern engines do it (general knowledge): Unity's `CanvasGroup.interactable` and `blocksRaycasts` cut the interaction of a subtree, and the selection visual of a `Selectable` follows its state; Godot's `Viewport.gui_disable_input` cuts the interface input, and a `Control` draws its focus style only while it has the focus; Unreal's `SetIsEnabled(false)` disables a widget.

## Decision

- **One blocking mechanism** (P2.2 a). The input of a screen is blocked while its command waits, on `wait_fade` (ADR-0081) or on `wait_animations` (ADR-0334). The suspension of ADR-0081 is reused as it is; no other flag blocks the input.
- **Optional key `hide_focus_markers_while_blocked`** (P2.1 a), a boolean of the envelope, false by default.

  ```json
  { "focus_markers": [ { "element": "NewGame", "marker": "NewGameCursor" } ], "hide_focus_markers_while_blocked": true }
  ```

  While it is true and the screen's command waits, every marker of the screen is hidden; when the wait ends, the markers follow the focus again on the same frame. The markers are written only when what they show changes. A value that is not a boolean is refused at load.

## Consequences

- An opening fade or animation shows no cursor until the screen can be used, with one key and no code.
- Without the key, a screen behaves as before: its markers follow the focus during a wait.
- The key speaks for the screen's own command only: a screen whose input is blocked by something else (a modal screen above it) keeps its markers, as ADR-0082 says of a frozen screen.
- The mouse is not part of this record: whether hovering can move the focus during a wait is measured in the chantier (open point O1), not decided here.

See also: ADR-0081, ADR-0082, ADR-0334.

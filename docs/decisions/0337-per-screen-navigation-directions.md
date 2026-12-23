# ADR-0337: A data-driven screen chooses the directions that navigate

- **Status**: Accepted
- **Date**: 2026-12-22
- **Source**: this chantier: [ui-transitions-and-input-actions-tasks.md](../tasks/ui-transitions-and-input-actions-tasks.md), points P4.1 and P4.2 (author approval of the plan's recommendations, 2026-12-22). Amends ADR-0080.

## Context

Facts of the code at `521052afc`:

- The six actions `Submit`, `Cancel`, `NavigateUp`, `NavigateDown`, `NavigateLeft`, `NavigateRight` are required in a UI mapping (`UINavigationInput`). MGUI moves the focus to an explicit neighbour, else by geometry (`UIFocusNavigationService`), so on a vertical list left and right can still move the focus to an element that happens to lie aside.
- The envelope already has a screen-level navigation key, `focus_wrap` (`vertical`, `horizontal`, ADR-0080), and a key that only means something with a UI mapping fails at load without one (`cancel_command`).
- `UIRoot.RunFrame` copies the suspension of the screen at the top into `UINavigationInput.IsSuspended` every frame (ADR-0081).

How modern engines do it (general knowledge): Unity's `Selectable.navigation.mode` is `None`, `Horizontal`, `Vertical`, `Automatic` or `Explicit`; Godot sets focus neighbours per `Control`; Unreal's UMG has navigation rules per direction on a widget.

## Decision

- **Optional envelope key `navigation_directions`** (P4.1 a): `all` (the default, not written), `vertical` or `horizontal`.

  ```json
  { "focus_wrap": "vertical", "navigation_directions": "vertical" }
  ```

  `vertical` lets up and down navigate and ignores left and right; `horizontal` the reverse. Another value is refused at load, and so is the key in a project without a UI input mapping, as `cancel_command` is.
- **Applied by the reader, for the screen at the top.** `UINavigationInput` gains a public property, the directions it sends; `UIRoot.RunFrame` copies it every frame from the screen at the top, as it copies the suspension, `all` when the top is not a data-driven screen. A binding of an ignored direction sends nothing and does not repeat; one held when its direction is ignored counts once released, like an input held through a suspension.
- **The required actions stay required** (P4.2 a). A mapping still binds left and right; the screen decides what they do.
- The directions are chosen per screen, not per element (P4.1 b would need MGUI changes).

## Consequences

- A vertical menu ignores left and right on every device, in data, without changing the mapping that other screens share.
- Screens without the key navigate as before. An engine without this record ignores the key and navigates in every direction.
- Limits: one rule for the whole screen; no per-element mode and no `Stop` or `Escape` rule per direction. The mouse and the fallback keys (Tab, Home, End, Page Up, Page Down) are not affected.

See also: ADR-0080, ADR-0081, ADR-0336.

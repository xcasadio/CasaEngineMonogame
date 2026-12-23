# ADR-0414: Any screen can suspend the navigation and choose its directions

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: this chantier: [openspec/changes/add-world-anchored-dialogue-and-screen-input-policy](../../openspec/changes/add-world-anchored-dialogue-and-screen-input-policy/design.md), branch `chantier/world-dialogue-mesh-flipbook-bone-attachment` (Q1 to Q6 of `proposal.md` approved by the author with their recommendations on 2026-12-23), design decision 7 (Q5 (a)).

## Context

- `ScreenStack.IsNavigationSuspended` and `NavigationDirections` test the type `DataDrivenScreen` (ADR-0081, ADR-0335, ADR-0337); `UIRoot.RunFrame` copies them into `UINavigationInput` and `MGDesktop.IsNavigationInputSuspended`, which blocks the mouse too.
- `DataDrivenScreen` is sealed; `IUIScreen` is public and may be implemented outside the engine.

How modern engines do it: Unity `CanvasGroup.interactable` and `blocksRaycasts`; Godot `Viewport.gui_disable_input`, `mouse_filter` and `focus_mode`; Unreal `SetIsEnabled(false)` on a widget. Common: any piece of UI can say it takes no input for a while.

## Decision

- A public optional interface `IUIScreenInputPolicy` (`IsNavigationSuspended`, `NavigationDirections`), read by `ScreenStack` on the screen at the top instead of the type `DataDrivenScreen` (Q5 (a)).
- `UIScreenBase` implements it with virtual properties, `false` and `All` by default; `DataDrivenScreen` overrides them from its waits and its `navigation_directions`, with no change of behaviour.
- A screen that does not implement it never suspends the navigation nor limits the directions.
- As for a data-driven screen, the directions act through a UI input mapping (ADR-0337); a code screen is not checked at load, having no load.

## Consequences

- A screen written in code suspends the keyboard, the gamepad and the mouse, and a press held through the suspension acts only once released, exactly as a waiting data-driven screen does.
- `IUIScreen` is unchanged: no implementation outside the engine breaks (Q5 (b) rejected).

See also: ADR-0081, ADR-0335, ADR-0337, ADR-0394.

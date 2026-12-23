# ADR-0397: A screen binds selectors to the player settings, and a result chooses the next command

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/add-ui-screen-settings-binding/design.md` (decisions 1, 3, 5, 7 and 9), approved by the author on 2026-12-23

## Context

- A `.uiscreen` describes the behaviour of a screen without code. Its commands are lists of actions with no condition (ADR-0078), so an options menu could neither show a value, change it, nor react to a save that fails.
- The settings of the player exist in data (ADR-0396). The `ComboBox` of MGUI reads up and down, opens a list and imposes its drawing.
- Left and right move the focus, and a screen can leave them out with `navigation_directions` (ADR-0337).

## Decision

- **Selectors.** The envelope has a `selectors` array. A selector puts a list of options on one focusable element and is bound to a declared setting, or to a state only the screen knows, never both. The chosen option shows its `marker`, which keeps its place when hidden, so the screen draws what it wants. A general binding system was refused: one need does not justify it.
- **Left and right go to the focused selector first,** before the filter of `navigation_directions` and before MGUI. They repeat as the UI input mapping says, so a selector needs a project with one. A click on the optional `button` of an option chooses it.
- **Confirming runs the command of the chosen option.** This stands in for a condition in a list of actions. A button that also names a command of its own is refused at load.
- **A save or a reload ends its list, and its result chooses the next command:** `succeeded_command`, `failed_command` and, for a reload, `not_found_command`. A damaged file and a disk error both are a failure.
- **Memory.** With `remember_state`, a screen finds its focus and its states again during the same run of the game. Nothing of it is written to disk, and the editor empties it when a play session starts.

## Consequences

- An options menu needs no DLL. Lists of actions still have no condition.
- The options of a selector must match the permitted values of its setting exactly: adding a value to a setting makes a screen that does not show it fail at load, with the value in the message.
- A result command runs on the frame of the save. If it saves or reloads too, the next one waits for the following frame, so a screen that retries for ever does not freeze the game; it does take the input away, which the documentation advises against.
- Saving writes the file on the game thread, as the saves do (ADR-0044).
- The only condition of an option is a connected gamepad (`available_when`). Another condition is a new key, and an unknown one is refused.

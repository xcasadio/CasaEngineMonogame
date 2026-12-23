# ADR-0398: Each player has a copy of the input mapping, and exchanges its buttons

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/add-runtime-input-rebinding/design.md` (decisions 1 to 4 and 6), approved by the author on 2026-12-23

## Context

- All gameplay actions lived in one shared list, found by name, and each action names its gamepad. Two players could not have the same action, which ADR-0027 left open.
- A player could not choose the buttons of the gamepad. The `.buttonsMapping` asset is part of the project and must not be rewritten by a game.
- The player settings (ADR-0396) already keep the choices of a player.

## Decision

- **One copy per player.** The project key `PlayerInputMapping` names one `.buttonsMapping`. The engine loads one copy for each of the four players, on the gamepad of that player. `PlayerInput` reads the copy of its player, then the shared list. Action names per player (`P1.Attack`) were refused: every read would have to compose the name.
- **A setting type, `input_bindings`.** It names a player and the actions that player may change. Each action has exactly one gamepad button among its first two inputs, and no two of them share one. The defaults are the buttons of the asset and are not repeated in the declaration. A declaration that does not fit stops the start of the game.
- **An exchange, not a capture.** A change swaps the buttons of two actions, so there is never a duplicate nor an action without a button. "Press the new key" and the keyboard were refused for this change. After an exchange a button still held counts only once it was released.
- **The file keeps the differences.** For each changed action, the name of its button, with the default buttons of that moment. A choice that is not a permutation of those defaults refuses the file, as any refused value does. A sound choice that no longer fits the buttons of a new version gives this setting its new defaults, with a line in the log, and the rest of the file is applied.
- **Screens in data.** A field of the screen asset, `input_binding_rows`, binds rows to buttons, so a project without a DLL can offer the choice. A row is a button and shows the action it carries; confirming one row then another exchanges them, and a cancel releases the first one instead of leaving the screen. While the optional animations of an exchange play, the screen takes no input, so an animation without end is refused at load.

## Consequences

- Several players read the same action names, and a new version may change a default without losing the choices that still fit.
- The keys of a mapping stay shared: a keyboard key presses the action of every player. Only the gamepad button is per player.
- The other inputs of an action (keys, additional bindings) are fixed. An action present in both the copy and the shared list is read in the copy, and a warning says so.
- The user interface keeps its own copy of its mapping (ADR-0080), so an exchange never changes how menus are driven.

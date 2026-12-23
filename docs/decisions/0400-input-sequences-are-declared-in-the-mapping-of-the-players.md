# ADR-0400: Input sequences are declared in the mapping of the players and read like actions

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/add-input-sequence-recognition/design.md` (decisions 1 to 7), approved by the author on 2026-12-23

## Context

- An action knows its current and its previous state, with no time (`InputMapping`). A double tap, directions followed by a button, a rotation or repeated presses had to be written again in the DLL of each game.
- ADR-0398 gives each player a copy of the actions, on the gamepad of that player, and lets the player exchange buttons.
- Unity counts taps with times in seconds (`MultiTap`). Unreal lists actions in order with a time per step (the Combo trigger). The Godot pages read (`Input`, `InputMap`) show named actions and no sequence. None of them shows a rotation, nor sequences mirrored by the side a character faces.

## Decision

- **Declared in the `.buttonsMapping`.** The optional keys `directions` and `sequences`. A step names an action, never a key, so a sequence follows the buttons of the player. A new `button_behavior` was refused, because an entry needs keys that mean nothing for a sequence; a separate asset was refused, because names would be checked across two files.
- **Three kinds of step.** A press, repeated presses and a rotation. The last two may only be the first step: they carry a limit on their whole duration, and the recognition below is exact only when every later limit is a longest time between two steps.
- **The latest time of each prefix.** For each sequence the engine keeps the latest time at which each of its beginnings was completed. With only longest times to respect, the latest is always the best, so no valid try is missed, with no history of presses to search.
- **Real time.** Times ignore the time scale of the game. This is an accepted exception to the rule that everything follows the time scale: the fingers of the player do not slow down with the game, and a freeze on a hit must not lose presses.
- **Every completed sequence is reported, at once.** The engine never waits to see whether a longer one follows and never chooses between two that end on the same press. The game asks in its own order with `PlayerInput.TryConsumeAction(name, withinSeconds)`, and the first one taken consumes the press. Priorities in the file were refused: a sequence that is useless in the current state of the character could hide a useful one.
- **Forgotten when the player does not play.** Progress and untaken presses are erased while the input of the player is closed or the window is inactive, and when a world that has a controller for the player begins or is resumed. An action held at the return counts only once released. A time scale of 0 closes nothing.
- **No mirroring.** The engine does not swap left and right by the side a character faces. The game declares one sequence per side and reads the right one.

## Consequences

- A project without a DLL can declare its sequences, and the code of a game only reads names.
- The change is additive: a file without the keys reads and saves as before. An older editor drops the keys when it saves the file.
- MonoGame gives states, not the time of a press. A press is dated by the update that sees it, so two frame rates can disagree on a gesture within one update of a limit.
- Sequences work for the mapping of the players only. The shared list and the mapping of the interface ignore them.
- The keyboard stays shared by the players (ADR-0398), and so are sequences done on it.
- Holding a direction for a time, releasing as a step, two actions in one step and actions that cancel a sequence are not covered; the format can take them later.

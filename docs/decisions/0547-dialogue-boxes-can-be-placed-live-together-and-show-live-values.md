# ADR-0547: Dialogue boxes can be placed, live together and show live values

- **Status**: Proposed
- **Date**: 2026-12-27
- **Source**: this chantier: the OpenSpec change [`add-placed-dialogue-boxes`](../../openspec/changes/add-placed-dialogue-boxes/design.md), decisions D1 to D9.

## Context

- A scene may show two lines at once, at chosen places, while a clock runs and the player walks. A game could only do it with a box of its own.
- `DialogueScreen` is always modal. It stands at the bottom of the screen or on a world point ([ADR-0423](0423-the-dialogue-box-can-follow-a-world-point-with-a-tail.md)). [ADR-0446](0446-the-dialogue-box-continues-on-the-ui-submit-action.md) left the non-modal box out of its scope.
- `IUIScreen` documents two flags: `IsModal` freezes the screens below, `BlocksViewsBelow` blocks the game. `ScreenStack` reads only the second, for both effects.
- The text of a line is fixed when the line is given.
- No cutscene action shows a line.

## Decision

- **A box can take a rectangle** in pixels of the design resolution, scaled with the interface and kept on screen. It excludes the world anchor.
- **The stack follows the two flags as documented.** Only a modal screen freezes the ones below. A dialogue box is modal by default; a non-modal one says whether it blocks the player.
- **One screen takes the keys**: the last opened that waits for them. A screen can declare that it does not wait. Closing a box gives the keys back to the previous one.
- **A press used by a non-modal box is hidden from the game until its release.** A non-modal box that blocks the player blocks the gamepad as well as the keyboard and the mouse.
- **A line shows live values** with `[value=name format=number|time digits=n/]`. They are read at every update. Their width is reserved, and the typewriter counts a value as one character, so a change neither restarts the line nor resizes the box.
- **The world owns the named boxes of a scene**: `World.DialogueBoxes` opens, finds and closes them, and holds the values. They close when the world is cleared.
- **Two cutscene actions, `ShowDialogue` and `CloseDialogue`**, use these boxes. The end of a play, however it comes, closes the boxes it opened.
- **The `.cutscene` format stays version 2.** The defaults are not written.

Rejected:

- A second box class: two looks and two typewriters to maintain.
- Giving the whole line again when a value changes: the typewriter would restart and the text would move.
- Asking the font for digits of equal width: the game would have to change its font.

## Consequences

- Existing screens, boxes and files behave as before: the two flags of every engine screen are equal.
- An older engine refuses the two new action types.
- A value set during the update of the world shows one frame later, because the interface updates first.
- Under existing modal screens, the gamepad still reaches the game. This is unchanged and left to a separate decision.
- Open boxes are not part of a saved game.

# ADR-0569: Dialogue boxes can be placed, live together and show live values

- **Status**: Accepted
- **Date**: 2026-12-27
- **Source**: this chantier: the OpenSpec change [`add-placed-dialogue-boxes`](../../openspec/changes/add-placed-dialogue-boxes/design.md), decisions D1 to D10 and its review of 2026-12-27.

## Context

- A scene may show two lines at once, at chosen places, while a clock runs and the player walks. A game could only do it with a box of its own.
- `DialogueScreen` is always modal. It stands at the bottom of the screen or on a world point ([ADR-0423](0423-the-dialogue-box-can-follow-a-world-point-with-a-tail.md)). [ADR-0446](0446-the-dialogue-box-continues-on-the-ui-submit-action.md) left the non-modal box out of its scope.
- A screen that sets `BlocksViewsBelow` freezes the screens below and leaves the game view without an input source. `ExitOnInput` then loses the keyboard too.
- `Submit` goes to the screen of the highest layer, even when a modal screen of a lower layer froze it.
- The text of a line is fixed when the line is given.
- No cutscene action shows a line.

## Decision

- **A box can take a rectangle** in pixels of the design resolution, scaled with the interface and kept on screen. It excludes the world anchor.
- **A box can be non-modal.** It then freezes no screen and cuts no input source. A box is modal by default.
- **Blocking the player is a state of its own**, read by `PlayerInput` for the keyboard, the mouse and the gamepad. `ExitOnInput` still works. A non-modal box that shows choices always blocks the player.
- **One screen takes the keys**, `Submit` included, among the screens that are not frozen and wait for keys. For a non-modal box, it is the topmost screen that has the focus or acts on `Submit` without it. So a menu above a box needs not be modal, and a HUD without the focus leaves the press to the box. A modal box keeps the layer rule of [ADR-0446](0446-the-dialogue-box-continues-on-the-ui-submit-action.md). Between boxes, it is the last opened. Closing it gives the keys back to the previous one, at the end of its closing animation. The pause of `Submit` follows the screen that gets it: a box that opens or closes lets no press choose, and a HUD without the focus that pauses the navigation does not hold the box below. A screen that is not an `IUIScreenSubmitHandler` still waits for the screen above, as in [ADR-0081](0081-screen-fades-and-waits-in-data-driven-commands.md).
- **A press used by a non-modal box is hidden from the game until its release**, in `InputComponent`, before the device managers. A press that no screen uses stays with the game.
- **A line shows live values** with `[value=name format=number|time digits=n/]`. They are read at every update. Each is written in a fixed-width inline block that never breaks, a new generic tag of MGUI recorded in its own ADR there. The typewriter counts a value as one character, so a change neither restarts the line nor resizes the box.
- **The world owns the named boxes of a scene**: `World.DialogueBoxes` opens, finds and closes them, and holds the values. They have no close button, and no title bar in the embedded markup: a replacement markup keeps the one it declares. They close when the world is cleared or when their view goes away; a sleeping world keeps its values, and the game opens its boxes again on `WorldResumed` ([ADR-0293](0293-a-world-can-sleep-while-another-plays-and-resume.md)).
- **A Yarn dialogue that a box continues stops with it**: when the box closes or its view goes away. Its end is told once and none of its commands runs afterwards. Another line in the box, or a box taken off and shown again, does not stop it. Of the boxes given to a runner, the last one whose box is open counts. A dialogue that a handler of the end starts goes on.
- **Two cutscene actions, `ShowDialogue` and `CloseDialogue`**, use these boxes. The end of a play, however it comes, closes the boxes it opened. A play never takes the box of a script or of another play: both actions fail it. An action that waits for the player fails in a project without a `UIInputMapping`; it ends when its line is no longer shown, whoever closed the box or gave it another line.
- **The editor preview goes on by itself** after the typing time of the line plus one second, when it plays and when it seeks. It opens the real boxes in its own view, with the design resolution the game would have and the clock of the preview, through an internal setting of `UIRoot`. After a seek the open lines are whole.
- **The `.cutscene` format stays version 2.** The defaults are not written.

Rejected:

- Blocking the player through `BlocksViewsBelow`: a cutscene could no longer be skipped with the keyboard.
- A `[space=n]` before the value: a line can break between the two.
- A `Continue` button in the preview: two behaviours for the same bar.
- Giving the keys to the box below as soon as one starts to close: a second press would skip a line the player has not read.
- A second box class: two looks and two typewriters to maintain.
- Giving the whole line again when a value changes: the typewriter would restart and the text would move.
- Asking the font for digits of equal width: the game would have to change its font.

## Consequences

- Existing boxes and files behave as before. One correction reaches existing screens: a modal menu now gets `Submit` over a box of a higher layer that it froze.
- Three more changes reach a game without a non-modal box. A modal box that has the focus under a non-modal screen of a higher layer moves its line on, where `Submit` used to press the focused button. A non-modal `IUIScreenSubmitHandler` leaves `Submit` to a screen above that has the focus, and gets it under a screen of a higher layer that has not. `ContinueWith` stops the runner with its box: a game that goes on with the same dialogue in another box binds it before it closes the first one.
- `Submit` of a modal box is no longer paused by a non-modal screen above it that suspends the navigation.
- An element removed from its window without being hidden keeps the focus in MGUI, so its screen keeps `Submit`. The game hides it first.
- An older engine refuses the two new action types.
- A value set during the update of the world shows one frame later, because the interface updates first.
- Under existing modal screens, the gamepad still reaches the game. This is unchanged and left to a separate decision.
- Open boxes are not part of a saved game.
- The author tried the demo and accepted the try on 2026-12-31. The try showed that nothing marked the chosen answer: MGUI ADR-0062 corrects it for every button.

## Not built at acceptance

The author accepted this decision on 2027-01-01. The acceptance covers the decision, not its realisation. Checked on the code of `d7474c7ac`:

- Nothing: every task of the OpenSpec change [`add-placed-dialogue-boxes`](../../openspec/changes/add-placed-dialogue-boxes/tasks.md) is done.

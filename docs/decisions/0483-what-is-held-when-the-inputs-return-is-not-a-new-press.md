# ADR-0483: What is held when a view gets its inputs back is not a new press

- **Status**: Proposed
- **Date**: 2026-12-24
- **Source**: point D10 of [input.md](../architecture/input.md) and of [the review](../audits/retrodoc-review-input.md), seen in a consumer project; the author accepted the correction on 2026-12-24

## Context

- A game registers the source of its window as the fallback of the `InputRouter` only. While a modal screen is open, the routing targets its view, which has no source, and `InputComponent` gives empty keyboard and mouse states to the gameplay.
- `KeyboardManager` and `MouseManager` compare a frame to the one before. On the frame the modal screen closes, every key still held was therefore a new press: the key that confirmed "play again" acted in the next round, and an attack key held while leaving the pause gave a blow.
- The mouse jumped for the same reason: its move was its whole position, and its wheel the whole value of the wheel.
- The interface updates before the `InputComponent`. A press that closes the modal screen is thus read by the gameplay on the frame of that press, with no empty frame in between: the last state before the return does not tell it from a new press.
- The gamepads are not routed: the gameplay reads them under a modal screen too. The button that closes a pause screen was therefore a new press for the gameplay on that same frame, and opened the pause again.

## Decision

- **The inputs return** on the first update where the gameplay reads them after an update with no source to read, or where no view is modal after an update where one was. The second case covers a view with its own source, as in the editor.
- **On that update, what is down is held.** The managers take the state of the frame as the previous state too: nothing is just pressed nor just released, `IsKeyHeld` is true, and `AnyKey` does not fire. A new press needs a release. A direction held through the screen acts at once.
- **An `InputMapping`** pressed by a held key or mouse button has `PressedPreviousFrame` true on that update.
- **The gamepads follow the same rule when a modal screen closes**, and only then: nothing is taken from them when the keyboard and the mouse have no source. A button, or an axis read as a button, that is down on that update is held until it is released; a stick or a direction held acts at once. The rule reads each button of each pad, so a player who presses on the next frame loses nothing.
- **A press the gamepad made under the modal screen and still holds at the return is taken**: `TryConsumeAction` does not give it afterwards. A sequence already completed stays pressed while its button is held, so a pause does not stop a run.
- **The sequences** ignore an action held at the return until it is released, the rule ADR-0475 already sets after a closed input.
- **The mouse does not jump**: its move and its wheel are 0 on the update that empties the state and on the one that brings it back.
- **No option.** No game wants the old behaviour, and a key to turn it on would have to be known to be used.

Keeping the raw state of the window during the modal screen and comparing with it was refused: it reports the press that closes the screen as a new one, which is the first defect seen.

## Consequences

- A press made on the very frame of the return belongs to the interface, even when it did not close the screen, and for every pad. A press on the next frame counts.
- The gameplay still reads the gamepads while the modal screen is open. A button pressed and released there can still be taken by `TryConsumeAction` or serve as a step of a sequence just after, unless the pause sets `IsInputEnable` to `false`.
- The interface reads the pads itself, so it keeps its own presses.
- A change of routed view with no modal screen and no empty state is not a return: a held key stays held, and the click that activates another view counts.
- An input closed by the gameplay (`IsInputEnable`), by a text box or by another window is not a return either. The window that becomes active again still reports a held key as a new press, because the source gives an empty keyboard while it is inactive.
- Local mouse positions still differ from one view to another, so the move of the mouse can jump when the routed view changes.

See also: ADR-0130 (`AnyKey`), ADR-0475 (input sequences).

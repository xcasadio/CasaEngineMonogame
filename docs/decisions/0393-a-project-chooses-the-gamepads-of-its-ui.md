# ADR-0393: A project chooses the gamepads that drive its UI

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/add-ui-input-for-every-gamepad` (option A for Q1, Q2 and Q3, approved by the author on 2026-12-23). Complements ADR-0080.

## Context

- `UINavigationInput` reads one gamepad, the one of MGUI's `GamePadTracker`, the first by default. ADR-0080 refuses a UI action that names another one, and an entry of `input_commands` that names another one is never pressed.
- A game for several players wants any gamepad, or some of them, to drive its menus.
- `UIRoot.Update` runs before the game components, so `InputComponent.GamePadManager` holds the state of the previous frame at that time.
- MGUI has one focus per desktop, and `TryHandleInputAction` is told that an action comes from a gamepad, not from which one.

## Decision

- **The project setting `UIGamePads` chooses the gamepads**: `"All"`, or a list, not empty, of distinct numbers from 1 to 4. Without it the first gamepad alone drives the UI, as before, and saving the project does not add it. Any other value stops the load with a message that names the key and the value, `null` included. So does the key without a `UIInputMapping`, since MGUI's own reading knows one gamepad only.
- **With the key, the gamepad an action names has no effect on the UI.** Every UI action and every named entry is read on each chosen gamepad. The number keeps its meaning for gameplay, which may share the file: this is why the choice is not in the `.buttonsMapping`. Without the key, the check of ADR-0080 stays.
- **An action is held as long as one gamepad holds it.** It fires when it goes from held by none to held by one, so a second press during the first adds nothing. This is the rule two keys of an action already follow. There is one focus, so there is one repeat timer, started again whenever the set of held inputs changes.
- **What is ignored until released, and the release point of a half axis, belong to each gamepad.** A button one player holds while a screen opens does not mask the button of another.
- **Each chosen gamepad is read once, at the start of the update of the UI**, with the dead zone of MGUI's tracker. The one MGUI reads is taken from its tracker. A gamepad that is absent is one at rest: unplugged during a press it releases, plugged again it works without loading anything.
- **The gamepad MGUI reads is a chosen one.** MGUI gives the focus and leaves pointer mode on the activity of its own gamepad, whoever reads the actions. When the list leaves that gamepad out, `UINavigationInput` makes the tracker read the first of the list, so a gamepad that is not chosen drives nothing.

## Consequences

- Additive: existing projects and mappings load, save and behave the same. MGUI does not change.
- The choice is fixed for the whole game. A menu driven only by the player who paused, one focus per player, and telling a command which gamepad ran it are out of scope.
- Two players who press together both move the one focus.
- MGUI's own activity still comes from its one gamepad. With nothing focused, a key or a button of that gamepad gives the focus and the action acts on it at once, while the first direction or confirm of another gamepad only gives the focus. Its Cancel and its named entries need no focus and act at once. While the screen at the top waits with nothing focused, another gamepad gives no focus. The key case and the other gamepads were measured on a headless desktop; that the gamepad of MGUI follows the key case is read in `MGDesktop.Update`.
- The tests inject the states of the gamepads. The author tried `Projects/PixelUiSample` with two real gamepads on 2026-12-23 and answered "manettes OK".

# Input sequences

> **Status:** Implemented
> **Verified against:** `79cbd6571` and the changes that follow it
> **Verification:** code, build, tests
> **Summary:** Double taps, directions followed by a button, rotations and repeated presses, declared in a `.buttonsMapping`. The engine recognizes them for each player, and the game reads them by name like an action.
> **Code:** `CasaEngine/Framework/Input/` (`InputSequence.cs`, `InputSequenceReader.cs`, `InputSequenceValidator.cs`, `InputSequenceRecognizer.cs`, `InputRotationTracker.cs`, `PlayerInputMappings.cs`, `PlayerInput.cs` (`TryConsumeAction`), `InputComponent.cs` (`IsWindowActive`), `ButtonsMapping.cs`)

Decision: [ADR-0475](../decisions/0475-input-sequences-are-declared-in-the-mapping-of-the-players.md).

## Quick use

1. Give the project a `PlayerInputMapping` ([player-input.md](player-input.md#actions-of-each-player)). Sequences exist only in the copies of the players, not in the shared list.
2. Declare the sequences in that `.buttonsMapping` (next section).
3. Read them by name, through the `PlayerInput` of the player:

```csharp
if (input.IsActionJustPressed("Dash"))
{
    StartDash();
}
```

| Member | For a sequence |
|---|---|
| `IsActionJustPressed(name)` | `true` on the update that completes it |
| `IsActionPressed(name)` | `true` from then on, while the action of its last press is held: run as long as the second tap is held |
| `GetActionValue(name)` | 0 |
| `GetButtonState(name)` | the three together, in a new object at each call |

The actions keep their own state: the press that completes a sequence is still a press of its action.

## Taking a press

A press often ends several things at once: `FireballRight`, `DashAttack` and `Attack` itself. The game decides which one wins by asking in order, and the first one taken uses the press:

```csharp
if (input.TryConsumeAction("FireballRight", 0.1f)) { /* ... */ }
else if (input.TryConsumeAction("Attack", 0.1f)) { /* ... */ }
```

`TryConsumeAction(name, withinSeconds)` accepts an action or a sequence of the player mapping, pressed or completed at most that long ago. A press made a little before the character can act is then not lost.

- A press is taken once. Taking a sequence takes its last press: its action, and the other sequences that this press ended, cannot be taken any more. Taking the action does the same to them.
- Taking a sequence does not touch the progress of the others, and `IsActionPressed` and `IsActionJustPressed` do not see what was taken.
- A time of 0 accepts the last input update only. The time is real time, like the limits of the sequences.
- A sequence ended by a rotation has no last press: only itself is taken.
- A name that the player mapping does not have throws, even when the shared list has it: the presses of the shared list have no time. While the input of the player is closed (next section), the answer is `false` whatever the name.

## Pause, menus and focus

The engine forgets the sequences in progress and the presses not taken of a player when:

- `PlayerController.IsInputEnable` is `false`;
- the player can read neither the keyboard nor a gamepad (the interface holds the keyboard, or another view has the input, and no pad is connected);
- the window is not active, for every player;
- a world that has a controller for the player begins or is resumed (`GameManager.ResumeWorld`): the button that validated a title screen does not make the character jump either.

When the input comes back, an action already held counts, for the sequences and for `TryConsumeAction`, only once released and pressed again. Read the jump with `TryConsumeAction`, and the button that closed a menu does not make the character jump. `IsActionPressed` tells the state of the button as soon as the input is back. `IsActionJustPressed` does too, except when a modal screen closes: a key, a mouse button or a gamepad button held at that moment is not a new press ([ADR-0483](../decisions/0483-what-is-held-when-the-inputs-return-is-not-a-new-press.md)).

**Set `IsInputEnable` to `false` in a pause menu.** A time scale of 0 is not enough: it also serves hit stops, so it stops nothing here. When a gamepad is connected, an interface that holds the keyboard does not close the input either ([player-input.md](player-input.md#limitations)).

## Demo

`Input sequence demo` (`CasaEngine.Demos/Demos/InputSequenceDemo.cs`, theme Gameplay) has one move for each kind of sequence, one sequence for each side, and a key that cuts the input. Its sequences are in `CasaEngine.Demos/Content/input-sequences.buttonsMapping`, which it loads itself because the project of the demos names no `PlayerInputMapping`.

## Configuration

Two optional keys of a `.buttonsMapping`, next to `buttons`, written by hand or in the [buttons mapping editor](../editor/buttons-mapping-editor.md). All times are in seconds.

```json
"directions": { "up": "Up", "down": "Down", "left": "Left", "right": "Right" },
"sequences": [
  { "name": "Dash",
    "steps": [ { "press": "Right", "count": 2, "duration": 0.25 } ] },
  { "name": "FireballRight",
    "steps": [ { "press": "Down" }, { "press": "Right", "within": 0.2 }, { "press": "Attack", "within": 0.2 } ] },
  { "name": "SpinAttack",
    "steps": [ { "rotation": "Clockwise", "degrees": 180, "duration": 0.4 }, { "press": "Attack", "within": 0.15 } ] }
]
```

| Step | Keys | Meaning |
|---|---|---|
| Press | `press` | Press the action once |
| Repeated presses | `press`, `count` (2 to 20), `duration` | Press the action `count` times; `duration` goes from the first to the last press |
| Rotation | `rotation` (`Clockwise` or `CounterClockwise`), `degrees` (a multiple of 45, from 90 to 720), `duration` | Turn the four `directions` by at least this angle |

- `within` is the longest time since the step before. Every step needs it, except the first, which refuses it.
- A time is more than 0 and at most 10 seconds.
- Repeated presses and a rotation can only be the first step.
- A sequence has 1 to 16 steps, and a single simple press is refused: read the action itself.
- The name of a sequence is not the name of an action of the file, nor of another sequence.
- `directions` is needed by rotations only. There is one per file, and it names four different actions.

## Rules

- **Real time.** The limits are in seconds of real time. The time scale of the game does not change them, and a time scale of 0 does not stop the recognition.
- **Actions, not buttons.** A sequence follows the buttons the player chose. After an exchange, a button still held counts once it is released and pressed again.
- **Each press counts once.** Holding an action does one step only. Other presses in between are ignored, so `Down` then `Right` also accepts the diagonal on the way.
- **No wait.** A sequence is reported at once, even when a longer one starts the same way. Several sequences ended by the same press are all reported.
- **Start again.** A reported sequence starts from zero: three quick taps are one double tap, four are two.
- **Same update.** Different actions pressed between two updates may be successive steps, whatever their order: nobody knows which came first.
- **Each side is a sequence.** The engine does not mirror left and right. Declare one sequence for each side and read the one of the side the character faces:

```csharp
string fireball = isFacingLeft ? "FireballLeft" : "FireballRight";
```

## Rotations

The direction has eight positions, read from the four actions of `directions`; two opposite actions cancel each other.

- A rotation counts from any direction, and is done as soon as the angle is reached.
- The time starts when the first direction is left: holding it before the turn costs nothing.
- A turn of 90 degrees between two updates counts. A larger one, or a change of sense, starts again.
- No direction at all between two of them is skipped.
- A rotation that ends its sequence is pressed for one update only: it has no button to hold.
- The press of a direction that ends the rotation is not the next step too: a next step on that direction needs another press.
- A quarter turn does not need a rotation: `Down` then `Right` is enough.

## Limits

- The devices are read once per update. At 30 updates per second a press may be dated 33 ms late, so use limits of 0.1 s or more, and expect different results between frame rates only within one update of a limit.
- An analog action that trembles around its threshold can count several presses. For a stick, use half axes in `additional_bindings`: they have a release threshold.
- The `PlayerInput` built last for a player tells whether that player's input is closed, until a world is resumed: the one of that world then does. Build it after `PlayerInputMappings.Load`: `Clear` forgets it. A world does this by itself for the `PlayerController.Input` of its controllers: use that one. A `PlayerInput` that the game builds itself is not taken back when its world is resumed, and each one built forgets the presses and the progress of its player: build it once and keep it.
- The keyboard is shared: a sequence made on it is recognized for the four players, as any action.
- Two sequences with the same start cannot wait for each other. If the short one must not start first, its action has to be one that the longer one can interrupt.

## Common errors

A file that breaks a rule is refused at load. `ButtonsMapping.Load` throws an `InvalidDataException` that names the sequence, the step and the key; when the engine loads the asset, this message is in the log, and the exception that follows only says that the asset cannot be loaded. For example: `Buttons mapping 'game': input sequence 'Fireball', step 2: 'press' is 'Atack', which is not an action of the mapping.` An unknown key is refused too.

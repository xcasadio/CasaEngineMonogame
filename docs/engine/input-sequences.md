# Input sequences

> **Status:** Partial
> **Verified against:** `132a02eed` and the change that adds this file
> **Verification:** code, build, tests
> **Summary:** Double taps, directions followed by a button, rotations and repeated presses, declared in a `.buttonsMapping`. The engine reads and checks them; it does not recognize them yet.
> **Code:** `CasaEngine/Framework/Input/` (`InputSequence.cs`, `InputSequenceReader.cs`, `InputSequenceValidator.cs`, `ButtonsMapping.cs`)

Decision: [ADR-0400](../decisions/0400-input-sequences-are-declared-in-the-mapping-of-the-players.md).

## Configuration

Two optional keys of a `.buttonsMapping`, next to `buttons`. All times are in seconds.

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
- `directions` is needed by rotations only. There is one per file, and it names four actions.

## Common errors

A file that breaks a rule is refused at load with an `InvalidDataException` that names the sequence, the step and the key, for example `Buttons mapping 'game': input sequence 'Fireball', step 2: 'press' is 'Atack', which is not an action of the mapping.` An unknown key is refused too.

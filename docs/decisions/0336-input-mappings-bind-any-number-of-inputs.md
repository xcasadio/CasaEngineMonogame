# ADR-0336: An input mapping entry binds any number of inputs, stick directions included

- **Status**: Accepted
- **Date**: 2026-12-22
- **Source**: this chantier: [ui-transitions-and-input-actions-tasks.md](../tasks/ui-transitions-and-input-actions-tasks.md), points P3.1, P3.2, P3.3 and P4.3 (author approval of the plan's recommendations, 2026-12-22). Amends ADR-0080.

## Context

Facts of the code at `521052afc`:

- An entry of a `.buttonsMapping` has two bindings, `key_button` and `alternative_key_button` (`InputMapping.KeyButton`, `InputMapping.AlternativeKeyButton`), read by `InputMapping.Load` and written by `EditorAssetJsonSerializer.SaveInputMapping`. Confirming with Enter, Z and the gamepad's A and Start needs four.
- The UI reader assumes two inputs per action (`UINavigationInput`, two bits per action in 64-bit masks) and refuses an action declared twice, so the limit cannot be worked around with a second entry.
- The UI reader refuses an analog entry, and reads the gamepad buttons only; a stick cannot navigate a menu read through a mapping. The data of an axis already exist on an entry: `analog_axis`, `invert`, `dead_zone`, with `Pressed = value >= DeadZone` for an analog entry (`InputMapping.Update`).
- Directions repeat after `repeat_initial_delay_ms`, then every `repeat_interval_ms` (ADR-0080), durations in real time.

How modern engines do it (general knowledge): Unity's Input System gives an `InputAction` any number of bindings, and its UI input module repeats the navigation with `moveRepeatDelay` and `moveRepeatRate` in seconds; Unreal's Enhanced Input maps any number of keys to an Input Action, with a dead zone modifier; Godot's `InputMap` gives an action a list of events, keys, buttons or axis motions, with a dead zone per action.

## Decision

- **An optional array `additional_bindings` on an entry** (P3.1 a). Each element is either a key button, in the form of `key_button`, or a half axis, recognised by its `analog_axis` key:

  ```json
  {
    "name": "Submit",
    "key_button": { "input_device": "Keyboard", "key": "Enter", "game_pad_button": "None", "mouse_button": "LeftButton" },
    "alternative_key_button": { "input_device": "Keyboard", "key": "Z", "game_pad_button": "None", "mouse_button": "LeftButton" },
    "additional_bindings": [
      { "input_device": "GamePad", "key": "None", "game_pad_button": "A", "mouse_button": "LeftButton" },
      { "input_device": "GamePad", "key": "None", "game_pad_button": "Start", "mouse_button": "LeftButton" }
    ]
  },
  {
    "name": "NavigateUp",
    "key_button": { "input_device": "Keyboard", "key": "Up", "game_pad_button": "None", "mouse_button": "LeftButton" },
    "alternative_key_button": { "input_device": "GamePad", "key": "None", "game_pad_button": "DPadUp", "mouse_button": "LeftButton" },
    "additional_bindings": [ { "analog_axis": "LeftStickY", "invert": false, "dead_zone": 0.5 } ]
  }
  ```

  `key_button` and `alternative_key_button` stay the first two bindings, read and written as before. The array is written only when it is not empty. All the bindings of an entry read the gamepad of its `game_pad_number`.
- **A half axis** is held while the value of its axis, negated when `invert` is true, is at least `dead_zone`. Its axis is a gamepad axis (`LeftStickX`, `LeftStickY`, `RightStickX`, `RightStickY`, `Triggers`); a mouse axis is refused, its deltas have no fixed range. `dead_zone` is greater than 0 and at most 1, default 0.75 as the entry's own; `invert` defaults to false. A malformed element is refused at load, with its index and key named.
- **Gameplay.** An entry is pressed when its own inputs are, as before, or when any of its additional bindings is held. The `Value` of an analog entry still comes from its own axis.
- **UI reader: no limit, no allocation** (P3.2 a). `UINavigationInput` keeps a flat array of every binding of every UI action and reused arrays of states. An action fires when one of its bindings becomes held while none was; the held binding that comes first in the entry's order says which device sent it. A binding held when the reader first reads the devices, or during a suspension, counts once released, as before. A half axis is accepted on the four directions only, and refused with context on another UI action; an analog entry (`button_behavior: AnalogInput`) is still refused.
- **Repeat unchanged** (P3.3 a). `repeat_initial_delay_ms` and `repeat_interval_ms` keep their meaning; a stick direction repeats as any direction does. There is no repeat per action.
- **Stick navigation** (P4.3 a). A menu navigates with a stick through half axes in `additional_bindings`, with a threshold of the data; binding `Buttons.LeftThumbstickUp` as a button keeps working as before, at MonoGame's own threshold.

## Consequences

- A project binds Enter, Z, A and Start to one action, and the stick to the directions with its own dead zone, in data.
- Existing `.buttonsMapping` files load, behave and save as before. An engine without this record ignores `additional_bindings` (it reads the keys it knows), so an older engine silently loses the extra bindings: a project relying on them needs this engine.
- `InputMapping` gains public members (the bindings and a way to add one); no member changes.
- No hysteresis on the threshold of a half axis (open point O2): a stick resting exactly on the threshold may flicker, which the repeat timer then restarts.

See also: ADR-0080, ADR-0081, ADR-0337.

# ADR-0338: A half axis is released below a lower threshold than the one it is pressed at

- **Status**: Accepted
- **Date**: 2026-12-22
- **Source**: this chantier: [ui-transitions-and-input-actions-tasks.md](../tasks/ui-transitions-and-input-actions-tasks.md), open point O2 and task T1.3 (author decision, 2026-12-22). Amends ADR-0336.

## Context

Facts of the code at `3237decb3`:

- A half axis of `additional_bindings` (ADR-0336) is held while the value of its axis, negated when `invert` is true, is at or above `dead_zone` (`InputBinding.IsHeldAt`). It is released below the same value.
- A stick resting on that threshold, or shaking around it, presses and releases the binding on consecutive frames: in a menu, each new press moves the focus once more.
- The UI reader keeps the held state of every binding from one frame to the next (`UINavigationInput`); the gameplay reader (`InputMapping.Update`) does not.

How Unity does it, read in its documentation and source: `InputSettings.defaultButtonPressPoint` (0.5 by default) is the value at which a button is pressed, and `InputSettings.buttonReleaseThreshold` is "the percentage of defaultButtonPressPoint at which a button that was pressed is considered released again", there to "avoid flickering around the button press point". Its source declares `m_ButtonReleaseThreshold = 0.75f` (`Packages/com.unity.inputsystem/InputSystem/Runtime/InputSettings.cs`, `develop` branch, read 2026-12-22); the documentation page does not state that default.

## Decision

- **An optional number `release_threshold` on a half axis**, a fraction of its `dead_zone`, greater than 0 and at most 1:

  ```json
  { "analog_axis": "LeftStickY", "invert": true, "dead_zone": 0.5, "release_threshold": 0.75 }
  ```

  A released half axis is pressed at or above `dead_zone`. A held one stays held at or above `dead_zone` times `release_threshold` (`InputBinding.ReleasePoint`) and is released below it. 1 releases it below `dead_zone`, the former behaviour.
- **Default 0.75**, the value of Unity's source default for the same setting (`InputBinding.DefaultReleaseThreshold`).
- **Written back only when it is not the default**, so a binding written before this record saves as it was. A value that is not a number, or out of range, fails the load with a message that names the entry, the index and the key.
- **Both readers apply it.** The UI reader uses the held state it already keeps, an input ignored until released included. The gameplay reader keeps one held state per additional binding and now reads every binding every update, even when the entry is already pressed.

## Consequences

- A stick resting near the threshold no longer moves the focus again and again. Without `release_threshold`, a half axis is now released below 0.75 times `dead_zone` rather than below `dead_zone`: half axes exist only since ADR-0336, on the same branch.
- One threshold pair per binding: there is no project-wide setting like Unity's.
- The key buttons are digital and have no threshold: the key changes nothing for them, and is not read on them.
- Proved on injected axis values only: no real gamepad was tried.

See also: ADR-0080, ADR-0336.

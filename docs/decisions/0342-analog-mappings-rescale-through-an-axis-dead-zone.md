# ADR-0342: Analog mappings rescale through an axis dead zone

- **Status**: Accepted
- **Date**: 2026-12-22
- **Source**: this chantier: [seconds-fades-mask-transitions-and-cutscene-signals-tasks.md](../tasks/seconds-fades-mask-transitions-and-cutscene-signals-tasks.md), branch `chantier/seconds-fades-mask-transitions-and-cutscene-signals` (points P1 to P18 approved by the author with their recommendations on 2026-12-22), points P13, P14 and P15. The implementation waits for the `additional_bindings` task of the plan `docs/tasks/ui-transitions-and-input-actions-tasks.md` (its T1.1) to be merged into `main`.

## Context

- `InputMapping.DeadZone` (key `dead_zone`, 0.75 by default) is only a press threshold: `Pressed = valueRaw >= DeadZone`, and `Value` stays the raw value after `Invert` (`CasaEngine/Framework/Input/InputMapping.cs`).
- An analog mapping reads one axis (`AnalogAxis`: `MouseX`, `MouseY`, `MouseWheel`, `LeftStickX`, `LeftStickY`, `RightStickX`, `RightStickY`, `Triggers`). The gamepad is read with MonoGame's fixed `GamePadDeadZone.IndependentAxes` (`CasaEngine/Engine/Input/GamePad.cs`). Nothing in the engine rescales a value past a dead zone.

How modern engines do it: Unity's Input System has the processors `AxisDeadzone` (one float) and `StickDeadzone` (a Vector2, radial) with `min` and `max`: below `min` the value is 0, above `max` it is 1, in between it is rescaled to 0..1. Unreal's Enhanced Input has a Dead Zone modifier with `LowerThreshold`, `UpperThreshold` and an `Axial` or `Radial` type, rescaled between the thresholds. Godot gives each action a `deadzone` and applies a circular dead zone to a vector in `Input.get_vector`. All separate a continuous rescaling, axial or radial, from the press threshold of a digital action.

## Decision

- **Key (P13).** An analog entry of a mapping gains the optional object `axis_dead_zone`: `{ "shape": "Radial" | "Axial", "lower": 0.2, "upper": 1.0 }`, with `0 <= lower < upper <= 1`. Axial: `sign(v) * saturate((|v| - lower) / (upper - lower))`. Radial: the length of the whole stick (the partner axis of the same gamepad) is rescaled the same way, the direction is kept, and the component of the mapping's axis is returned. It is refused at load, with the entry's name and the faulty key, on `MouseX`, `MouseY` and `MouseWheel`, and `Triggers` accepts `Axial` only. The file writes the object only when it is set.
- **Raw stick (P14).** The gamepad also keeps a state read with `GamePadDeadZone.None`, used only by an entry that has `axis_dead_zone`, so that MonoGame's own dead zone does not add to it. Entries without the key keep reading `IndependentAxes`.
- **Order (P15).** Raw value, then `axis_dead_zone`, then `invert`, then the press threshold `dead_zone`. The same order applies to a half-axis of `additional_bindings`. The key `dead_zone` keeps its name and meaning (a press threshold); the documentation says so.

## Consequences

- An entry without `axis_dead_zone` reads, saves and behaves exactly as before.
- The cost of a second gamepad read per update is measured when it is implemented; if it is not negligible, the raw state is read only when an entry asks for it.
- Deferred: a 2D (vector) action type, a hysteresis of the press threshold, an editor for mappings.

## Fixed while building it (2026-12-22)

- The `additional_bindings` task of the other plan, with the release threshold of a half axis (ADR-0338), was merged into `main` and `main` merged into this branch, so both landed here.
- **Raw state read on demand.** `GamePad.RawState` is read with `GamePadDeadZone.None` the first time it is asked for after an update, by the same provider, once per update; a pad already read with `None` gives its state with no second read. The second read was not measured: a game whose mappings do not ask for it does not pay it.
- **With `release_threshold` (ADR-0338).** A half axis with `axis_dead_zone` reads the raw axis, rescales it, applies `invert`, then compares the result with `dead_zone` to press and with `dead_zone * release_threshold` to release. Both thresholds apply to the rescaled value.
- **Where the key is refused.** On an entry whose `button_behavior` is not `AnalogInput`, and on a key or button binding of `additional_bindings`. In code, `InputBinding.ForHalfAxis` gains an overload with the dead zone; `AxisDeadZone` and `AxisDeadZoneShape` live in `CasaEngine.Framework.Input`.

See also: ADR-0340, ADR-0343, ADR-0344.

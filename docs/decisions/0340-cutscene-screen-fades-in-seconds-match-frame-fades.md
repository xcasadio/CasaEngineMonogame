# ADR-0340: Cutscene screen fades in seconds match frame fades

- **Status**: Accepted
- **Date**: 2026-12-22
- **Source**: this chantier: [seconds-fades-mask-transitions-and-cutscene-signals-tasks.md](../tasks/seconds-fades-mask-transitions-and-cutscene-signals-tasks.md), branch `chantier/seconds-fades-mask-transitions-and-cutscene-signals` (points P1 to P18 approved by the author with their recommendations on 2026-12-22), points P1, P2 and P3. Extends ADR-0088 and ADR-0172.

## Context

- The cutscene action `FadeScreen` has `r`, `g`, `b`, `duration_seconds` and `blend_mode` (`CasaEngine/Framework/Cutscenes/FadeScreenCutsceneActionData.cs`). It ramps from the colour the service holds when the action is reached, always opaque (the R/G/B overload of `ScreenEffectService.StartFade`), does not touch the layer, starts its ramp one update after the action is reached (ADR-0088) and ends on its own counter of `CoroutineUpdateContext.DeltaTime`, while the service advances on `ElapsedGameTime` (`ScreenEffectComponent.cs:102`).
- `FadeScreenFrames` has an explicit `from` and `to` colour with alpha, a `layer`, a `blend_mode` and a wipe (`wipe_edge`, `wipe_from`, `wipe_to`, ADR-0172), counted in game updates. The ramp in seconds of `ScreenEffectService` resets the coverage to 1: no wipe exists in seconds.
- Data-driven screens already read `from` and `to` as `[r, g, b]` or `[r, g, b, a]` for `fade_screen` (ADR-0081).

How modern engines do it: Unreal's `APlayerCameraManager::StartCameraFade(FromAlpha, ToAlpha, Duration, Color, ...)` takes a duration in seconds and an explicit start and end alpha; Unity has no built-in screen fade and animates a full-screen `Image` on a high-order `Canvas` in seconds; Godot animates a full-screen `ColorRect` on a `CanvasLayer`, whose `layer` puts it above or below the interface, with a `Tween`. All three give an explicit start and end colour and alpha, a duration in seconds and a draw order.

## Decision

- **Service (additive).** `ScreenEffectService` gains `StartFade(fromR, fromG, fromB, fromA, toR, toG, toB, toA, float durationSeconds, SpriteBlendMode blend, ScreenWipeEdge edge, float fromCoverage, float toCoverage)`: the wipe of ADR-0172 ramped over seconds, with the validation of the frame overload (`ArgumentOutOfRangeException` for an undefined edge or a coverage outside 0..1 or NaN). The coverage follows the progress of the ramp, without rounding, and the arrival sets the exact target. It also gains `RampSerial`, an integer incremented by every `StartFade`, `StartFadeFrames`, `SetOverlay` and `Clear`, so that a caller knows whether the ramp it started is still the current one. The existing overloads do not change.
- **Explicit form of `FadeScreen` (P1).** `FadeScreen` gains optional keys, the same as `FadeScreenFrames` and `fade_screen`: `from` and `to` (`[r, g, b]` or `[r, g, b, a]`, integers 0 to 255), `layer` (`BelowUI` or `AboveUI`), `wipe_edge`, `wipe_from` and `wipe_to`. An action that has any of these keys is in the explicit form: `from` and `to` are then required, `layer` defaults to `BelowUI`, the wipe keys follow the rules of ADR-0172, and `r`, `g` or `b` together with these keys is a validation error. An action with none of them is the colour-only form, read, written and played exactly as before.
- **Start of the ramp (P2).** The explicit form sets the layer and starts the ramp during the update in which the action is reached, as `FadeScreenFrames` does, so the first value drawn belongs to the ramp and the result does not depend on a previous fade. The colour-only form keeps its start one update later.
- **End of the action (P3).** The explicit form ends when the service's ramp it started has reached its target, or when the service's `RampSerial` shows that another ramp or overlay replaced it. It keeps no clock of its own: the clock that draws is the clock that decides. A duration of zero applies the target at once and ends the action in the same update.
- **Game-driven clock.** Like the colour-only form, the explicit form is refused on a director whose clock the game advances (ADR-0304), because the service ramps on the world's updates.

## Consequences

- A cutscene can fade in seconds above the interface, from and to an explicit colour and alpha, with a wipe: everything `FadeScreenFrames` does, in the unit of a modern engine. This is the replacement ADR-0341 points to.
- Existing `.cutscene` files read, save and play as before. An engine without this record ignores the new keys (its loader reads only `r`, `g`, `b`, `duration_seconds` and `blend_mode`) and plays the colour-only form with `r`, `g`, `b` at their default of 0.
- The explicit form and the colour-only form differ in when the ramp starts (P2); the documentation says so.
- Deferred: `fade_screen` of data-driven screens gains no new key here.

See also: ADR-0081, ADR-0088, ADR-0172, ADR-0304, ADR-0341, ADR-0343.

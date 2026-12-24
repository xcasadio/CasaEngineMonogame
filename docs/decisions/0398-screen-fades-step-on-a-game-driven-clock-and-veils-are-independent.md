# ADR-0398: Screen fades step on a game-driven clock, and screen veils are independent

- **Status**: Proposed
- **Date**: 2026-12-24
- **Source**: this chantier: `openspec/changes/add-screen-veils-and-stepped-fades/design.md` (decisions 1 to 6). Completes [ADR-0304](0304-cutscene-directors-may-run-on-a-clock-the-game-advances.md) P4.

## Context

- A cutscene director whose clock the game advances refuses `FadeScreen`, because the screen effect service ramps the fade on the updates of the world (`CutsceneDirector.GetWorldTimeReason`).
- `FadeScreen` already has seconds, blend, layer, order, wipe and gradient picture ([ADR-0340](0340-cutscene-screen-fades-in-seconds-match-frame-fades.md), [ADR-0343](0343-screen-fades-can-reveal-through-a-mask-texture.md), [ADR-0391](0391-a-views-screen-space-layers-are-drawn-in-an-explicit-order.md)).
- `ScreenEffectService` holds one overlay. A flash over a held veil cannot be drawn.
- An unmerged branch, `chantier/screen-fade-game-clock`, solved the first point before durations moved to seconds ([ADR-0392](0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md)). Its record was numbered 0361 there; this one replaces it.

Unreal evaluates a fade track at the time of its sequence; a manually advanced Unity `PlayableDirector` and a manually advanced Godot `AnimationPlayer` do the same.

## Decision

- **D1. Same action, evaluated.** On a game-driven clock, `FadeScreen` poses the value of each step on the service instead of starting a ramp. The `.cutscene` format and the director of the world do not change.
- **D2. Steps.** F is 0 for a duration of zero, otherwise `StepsFor(duration_seconds)`. Step k of the action poses k / F, step F the exact target, and the next action runs on step F + 1. F = 0 poses the target and the next action runs on the same step. The first step sets the order, then the layer. This is the contract of the director of the world, kept: a fade reaches its target one step before a gesture or an effect key of the same duration, and its `from` value is never drawn.
- **D3. Pose at a progress.** `ScreenEffectService.PoseFade` poses a value at a normalized progress, with the rounding of `Update`. It has overloads for the wipe and for the gradient picture.
- **D4. Between steps nothing moves**, whatever the drawing rate. The fade is drawn as posed, without render interpolation.
- **D5. Stop.** When a play ends, fails, is stopped or replaced, or the world is cleared, `RaiseEnded` poses the target of each unfinished fade at once. Without a screen effect service the action still lasts its steps.
- **D6. Independent veils.** The service holds any number of `ScreenVeil` objects next to its main overlay, each with its world, colour, opacity, blend, layer and order. A veil is drawn in screen space in every view of its world, under any camera, and in no other view; the main overlay stays on the active view. A veil at the default order does not change how the main overlay is drawn. Veils of the same order share one registered layer and draw in creation order. The opacity weighs the effect of the veil in the three blends: the additive and subtractive ones ignore the alpha, so the colour is multiplied by the opacity.
- **D7. `screen_veil` element.** A `.vfx` effect takes a `screen_veil` element with `color`, `opacity` and `visible` tracks. Repeated flashes and held veils are keys. The veil goes away with its element.
- **D8. Render time.** A `screen_veil` follows [ADR-0378](0378-visual-effects-drawn-at-the-render-time-of-their-clock.md): it is drawn by step on the render clock of its director, without an anchor.

Rejected: a gradient picture on a veil (`FadeScreen` has it, and no need asks for it on an effect); veils on the active view only (an effect of a sleeping world would cover another world); merging the paused branch (it would bring back a removed action and a record under a number now taken); a named channel on `FadeScreen` (one action per flash where keys are enough); a `finally` that poses the target (a stopped coroutine is disposed only at the next update of its manager).

## Consequences

- One cutscene asset works on both kinds of clock.
- A flash that must match an interpolated character is written as a `screen_veil`; a `FadeScreen` is drawn one step ahead of that character.
- `FadeScreen` is for a transition whose state outlives the cutscene; `screen_veil` is for a veil that belongs to an effect.
- The main overlay stays active on its target after a fade, as before. Several directors that pose it are not arbitrated: the last pose wins.
- A step made after `ScreenEffectComponent.Update` is drawn one frame later below the interface.
- Files that use the new element need the next `.vfx` version; other files keep their bytes.
- Each veil costs a full-view fill; a veil with no opacity is not drawn.

# ADR-0348: The dialogue box opens and closes with an animation in seconds

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: this chantier: [openspec/changes/add-world-anchored-dialogue-and-screen-input-policy](../../openspec/changes/add-world-anchored-dialogue-and-screen-input-policy/design.md), branch `chantier/world-dialogue-mesh-flipbook-bone-attachment` (Q1 to Q6 of `proposal.md` approved by the author with their recommendations on 2026-12-23), design decision 6 (Q4 (a)).

## Context

- MGUI animates an element in seconds (`UIAnimateExtensions`, `Opacity`, `RenderTransform.Scale`, named curves of `UIEasing`), on the animation manager of its desktop; data-driven screens use it (ADR-0334).
- The dialogue box opens and closes at once.

How modern engines do it: Unreal plays a widget animation (`PlayAnimation`) and waits for its end; Godot runs a `Tween` on `scale` and `modulate:a` and waits for its `finished` signal; Unity tweens `localScale` and `CanvasGroup.alpha`.

## Decision

- `DialogueScreen.OpenAnimation` and `CloseAnimation` (`DialogueWindowAnimation`: `DurationSeconds`, `Scale`, `Opacity`, `Easing`, a name of `UIEasing`), set by code (Q4 (a)); null by default: no animation, as before this record.
- Opening goes from those values to full scale and opacity about the pivot of the box (the anchored point, or the middle of the bottom edge); the reveal starts at its end. `Close()` plays the closing animation, from full to those values, and asks to close only at its end; without a closing animation it asks at once.
- An unknown curve name is refused when the animation is set (`ArgumentException`).
- While it opens or closes, the box suspends the navigation of the UI (ADR-0349) unless `SuspendNavigationWhileAnimating` is false (true by default).

## Consequences

- A box grows in and fades out in seconds, whatever the update rate.
- Keys of the `.uiscreen` envelope for these animations are deferred (Q4 (b)).

See also: ADR-0345, ADR-0349.

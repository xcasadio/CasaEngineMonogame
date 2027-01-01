# ADR-0579: Root motion goes on across the loop, and a layer raises the events of its clip

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: `openspec/changes/repair-animation-and-layer-playback/design.md` (D1, D2), approved by the author on 2026-12-31; S14-D24 and S14-D26 of `docs/audits/retrodoc-defects-status.md`

## Context

`AnimationController` measured the root motion as the difference between the root of the output pose at two steps. On the step
that wrapped a looping clip, this took the character back to where the clip began (S14-D24). In a fade, it also turned the gap
between the positions of the two clips into a move. Only the current state dispatched its events: a clip played in a layer was
silent (S14-D26).

## Decision

- **Root motion of a turn.** A step that leaves a turn of a looping clip is: previous position to the end of the clip, the whole
  turns, start of the clip to the current position. The rotation is composed in the same order. The root is read from the clip and
  held at its end past the last key, so the interval a longer loop period adds gives no move. Backward playback is symmetric.
- **Fades.** In a cross-fade or an inertialized transition each state gives its own move and the weight of the fade mixes them. The
  gap between the two clips is not a move.
- **Facing of a clip.** The clip of a state takes the rotation its root has at time 0 as facing forward. The clip of a graph node
  takes the rotation at the time the node has at `PlayGraph`, or when it joins the playing graph: the character looks forward at
  that moment (ADR-0495). A time set on a node later does not change it. After a fade a clip moves the character as when it is
  played. The difference of posture between the two clips is lost: it does not turn
  the character, as `Play` does not turn it.
- **Events.** The move of a step is read before its events are raised: a handler that starts a fade does not change it. After
  `Play`, `PlayGraph`, `Stop` or `Seek` from a handler, the step gives no move.
- **Layers.** After the layers advance, each active layer raises the events of its clip through `AnimationEventTriggered`, so its
  sounds play through the same reader: current state first, then the layers by number. A layer of zero weight, disabled or paused
  raises nothing.

This replaces the part of [ADR-0495](0495-a-root-motion-delta-is-given-in-the-frame-of-the-character.md) that said the character
has the path of the pose read without extraction over a loop, a cross-fade and an inertialized transition. The rest of ADR-0495,
the frame a delta is given in and how to apply it, is unchanged.

## Consequences

- **The result changes for a game that reads root motion**: no jump back at a loop, and during a fade the character no longer
  slides towards the root position of the incoming clip.
- **A clip with a sound, played in a layer, is now heard**, and its events reach the gameplay handlers. A layer sound can double a
  sound of the body: the content decides.
- When a layer writes the root joint (mask weight above zero there), the move is still measured on the output pose, loop wrap
  included: mixing the root motion of a layer is out of scope. An additive layer whose clip has no track for the root does not
  write it.
- **Limits of the facing in a graph** (not corrected). The character turns by the rotation of each clip weighted by its blend weight,
  so blending in and out of a clip whose root turns or sways leaves it turned: with an idle and a walk whose root sways by 5
  degrees, eight round trips (0.2 s ramps) left the facing up to 5.7 degrees off and the heading of a walk up to 8.4 degrees off.
  Measured on the output pose, as before this decision, both stay at 0 (the loop wrap aside). A constant difference of rotation
  between two clips gives no drift. Holding the facing of a clip node again each time its weight leaves zero was tried and not
  kept: the heading stayed up to 3.5 degrees off and the facing did not change.
- A clip node that leaves a playing graph keeps its held facing: if it comes back, it takes the old value, and the values stay
  until the next `PlayGraph`, `Play` or `Stop`.
- Events are made for backward playback too (added 2027-01-01): when the time goes back, the current state and the layers
  raise the events it crosses, in the reverse order, once per turn, on the interval closed at the new time and open at the old one.
- `PreserveRootTranslationVelocity` acts on the pose only: the move is the mix of the moves of both states.

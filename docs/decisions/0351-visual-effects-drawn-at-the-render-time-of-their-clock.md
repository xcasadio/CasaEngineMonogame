# ADR-0351: Visual effects drawn at the render time of their clock

- **Status**: Proposed
- **Date**: 2026-12-20
- **Source**: this chantier: [plan](../tasks/vfx-render-clock-tasks.md), D1 to D12

## Context

A skinned body driven by a fixed-step logic and attached to a `RenderInterpolationClock` is drawn one step late, between its two last committed steps ([ADR-0323](0323-logic-steps-are-drawn-interpolated.md)). A `.vfx` effect ([ADR-0324](0324-visual-effect-assets.md)) played by a director on a game-driven clock was drawn at its last logic state: an element anchored on such a body appeared one step before the pose it came from (an impact anchored on a target drawn next to the target's previous pose, a puff taken under a foot drawn ahead of the drawn foot). The host can attach its bodies to a clock itself and leave its directors without one, so the director of the effect often has no clock; only the anchored entity has one.

Unity interpolates a `Rigidbody` one physics update late, Godot interpolates the nodes of a scene between two physics ticks, and Unreal orders ticks by prerequisites; none of the three documents a rule for an effect carried by an interpolated body (see the plan, "Modern equivalent").

## Decision

- **Rule.** What the logic drives is drawn at the render time of its clock, effects included. A mesh or particles element of an effect played by a director on a game-driven clock (`IsManualClock`) whose anchor resolves a render clock is drawn on that clock. Its logic (dates, events, traces, `StepIndex`, `ElapsedSeconds`, `IsEnded`, `EffectCount`, `IsEffectPlaying`) does not change. There is no option per director: the rule applies whenever a clock is resolved.
- **Resolution of the clock**, once per element, when the effect starts. Only the effective anchor of the element decides; a `velocity_frame` does not count.
  - An entity (with or without `child_path`, with or without a bone): the clock of its root, else the first one found up its parent components and the roots of its parent entities (the rule of the camera sources, `SharesRenderClock`), else the clock of the director.
  - A fixed position: the clock of the director.
  - Several targets: their common clock when they all share it; otherwise the clock of the director, with one warning for the element.
  - No clock found: the element is drawn as before. A clock that the host attaches after the start is not taken. An effect of a director the world advances never changes.
- **Drawing.** The root of the element is attached to the clock and its transform (position, orientation, scale) is interpolated like the bodies' (`LocalTransformRenderState`). Its visibility (start, end, `visible` track) and the values of its `StaticModelEffectDraw` are drawn by step: the element keeps a state before (P) and after (L) the last commit. At every commit that is not at the same instant as the previous one, P takes the former L whatever the `fromAlpha` of the commit, and L takes the logic state; a commit at the same instant keeps P. Inside the render scope, L is drawn once `Alpha` reaches 1 and P until then; outside the scope, the logic state (a hidden or ended element is not drawn). The draw of the model and of the particles always reads the state of the element, never `Entity.IsVisible`.
- **Appearance.** An element born at step k is drawn from the commit after it, or from `Alpha >= 1` after the commit of k: it appears with the pose k of the body. Its root is reset at its birth, so it does not glide from where it waited.
- **Disappearance.** An element whose logic ends at step e stays drawn until the commit after e: its entity lives one more commit, without logic. An element of one step is drawn one whole interval. The elements of a play that ends `Completed` are released the same way, as the roots a director attached are (`_renderDetachPending`), even when an `Ended` handler starts another play. Immediate, as before: `VisualEffectRuntime.Stop`, `StopEffect`, `StopEffects`, a play `Stopped` or `Failed`, a replaced play, `ReleaseCutsceneDirector` and `World.Clear`.
- **Mechanism.** An element whose logic ended waits in a list of its director, apart from the effects, whose capacity is reserved when an effect starts. It notes the `CommitCount` of its clock at its end and is released at the first `Step` of the director at which the count grew by two (the first commit draws the step before the end, the second the end itself), or at which its clock, registered in the world at the end of the element, has left `RenderInterpolationClocks`. The test is O(n) and allocates nothing.
- **Host contract.** Commit the clock after the steps and the effect starts of the frame. An effect started after the commit appears one commit later.

## Consequences

- An effect anchored on an interpolated body is drawn with the pose it comes from; the impact that starts with the reaction of its target appears with the first key of that reaction.
- **Observable change.** For an element drawn on a clock, `Entity.IsVisible` stays true from its birth to its release and no longer reflects the visibility of the logic, which goes through the state of the element. The entity "Effect '…' element n" stays in `World.Entities` (and enabled) until its release, one commit after the end of its logic.
- **Limits.** The scale of the root is interpolated with its position and orientation. If the host stops stepping the director, a waiting element stays until one of the immediate releases. A clock never registered in the world is only released by its commits. Bounds and culling stay on the logic, at most one step from what is drawn.
- **Rejected option: reading the drawn joint** ([ADR-0342](0342-read-joints-and-camera-tracks-at-render-time.md), `TryGetDrawnJoint`). An anchor with `follow: false` is fixed at its birth, at the logic pose; reading it at the render time would move the effect without delaying it, and it would still appear one step early. What is needed is to draw the state of the effect at the same commit as the body.
- The editor preview creates its directors without a render clock: it does not change. The `.vfx`, `.particle` and `.cutscene` formats do not change.

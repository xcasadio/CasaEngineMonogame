# ADR-0159: A skinned mesh component chooses looping, keeps its playback speed and signals the end of an animation

- **Status**: Proposed
- **Date**: 2026-11-23
- **Source**: this chantier: `ai-agent/tasks/skinned-vertex-colour-step-animation-tasks.md` (arbitrations P8, P9 and P10, tasks T2.4 and T2.5)

## Context

A character that plays a one-shot animation then returns to a loop needs to choose looping per play, to keep a speed from one animation to the next, and to know when an animation ends. Verified on the code before the work:

- `AnimationController.Play` and `CrossFade` already take `loop` and `speed`, but `SkinnedMeshAnimationRuntime.PlayAnimation` played in a loop at speed 1 and `CrossFadeToAnimation` forced `loop: true`; the component relayed the same.
- The speed was stored nowhere: `AnimationPlaybackSpeed` read and wrote the speed of the current state, so it was lost at each `Play`, at `Stop` and when the component recreated its runtime, and a value set before the runtime existed was ignored.
- At the end of a non-looping clip the state keeps its last pose and `IsPlaying` becomes false, with no event. The only event was `AnimationEventTriggered`, which returns early for a clip without an event track. The 2D animation names its events `AnimationFinished` and `AnimationLooped` and does not raise them when the execution policy forbids game notifications (`GameplayExecutionPolicy.RaiseGameplayNotifications`).
- The component exposed the current time but not the index of the current clip.

## Decision

- **Overloads, existing signatures untouched.** On `SkinnedMeshAnimationRuntime` and `SkinnedMeshComponent`: `PlayAnimation(int, bool loop)`, `PlayAnimation(string, bool loop)`, `CrossFadeToAnimation(int, float, bool loop)` and `CrossFadeToAnimation(int, float, AnimationCrossFadeSettings, bool loop)`. The existing methods call them with `loop: true`. A non-looping animation holds its last pose and `IsAnimationPlaying` becomes false.
- **The playback speed is a value kept by the component** (1 by default). It is retained when set before the runtime exists, applied after every play and cross-fade, survives `StopAnimation` and the recreation of the runtime, and is copied by the copy constructor. Setting it during a play changes that animation's speed. It is not serialized.
- **Two signals**, named as in 2D, on `AnimationController`, `SkinnedMeshAnimationRuntime` and `SkinnedMeshComponent`, of type `Action<AnimationClip>`:
  - `AnimationFinished`: once, when a non-looping current state reaches its end. The detection follows time, not `IsPlaying`: the duration when playing forward, time 0 when playing backward, the first update for a non-looping clip of zero duration. It is raised for a clip without events and when the end is reached through `Advance`.
  - `AnimationLooped`: once per turn, counted by `LoopPeriodSeconds` in both directions, several times when one step covers several turns.
  - A zero speed raises nothing. A state that has signalled does not signal again, even after `Seek` and `Resume`: only a new play arms it again (`AnimationState` has two `internal` members for this, `EndReached` and `EndSignalled`).
  - They concern the current state only, not the layers or the graph. A cross-fade target that is finished before its promotion signals `AnimationFinished` at its promotion.
  - They are raised last in `Update` and `Advance`, once the state is stable, so a handler can start another animation without being overwritten by the promotion. No closure, no per-frame subscription, no allocation.
  - On the component they follow the execution policy (`RaiseGameplayNotifications`), as in 2D; with no world or no policy they are raised. On the controller and the runtime they are not filtered.
- **`SkinnedMeshComponent.CurrentAnimationIndex`** (read only): the index in `AnimationClips` of the clip of the current state, or -1 when none is current (never played, stopped, animation graph). During a cross-fade it is the clip being faded out until the target is promoted. `SkinnedMeshAnimationRuntime.CurrentPlayingAnimationIndex` is unchanged.

## Consequences

- A game can play an animation once, hold its last pose, and go back to a loop from `AnimationFinished`.
- Behaviour changes of the component: the speed now persists across plays (code that relied on the reset to 1 would change; no code of the repository does), the copy constructor copies it, and the two new events are filtered by the execution policy. The existing `AnimationEventTriggered` is not filtered and does not change.
- Known limits: if two entries of `AnimationClips` are the same clip instance, `CurrentAnimationIndex` is the first one. A non-looping state whose time was placed outside [0, duration] by `Seek` and then advanced away from the boundary stops without a signal (existing `AnimationState` behaviour). A handler of `AnimationLooped` that starts another animation during a burst of several turns still receives the remaining turns of the old clip.
- Tests: controller (one test per rule), runtime relay, component (speed, loop, current index, relay, execution policy, handler that starts an animation) and a measurement of 0 allocated bytes over 100 updates with subscribers.

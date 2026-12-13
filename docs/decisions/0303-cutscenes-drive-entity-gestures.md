# ADR-0303: Cutscenes drive entity gestures

- **Status**: Accepted (P6 no-follow superseded in part by ADR-0315)
- **Date**: 2026-12-11
- **Source**: this chantier: `docs/tasks/archive/sequence-entity-gestures-tasks.md` (decisions D1 to D5, choices P1 to P8 approved by the author on 2026-12-11)

## Context

ADR-0302 lets one cutscene asset be played by different actors (roles), several times at once, and tell the game when something happens (`Event`). A reusable action sequence, like an attack, also needs the actor to move. It plays a skeletal clip, turns toward its target, approaches it to a distance, steps back, returns to its start pose, and plays a sound where it stands. Modern engines do this with Anim Montages and "Move To" or "Rotate To" tasks (Unreal), animation and transform tracks (Unity Timeline), and the AnimationPlayer (Godot).

Facts of the code at `c6e1ad2d4`:

- `SkinnedMeshComponent` plays clips by name or index, cross-fades by index, stops, pauses and seeks. It raises `AnimationFinished` once when a non-looping clip ends (`AnimationController.cs:504-510`). No counter tells a caller that someone else has replaced its clip. During a cross-fade, `CurrentAnimationIndex` still returns the outgoing clip (`SkinnedMeshComponent.cs:215-243`).
- Cutscene `PlaySound` plays without a position (`CutsceneActionCoroutineFactory.cs:633-651`). `AudioService.PlaySoundAt` exists and plays a non-spatial asset like `PlaySound` (`AudioService.cs:681`).
- Three systems write an entity's transform:
  - a dynamic physics body copies its pose to its parent at each update (`PhysicsBaseComponent.cs:196-207`), while a kinematic body follows the scene (`:190-194`);
  - a `CharacterControllerComponent` writes `Position` (`CharacterControllerComponent.cs:1168`), and on a walk mesh also `Orientation` (`CharacterControllerComponent.WalkMesh.cs:356-375`);
  - the root-motion bridge writes `Orientation` (`CharacterControllerRootMotionBridgeComponent.cs:93`).
- No cutscene action sets the transform of an arbitrary entity. `MoveTo` and `NavigateTo` go through a character controller or a navigation agent.

## Decision

- **D1. Generic actions.** The gestures are cutscene actions. Like the others, they target an entity by name or by `$role` (ADR-0302). The game reacts through `Event`.
- **D2. Additive.** Existing formats, APIs and behaviours do not change. `PlaySound` without `entity` plays as before.
- **D3. Units.** Seconds, world meters, and degrees for angles written in the asset.
- **D4. Exact end.** An interpolated gesture follows the play clock and sets the exact final value when it ends.
- **D5. Space and clock.** Gestures compute in world space and write the pose of the entity's root component. The play clock (`PlayElapsedSeconds`) is advanced after the coroutines, so an interpolated gesture lags one update behind `Wait`.
- **PlayClip (P1, P2).**
  - Fields: `entity`, `clip`, `loop` (false), `wait` (`"end"` or `"none"`, default `"end"`), `hold` (false), `speed` (1), `fade_seconds` (0).
  - The clip is played by the entity's root `SkinnedMeshComponent`, or else by the first one found. If the component or the clip is missing, the action fails and names both.
  - `wait: "end"` with `loop: true` is refused by the validator.
  - `wait: "end"` never blocks the play. `SkinnedMeshComponent.AnimationPlayGeneration`, a new counter, rises on each `PlayAnimation`, `CrossFadeToAnimation`, `PlayAnimationGraph`, `StopAnimation` and `PauseAnimation` call, and on each change of `AnimationPlaybackSpeed` to another value. The action records the counter after its own call. Any other value means another caller took the component, and the action ends. If the entity leaves the world, the action fails.
  - A stopped play leaves the clip running, as `MoveSprite` leaves its sprite.
- **FaceEntity (P4).**
  - Fields: `entity`, `toward`, `seconds` (0), `yaw_offset_degrees` (0).
  - The entity turns about the world's vertical axis, so that its `Forward` (−Z local), turned by the offset, points at `toward`. It takes the shortest way.
- **Play parameters and MoveRelative (P3).**
  - `CutsceneDirector.Play(asset, roles, parameters)` also takes named numbers, `IReadOnlyDictionary<string, float>`, which are copied like the bindings and do not outlive their play.
  - `MoveRelative` fields: `entity`, `toward`, `stop_distance`, `stop_distance_add` (the name of a parameter, optional), `seconds`, `keep_height` (true).
  - It moves the entity in a straight line toward the point at the stop distance from `toward`.
  - A named parameter that is not given makes the play `Invalid`, with a message that names it.
- **MoveBy and RestoreTransform (P5).**
  - `MoveBy { entity, offset, seconds }` moves the entity by an offset expressed in its own frame at the start of the action.
  - `RestoreTransform { entity, position, rotation, seconds }` returns an entity bound to a role to the **local** pose of its root component at `Play`. `Play` records that pose for each bound role. The validator refuses a plain name, and refuses an action where both flags are false.
- **PlaySound on an entity (P6).** An optional `entity` field, saved only when given. With it, the sound is played by `PlaySoundAt` at the entity's position when the sound starts. The sound does not follow the entity.
- **Who drives the transform (P8).** A transform gesture (`FaceEntity`, `MoveRelative`, `MoveBy`, `RestoreTransform`) fails when it starts if the entity has a dynamic physics body or a `CharacterControllerComponent`. The failure names the entity and the reason. A kinematic body follows the scene, so a gesture may move it. `PlayClip` neither enables nor consumes root motion.
- **Editor (P7).**
  - The four transform gestures have a declared duration (`seconds`), which can be resized on the timeline (ADR-0280).
  - `PlayClip` shows the clip's duration divided by its speed, when the preview world has the clip for that entity. Otherwise its duration is measured, as it is today.

## Consequences

- Existing files load, play and save as before. A file that uses a gesture, or `PlaySound.entity`, is refused by an older engine.
- An entity driven by physics or by a character controller cannot be moved by a gesture. Suspending a controller during a gesture would be a separate change.
- Two plays that animate the same entity are not arbitrated. With `wait: "end"`, the last caller wins and the other action ends.
- A gesture interpolated over the play clock lags `Wait` by one update.
- Per-role timeline rows, resizing a clip to change its speed, and preview bindings in a demonstration world remain editor work for later.

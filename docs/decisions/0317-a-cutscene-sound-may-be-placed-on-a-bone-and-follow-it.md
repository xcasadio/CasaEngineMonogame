# ADR-0317: A cutscene sound may be placed on a bone of its entity, and may follow it

- **Status**: Proposed. Amended by ADR-0419 (a held sound stops with its entity)
- **Date**: 2026-12-13
- **Source**: this chantier: `docs/tasks/cutscene-sound-bone-tasks.md` (choices P1 to P5, option (a) each, approved by the author on 2026-12-13)

## Context

ADR-0303 P6 gave the cutscene action `PlaySound` an optional `entity`: the sound starts at the world position of the entity's root component when the action starts, and it does not follow the entity afterwards.

A skinned model often moves its body through the bones of a clip while its entity's root stays in place: an attack that steps toward its target is one. A sound placed at the root is then heard where the body no longer is.

Facts of the code at `37298d319`:

- `TryGetSoundPosition` reads `AudioScenePose.GetWorldPosition(entity.RootComponent)` when the action starts (`CutsceneActionCoroutineFactory.cs:1040-1059`). `PlaySoundAt` in the factory drops the voice handle that `AudioService.PlaySoundAt` returns (`:1019-1034`).
- `PlayClip` finds the mesh of an entity as `entity.RootComponent as SkinnedMeshComponent ?? entity.GetComponent<SkinnedMeshComponent>()` (`:1259`).
- `SkinnedMeshComponent.CurrentModelPose` holds the model-space pose (`SkinnedMeshComponent.cs:171`). Its skeleton finds a joint by name.
- `AudioService.SetVoicePosition` moves a voice started at a position (`AudioService.cs:1148`). `IsAlive` tells whether a voice still exists (`:1056`).
- A detached `PlayClip` coroutine stops itself once its play is aborted or replaced (`IsPlayAborted(playToken) || !IsPlayingToken(playToken)`, `:848`).

Engines in wide use do this with an animation event that plays a sound at a bone or socket of the skeleton. The event can either attach the sound, so it follows the bone, or play it once at the bone's position.

## Decision

- **P1. Two optional keys.** `PlaySound` gains:
  - `bone`: the name of a joint of the entity's skeleton;
  - `follow`: a boolean, false by default.

  Each key is saved only when it is given, so a file without them loads and saves as before. Both keys need `entity`; the validator refuses either without it.
- **P2. A missing bone fails.** The bone is looked up in the mesh that `PlayClip` would use. The play fails, with a message that names the entity and the bone, in three cases: the entity has no such mesh, the mesh has no pose, or the skeleton has no such joint. This is the same rule as for an entity that is not found.
- **P3. The bone's origin at the start.** With `bone`, the sound starts at the world position of the joint's origin, in the mesh's current pose when the action starts.
- **P4. Follow, within the play.** With `follow`, a coroutine detached from the director reads the position again on each update of the director: the bone's origin, or the entity's root without `bone`. It pushes that position to the voice with `SetVoicePosition`. It allocates nothing per update. It stops at the first of these:
  - the voice no longer exists;
  - the entity has left the world;
  - its play is aborted or replaced, as the detached `PlayClip` stops;
  - the source can no longer be read: the mesh lost its pose or changed skeleton, or the entity lost its root component.

  The voice keeps playing at its last position.
- **P5. Editor.**
  - `bone` is a text field and `follow` a check box, both after `entity`.
  - The summary reads `PlaySound ... at entity:bone`, followed by `(follow)`.
  - The read-only document shows both fields.

This record supersedes ADR-0303 P6 in part: "the sound does not follow the entity" now holds only when `follow` is absent or false.

Rejected alternatives:

- **Fall back to the root when the bone is missing.** A typo or a changed skeleton would then go unnoticed.
- **A `SoundEmitterComponent`.** It is the component that ADR-0303's documentation names for a sound that follows its source. Its voice follows a scene transform, so an entity and not a bone. It is also placed in the world before the play, whereas a sequence sound is a one-shot fired by an action.

## Consequences

- Existing files load, play and save as before. A file that uses `bone` or `follow` is refused by an older engine.
- Only the origin of a bone is used: there is no offset from it (no socket transform).
- A followed voice stops moving when its play ends, even if the sound goes on. Following beyond the play would need an owner that outlives it.
- No other action gains a bone (sprites, camera, effects).

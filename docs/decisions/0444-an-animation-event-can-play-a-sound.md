# ADR-0444: An animation event can play a sound

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: this chantier: OpenSpec change `openspec/changes/archive/2026-12-31-add-animation-event-sounds/` (`design.md`, decisions D1 to D8, D10 and D11, and the answers of the author of 2026-12-23 to Q2 to Q8 and Q11, all with their recommendation), branch `chantier/animation-sound-events`.

## Context

- An event of a skeletal clip is a time and a name (`AnimationEventKeyframe`). It is only signalled to the game, through `AnimationController.AnimationEventTriggered` and `SkinnedMeshComponent.AnimationEventTriggered`: a footstep needs game code that finds a sound, a bone and a position.
- The file event (`AnimationEventAsset`, `AnimationEventAssetJsonSerializer`) is shared by `.skeletonAnim` and `.anim2d`.
- The `.sound` asset already carries variations, volume and pitch ranges and their draw (`SoundAsset`, `SoundVariation.Draw`, `AudioService.VariationRandom`). Its exclusion group applies to the whole audio service (ADR-0083). Audio files are only read at the first play of a sound; nothing preloads them.
- A cutscene `PlaySound` can already be placed on a bone and follow it (ADR-0317). Its voice owner is the world (ADR-0161).
- The event crossing rules were pinned by tests before this change: interval `(start, end]`, every loop turn replayed, only the current clip during a transition, nothing under a graph or for a `Seek`, never an event at time 0.
- Unreal plays a sound from a "Sound" notify on the animation (sound asset, volume, follow, attach bone, variations in the sound asset). Unity and Godot call a function or an audio track; Godot bounds the polyphony per player.

## Decision

- **Format (D1, Q2).** An event of a `.skeletonAnim` may carry a `sound` object: `sound_asset_id` (a `.sound`, required), `volume` (multiplier, default 1), `bone` (default empty: the entity root), `follow` (default false) and `group` (default empty). A key at its default value is not written; an event without `sound` is written as before. One `.sound` per event: its variations and ranges do the variety.
- **Draw (D2, Q3).** No draw of its own: the `.sound` is drawn by `AudioService.VariationRandom`, which a test or a replay can replace. No seed per entity or per clip.
- **Types (D3).** `AnimationEventSound` (asset id, volume, bone name and resolved joint index, follow, group, loaded `SoundAsset`) is carried by an `init` property `Sound` of `AnimationEventKeyframe`; the file side is `AnimationEventSoundAsset` on `AnimationEventAsset.Sound`. The positional constructors are unchanged. The compressor and `WithLoopPeriod` keep the event track; retargeting maps the bone through the profile, else by name, and refuses a bone the target lacks.
- **Validation (D4, Q5).** A malformed `sound` fails the read of the file; an empty `sound_asset_id`, a negative or non-finite `volume` or a `bone` the skeleton lacks fails the clip. The message names the clip, the event and the key. No fallback to the root.
- **Ownership (D5, Q6).** A `.skeletonAnim` acquires the `.sound` assets of its events when it is loaded and gives them back when it is freed, like its skeleton (ADR-0037). A `.sound` that cannot be loaded is logged once at load and its events play nothing. `AudioService.PreloadSound(SoundAsset)` loads the main file and the variations through the clip provider, so that the first crossing reads no file.
- **Player in the component (D6, Q7).** `SkinnedMeshComponent` owns an internal player, always on. The sounds an update crosses are queued and played after the pose of that update is refreshed, at the end of `Update`, `DriveAnimation` and `AdvanceAnimation`.
- **Position, follow, owner (D7).** The sound plays at the origin of the bone in the pose of the component placed by its world matrix, or at the world position of the entity root; a non-spatial `.sound` plays without position. With `follow`, the voice is moved at each update of the component until it ends, the component is disabled or removed, or the pose is lost; it then keeps playing at its last position. The voice owner is the world: clearing the world stops it.
- **Audio service.** The one of the effect host of the world's cutscene director when a host is set, as for the sound actions of a play (`ICutsceneEffectHost`: a host that gives no service plays nothing), otherwise the one of the world's game. The cutscene preview of the editor (ADR-0142) therefore controls these sounds with its sound button, like the sounds of the play. Voices started on a previous service are forgotten when the service changes: a handle means nothing to another service.
- **Group per component and one sound per update (D8, Q11).** Starting a sound of a non-empty group stops at once the voice the previous sound of the same group started on the same component; groups are compared without case; other components are left alone and the exclusion group of the `.sound` still applies. In one update an event plays at most once, even over several loop turns, and within a group only the last crossed sound starts. The game is still signalled at every crossing.
- **Crossing rules unchanged (D10, Q4).** The sound follows the signal exactly: current clip only during a transition, nothing under a graph or for a `Seek`.
- **Silent cases (D11, Q8).** No audio service, a world whose policy is `IsEditorPreview`, a `.sound` that was not loaded, a disabled component: nothing is played, with no exception and no message per update; the event is still signalled.

## Consequences

- A footstep, a swing or a shout is data: no game code and no setting to hear it.
- Crossing an event allocates nothing and loads nothing: sounds and files are held from the load of the clip.
- The sounds of a clip that enters during a cross-fade are lost until it becomes the current clip, as its events are; an event at time 0 never plays. A weight threshold as in Unreal would change the signal too and is left to a later change.
- The position is the one of the update that crosses the event, not of the exact time of the event inside the update.
- Stopping the previous voice of a group has no fade; a click is possible, as with ADR-0083.
- Deferred: the sounds of `.anim2d` events (the key is kept but not played), audition and editing of 3D events in the editor, a list of sounds per event, a trigger chance, a weight threshold, a bone offset.

See also: ADR-0037, ADR-0083, ADR-0142, ADR-0161, ADR-0317.

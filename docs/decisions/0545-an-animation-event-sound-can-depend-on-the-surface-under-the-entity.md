# ADR-0545: An animation event sound can depend on the surface under the entity

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: this chantier: OpenSpec change `openspec/changes/archive/2026-12-31-add-surface-event-sounds/` (`design.md`, decisions D2, D3, D5, D6, D8 and D9, and the answers of the author of 2026-12-23 to Q2, Q3, Q5, Q6 and Q8, all with their recommendation), branch `chantier/surface-event-sounds`.

## Context

- Since ADR-0444 the `sound` of an animation event plays one `.sound`, whatever the ground under the entity: a footstep cannot sound different on wood and on grass without game code.
- The ground already carries a free surface tag per triangle of a `.collisionMesh` and per cell of a height grid, and the character controller knows the tag of its ground (ADR-0546).
- Unreal gives the geometry a Physical Material whose Surface Type a trace returns; Unity's `PhysicsMaterial` and Godot's `RayCast3D` carry no surface identity, so a game maps the hit collider to a sound itself (pages cited in the `design.md` of the change).

## Decision

- **Format (D2, Q3, Q5).** The `sound` of an event may carry `surfaces`: an array of objects with `surface` (a surface tag) and `sound_asset_id` (a `.sound`), both required, no other key. The entries live in the event, not in a shared table. `sound_asset_id` of the `sound` stays required and is the default sound (Q2). `volume`, `bone`, `follow` and `group` apply to the chosen sound. An empty array is not written; the order of the entries is kept. The key is the same in `animation_events` of a `.model` (ADR-0445) and is kept, not played, in a `.anim2d`.
- **Types.** `AnimationEventSurfaceSoundAsset(Surface, SoundAssetId)` on `AnimationEventSoundAsset.Surfaces` (file side; two sounds are equal when their entries are equal one by one), `AnimationEventSurfaceSound(Surface, SoundAssetId)` with its loaded `SoundAsset` on `AnimationEventSound.Surfaces` (runtime side). Both lists are empty by default, never null.
- **Validation (D3, Q8).** A `surfaces` that is not an array, an entry that is not an object or a key of the wrong type fails the read of the file. A blank `surface`, an empty `sound_asset_id` of an entry, or two surfaces equal without case fail the clip, with a message that names the clip, the event and the key.
- **Optional values of the wrong type (answer of the author of 2026-12-26, amends the validation of ADR-0444).** A `volume`, `follow`, `bone` or `group` of the `sound` that has the wrong type takes its default with a warning that names the asset, the event and the key, as ADR-0500 says; an absent or null one takes it without a warning, since the writer leaves the defaults out. A missing or invalid `sound_asset_id`, a key an entry of `surfaces` does not have, and an entry without its `surface` or its sound are still refused.
- **Ownership (D6).** The `.skeletonAnim`, or the `SkinnedMesh` for `animation_events`, acquires the `.sound` of each entry with the default sound, once per distinct id, and gives it back with itself (ADR-0444 D5).
- **Missing sound (Q6).** An entry whose `.sound` cannot be loaded is logged once at load and plays nothing; the default is not played in its place.
- **Choice (D4, D5, Q8).** When the sound of an event that has `surfaces` starts, the surface tag under the entity is read (ADR-0546) and the entry whose `surface` equals it without case is played; with no tag, or no entry for it, the default is played. The queue, the one-sound-per-update rule, the position, the follow and the group per component of ADR-0444 do not change.
- **Editor (D8).** A world whose policy is `IsEditorPreview` plays nothing and reads no ground, as before. The `.skeletonAnim` document lists the entries after the default sound, read only.

## Consequences

- A footstep per surface is data: tags on the ground, entries on the event, no game code.
- A file without `surfaces` is read, played and written as before.
- Each footstep event repeats its entries: a clip with several footsteps lists them several times. A shared table is a later change if this repetition becomes a burden.
- An entry cannot change the volume, the bone or the group: the variety of an entry comes from its `.sound` (variations, ranges).
- Deferred: a shared surface-to-sound table, per-entry settings, playing the sounds of `.anim2d` events, editing 3D events in the editor.

See also: ADR-0444, ADR-0445, ADR-0546.

# ADR-0546: The surface under an entity is the surface tag of its ground

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: this chantier: OpenSpec change `openspec/changes/archive/2026-12-31-add-surface-event-sounds/` (`design.md`, decisions D1, D4 and D7, and the answers of the author of 2026-12-23 to Q1, Q4, Q7, Q9 and Q10, all with their recommendation), branch `chantier/surface-event-sounds`.

## Context

- A triangle of a `.collisionMesh` carries a free `SurfaceTag` (a string of the string table of the file, filled from `usemtl` by the OBJ importer) and free `Flags` the engine gives no meaning (ADR-0166, ADR-0282). A cell of a height grid carries a tag too. `ICollisionField.TrySampleGround` returns the tag of the ground under a point, allocation-free.
- `CharacterControllerComponent.LastContact.GroundSurfaceTag` is the tag of the ground of the controller: the current triangle in the heading mode, the footprint corner on the field path, and always null on the sweep path, since a physics body (`PhysicsDefinition`) carries no surface.
- The character motion system moves the controllers in `WorldRuntimeSystems.Update`, before the loop of the entity updates of `World.Update`: a component of an entity reads, in its own update, the ground the controller found in the same world update (pinned by `EntityGroundSurfaceTests`).
- An animation event sound may now depend on the surface (ADR-0545).

## Decision

- **Identity (D1, Q1).** The surface of a ground is its `SurfaceTag`, null when it has none. The engine gives no surface meaning to the `Flags` of a triangle: a project that starts from other data (flag bits, materials) writes the tag when it converts or imports the mesh.
- **Under an entity (D4, Q9, Q10).** The internal `EntityGroundSurface.GetSurfaceTag(entity)` gives, for an entity with a `CharacterControllerComponent`, `LastContact.GroundSurfaceTag` when the controller is grounded and no tag when it is not; for an entity without controller, the tag of `World.CollisionField.TrySampleGround` under the world position of its root; otherwise no tag. The point read is the root, not the bone of the sound. No ray is cast into the physics world.
- **Sample (Q7).** The field is sampled from the root raised by 1e-3 along the up axis of the triangle field (else the up axis of the simulation space of the world), with a drop of 0.5 world units below the root. Both are internal constants; there is no setting.
- **Cost (D7).** The read allocates nothing; it is done once per flush of the event sounds of a component, and only when a queued sound has surfaces.
- **Physics bodies (Q4).** No surface on physics bodies in this decision.

## Consequences

- A tagged walk mesh is enough for surface-dependent sounds: the controller already knows its triangle, and an entity without controller is sampled from the same field.
- A character walking on physics bodies (sweep path) has no surface tag and hears the default sound.
- A foot standing on another surface than the root takes the sound of the root's surface.
- A controller that did not step in an update reports the ground of its last step.
- Deferred: a surface tag on `PhysicsDefinition` and its report by the sweep path, as the Physical Material of other engines; a setting of the sample margin and drop; a sample under the bone of the sound.

See also: ADR-0166, ADR-0282, ADR-0444, ADR-0545.

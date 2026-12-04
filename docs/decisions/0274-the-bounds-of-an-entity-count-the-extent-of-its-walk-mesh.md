# ADR-0274: The bounds of an entity count the extent of its walk mesh

- **Status**: Proposed
- **Date**: 2026-12-01
- **Source**: this chantier: `docs/tasks/editor-hidden-entities-up-axis-tasks.md`, task T1.4, asked by the author on 2026-12-01 after looking at a world in the editor (the bounds of an entity whose only content is a walk mesh "are wrong", and the small box of an entity with no content must be centered on the position of the element). Completes ADR-0152 without rewriting it.
- Renumbered from ADR-0171 on 2026-12-04 when origin/main was merged (its ADR-0171 is another decision)
- Amended by ADR-0282 on 2026-12-04: the entity extent comes from `CollisionMeshComponent` (the box of the vertices of its `.collisionMesh`); the decision is unchanged.
- Amended by ADR-0257 on 2026-12-04 (the life cycle of components): `CollisionMeshComponent` computes the extent in `InitializeWithWorld`, before the entity is indexed, and keeps it until `Detach`, whether the component is active or not; the field, the segments and the points are installed in `OnEnable` and removed in `OnDisable`. The decision is unchanged.

## Context

- `Entity.GetBoundingBox` is the one box of an entity: the world index stores it to find the entities of a frustum, `World.QueryEntities` returns by it, and the editor reads it to frame a selection (key F, double click in the hierarchy) and to pick by a click. ADR-0152 (`Accepted`) fixed what it counts: the root component and the entity components that are scene components, extended by their descendants outside physics.
- `WalkMeshComponent` is an `EntityComponent`, not a scene component (ADR-0267): it has no transform and it builds its field from the asset alone, so in the simulation space of the world, not under the transform of its entity. It counted for nothing in the box.
- An entity whose only content is a walk mesh, with a `TransformComponent` as its root, therefore had the small box of the root (a cube of 1, centered on the root, usually at the origin) as bounds. The frame and the click aimed at that cube while the walk mesh was somewhere else.
- The small box that a scene component returns by default is centered on the world position of the component (`SceneComponent.GetBoundingBox`: -0.5 to 0.5, transformed by the world matrix); the camera's is -1 to 1, centered on the camera. An entity with no root and a scene component among its entity components, a light for instance, started from `new BoundingBox()` at the origin and extended it by the box of the component: the box of that entity went from the origin to the light, instead of being centered on the light.

## Decision

- **A component with a place in render space says its extent.** A new interface `IEntityExtentSource` (`bool TryGetRenderExtent(out BoundingBox extent)`), implemented by `WalkMeshComponent`. `Entity.GetBoundingBox` takes the union of the extents of its entity components that implement it.
- **The extent of a walk mesh is computed once, when it is installed.** The component takes the minimum and the maximum of the vertices of its asset, passes the eight corners of that box through `DeriveRenderPosition` of the space policy of the world (the policy of the physics world, or the one `PhysicsSystemComponent.ResolveSpacePolicy` resolves: the name of the world, or the policy of the project when the name is empty), and keeps the resulting box. The policy maps a position linearly, so the box of the mapped corners holds every mapped vertex (it can be larger than the tight box, for `TopDownElevation`). A component that is not installed has no extent. `TryGetRenderExtent` allocates nothing.
- **An entity that draws nothing takes the extent alone.** A scene component declares `DrawsContent` (`internal virtual`, true by default); it is false for the components that only mark a place: `TransformComponent`, `LightComponent`, `CameraComponent`, `PlayerStartComponent`, `RenderProjectionComponent`, `AudioListenerComponent` and `SoundEmitterComponent`. When the root, an entity component that is a scene component, or one of their descendants outside physics has content, the box of the entity is the union of what ADR-0152 counts and the extent. When none has, and there is an extent, the box is the extent alone: the small box that marks a place would stretch it to a point where the entity has nothing. A component that does not say it draws nothing counts as content, so a new kind of component never loses its box.
- **The small box of an entity with no extent stays centered on the element.** Nothing changes for a light, a camera, a root with nothing to draw or a physics root: their box is the one they return, centered on their own position. The one correction is the start of the box: an entity with no root component starts from an empty box, not from a point at the origin, so a scene component among its entity components is no longer joined to the origin. An entity with no component at all keeps the empty box at the origin.
- **The index is told.** `WalkMeshComponent` marks the root component of its entity (`MarkBoundingBoxDirty`) when it installs its extent and when it removes it, so a world that maintains its index dynamically moves the entity.
- Solids, controllers and segments are not counted: they live in the physical world (ADR-0152).

## Consequences

- The frame and the click of the editor go where the walk mesh is; `World.QueryEntities` and the index find the entity there. The box of an entity that carries a walk mesh and draws nothing moves from the origin to the walk mesh.
- An entity that carries a walk mesh and also draws (a model, a sprite) has a larger box: the union. It is drawn more often, never less.
- The box of an entity with no root and a scene component among its entity components is no longer stretched to the origin; it is centered on that component.
- A world whose index is not maintained dynamically (an entity whose policy does not ask for it) takes the extent when the entity is added, and does not see a walk mesh that leaves later; the entity leaves the world at the same time in the normal case.
- The extent is a box of the vertices as the asset gives them: a walk mesh that moves after its installation is not followed (the field of the world does not move either).
- Tests: `EntityExtentBoundsTests`.
- The status stays Proposed until the author has framed and clicked a walk mesh in the editor.

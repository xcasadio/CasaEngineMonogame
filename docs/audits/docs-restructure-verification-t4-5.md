# Documentation restructure: verification against the code, t4-5

| Document | Status | Confirmed | Corrected | Moved to design notes | Unverified |
|---|---|---|---|---|---|
| collision-2d-3d-architecture.md | Partial | many (listed below) | 13 items listed below | 7 items | 0 |
| collision-2d-3d-architecture-design-notes.md (new) | Design only | n/a | n/a | n/a | 0 |

## collision-2d-3d-architecture.md

- Corrected: Section "État vérifié" described Bullet-era state (three vocabularies, one body = one shape, raw Bullet filter groups, `Physics2dHelper`, `CollisionHitType`, `IsPhysics2dActivated`, `Physics2dComponent`) -> rewritten as the current model: `Shape3d` only public volume vocabulary, `ColliderFixture`, `CollisionComponent`, profiles, `SimulationSpacePolicy` (none of the removed types exist; `rg` finds no `Physics2dHelper`, `CollisionHitType`, `PhysicsShape`, `PhysicsCollisionFilterGroups`, `Box2dCollisionComponent`).
- Corrected: "World = IPhysicsWorld / BulletPhysicsEngine" and "pools d'événements de BulletPhysicsEngine" -> `PhysicsWorld` over `BepuPhysicsEngine` (`CasaEngine/Framework/Application/Components/Physics/PhysicsWorld.cs`, `_contactsPool`, `_pendingRemovalPool` in `BepuPhysicsEngine.cs`).
- Corrected: `ISimulationSpacePolicy` interface with `Matrix DeriveRenderTransform` and `Planar2d(plan, extrusion)` -> class `SimulationSpacePolicy` with `Lower`, `ApplyDefaultConstraints`, `DeriveRenderPosition(Vector3)`, `SnapRenderPosition`, `Up`, `ExtrusionDepth`, `CreateByName` and three subclasses (`CasaEngine/Engine/Physics/SimulationSpacePolicy.cs`). The interface form is in the design notes.
- Corrected: "V1: un système de projection côté gameplay écrit les transforms de rendu" -> `RenderProjectionComponent` does it (`RenderProjectionComponent.cs`); added `SnapToPixel` and `SnapRenderPosition`, which the old text did not mention.
- Corrected: `CharacterControllerSettings` exposes `CollisionGroup`/`CollisionMask` raw Bullet groups -> `ProfileName` (default `Pawn`, key `collision_profile`), `GetSweepChannelMask` (`CharacterControllerSettings.cs`).
- Corrected: `TileCollisionManager` "devient un détail d'un champ" (table of correspondence) -> it is still an `ICollideableComponent` per tile body and not an `ICollisionField` (`TileCollisionManager.cs`, `TileMapComponent.cs`); moved as a lead to the design notes.
- Corrected: ADR-0045 "1e-3 px" and "pré-test d'un ULP" details -> kept the 24-iteration bisection (`ContactBisectionIterations`) and the one-ULP pre-probe (`AdvanceBlockedAxisToContact`); the "1e-3 px" figure is dropped because the code names it `MinMoveDistance` (default 0.001, ADR-0065), not a field-stage constant I could trace.
- Corrected: HeightGrid doc said "grille sur le plan XZ" only -> default `up = Vector3.Up` gives X/Z, `UnitZ` gives X/Y (`HeightGridCollisionField` constructor).
- Corrected: "the project defines the channel table" -> the table is `PhysicsEngineSettings.CollisionProfiles`, built in code in the static `GameSettings.PhysicsEngineSettings`; no loader exists for it.
- Corrected: "Moteurs ... n'a que Bullet" -> bepuphysics2 only (ADR-0009, `BepuPhysicsEngine`).
- Corrected: demo named for sample (`Collision2dBasicDemo` "réécrite sur la nouvelle API") -> kept as 2D case; it sets `LinearFactor` by hand (`Collision2dBasicDemo.cs:91`).
- Corrected: `PhysicsEngineSettings` section ("s'étend", `IsPhysics2dActivated` disparaît) -> settings are global; only the space policy is per world; `PhysicsEngineFlags.CollisionsOnly` exists but no code reads it (`rg CollisionsOnly`). Added the `(0,-9.87,0)` default gravity (`PhysicsEngineSettings.Gravity`).
- Corrected: "Collision / ContactPoint / HitResult: + identité de fixture via child shape index" -> only `ContactPoint` (`FixtureTagA/B`, via `GetContactPoints`) and `HitResult.Tag` carry tags; `Collision` does not.
- Corrected: sleeping fields of `PhysicsDefinition` -> single `SleepThreshold` default 0.64, `SleepDelaySeconds` 2 (`PhysicsDefinition.cs`).
- Confirmed (kept): backend behaviours of sensors (`ComputeMaterial` returns false), child indices on contacts, no tag on sweeps (`ShapeSweep_ReportsNoTag_WhenItHitsACompoundBody`), scale baked in `BepuShapeCache`, `LinearFactor` in `BepuPoseIntegratorCallbacks`; profile table values and reserved profiles; `Planar2d` defaults and heuristic; `TopDownElevation` render formula; `World.SpacePolicyName`/`space_policy`, `CollisionField`, `MovementObstacleProbe` reset rules; `TransformComponent` bounding box; `MarkBoundingBoxDirty`; `IEntityPolicyDefaultsProvider`; `collision_keyframes`, `CurrentCollisionKeyframeIndex`, caching per (sampler, keyframe), `Detach` cleanup; `ICollisionField` shape and `GroundSample`; `IMovementObstacleProbe`; `H1Curtailed`/`H1Obstacle`; one body per profile and Dynamic single-profile error; `ContactPoint.ColliderA/B` as `ICollideableComponent`; editor has no keyframe UI (only `EditorAssetJsonSerializer`).
- Moved: world presets table, `ISimulationSpacePolicy` interface form, disc/hull lowering, Convex2D idea, tile-backed field, unbuilt `HeightGridCollisionField` extensions, no wall sliding, and the three generic validation scenes -> `collision-2d-3d-architecture-design-notes.md`.
- Unverified: none. The claim that the Alundra converter references no physics type could not be settled (no converter in this repository; `Launcher/Program.cs` only mentions an external path), so it was removed rather than kept; same for "la conversion Alundra consomme A+B+D+E+F".
- History removed: the compatibility-posture paragraph (now one line to ADR-0008), the Bullet-to-Bepu callout, the phases A to F journal with "FAIT (2026-08)" entries, the "supprimé en phase X" narratives, the "existant -> cible" correspondence table, the phase dependency list, and the old gap summary.

## Decisions without ADR

The removed text states no architecture decision that is absent from the document now: all current-behaviour decisions below were kept in the main document, but `rg` finds no ADR (0003 to 0009, 0045, 0047) that records them, so they are listed for the main session:

- A collision component creates one body per resolved collision profile; a `Dynamic` component allows one profile only (error otherwise); only a `Dynamic` body writes the entity transform (kept in section 1).
- `Planar2d.ApplyDefaultConstraints` heuristic: a factor left at `Vector3.One` is "unexpressed"; a deliberately unconstrained body is not expressible (kept in section 1).
- `World.SpacePolicyName` serialized key `space_policy`; `World.Clear()` resets `CollisionField` and `MovementObstacleProbe`, `ClearEntities()` does not (kept).
- `collision_keyframes` asset key (Step sampling, `-1` before the first keyframe, keyframe needed at `t = 0`), `fixtures` key on the component node, `collision_profile` key on volumes and definitions (kept).
- `RenderProjectionComponent` (translation only, descendant of the root, `SnapToPixel`) and `TransformComponent` as inert logical-pose root (kept).
- `ContactPoint.ColliderA/ColliderB` typed `ICollideableComponent` so a non-physics component (animated sprite) reports contacts (kept).
- `HeightGridCollisionField` optional `up` axis parameter and the `delta` acceptance interval (kept).
- Reserved profiles `AttackVolume` (channel 4, red) and `DamageableVolume` (channel 5, green) replacing the former sprite hit type (ADR-0005 mentions `AttackVolume`; kept).

## Index lines

- [collision-2d-3d-architecture.md](../engine/collision-2d-3d-architecture.md) — One 3D simulation (bepuphysics2 behind IPhysicsWorld) for 2D, 2.5D and 3D; fixtures, profiles, space policy, animated fixtures, fields.
- [collision-2d-3d-architecture-design-notes.md](../engine/collision-2d-3d-architecture-design-notes.md) — Unbuilt proposals of the collision architecture: world presets, policy interface, disc/hull lowering, tile-backed field.

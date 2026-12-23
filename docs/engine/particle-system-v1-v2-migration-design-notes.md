# Particle System V1 To V2 Migration: design notes

> **Status:** Design only
> **Verified against:** `2c6f8cae`
> **Verification:** code
> **Summary:** The proposed V2 modular particle pipeline, its V1-to-V2 module mapping, the migration rules and the transition plan; none of the public V2 module types or the `modules` JSON field exist yet.
> **Code:** none yet; the current V1 and the internal module seam are described in [particle-system-v1-v2-migration.md](particle-system-v1-v2-migration.md)

None of the types `RateOverTimeSpawnModule`, `BurstSpawnModule`, `ShapeSpawnModule`, `BillboardRenderModule` exists, and the JSON has no `modules` field. Only the internal seed described in the main document (interfaces `IParticleEmitterInitializeModule` and `IParticleEmitterUpdateModule`, implemented by `FixedParticleEmitterRuntimeModules`) is built.

## Modular V2 direction

V2 must turn the fixed V1 modules into a more explicit internal pipeline, without breaking the V1 UX or the existing assets.

Split goal:
- Spawn: decides how many particles are born and when
- Shape: produces the spawn position and direction
- Initialize: writes the initial values of lifetime, speed, size, color, rotation, custom data
- Update: modifies velocity, position, size, color, alpha, frame, forces and events during the lifetime
- Render: converts the particle state into packets, materials or draw data

V1 to V2 mapping:
- `ParticleEmissionModule` -> `RateOverTimeSpawnModule` and `BurstSpawnModule`
- `ParticleShapeModule` -> `ShapeSpawnModule`
- `ParticleInitialModule` -> initialize modules for lifetime, velocity, size, rotation and color
- `ParticleSimulationModule.Gravity` / `Drag` -> force and drag update modules
- `SizeOverLifetime`, `AlphaOverLifetime`, `VelocityOverLifetime`, `ColorOverLifetime` -> curve/gradient update modules
- `ParticleRendererModule` -> `BillboardRenderModule`
- `ParticleFlipbookModule` -> frame sheet render/update module

## Migration rules

Compatibility:
- V1 assets must keep loading without a `modules` field
- new fields stay optional with stable defaults
- a version bump must keep a deterministic and tested migration
- the editor must not mass-rewrite assets if no user edit takes place

Runtime implementation:
- start with internal interfaces, not a public plugin API
- keep the V1 modules as the authoring facade until the UX is ready
- compile the fixed V1 modules into a runtime sequence preallocated when the instance is rebuilt
- do not allocate in Update/Draw: no LINQ, no closures, no List/Dictionary created per frame
- keep the existing particle pools and render packet buffers

Editor implementation:
- first present the V1 modules as stable sections of the current inspector
- add the module stack only when the order, undo/redo and serialization are clear
- every new visible module must have a preset or a minimal sample
- the automation diagnostics must keep covering preview, hot reload, undo/redo and smoke render

Expected validation:
- JSON round-trip tests V1 -> current
- equivalence tests between fixed V1 modules and V2 adapters
- simulation tests without avoidable allocations in the critical hot paths
- editor solution build
- preview smoke test on an existing particle asset

## Recommended transition plan

1. Add internal runtime module interfaces and V1 adapters without changing the public JSON.
2. Compile `ParticleEmitterDefinition` into a pipeline preallocated during the `ParticleRuntimeInstance` rebuild.
3. Add module-by-module equivalence tests with the current V1 behaviors.
4. Introduce an optional JSON field `modules` in a future version, while keeping the fixed fields.
5. Make the editor read from the fixed fields or from `modules`, but write `modules` only for new opt-in assets.
6. Gradually move the inspector UX to a module stack, with undo/redo and samples.

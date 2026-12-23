# Particle System V1 And V2 Migration

> **Status:** Partial
> **Verified against:** `9f08ec813`
> **Verification:** code
> **Summary:** What the V1 CPU particle system supports and where it stops, and how far the V2 direction has gone: only an internal module seam exists. The proposed V2 pipeline, mapping, migration rules and plan are in the design notes.
> **Code:** `CasaEngine/Framework/Particles/`, `ParticleSystemComponent`, `ParticleRendererComponent`, `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs`

The V1 particle system is a CPU base for billboard effects in the runtime and in the MonoGame editor. The detailed description (types, defaults, JSON keys, behaviour) is in [particle-system-features.md](particle-system-features.md). The V2 proposal (public module stack, `modules` JSON field, migration rules and plan) is in [particle-system-v1-v2-migration-design-notes.md](particle-system-v1-v2-migration-design-notes.md).

Main sources: `ParticleEffectAsset`, `ParticleEmitterDefinition`, `ParticleSystemComponent`, `ParticleRuntimeInstance`, `ParticleRendererComponent`.

Asset files: extension `.particle`, JSON versioned by `ParticleEffectAsset.CurrentVersion` (currently 2); resolved through `AssetCatalog`, `ParticleEffectAssetLoader` and `AssetContentManager`.

## Current V1 support

Authoring:
- several emitters per effect asset;
- `Duration`, `Looping`, `StartDelay`, `MaxParticles`;
- continuous emission by `RateOverTime`;
- bursts with `Time`, `CountMin`, `CountMax`;
- shapes `Point`, `Circle`, `Sphere`, `Box`, `Cone`;
- initial size, speed, rotation, angular velocity, lifetime and colour;
- local or world simulation space;
- gravity, gravity scale and drag;
- linear curves for size, alpha and velocity over lifetime;
- colour gradient over lifetime.

Rendering:
- camera-facing billboards;
- optional texture by asset id, with a fallback texture when the texture is missing;
- blend modes `Alpha`, `Additive`, `Multiply`;
- sort mode `Distance` (far to near), plus render queue and layer ordering; `ParticleSortMode.Layer` has no behaviour of its own;
- depth test, depth write, render queue and layer;
- flipbook texture sheet: grid columns/rows, frame count, random start frame, FPS or frame-over-lifetime curve;
- render statistics: draw calls, texture binds, state changes, particle count and CPU render time of particles (`ParticleRendererComponent` counters and `RenderStats`).

Runtime:
- CPU simulation with a fixed pool per emitter;
- no automatic resize of the particle pools during `Update` or `Draw` (the renderer vertex and index buffers do grow when a flush needs more room);
- free list and alive list reused;
- runtime bounds per emitter and per instance;
- profiling counters (`ParticleRuntimeMetrics`): capacity, alive, dead, last emitted, last killed, max alive reached, max reached, simulation CPU;
- render packet extraction with the extraction CPU time kept on each `ParticleSystemComponent`.

Editor:
- `.particle` assets open from the Content Browser;
- MGUI inspector (`ParticleAssetInspectorPanel`) for the fixed V1 modules, covering a subset of the authoring fields (see particle-system-features.md);
- preview with play, pause, stop, restart, loop and speed;
- editable curves and gradients with presets;
- creation of effect presets: Default, Fire Loop, Smoke Puff, Spark Burst;
- Content Browser thumbnails for `.particle`, produced by a real preview scene render (`ParticleSceneThumbnailRenderer`) and not by a synthetic icon;
- drag and drop on an entity to create or configure a `ParticleSystemComponent`;
- asset hot reload (`CasaEngineGame.ReloadParticleAsset`);
- undo/redo of inspector edits;
- emission gizmos and bounds in the viewport (`EditorParticleWireOverlayRenderer`);
- editor automation options for smoke tests (create, edit, undo/redo and drop of a particle asset).

## V1 limits

Out of scope for V1 (none of it exists in the code):
- particle collisions against planes, AABB, spheres or the physics world;
- sub-emitters and events on birth, death or collision;
- trails, ribbons and advanced stretched billboards;
- soft particles, distortion and refraction;
- lit particles, shadows, normal maps or a per-particle material graph;
- mesh particles and decal particles;
- GPU simulation or advanced GPU instancing;
- vector fields, turbulence/curl noise, attractors and repulsors;
- full automatic LOD;
- a Niagara-style exposed parameter blackboard;
- public custom modules loadable by a game or plugin.

Technical limits:
- the V1 modules are fixed properties, not an extensible stack;
- the V1 curves are linear and normalized;
- the renderer targets billboards and the effect `TexturedPrimitive.fx` (`BuiltInShaderCatalog.TexturedPrimitiveContentName`); it does not use `BasicEffect`;
- batching groups consecutive packets by texture, blend mode and depth state, not by custom material;
- the flipbook picks one frame per particle and has no frame events;
- the profiling counters are simple runtime snapshots, not a full history profiler;
- the editor preview uses an isolated world and does not guarantee exact parity with every game world.

## State of the V2 direction

Only an internal seam exists. `ParticleEmitterRuntime` initializes and updates particles through the internal interfaces `IParticleEmitterInitializeModule` and `IParticleEmitterUpdateModule` (`CasaEngine/Framework/Particles/Runtime/ParticleRuntimeModuleInterfaces.cs`), implemented by `FixedParticleEmitterRuntimeModules`, which reads the fixed V1 properties of the emitter definition. There is no public module type, no module list in the asset and no `modules` JSON field. Asset loading accepts versions 1 to `CurrentVersion`, and a file with no `version` key is read as `CurrentVersion`. `ParticleEffectAssetJsonSerializer.MigrateToCurrent` only rewrites the `version` and `schema_version` fields and nothing is logged; missing fields take their defaults, so version 1 files load unchanged. The "V1" and "V2" of this document name a generation of the system, not the `.particle` format number (see [particles.md](particles.md#versions)).

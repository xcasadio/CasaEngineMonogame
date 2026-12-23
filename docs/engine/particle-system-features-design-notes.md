# CasaEngine — Particle system: design notes

> **Status:** Design only
> **Verified against:** `2c6f8cae`
> **Verification:** code
> **Summary:** Specification passages for the particle system that the code does not contain: stackable modules, GPU simulation, overrides, advanced editor features, modern-engine feature catalogue, performance budgets and the roadmap beyond the fixed-module CPU V1.
> **Code:** none yet; the built V1 is described in [particle-system-features.md](particle-system-features.md) and the V2 direction in [particle-system-v1-v2-migration.md](particle-system-v1-v2-migration.md)

These passages are taken from the original functional specification. They describe what the code does not contain. When a passage overlaps a feature that is already built (flipbook, presets, undo/redo, hot reload), the description in the main document prevails.

---

## V1 specification items that the code does not contain

- Stop action: `None`, `DisableComponent`, `DestroyEntity`, `NotifyOnly` (no `StopAction` in the code).
- Simple prewarm for continuous effects, such as fire or smoke.
- Optional random seed exposed to authoring: the seed is only a parameter of the `ParticleRuntimeInstance` constructor (default 1).
- Optional V1 custom data: `float Custom0`, `float Custom1`.
- Rotation over lifetime (only the constant `AngularVelocity` exists).
- Culling: `AlwaysVisible` option wired to the camera culling, and simulation pause when the effect is culled (the `AlwaysVisible` flag is stored and exposed but no culling code reads it).
- `ParticleMaterial` (texture, blend mode, optional shader/effect): the emitter render module carries these fields directly, without a material object.
- Reuse of `ParticleRuntimeInstance` through a pool for frequent effects.
- 2D sprite rendering distinct from the 3D billboard: `ParticleRenderMode.Sprite` exists in the enum and is serialized, but the renderer always draws camera-facing billboards.

---

## Stackable modules

### ParticleModifier / Module

Behavior block applied to the particles.

Examples:

- `GravityModifier`;
- `DragModifier`;
- `ColorOverLifetimeModifier`;
- `SizeOverLifetimeModifier`;
- `VelocityOverLifetimeModifier`;
- `RotationOverLifetimeModifier`;
- `CollisionModifier`.

For V1, the modifiers can be coded as simple properties. For the advanced versions, they become stackable modules as in modern engines.

---

## CPU first, GPU later

### 3.3 CPU first, GPU later

For CasaEngine / MonoGame, V1 must be **CPU based**.

Reasons:

- simpler to debug;
- simpler to serialize;
- simpler to preview in the editor;
- sufficient for a 2D/3D billboard V1;
- compatible with all MonoGame backends.

Then, the modern evolution can add:

- GPU instanced rendering;
- optional GPU simulation;
- compute shaders only if the chosen backend really supports them;
- mandatory CPU fallback.

---

---

## Dedicated editing window

### 5.2 Particle Editor editing window

A dedicated window must contain:

```text
+---------------------------------------------------------------+
| Toolbar: Play Pause Stop Restart Loop SimSpeed Camera         |
+-------------------------+-------------------------------------+
| Emitters list           | Preview viewport                    |
| - Smoke                 |                                     |
| - Sparks                |        real-time effect             |
| - Flash                 |                                     |
+-------------------------+-------------------------------------+
| Properties / Modules                                          |
| Emission / Shape / Initial / Simulation / Renderer             |
+---------------------------------------------------------------+
| Timeline / Bursts / Events / Debug stats                       |
+---------------------------------------------------------------+
```

---

## Editing features not built

Preview: transparent, black, gray or checkerboard background; show/hide the grid; 2D camera and/or 3D orbit camera; display of the estimated draw call count (the preview panel already shows live, dead, emitted and killed particles, the maximum reached and a CPU time).

Property editing: start delay, shape parameters (radius, size, angle, emission from the surface), rotation, angular velocity, gravity, drag, simulation space, render mode, sort mode, depth test/write, render queue, layer and `AlwaysVisible` are serialized but have no field in the `ParticleAssetInspectorPanel` inspector. Emitter duplication, copy/paste of a curve, gradient or module, property search, reset to default values.

Advanced features:

- tangents;
- smooth interpolation;
- bezier;
- multi-curve editing;
- zoom/pan in the graph;
- snapping;
- value preview under the cursor.

### 5.8 PropertyGrid integration

The system must be compatible with the future CasaEngine/MGUI `PropertyGrid`.

Constraints:

- real-time editing;
- no excessive allocation on each frame;
- clean property binding;
- undo/redo;
- reset to default value;
- indication of overrides;
- range validation.

---

## Versioning and overrides

Plan migrations:

```csharp
public interface IAssetMigration
{
    int FromVersion { get; }
    int ToVersion { get; }
    void Migrate(JsonObject assetJson);
}
```

### 6.4 Overrides

From V1 or V1.5, plan the notion of override:

```json
"overrides": {
  "SimulationSpeed": 0.8,
  "Emitters[Smoke].MaxParticles": 100
}
```

This will allow:

- using the same effect with variations;
- modifying an effect per instance;
- preparing a prefab system.

---

## 7.2 V1.5 — Production quality (elements not built)

Goal: make the system comfortable and reliable. Remaining features:

- emitter duplication;
- texture drag & drop;
- advanced curve editing;
- advanced gradient editing;
- velocity-oriented billboards;
- camera / world / velocity alignment;
- stable prewarm;
- deterministic mode with seed;
- detailed profiling.

## 7.3 V2 — Modular system

Goal: move from a fixed-property system to an extensible system.

Features:

- stackable modules;
- module categories: Spawn, Initialize, Update, Render;
- module order visible in the editor;
- per-module enable/disable;
- module presets;
- exposed parameters;
- blackboard/parameters system;
- gameplay bindings: intensity, color, size, direction;
- custom C# modules;
- editor/runtime extension API.

Stack example:

```text
Emitter: Sparks
  Spawn
    - Rate Over Time
    - Burst At Time
  Initialize Particle
    - Set Lifetime
    - Set Position From Cone
    - Set Velocity Random
    - Set Color Random Gradient
  Update Particle
    - Gravity
    - Drag
    - Color Over Lifetime
    - Size Over Lifetime
    - Kill When Below Plane
  Render
    - Sprite Billboard Renderer
```

## 7.4 V2.5 — Composite effects and events

Goal: create complex effects without specific gameplay code.

Features:

- sub emitters;
- event on spawn;
- event on death;
- event on collision;
- spawn child particles;
- simple trails;
- ribbons;
- particles attached to bones/sockets;
- emission from a mesh;
- emission from a texture/mask;
- simple collisions with ground/plane;
- collisions with primitives;
- optional gameplay callbacks.

Examples:

- a spark particle dies → spawn a mini flash;
- a drop touches the ground → spawn a splash;
- a projectile leaves a ribbon trail;
- a mesh burns → emission from its vertices.

## 7.5 V3 — Advanced rendering

Goal: obtain a rendering close to modern engines.

Features:

- soft particles with depth buffer;
- distortion / refraction;
- normal mapped particles;
- lit particles;
- optional shadow receiving;
- particles affected by lights;
- emissive particles;
- bloom-friendly HDR color;
- depth fading;
- camera fading;
- GPU instancing;
- sorting by material/render queue;
- atlas packing;
- robust ribbon renderer;
- mesh particles;
- decal particles;
- volumetric-like particles via slicing or impostors;
- interaction with the forward/deferred pipeline.

## 7.6 V4 — Advanced simulation / GPU

Goal: support high particle volumes.

Features:

- optional GPU simulation;
- compute shader backend if available;
- CPU fallback;
- millions of particles for non-gameplay effects;
- simulation in texture/buffer;
- depth buffer collisions;
- vector fields;
- turbulence/noise fields;
- attractors/repulsors;
- curl noise;
- optional signed distance fields;
- automatic LOD;
- optional fixed timestep;
- simulation cache for cinematics.


---

## 8. Advanced features to plan

### 8.1 Modern modules

#### Spawn modules

- Rate over time.
- Rate over distance.
- Burst.
- Spawn from event.
- Spawn from mesh.
- Spawn from texture mask.
- Spawn from spline/path.
- Spawn from gameplay trigger.

#### Initialize modules

- Lifetime.
- Position.
- Velocity.
- Acceleration.
- Color.
- Alpha.
- Size.
- Rotation.
- Mass.
- Custom data.
- Random frame.
- Random material variant.

#### Update modules

- Gravity.
- Drag.
- Force.
- Vortex.
- Attractor.
- Repulsor.
- Turbulence.
- Curl noise.
- Collision.
- Kill by age.
- Kill by distance.
- Kill by bounds.
- Color over lifetime.
- Size over lifetime.
- Velocity over lifetime.
- Rotation over lifetime.
- Texture frame over lifetime.
- Custom curve over lifetime.

#### Render modules

- Sprite billboard.
- Stretched billboard.
- Velocity aligned billboard.
- Mesh renderer.
- Ribbon renderer.
- Trail renderer.
- Decal renderer.
- Light renderer.
- UI renderer.

### 8.2 Force fields

Force types:

- directional;
- point attractor;
- point repulsor;
- vortex;
- turbulence;
- wind zone;
- noise field;
- imported vector field;
- gravity well.

These forces can be:

- global to the scene;
- local to an effect;
- attached to an entity;
- limited by volume.

### 8.3 Collisions

Possible levels:

#### V1

- no collision or simple plane collision.

#### V2

- collision with a plane;
- collision with AABB/sphere;
- kill on collision;
- bounce;
- dampening;
- spawn event on collision.

#### V3

- collision with the physics world;
- depth buffer collision;
- heightmap/tilemap collision;
- signed distance field collision.

### 8.4 Trails and ribbons

Features:

- per-particle trail;
- ribbon between particles;
- width over lifetime;
- color over lifetime;
- texture tiling;
- UV scrolling;
- smoothing;
- max segments;
- segment lifetime;
- camera alignment;
- projectile/tracer mode.


### 8.5 Flipbooks: elements not built

- loop animation;
- random row;
- optional blending between frames.

### 8.6 Lit particles

Advanced features:

- unlit particles;
- lit particles;
- normal map;
- optional roughness/metallic;
- contribution to the light buffers;
- emissive particles;
- link with bloom;
- temporary light spawn, for example an explosion flash.

### 8.7 Interaction with gameplay

The system must expose a clear API:

```csharp
particleSystem.Play();
particleSystem.Stop();
particleSystem.Restart();
particleSystem.SetFloat("Intensity", 2.0f);
particleSystem.SetColor("MainColor", Color.OrangeRed);
particleSystem.Emit(25);
particleSystem.EmitAt(position, count: 10);
```

Features:

- exposed parameters;
- runtime overrides;
- burst trigger from code;
- optional callbacks;
- no gameplay dependency in the core of the system.

---

---

### 9.2 Runtime systems

Create dedicated systems:

```text
ParticleSystemManager
  - creates/destroys the runtime instances
  - updates the simulation
  - handles pooling
  - exposes the global API

ParticleRenderSystem
  - collects the render packets
  - sorts by camera/render queue/material
  - fills the buffers
  - runs the draw calls

ParticleEditorService
  - isolated preview
  - gizmos
  - thumbnails
  - hot reload
```

### 9.3 Rendering pipeline

Desired integration:

```text
Opaque geometry
Skybox
Transparent geometry
Particles alpha blended
Particles additive
Distortion particles
Post-processing / bloom
Optional UI particles
```

To plan depending on the engine:

- render queues;
- shared blend states;
- accessible depth buffer;
- camera-specific particle collection;
- distance sorting for transparency;
- UI particles mode rendered in MGUI or overlay.

### 9.4 Multi-camera and editor

The system must work with:

- game camera;
- editor camera;
- several viewports;
- isolated asset preview;
- split screen;
- render to texture for the editor.

A runtime instance must not be bound to a single camera. The rendering must produce data that each camera can consume.

---

## 10. Performance

### 10.1 Base rules

- No per-frame allocation in the simulation.
- Preallocated arrays.
- Freelist for dead particles.
- Strict max particles.
- Batch by texture/material/blend mode.
- Culling before rendering.
- Update only the active instances.
- Avoid LINQ in runtime loops.
- Avoid delegates/events per particle.
- Use simple structs for the particles.
- Measure simulation time and render time.

### 10.2 Recommended budgets

Define budgets per quality level:

```text
Low quality:
  max global particles: 5 000
  max per effect: 500

Medium quality:
  max global particles: 20 000
  max per effect: 2 000

High quality:
  max global particles: 100 000+
  max per effect: 10 000+
```

These values depend heavily on the rendering, the sorting, the backend and the hardware.

### 10.3 Editor profiling

Display in the Particle Editor:

- live particles;
- particles emitted per second;
- particles dead per second;
- max particles reached;
- simulation CPU time;
- render CPU time;
- draw calls;
- number of materials/textures;
- estimated memory;
- approximate overdraw if possible.

### 10.4 LOD

Advanced features:

- reduce rate over time with distance;
- reduce max particles;
- disable some emitters;
- change texture/material;
- disable collisions;
- disable lighting;
- replace with a sprite impostor;
- full cull beyond a distance.

---

## 11. Modern editor UX

### 11.1 Property organization

The editor must avoid a huge flat panel.

Recommended organization:

```text
Particle Effect
  General
  Parameters
  Emitters
    Emitter: Smoke
      General
      Emission
      Shape
      Initial
      Simulation
      Renderer
      Debug
```

### 11.2 Search and filters

Useful features:

- property search;
- hide advanced properties;
- show only modified values;
- show only active modules;
- favorites;
- reset section.


### Presets not built

Effect presets: Explosion, Magic hit, Rain, Snow, Dust footstep, Projectile trail, UI sparkle (the editor offers Default, Fire Loop, Smoke Puff, Spark Burst).

Module presets: fade out alpha; grow then shrink; gravity sparks; smoke upward drift; fire gradient; additive magic glow.

### 11.5 Timeline

Even in V1, a simple timeline is useful:

- duration;
- start delay;
- bursts;
- time cursor;
- loop region;
- event markers.

Advanced version:

- time scrub;
- simulation cache;
- burst visualization;
- events;
- audio/cutscene synchronization.

---

## 12. Recommended minimal API

### 12.1 Runtime API

```csharp
public interface IParticleSystem
{
    bool IsPlaying { get; }
    bool IsPaused { get; }
    bool IsAlive { get; }

    void Play();
    void Pause();
    void Stop(bool clearParticles = true);
    void Restart();
    void Emit(int count);

    void SetFloat(string parameterName, float value);
    void SetVector3(string parameterName, Vector3 value);
    void SetColor(string parameterName, Color value);
}
```

### 12.2 Editor API

```csharp
public interface IParticlePreviewService
{
    ParticlePreviewSession CreateSession(ParticleEffectAsset asset);
    void DestroySession(ParticlePreviewSession session);
    void RenderPreview(ParticlePreviewSession session, RenderTarget2D target, float deltaTime);
}
```

### 12.3 Asset API

```csharp
public interface IParticleEffectSerializer
{
    ParticleEffectAsset Load(string path);
    void Save(ParticleEffectAsset asset, string path);
    bool CanMigrate(int version);
    ParticleEffectAsset Migrate(ParticleEffectAsset asset);
}
```

### Phase 8 — Modular V2

- ⬜ Introduce the `IParticleModule` interface.
- ⬜ Separate the Spawn/Initialize/Update/Render modules.
- ⬜ Add an editable module order.
- ⬜ Add module enabling/disabling.
- ⬜ Add exposed parameters.
- ⬜ Add runtime bindings.
- ⬜ Add custom C# modules.

### Phase 9 — Advanced rendering

- ⬜ Add stretched billboard.
- ⬜ Add velocity alignment.
- ⬜ Add soft particles.
- ⬜ Add distortion.
- ⬜ Add trails.
- ⬜ Add ribbons.
- ⬜ Add mesh particles.
- ⬜ Add lit/emissive particles.

### Phase 10 — Advanced simulation

- ⬜ Add simple collisions.
- ⬜ Add sub emitters.
- ⬜ Add events on death/collision.
- ⬜ Add local forces.
- ⬜ Add turbulence/noise.
- ⬜ Add LOD.
- ⬜ Add GPU instancing.
- ⬜ Study GPU simulation depending on the MonoGame backend.


---

## 16. MonoGame-specific points of attention

### 16.1 SpriteBatch

`SpriteBatch` is convenient to start with, especially in 2D, but it must not become the only particle rendering architecture.

Limits to anticipate:

- less control over per-particle data;
- sorting and batching limited by the SpriteBatch modes;
- more specific shaders harder to organize;
- transition to ribbons/mesh particles less natural.

Recommended approach:

- V1: SpriteBatch accepted for 2D/simple;
- V1/V2: create a dedicated particle renderer with dynamic vertex buffers;
- V2+: consider instancing for the billboards;
- V4: study GPU simulation only if the CasaEngine backend allows it.

### 16.2 DynamicVertexBuffer

For 3D billboard particles, generating dynamic quads is a good intermediate step:

- one dynamic vertex buffer;
- one shared index buffer;
- 4 vertices per particle;
- 6 indices per particle;
- CPU-side sorting if needed;
- batch by material/blend mode.

### 16.3 MGFX shaders

Plan several effects/shaders:

- particle unlit alpha;
- particle additive;
- particle flipbook;
- particle soft;
- particle distortion;
- particle lit.

Do not do everything in a single, too complex shader in V1.

---

## 17. Final design recommendation

For CasaEngine, the best trajectory is:

1. **Simple but clean CPU V1**, with asset, component, emitters, curves, gradients, editor preview and JSON.
2. **Production-ready V1.5**, with undo/redo, presets, thumbnails, hot reload, flipbooks and profiling.
3. **Modular V2**, with stackable modules and exposed parameters.
4. **Advanced rendering V3**, with trails, ribbons, soft particles, distortion, lit particles.
5. **GPU/large scale V4**, only after having a reliable CPU base and a dedicated renderer.

The priority must be editor ergonomics: a particle system without preview, curves, gradients, presets and hot reload will be technically usable, but not very productive.

---

## 18. Inspiration references

These references serve to align the spec with concepts used in current engines:

- Unity Particle System modules: https://docs.unity3d.com/6000.4/Documentation/Manual/ParticleSystemModules.html
- Unity Visual Effect Graph contexts: https://docs.unity3d.com/Packages/com.unity.visualeffectgraph%4017.0/manual/Contexts.html
- Unreal Engine Niagara overview: https://dev.epicgames.com/documentation/unreal-engine/overview-of-niagara-effects-for-unreal-engine
- Unreal Engine Niagara key concepts: https://dev.epicgames.com/documentation/unreal-engine/key-concepts-in-niagara-effects-for-unreal-engine
- Godot GPUParticles3D: https://docs.godotengine.org/en/stable/classes/class_gpuparticles3d.html
- Godot ParticleProcessMaterial: https://docs.godotengine.org/en/stable/classes/class_particleprocessmaterial.html
- MonoGame SpriteBatch API: https://docs.monogame.net/api/Microsoft.Xna.Framework.Graphics.SpriteBatch.html
- MonoGame DynamicVertexBuffer API: https://docs.monogame.net/api/Microsoft.Xna.Framework.Graphics.DynamicVertexBuffer.html

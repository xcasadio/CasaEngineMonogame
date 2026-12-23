# CasaEngine — Particle system

> **Status:** Partial
> **Verified against:** `9f08ec813`
> **Verification:** code, build, tests
> **Summary:** The CPU billboard particle system: `.particle` effect assets, fixed authoring modules, runtime pools, render packets, `ParticleSystemComponent`, and the editor tools around them. Stackable modules, GPU simulation and the other roadmap items are in the design notes.
> **Code:** `CasaEngine/Framework/Particles/`, `ParticleSystemComponent`, `ParticleRendererComponent`, `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs`

The system has three layers: authoring data (`ParticleEffectAsset`), runtime state (`ParticleRuntimeInstance`) and rendering (`ParticleRenderPacket` extraction plus `ParticleRendererComponent`). Everything is CPU based. The V1-to-V2 direction (modules compiled into an internal runtime pipeline) is in [particle-system-v1-v2-migration.md](particle-system-v1-v2-migration.md); the unbuilt specification (stackable modules, GPU, collisions, trails, lit particles, overrides, budgets) is in [particle-system-features-design-notes.md](particle-system-features-design-notes.md).

## Architecture

```text
ParticleEffectAsset (.particle JSON, ParticleEmitterDefinition list)
        | ParticleSystemComponent builds
ParticleRuntimeInstance -> one ParticleEmitterRuntime per emitter (fixed Particle[] pool)
        | ParticleRenderPacketExtractor.Extract (per Draw)
List<ParticleRenderPacket>  -> ParticleRendererComponent.Submit
        | IViewFlushableRenderer.Flush(in RenderFrame)
sort, camera-facing quads, DrawUserIndexedPrimitives per state run
```

The asset never holds live particles: several components can share one asset (held through an `AssetHandle<ParticleEffectAsset>`, ADR-0037) and each builds its own `ParticleRuntimeInstance`.

## Effect asset

`ParticleEffectAsset` (`CasaEngine/Framework/Particles/Authoring/ParticleEffectAsset.cs`) derives from `ObjectBase` (`Id`, `Name`). It carries `Version` (`CurrentVersion = 2`) and `Emitters` (`List<ParticleEmitterDefinition>`). `Validate()` returns an error list: version above zero, at least one emitter, no null emitter, and the per-module checks below. Files use the extension `.particle` (`Constants.FileNameExtensions.Particle`); `ParticleEffectAssetLoader` (registered in `AssetLoaderRegistry`) parses the JSON and calls `ParticleEffectAsset.Load`, returning `null` and logging on failure.

### ParticleEmitterDefinition

| Member | Default | Validation |
|---|---|---|
| `Name` | `"Emitter"` | |
| `Enabled` | `true` | |
| `Duration` | 5.0 s | finite, greater than 0 |
| `Looping` | `true` | |
| `StartDelay` | 0 | finite, not negative |
| `MaxParticles` | 1000 | greater than 0 |
| `Emission` (`ParticleEmissionModule`) | | module present |
| `Shape` (`ParticleShapeModule`) | | module present |
| `Initial` (`ParticleInitialModule`) | | module present |
| `Simulation` (`ParticleSimulationModule`) | | module present |
| `Renderer` (`ParticleRendererModule`) | | module present |

`Enabled` is serialized and editable but the runtime does not read it (`ParticleEmitterRuntime` and `ParticleRenderPacketExtractor` never test it; D8, see [particles.md](particles.md#limitations)).

### Modules

| Module | Members (default) |
|---|---|
| `ParticleEmissionModule` | `RateOverTime` 10 (finite, not negative); `Bursts` (`ParticleBurst`: `Time` in seconds, `CountMin`/`CountMax` default 1, the setters keep `Min <= Max`) |
| `ParticleShapeModule` | `ShapeType` `Point`; `Size` (`Vector3.One`, finite, not negative); `Radius` 1; `AngleDegrees` 25 (0 to 180); `EmitFromShell` false |
| `ParticleInitialModule` | `Lifetime` 1 to 2 s; `Speed` 1 to 3; `Rotation` 0 to 360 degrees; `AngularVelocity` -90 to 90 degrees/s; `Size` (`Vector2Range`) constant `(1, 1)`; `StartColor` (`ColorGradient`) white |
| `ParticleSimulationModule` | `SimulationSpace` `Local`; `Gravity` `(0, -9.81, 0)`; `GravityScale` 0; `Drag` 0 (not negative); `SizeOverLifetime`, `AlphaOverLifetime`, `VelocityOverLifetime` (`FloatCurve`, constant 1); `ColorOverLifetime` (`ColorGradient`, white) |
| `ParticleRendererModule` | `RenderMode` `Billboard`; `TextureAssetId` (`Guid.Empty`); `Flipbook`; `BlendMode` `Alpha`; `SortMode` `None`; `DepthTest` true; `DepthWrite` false; `RenderQueue` 3000 (not negative); `Layer` 0; `AlwaysVisible` false |
| `ParticleFlipbookModule` | `Columns` 1, `Rows` 1, `FrameCount` 1 (between 1 and columns times rows), `RandomStartFrame` false, `FramesPerSecond` 0 (finite, not negative), `FrameOverLifetime` (`FloatCurve`, constant 0); `EffectiveFrameCount` clamps `FrameCount` to the atlas capacity |

Enums (`ParticleEnums.cs`): `ParticleBlendMode` (`Alpha`, `Additive`, `Multiply`), `ParticleSortMode` (`None`, `Distance`, `Layer`), `ParticleShapeType` (`Point`, `Circle`, `Box`, `Sphere`, `Cone`), `ParticleSimulationSpace` (`Local`, `World`), `ParticleRenderMode` (`Billboard`, `Sprite`), `ParticlePlaybackState` (`Stopped`, `Playing`, `Paused`).

### Value types

- `FloatRange`, `Vector2Range`: immutable `Min`/`Max` (`FloatRange` swaps reversed bounds and rejects non-finite values), `Sample(ref ParticleRandom)`, `Constant(...)`.
- `FloatCurve`: sorted keys (time, value), `AddKey`, `RemoveKeyAt`, `Clear`. `Evaluate(time)` clamps time to 0..1, is linear between keys, holds the first/last key value outside them and returns 0 when empty. Factories: `Constant`, `FadeIn`, `FadeOut`, `Bell`, `Pulse`, `EaseOut`, `Pop`.
- `ColorGradient`: separate sorted colour keys and alpha keys, `Evaluate(time)`; when alpha keys exist they override the colour alpha. Factories: `Constant`, `White`, `Fire`, `Smoke`, `MagicBlue`, `Spark`, `Ember`.
- `ParticleRandom`: small deterministic generator (`NextUInt`, `NextFloat01`, `NextFloat`, `NextInt` inclusive bounds) seeded per emitter.

## Runtime

### ParticleRuntimeInstance and ParticleEmitterRuntime

`ParticleRuntimeInstance(asset, randomSeed = 1)` creates one `ParticleEmitterRuntime` per emitter (emitter seed `randomSeed + index * 747796405`; a zero seed becomes 1). Each emitter preallocates `Particle[MaxParticles]`, an alive list and a free list; nothing is resized during `Update` or `Draw`, and spawning stops silently when the pool is full. `Particle` (`Runtime/Particle.cs`) holds `IsAlive`, `Age`, `Lifetime`, `Position`, `InitialVelocity`, `Velocity`, `StartSize`, `Size`, `Rotation`, `AngularVelocity`, `StartColor`, `Color`, `Alpha`, `FlipbookStartFrame`, `FlipbookFrame`.

Instance members: `Play`, `Pause`, `Stop(clearParticles)`, `Restart(clearParticles = true)`, `Emit(count)`, `Update(dt)` (returns emitted count), `UpdateEmission`, `AdvancePlayback`, `Clear`, `UpdateBounds`, `PlaybackState`, `SimulationSpeed`, `EmissionScale` (both finite and not negative), `AliveCount`, `IsAlive`, `Bounds`/`HasBounds` and `Metrics` (`ParticleRuntimeMetrics`: `Capacity`, `AliveCount`, `DeadCount`, `LastEmittedCount`, `LastKilledCount`, `MaxAliveCountReached`, `MaxReached`, `SimulationCpuMilliseconds`).

### Playback and emission

- `PlaybackTime` advances by `dt * SimulationSpeed` while `Playing`. Before `StartDelay` nothing is emitted. A looping emitter cycles every `Duration`; a non-looping emitter goes to `Stopped` once the active time reaches `Duration` (living particles keep simulating; `IsAlive` stays true while any is alive).
- Continuous emission: `RateOverTime * EmissionScale` particles per second with a fractional accumulator, so low frame rates lose no particles.
- Bursts: `ParticleBurst.Time` is in seconds inside the cycle (it must be between 0 and `Duration` to fire), and fires once per cycle when the playback crosses it. The count is sampled between `CountMin` and `CountMax` and multiplied by `EmissionScale`. A burst at time 0 fires on the first active update.
- `Emit(count)` spawns immediately on every emitter, whatever the playback state.
- `Stop` resets playback time, cycle and the emission accumulator, and re-seeds the random generator from the emitter seed (a restart replays the same sequence).
- `Paused` freezes emission and simulation; `SimulationSpeed <= 0` freezes both too.

### Spawning (`FixedParticleEmitterRuntimeModules`)

Position and direction come from `ParticleShapeSampler.Sample`:

| Shape | Position | Direction |
|---|---|---|
| `Point` | origin | `+Y` |
| `Circle` (XY plane) | random angle; radius uniform in the disc, or exactly `Radius` with `EmitFromShell` | outward from the centre (`+Y` at the centre) |
| `Box` | uniform in the box of `Size` (or on one random face with `EmitFromShell`) | outward; the face normal on the shell |
| `Sphere` | uniform in the volume of `Radius`, or on the surface with `EmitFromShell` | outward |
| `Cone` | origin | uniformly inside the cone of half-angle `AngleDegrees` around `+Y` (on the cone surface with `EmitFromShell`) |

Then `Lifetime`, `Speed`, `Size` are sampled (lifetime floored at 0.0001 s), `Rotation` and `AngularVelocity` are authored in degrees and stored in radians, `StartColor` is evaluated at time 0, and the flipbook frame is chosen (random start frame when enabled). With `SimulationSpace = World` the sampled position and direction are transformed by the emitter world matrix at spawn time.

### Update

For each living particle: `Age += dt`; at `Age >= Lifetime` it is killed. Otherwise `Velocity += Gravity * GravityScale * dt`; when `Drag > 0`, `Velocity *= max(0, 1 - Drag * dt)`; `Position += Velocity * VelocityOverLifetime(t) * dt`; `Rotation += AngularVelocity * dt`; `Size = StartSize * SizeOverLifetime(t)`; `Color = StartColor * ColorOverLifetime(t)` (per channel product); `Alpha = Color.A / 255 * AlphaOverLifetime(t)`; the flipbook frame is resolved. `t` is `Age / Lifetime`.

Flipbook frame (`ParticleEmitterRuntime.ResolveFlipbookFrame`): with `FramesPerSecond > 0` the frame is `start + floor(age * fps)` wrapped over the frame count; otherwise `start + floor(clamp(FrameOverLifetime(t), 0, 1) * frameCount)` clamped to the last frame. The frame is chosen per particle, with no frame events.

### Simulation space and bounds

`Local` keeps positions in emitter-local space; `World` stores them in world space. A `Local` emitter is drawn around the world origin and not around its entity, because nothing applies the world matrix to its positions at draw time (D1 of [the review](../audits/retrodoc-review-particles.md); see [particles.md](particles.md#limitations)). `ParticleRenderPacketExtractor` copies `Particle.Position` unchanged, and the runtime applies the world matrix only to the bounds (`WorldBounds` of a `Local` emitter is the local box transformed by the world matrix). The built-in editor presets and the demo all use `World`.

`UpdateBounds` builds an axis-aligned box from living particle positions padded by half the largest size component; `ParticleRuntimeInstance.Bounds` is the union of the emitters.

### Internal module seam

`ParticleEmitterRuntime` runs its spawn and update through the internal interfaces `IParticleEmitterInitializeModule` and `IParticleEmitterUpdateModule` (`Runtime/ParticleRuntimeModuleInterfaces.cs`), implemented by one `FixedParticleEmitterRuntimeModules` built from the emitter definition. They are not public and there is no module list in the asset.

## Rendering

### Packets and sorting

`ParticleRenderPacketExtractor.Extract(instance, cameraPosition, colorTint, destination)` clears `destination` and adds one `ParticleRenderPacket` per living particle: position, size, rotation, colour (particle colour multiplied by `ColorTint`), alpha, texture id, flipbook columns/rows/frame, blend mode, sort mode, render mode, depth test/write, render queue, layer, emitter and particle index, and squared camera distance.

`ParticleRendererComponent` (`DrawableGameComponent`, `IViewFlushableRenderer`) collects packets with `Submit` and draws them in `Flush(in RenderFrame, RenderStats)`. `ParticleRenderPacketSorter` (insertion sort) orders by `RenderQueue`, then `Layer`, then, when either packet has `SortMode.Distance`, far to near. `ParticleSortMode.Layer` has no behaviour of its own: queue and layer always apply.

### Drawing

Each packet becomes a camera-facing quad (camera right/up from the view matrix, rotated by the particle rotation); the vertex and index buffers (`VertexPositionColorTexture`) grow when needed (`EnsureCapacity`) and are drawn with `DrawUserIndexedPrimitives`. Consecutive packets with the same blend mode, depth test, depth write and texture are drawn in one call. The effect is `BuiltInShaderCatalog.TexturedPrimitiveContentName` (`TexturedPrimitive.fx`), cloned. State: `RasterizerState.CullNone`, `SamplerState.LinearClamp`; blend `Alpha` = `BlendState.AlphaBlend`, `Additive` = `BlendState.Additive`, `Multiply` = a custom state; the previous blend, depth stencil, rasterizer, sampler 0 and index buffer are restored afterwards. `RenderMode` is carried in the packet but the renderer always draws billboards.

Textures are resolved from `TextureAssetId` through `AssetContentManager.Acquire<TextureAsset>` and cached; an empty id, a missing asset or a load failure uses a 2x2 magenta/white fallback texture, without a log message and without a retry (D3, see [particles.md](particles.md#limitations)). Flipbook UVs are computed per packet from columns, rows and frame index (`GetFlipbookTextureCoordinates`).

Counters on the component (reset each `Update`): `FrameFlushedParticleCount`, `FrameDrawCallCount`, `FrameTextureBindCount`, `FrameStateChangeCount`, `FrameFlushCpuMilliseconds`; they also feed `RenderStats` (`ParticleCount`, `TransparentItems`, `ParticleRenderCpuMilliseconds`, state changes, effect binds).

## ParticleSystemComponent

`ParticleSystemComponent` (`[DisplayName("Particle System")]`, `SceneComponent`, `CasaEngine/Framework/Scene/Entities/Components/ParticleSystemComponent.cs`):

| Property | JSON key | Default |
|---|---|---|
| `ParticleEffectAssetId` | `particle_effect_asset_id` | `Guid.Empty` |
| `PlayOnStart` | `play_on_start` | true |
| `Looping` | `looping` | true (applied to every emitter when the runtime is rebuilt, overriding the emitter value; D7, see [particles.md](particles.md#limitations)) |
| `SimulateInEditor` | `simulate_in_editor` | true |
| `SimulationSpeed` | `simulation_speed` | 1 (finite, not negative) |
| `EmissionScale` | `emission_scale` | 1 (finite, not negative) |
| `ColorTint` | `color_tint` | white |

Read-only: `ParticleEffectAsset`, `RuntimeInstance`, `LastEmittedCount`, `LastExtractedPacketCount`, `LastExtractionCpuMilliseconds`, `AlwaysVisible` (true when any emitter has `Renderer.AlwaysVisible`; no culling code reads it). Methods: `Play`, `Pause`, `Stop(clearParticles = true)`, `Restart(clearParticles = true)`, `Emit(count)`, `SetParticleEffectAsset(asset)` (the caller keeps ownership), `ClearParticleEffectAsset`.

`InitializeWithWorld` finds the `ParticleRendererComponent` of the game, loads the asset by id (`AssetContentManager.Acquire`) and builds the runtime; it does not play. `OnEnable` restarts the effect from the beginning when `PlayOnStart` (ADR-0257), and `OnDisable` stops it and clears its particles. `Detach` releases the asset handle. `Update` runs at most once per `World.UpdateSequence`, only when the entity is enabled, and not in an editor-preview world when `SimulateInEditor` is false. `Draw` needs `World.CurrentRenderFrame`; it extracts packets with the frame camera position and submits them. `GetBoundingBox` returns the runtime bounds when there are living particles, otherwise an authoring estimate (largest of shape radius or box half-size plus half the largest particle size, at least 0.5, per emitter) transformed by the world matrix. `EditorEntityJsonSerializer.SaveParticleSystemComponent` writes the same keys.

## Serialization

`ParticleEffectAssetJsonSerializer` (`Save`, `Load`, `CanMigrate`, `MigrateToCurrent`) writes `id`, `name`, `type` (`ParticleEffectAsset`), `version` and `schema_version` (both `CurrentVersion`), and `emitters`. `Load` accepts versions from 1 to `CurrentVersion` (a newer version throws `InvalidOperationException`; a file with no `version` key is read as `CurrentVersion`) and `MigrateToCurrent` only rewrites `version` and `schema_version`; every missing field falls back to the defaults above, so a file without the newer fields loads (D12, see [particles.md](particles.md#limitations)). Emitter keys: `name`, `enabled`, `duration`, `looping`, `start_delay`, `max_particles`, and the objects:

| Object | Keys |
|---|---|
| `emission` | `rate_over_time`, `bursts` (`time`, `count_min`, `count_max`) |
| `shape` | `shape_type`, `size` (`x`,`y`,`z`), `radius`, `angle_degrees`, `emit_from_shell` |
| `initial` | `lifetime`, `speed`, `rotation`, `angular_velocity` (`min`,`max`), `size` (`min`,`max` as `x`,`y`), `start_color` |
| `simulation` | `simulation_space`, `gravity`, `gravity_scale`, `drag`, `size_over_lifetime`, `alpha_over_lifetime`, `velocity_over_lifetime` (`keys` of `time`,`value`), `color_over_lifetime` |
| `renderer` | `render_mode`, `texture_asset_id`, `flipbook` (`columns`, `rows`, `frame_count`, `random_start_frame`, `frames_per_second`, `frame_over_lifetime`), `blend_mode`, `sort_mode`, `depth_test`, `depth_write`, `render_queue`, `layer`, `always_visible` |

A gradient is `color_keys` (`time`, `color` as `r`,`g`,`b`,`a`) and `alpha_keys` (`time`, `alpha`). Enums are written by name. Textures are referenced by asset GUID (`texture_asset_id`), never by object.

## Editor

- **Content Browser**: `.particle` items open in `ParticleAssetInspectorPanel`; folders offer `Create Particle Preset` entries (Default, Fire Loop, Smoke Puff, Spark Burst, built in `GameEditor`). Assets get a thumbnail rendered by `ParticleSceneThumbnailRenderer` from a real preview scene.
- **Inspector** (`ParticleAssetInspectorPanel`): name, `Add Emitter`/`Remove`, and per emitter: name, enabled, duration, looping, max particles, rate, bursts (time, min, max, add/remove), shape type, lifetime, speed, size min/max, start colour and gradient, texture selector, blend mode, the flipbook fields (columns, rows, frames, random frame, FPS, curve), and the size, alpha, velocity curves and the colour-over-lifetime gradient. Curve editors offer `Add Key` and presets (constant, fade in, fade out, bell, pulse, ease out, pop); gradient editors offer white, fire, smoke, magic blue, spark, ember. Every edit goes through `EditorHistoryService` (undo/redo), marks the asset dirty by comparing a serialized snapshot, and `Save`/`Reload` buttons write through `EditorAssetWriterService`. Other authoring fields (start delay, shape size/radius/angle/shell, rotation, angular velocity, gravity, drag, simulation space, render mode, sort mode, depth, render queue, layer, always visible) have no inspector field; they are edited in the JSON or by code.
- **Preview** (`ParticlePreviewViewport`, ADR-0307): the tab shows the preview world in the standard viewport (editor camera and its controls, framing of the effect when the tab opens and with F, grid; a click selects the effect, which highlights its emitter shapes) under a toolbar with Play, Pause, Stop and Restart. The Inspector shows, above the emitters, the preview status, a metrics line (alive, dead, emitted/killed, max alive reached, state, speed), `Loop` and the `Sim Speed` slider (0 to 3). The former mouse-wheel zoom and Reset Camera button are replaced by the standard camera.
- **Scene**: dropping a `.particle` item on an entity in `EntitiesPanel` creates or updates its `ParticleSystemComponent` (undoable, through `EditorParticleSystemComponentService`). `EditorParticleWireOverlayRenderer` draws the emission shape gizmos (cross, circle, box, sphere, cone) and the runtime bounds.
- **Hot reload**: saving a `.particle` asset triggers `CasaEngineGame.ReloadParticleAsset`, which rebuilds the runtime of every `ParticleSystemComponent` using the asset and invalidates the views (`ParticleHotReloadMetrics`).
- **Remote control**: the `casa-editor` remote exposes `particle.create`, `particle.get`, `particle.set_property`, `particle.save` and `particle.drop` (`EditorRemoteParticleCommands`).

## Demo and tests

`ParticleSystemDemo` (title "Particle system demo", `CasaEngine.Demos/Demos/ParticleSystemDemo.cs`) shows an additive looping fire, recurring spark bursts and alpha smoke puffs; the spark bursts are simulated but draw nothing visible (D17, see [particles.md](particles.md#limitations)). Tests are in `CasaEngine.Tests/Particles/` (curves, gradients, ranges, emission, playback, simulation, flipbook, shape sampler, bounds, buffers, stability, packet extractor and sorter, serializer, asset, component).

## Limits

- Billboards only: `ParticleRenderMode.Sprite` is serialized but not drawn differently; no stretched or velocity-aligned billboards, trails, ribbons or mesh particles.
- No collisions, sub-emitters, events, force fields, soft particles, lighting, GPU simulation or instancing.
- Modules are fixed properties; curves and gradients are linear and normalized to 0..1.
- `ParticleEmitterDefinition.Enabled` and `ParticleRendererModule.AlwaysVisible` are stored but not consumed at runtime (D8, see [particles.md](particles.md#limitations)).
- No stop action, prewarm, authoring-level seed or effect parameters/overrides.
- Batching is per texture, blend and depth state, not per custom material.
- The preview uses an isolated world and does not guarantee identical results in every game world.

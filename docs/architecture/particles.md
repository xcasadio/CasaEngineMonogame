# Particles architecture

> **Status:** Implemented
> **Verified against:** `9f08ec813`
> **Verification:** code, build, tests
> **Summary:** How a `.particle` asset becomes quads on screen: the authoring types, the per-emitter runtime pools, the packet extraction and sort, `ParticleRendererComponent`, the serialization and its version handling, who owns what, and the defects of the review that sit in these paths.
> **Code:** `CasaEngine/Framework/Particles/` (`Authoring/`, `Runtime/`, `Rendering/`, `Serialization/`), `CasaEngine/Framework/Scene/Entities/Components/ParticleSystemComponent.cs`, `CasaEngine/Framework/Application/Components/ParticleRendererComponent.cs`, `CasaEngine/Framework/Assets/Loaders/ParticleEffectAssetLoader.cs`, `CasaEngine/Framework/Rendering/DefaultViewPipeline.cs`

This document describes the particle system (S19 of the retrodocumentation audit) as the code stands. For usage see [../engine/particles.md](../engine/particles.md); the editor tool is in [../editor/particles-editor.md](../editor/particles-editor.md). Defects found by the review are written where the behaviour is described, with their identifier and a link to [the review](../audits/retrodoc-review-particles.md). There is no OpenSpec spec for particles.

## Solutions and projects

Both solutions contain the runtime project `CasaEngine/CasaEngine.csproj`. Every runtime type of the system is in it.

| Project | What it holds for particles |
|---|---|
| `CasaEngine` | `Framework/Particles/` (19 files), the two components, the asset loader, hot reload (`CasaEngineGame.ReloadParticleAsset`) |
| `CasaEngine.EditorServices` | `EditorEntityJsonSerializer.SaveParticleSystemComponent` (writes the component keys), `Particles/EditorParticleSystemComponentService` |
| `CasaEngine.Editor` | `ParticleAssetInspectorPanel`, `ParticlePreviewViewport`, `ParticleSceneThumbnailRenderer`, overlays (`EditorParticleOverlayCollector`, `EditorParticleWireOverlayRenderer`), `EditorRemoteParticleCommands` |
| `CasaEngine.Demos` | `Demos/ParticleSystemDemo.cs` |
| `CasaEngine.Tests` | `Particles/` (18 files, namespace `CasaEngine.Tests.Particles`) |

## Runtime and editor boundary

The runtime never references the editor. Loading (`ParticleEffectAssetLoader`, `ParticleEffectAssetJsonSerializer.Load`) and execution are in `CasaEngine`. The serializer is a runtime type with both `Save` and `Load`; asset saving from the editor goes through `EditorAssetWriterService` (see the editor guide). The editor Inspector (`ParticleAssetInspectorPanel.TryLoadAsset`) and the thumbnail renderer (`ParticleSceneThumbnailRenderer.TryLoadParticleAsset`) each read the same JSON themselves: with the runtime loader, three paths with three error treatments (X1 in the review).

## Dependencies

- Depends on: MonoGame (`Vector3`, `Matrix`, `Color`, `BoundingBox`, `GraphicsDevice`, `Effect`), `CasaEngine.Framework.Assets` (`AssetContentManager`, `AssetHandle<T>`, the texture asset), `BuiltInShaderCatalog.TexturedPrimitiveContentName` (the effect `TexturedPrimitive.fx`), `RenderFrame` and `RenderStats`, the scene (`SceneComponent`, `World.UpdateSequence`, `World.CurrentRenderFrame`, `World.ExecutionPolicy`).
- Depended on by: `CasaEngineGame` (creates the renderer, hot reload), the editor tools above, `EditorEntityJsonSerializer`.
- Graph limit: this list comes from reading and `rg`, not from a CodeGraph query.

## Responsibilities

| Type | Path | Duty |
|---|---|---|
| `ParticleEffectAsset` | `Particles/Authoring/ParticleEffectAsset.cs` | Authoring asset: `Version`, `Emitters`, `Validate()` |
| `ParticleEmitterDefinition` and the five modules | `Particles/Authoring/ParticleEmitterDefinition.cs` | Authoring data of one emitter and its per-module `Validate` |
| `FloatCurve`, `ColorGradient`, `FloatRange`, `Vector2Range`, `ParticleBurst` | `Particles/Authoring/` | Value types of the modules |
| `ParticleRandom` | `Particles/Authoring/ParticleRandom.cs` | Small deterministic generator held by value in each emitter runtime |
| `ParticleRuntimeInstance` | `Particles/Runtime/ParticleRuntimeInstance.cs` | One effect playing: one `ParticleEmitterRuntime` per emitter, world matrix, aggregate bounds and `ParticleRuntimeMetrics` |
| `ParticleEmitterRuntime` | `Particles/Runtime/ParticleEmitterRuntime.cs` | Fixed particle pool, alive and free lists, playback time, emission, bursts, bounds, flipbook frame |
| `FixedParticleEmitterRuntimeModules` | `Particles/Runtime/ParticleRuntimeModuleInterfaces.cs` | Internal: spawn values and per-frame update of a particle |
| `ParticleShapeSampler` | `Particles/Runtime/ParticleShapeSampler.cs` | Birth position and direction by shape |
| `ParticleRenderPacketExtractor`, `ParticleRenderPacket`, `ParticleRenderPacketSorter` | `Particles/Rendering/` | Living particles to packets; packet order |
| `ParticleEffectAssetJsonSerializer` | `Particles/Serialization/` | JSON `Save` and `Load`, version check |
| `ParticleSystemComponent` | `Scene/Entities/Components/` | Entity side: asset hold, runtime build, update, extraction, bounds |
| `ParticleRendererComponent` | `Application/Components/` | Game side: collects packets, sorts, builds quads, draws, textures, counters |
| `ParticleEffectAssetLoader` | `Assets/Loaders/` | `.particle` file to `ParticleEffectAsset` |

## Entry points

- Creation of the renderer: `CasaEngineGame` constructs `ParticleRendererComponent` (property `ParticleRendererComponent`) and lists it in the `IViewFlushableRenderer` array given to `RenderPipeline`.
- Registration of the loader: `AssetLoaderRegistry` calls `RegisterAssetLoader(typeof(ParticleEffectAsset), new ParticleEffectAssetLoader())`.
- Use: an entity with a `ParticleSystemComponent`; from code, `SetParticleEffectAsset(asset)`; from a world file, `particle_effect_asset_id`.
- Hot reload: `CasaEngineGame.ReloadParticleAsset(id[, asset])`.

## Lifecycles

```mermaid
flowchart TD
    A[Entity enters world] --> B[InitializeWithWorld: find ParticleRendererComponent, Acquire asset by id]
    B --> C[RebuildRuntime: new ParticleRuntimeInstance, copy component Looping to every emitter]
    C --> D{IsActiveInWorld and PlayOnStart?}
    D -- yes --> E[Play]
    D -- no --> F[Stopped; OnEnable restarts it when PlayOnStart]
    E --> G[Update each world update]
    F --> G
    G --> H[Draw: extract packets, Submit]
    I[OnDisable] --> J[Stop clearing particles]
    K[Detach] --> L[Release asset handle]
```

- **Component.** `InitializeWithWorld` calls `LoadParticleEffectAsset` (an empty id or no `AssetContentManager` does nothing). `RebuildRuntime` creates the `ParticleRuntimeInstance` (default seed 1), applies `SimulationSpeed` and `EmissionScale`, copies the component `Looping` to every emitter (D7), and plays immediately only when `PlayOnStart` and the component is already active (ADR-0257). `OnEnable` restarts it when `PlayOnStart`; `OnDisable` stops it, clears the particles and the packet list. `Detach` gives back the asset handle. `SetParticleEffectAsset` releases the handle and rebuilds; an asset passed directly is not acquired, the caller owns it.
- **Update.** `CanUpdateRuntime` needs a runtime, a world, an active component, a new `World.UpdateSequence` (one update per world update), and, in an editor preview world, `SimulateInEditor`. It then sets `WorldMatrix` (with scale) and calls `ParticleRuntimeInstance.Update`.
- **Emitter playback.** `PlaybackState` is `Stopped`, `Playing` or `Paused`. `AdvancePlayback` adds `elapsed * SimulationSpeed` to `PlaybackTime`; during `StartDelay` nothing is active; a looping emitter derives `CycleIndex` and `CycleTime`; a non-looping one goes to `Stopped` at `Duration` while alive particles continue. `Stop` resets time, cycle, accumulator and the random generator; `Restart` is `Stop` then `Play`.
- **Disposal.** The runtime has no unmanaged resource. The renderer disposes its cloned effect, its fallback texture and its texture handles.

## Update and render order

Time is elapsed seconds everywhere (the review checked emission, bursts, lifetime and flipbook): no per-frame counter.

1. World update: `ParticleSystemComponent.Update` runs `ParticleRuntimeInstance.Update`: for each emitter, `UpdateEmission` (advance playback, `EmitContinuous`, `EmitBursts`), then `SimulateParticles(elapsed * SimulationSpeed)` unless paused, then bounds and metrics.
2. Game component update: `ParticleRendererComponent` has `UpdateOrder = ComponentUpdateOrder.ParticleComponent`; its `Update` only resets the per-frame counters.
3. World draw: `ParticleSystemComponent.Draw` needs `World.CurrentRenderFrame`; it extracts packets with the frame camera position and the component `ColorTint`, then `Submit`s them to the renderer. It draws nothing itself.
4. View flush: `DefaultViewPipeline` loops over the `IViewFlushableRenderer` list in order and calls `Flush(in frame, view.RenderStats)` for each; the particle renderer takes the plain `else` branch (it does not use the transparent queue). In the list of `CasaEngineGame` it comes after `SpriteRendererComponent` and before `Line3dRendererComponent`, and the mesh transparent queue is drawn right after the last mesh renderer, which is earlier in the list. `Flush` sorts all submitted packets, builds the vertex and index buffers, draws, then clears the packet list.

With several views, `DefaultViewPipeline.RenderSceneCore` calls `view.World.Draw` before `FlushRenderers` for each view, so each view extracts its packets again with its own camera frame and the `_packets.Clear()` at the end of `Flush` takes nothing from the next view. Read from the code; no run with more than one view.

No path draws particles outside this order.

## Data flows

```mermaid
flowchart LR
    F[.particle JSON] -->|ParticleEffectAssetLoader| A[ParticleEffectAsset]
    A -->|ParticleSystemComponent.RebuildRuntime| R[ParticleRuntimeInstance]
    R --> E[ParticleEmitterRuntime Particle array]
    E -->|ParticleRenderPacketExtractor.Extract| P[List of ParticleRenderPacket]
    P -->|Submit| C[ParticleRendererComponent packets]
    C -->|Sort, BuildBillboardBuffers, DrawPackets| G[GPU]
```

- **Birth** (`FixedParticleEmitterRuntimeModules.Initialize`): `ParticleShapeSampler.Sample` gives a position and a direction; lifetime, speed, size, rotation and angular velocity are sampled; the start colour is `StartColor.Evaluate(0)` (D13: only t = 0). Only with `SimulationSpace == World` are the position and direction transformed by the world matrix.
- **Simulation** (`FixedParticleEmitterRuntimeModules.Update`): age, kill at `Lifetime`, velocity += `Gravity * GravityScale * dt`, drag, position += velocity * `VelocityOverLifetime(t)` * dt, rotation, size, colour (`StartColor` times `ColorOverLifetime(t)` per channel), alpha, flipbook frame (`ResolveFlipbookFrame`: `FramesPerSecond` times age when above 0, else `FrameOverLifetime`).
- **Extraction** (`ParticleRenderPacketExtractor.Extract`): clears the destination list, adds one `ParticleRenderPacket` per living particle with `Position = particle.Position` unchanged, the tinted colour, the renderer module fields and `DistanceToCameraSquared`.
- **Simulation space defect (D1, blocking).** Only the `World` branch of `Initialize` applies the world matrix, the extractor copies the position as is, and `DrawPackets` sets the effect matrix to `frame.View * frame.Projection` with an identity world. A `Local` particle is thus drawn at its local position in world coordinates, i.e. around the world origin; its distance for the `Distance` sort is also computed from that position. `ParticleEmitterRuntime.UpdateBounds` does transform the bounds by the world matrix for `Local`, so bounds and drawing disagree. No test covers the extracted position of a moved `Local` emitter. See [the review](../audits/retrodoc-review-particles.md).
- **Sort** (`ParticleRenderPacketSorter`): an insertion sort of the whole packet list, comparing `RenderQueue`, then `Layer`, then, if either packet has `SortMode.Distance`, far to near. The comparison is not transitive when `Distance` and `None` packets share a queue and layer (D10). `ParticleSortMode.Layer` has no code of its own.
- **Quads** (`BuildBillboardBuffers`): camera right and up from the view matrix, rotated by the particle rotation, four vertices and six indices per packet, flipbook UVs from `GetFlipbookTextureCoordinates`.
- **Draw** (`DrawPackets`): segments of consecutive packets sharing blend mode, depth test, depth write and texture id are drawn with `DrawUserIndexedPrimitives`. `RenderMode`, `AlwaysVisible`, `Enabled` are never read here (D8).

## Memory and ownership

- `ParticleEmitterRuntime` allocates, once, `Particle[MaxParticles]`, an alive-index array, a free-index array and a slot map. `Particle` is a struct; killing swaps the last alive slot into the freed one. Nothing is resized during `Update`; a full pool silently drops spawns.
- `ParticleSystemComponent` keeps one `List<ParticleRenderPacket>` (initial capacity 64), cleared by `Extract`; it grows only when needed.
- `ParticleRendererComponent` keeps its own packet list (1024), vertex and index arrays (grown by `EnsureCapacity` when a frame needs more) and, per texture id, an `AssetHandle<Texture>` held for the life of the component and released in `Dispose` (ADR-0037). `_effect` is a clone of the content effect, disposed by the component.
- The effect asset is held by the component through `AssetHandle<ParticleEffectAsset>` when loaded by id, and not held when given directly.
- A texture load failure: `TryAcquireTexture` catches every exception, disposes the handle and returns null, which `ResolveTexture` stores in the dictionary. The failure is not logged and not retried for the life of the component, and the fallback texture is drawn (D3).

## Threading

No `Task`, `Thread` or `Parallel` use found in the system. The only `lock` is in `ParticleRendererComponent.Dispose`, around `Game.RemoveGameComponent`. Everything runs on the update and draw thread.

## Events

No C# event declared in the system. Hot reload is a direct call: `CasaEngineGame.ReloadParticleAsset` resolves the asset (the one passed by the editor, or `AssetContentManager.LoadCopy`), caches it in the catalog entry, walks the entities of the current world and of every view world, calls `SetParticleEffectAsset` on each `ParticleSystemComponent` with the same asset id, invalidates the views and logs one line.

## Serialization

Writer and reader: `ParticleEffectAssetJsonSerializer` (`Save`, `Load`). The key tables are in [../engine/particle-system-features.md](../engine/particle-system-features.md#serialization) and [../engine/particles.md](../engine/particles.md#the-particle-file). Facts about versions:

- `Save` writes `version = asset.Version` and `schema_version = CurrentVersion` (2).
- `Load` reads `version` (absent: `CurrentVersion`), asks `CanMigrate` (`0 < version <= 2`), throws `InvalidOperationException` naming the version, not the file, when it refuses, then calls `MigrateToCurrent`.
- `MigrateToCurrent` rewrites only `version` and `schema_version` to 2 in the `JObject` it is given (the caller's node is modified in place). There is no transformation: the only difference between 1 and 2 is the `flipbook` object (commit `8411270cf`, "add flipbook texture sheet animation"). The mechanism would not convert a non-additive future change.
- Effect on files (silent version 1, absent version read as current, default flipbook, D12): [../engine/particles.md#versions](../engine/particles.md#versions). According to the review, the serializer test covers only the refusal of a future version (`ParticleEffectAssetJsonSerializerTests`).
- Every other key falls back to its default without a message; an emitter that is not a JSON object is skipped; a missing `emitters` array leaves the asset empty (D2).
- `GetEnum` of `JsonHelper` throws on an unknown enum name without the key (the review records this under the assets system, D1 of its review).

The component keys are written by `EditorEntityJsonSerializer.SaveParticleSystemComponent` and read by `ParticleSystemComponent.Load`.

## Asset pipeline

`.particle` files are listed in the project asset catalog. `AssetContentManager.LoadNew` finds the loader by type through the registry, and `ParticleEffectAssetLoader.LoadAsset` parses the file and calls `ParticleEffectAsset.Load`. The loader catches any exception, logs it wrapped with the file name and returns `null`; `LoadNew` turns that `null` into `InvalidOperationException` ("IAssetLoader can't load <path>"), and an id missing from the catalog throws "Asset not found with id". `ParticleSystemComponent.LoadParticleEffectAsset` calls `Acquire` without a `try`, so the exception leaves `InitializeWithWorld` (D15, see [the review](../audits/retrodoc-review-particles.md)). The asset is shared and reference counted (ADR-0037). The editor creates files from presets and saves through the editor writer; those paths are in the editor guide.

## Errors

- Loader: logs with the file name and returns null (the only particle read path that logs, X1). For the component the failure is not a null asset: `AssetContentManager.LoadNew` throws, and nothing in `LoadParticleEffectAsset` or `InitializeWithWorld` catches it (D15). The refused-version message is only in the log.
- `ParticleEffectAsset.Validate()` returns a list of messages but `Load` does not call it. Outside tests the only caller found by the review is the thumbnail renderer, which drops the list (D2, D5).
- Runtime: `ParticleEmitterRuntime` throws `ArgumentOutOfRangeException` for `MaxParticles <= 0` with no asset name, from `RebuildRuntime` when the entity is initialized (D2). `SimulationSpeed` and `EmissionScale` throw on non-finite or negative values at the component, the instance and the emitter (X4).
- A null runtime (no asset) is tolerated: update, draw and play are no-ops.
- Rendering: texture failures are swallowed (D3).
- Nothing is thrown or logged per frame in the runtime paths read.

## Extension points

None designed for contributors. `IParticleEmitterInitializeModule` and `IParticleEmitterUpdateModule` are `internal` and have one implementation, `FixedParticleEmitterRuntimeModules`, built from the emitter definition; there is no module list in the asset and no registry. A new asset type could be added through `AssetLoaderRegistry`. The unbuilt stackable-module direction is in [../engine/particle-system-v1-v2-migration-design-notes.md](../engine/particle-system-v1-v2-migration-design-notes.md).

## Performance constraints

Rules of `AGENTS.md` section 9.3, as the code stands:

- Followed: preallocated pools, arrays and `for` loops, `Particle` as struct, `ParticleRuntimeMetrics` as a `readonly record struct`, a retained packet list, buffers grown only on demand, no LINQ or lambda in the simulation or the flush, no string formatting in `Update` or `Draw` of the runtime.
- Costs: the insertion sort is quadratic in the worst case (packets of `Distance` emitters arriving in reverse order), without allocation (D10). The extractor builds one packet struct per living particle per frame. The draw call count follows the number of state segments.
- Open question: `DrawPackets` iterates the effect passes with `foreach`; whether MonoGame's `EffectPassCollection` enumerator allocates was not checked (D14).
- The CPU times are exposed (`ParticleRuntimeMetrics.SimulationCpuMilliseconds`, `LastExtractionCpuMilliseconds`, `FrameFlushCpuMilliseconds`); no figure was measured for this document.

## Patterns in use

- Three-layer split: authoring data (`Authoring/`), runtime state (`Runtime/`), render data (`Rendering/`).
- Object pool with a free list and an alive list (`ParticleEmitterRuntime`).
- Strategy seam, internal only: `IParticleEmitterInitializeModule`, `IParticleEmitterUpdateModule`.
- Flushable renderer: `ParticleRendererComponent : DrawableGameComponent, IViewFlushableRenderer`, fed by `Submit` and drained by `Flush`.
- Counted asset handle (ADR-0037).
- Duplicates the review lists, as facts: three readers of a `.particle` with different error handling (X1); `NormalizeOrFallback` copied in `ParticleShapeSampler` and `FixedParticleEmitterRuntimeModules` (X2); the same keyed linear interpolation three times in `FloatCurve.Evaluate`, `ColorGradient.EvaluateColor` and `EvaluateAlpha` (X3); validation of `SimulationSpeed` and `EmissionScale` and the elapsed-milliseconds helper copied at several levels (X4); two per-byte colour multiplications (X5); and a candidate overlap between `ParticleRenderPacketSorter` and `SortKeyGenerator` (C1). See [the review](../audits/retrodoc-review-particles.md).

## Related ADRs

- [ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md): counted asset handles (asset and texture holds).
- [ADR-0228](../decisions/0228-backfill-particle-system-implementation.md): backfill of the particle system implementation.
- [ADR-0256](../decisions/0256-an-inactive-component-is-neither-updated-nor-drawn-and-visibility-only-affects-rendering.md): an inactive component is neither updated nor drawn.
- [ADR-0257](../decisions/0257-components-register-in-onenable-and-ondisable.md): `OnEnable` and `OnDisable`.
- [ADR-0307](../decisions/0307-a-viewable-asset-opens-in-the-standard-viewport-with-its-details-in-the-inspector.md): the editor preview of a particle asset.

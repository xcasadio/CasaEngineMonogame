# Particles architecture

> **Status:** Implemented
> **Verified against:** `bbb01da66`; format version 7 and the HDR colour keys against `ee5e82177`; the presets and the start gradients against `6f76fd28f`; the loading of an invalid effect against `76fc251fb` + this change; the warnings of an effect that does not open against `a20a6f7f0` + this change; the warning of a missing particle texture against `59674e243` + this change; the loading of an unreadable effect against `2c0093922` + this change; the refusal of a mesh with invalid ranges against `54022f395` with the change that adds it; the loop of a particle component against `3ecfed651` + this change (tests); the disabled emitter against `c2f9c54ca` + this change (tests); Always Visible against `31d5ba755` + this change (tests); the shared order of the particle effects (ADR-0590) against `7488816f8` + this change (tests); the compiled passes of the simulation against `63d5312b2` + this change (tests); the effect parameters (ADR-0657) against `b261046c0` + this change (tests, demo, editor)
> **Verification:** code, manual check missing
> **Summary:** How a `.particle` asset becomes quads on screen: the authoring types, the per-emitter runtime pools, the packet extraction and sort, `ParticleRendererComponent`, the serialization and its version handling, who owns what, and the defects of the review that sit in these paths.
> **Code:** `CasaEngine/Framework/Particles/` (`Authoring/`, `Runtime/`, `Rendering/`, `Serialization/`), `CasaEngine/Framework/Scene/Entities/Components/ParticleSystemComponent.cs`, `CasaEngine/Framework/Application/Components/ParticleRendererComponent.cs`, `CasaEngine/Framework/Assets/Loaders/ParticleEffectAssetLoader.cs`, `CasaEngine/Framework/Rendering/DefaultViewPipeline.cs`

This document describes the particle system (S19 of the retrodocumentation audit) as the code stands. For usage see [../engine/particles.md](../engine/particles.md); the editor tool is in [../editor/particles-editor.md](../editor/particles-editor.md). Defects found by the review are written where the behaviour is described, with their identifier and a link to [the review](../audits/retrodoc-review-particles.md). There is no OpenSpec spec for particles.

It was checked by reading the code; nothing was built or run after the merge of `main`. Sub-emission, ground collision, mesh particles, step playback and render snapshots are only named here; [../engine/particle-system-features.md](../engine/particle-system-features.md) describes them.

## Solutions and projects

Both solutions contain the runtime project `CasaEngine/CasaEngine.csproj`. Every runtime type of the system is in it.

| Project | What it holds for particles |
|---|---|
| `CasaEngine` | `Framework/Particles/` (24 files), the two components, the asset loader, hot reload (`CasaEngineGame.ReloadParticleAsset`) |
| `CasaEngine.EditorServices` | `EditorEntityJsonSerializer.SaveParticleSystemComponent` (writes the component keys), `Particles/EditorParticleSystemComponentService` |
| `CasaEngine.Editor` | `ParticleAssetInspectorPanel`, `ParticlePreviewViewport`, `ParticleSceneThumbnailRenderer`, `ParticleTimelinePanel`, `SystemOverviewCanvas`, overlays (`EditorParticleOverlayCollector`, `EditorParticleWireOverlayRenderer`), `EditorRemoteParticleCommands` |
| `CasaEngine.Demos` | `Demos/ParticleSystemDemo.cs` |
| `CasaEngine.Tests` | `Particles/` (35 files, namespace `CasaEngine.Tests.Particles`) |

## Runtime and editor boundary

The runtime never references the editor. Loading (`ParticleEffectAssetLoader`, `ParticleEffectAssetJsonSerializer.Load`) and execution are in `CasaEngine`. The runtime serializer only loads; `ParticleEffectAssetJsonWriter`, in `CasaEngine.EditorServices/Particles/`, writes the file ([ADR-0527](../decisions/0527-the-runtime-loads-and-the-editor-saves.md)), and asset saving from the editor goes through `EditorAssetWriterService` (see the editor guide). The editor Inspector (`ParticleAssetInspectorPanel.TryLoadAsset`) and the thumbnail renderer (`ParticleSceneThumbnailRenderer.TryLoadParticleAsset`) each read the same JSON themselves: with the runtime loader, three paths with three error treatments (X1 in the review).

## Dependencies

- Depends on: MonoGame (`Vector3`, `Matrix`, `Color`, `BoundingBox`, `GraphicsDevice`, `Effect`), `CasaEngine.Framework.Assets` (`AssetContentManager`, `AssetHandle<T>`, the texture asset), `BuiltInShaderCatalog.TexturedPrimitiveContentName` (the effect `TexturedPrimitive.fx`) and `UnlitTextureContentName` (mesh particles), static models, `RenderFrame` and `RenderStats`, the scene (`SceneComponent`, `World.UpdateSequence`, `World.CurrentRenderFrame`, `World.ExecutionPolicy`).
- Depended on by: `CasaEngineGame` (creates the renderer, hot reload), the editor tools above, `EditorEntityJsonSerializer`.
- Graph limit: this list comes from reading and `rg`, not from a CodeGraph query.

## Responsibilities

| Type | Path | Duty |
|---|---|---|
| `ParticleEffectAsset` | `Particles/Authoring/ParticleEffectAsset.cs` | Authoring asset: `Version`, `Seed`, `Emitters`, `Validate()`, sub-emitter routes |
| `ParticleEmitterDefinition` and its modules | `Particles/Authoring/ParticleEmitterDefinition.cs` | Authoring data of one emitter and its per-module `Validate` |
| `FloatCurve`, `ColorGradient`, `FloatRange`, `Vector2Range`, `ParticleBurst` | `Particles/Authoring/` | Value types of the modules |
| `ParticleRandom` | `Particles/Authoring/ParticleRandom.cs` | Small deterministic generator held by value in each emitter runtime |
| `ParticleRuntimeInstance` | `Particles/Runtime/ParticleRuntimeInstance.cs` | One effect playing: one `ParticleEmitterRuntime` per emitter, world matrix, aggregate bounds and `ParticleRuntimeMetrics` |
| `ParticleEmitterRuntime` | `Particles/Runtime/ParticleEmitterRuntime.cs` | Fixed particle pool, alive and free lists, playback time, emission, bursts, bounds, flipbook frame |
| `ParticleEmitterProgram` | `Particles/Runtime/ParticleEmitterProgram.cs` | Internal: spawn values of a particle, and the passes of a step over the particles of an emitter |
| `ParticleShapeSampler` | `Particles/Runtime/ParticleShapeSampler.cs` | Birth position and direction by shape |
| `ParticleTrails` | `Particles/Runtime/ParticleTrails.cs` | Internal: the points of the ribbons of one emitter, and which ribbon belongs to which particle |
| `ParticleRenderPacketExtractor`, `ParticleRenderPacket`, `ParticleRenderPacketSorter` | `Particles/Rendering/` | Living particles to packets; packet order. The folder also holds `ParticleMeshResources`, `ParticleRenderSnapshot`, `ParticleExplicitQuad`, `ParticleStretchedQuad` and `ParticleRibbonExtractor` |
| `ParticleEffectAssetJsonSerializer` | `Particles/Serialization/` | JSON `Load`, version check |
| `ParticleEffectAssetJsonWriter` | `CasaEngine.EditorServices/Particles/` | JSON `Save` |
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
    B --> C[RebuildRuntime: new ParticleRuntimeInstance, reserve rendering, apply the component LoopingOverride if set]
    C --> D{IsActiveInWorld and PlayOnStart?}
    D -- yes --> E[Play]
    D -- no --> F[Stopped; OnEnable restarts it when PlayOnStart]
    E --> G[Update each world update]
    F --> G
    G --> H[Draw: extract packets, Submit]
    I[OnDisable] --> J[Stop clearing particles]
    K[Detach] --> L[Release asset handle]
```

- **Component.** `InitializeWithWorld` calls `LoadParticleEffectAsset` (an empty id or no `AssetContentManager` does nothing). `RebuildRuntime` creates the `ParticleRuntimeInstance` (with the `Seed` of the asset, or the seed given to `SetParticleEffectAsset`), prepares its rendering (`PrepareRendering`: capacity reserved in the renderer, model resources of mesh emitters), applies `SimulationSpeed` and `EmissionScale`, writes the component `LoopingOverride` into every emitter when it is set, and otherwise leaves each emitter as its definition says (ADR-0584), and plays immediately only when `PlayOnStart` and the component is already active (ADR-0257). `OnEnable` restarts it when `PlayOnStart`; `OnDisable` stops it, clears the particles and the packet list. An effect with an Always Visible emitter is registered with its world only while the component is active (ADR-0257, ADR-0584). `Detach` gives back the asset handle. `SetParticleEffectAsset` releases the handle and rebuilds; an asset passed directly is not acquired, the caller owns it.
- **Update.** `Update` does nothing for an owner-driven component (`OwnerDriven`, advanced by `UpdateByOwner` or `StepByOwner`); otherwise `CanUpdateRuntime` needs a runtime, a world, an active component, a new `World.UpdateSequence` (one update per world update), and, in an editor preview world, `SimulateInEditor`. It then sets `WorldMatrix` (with scale) and calls `ParticleRuntimeInstance.Update`.
- **Emitter playback.** `PlaybackState` is `Stopped`, `Playing` or `Paused`. `AdvancePlayback` adds `elapsed * SimulationSpeed` to `PlaybackTime`; during `StartDelay` nothing is active; a looping emitter derives `CycleIndex` and `CycleTime`; a non-looping one goes to `Stopped` at `Duration` while alive particles continue. `Stop` resets time, cycle, accumulator and the random generator; `Restart` is `Stop` then `Play`.
- **Disposal.** The runtime has no unmanaged resource. The model resources of mesh emitters are disposed by the component (`ReleaseRendering`). The renderer disposes its two cloned effects, its fallback and white textures and its texture handles.

## Update and render order

Time is elapsed seconds (the review, made before the merge of `main`, checked emission, bursts, lifetime and flipbook), except for step playback, which counts whole steps of a clock given by the owner.

1. World update: `ParticleSystemComponent.Update` runs `ParticleRuntimeInstance.Update`: for each emitter, `UpdateEmission` (advance playback, `EmitContinuous`, `EmitBursts`), then `SimulateParticles(elapsed * SimulationSpeed)` unless paused; then the sub-emitter events are drained, then bounds and metrics.
2. Game component update: `ParticleRendererComponent` has `UpdateOrder = ComponentUpdateOrder.ParticleComponent`; its `Update` only resets the per-frame counters.
3. World draw: `ParticleSystemComponent.Draw` needs `World.CurrentRenderFrame`; it extracts packets (from a render snapshot when the component is drawn at the render time of a clock) with the frame camera position and the component `ColorTint`, then `Submit`s them to the renderer. It draws nothing itself.
4. View flush: `DefaultViewPipeline` loops over the `IViewFlushableRenderer` list in order and calls `Flush(in frame, view.RenderStats)` for each; in the list of `CasaEngineGame` the particle renderer comes after `SpriteRendererComponent` and before `Line3dRendererComponent`. At the slot of the sprites, `ViewTransparentQueue` calls `PrepareGroups`, which sorts the groups and their packets and sends the quads of the view, then draws the groups among the translucent sprites and meshes with `DrawGroups` ([ADR-0590](../decisions/0590-a-particle-effect-is-sorted-as-one-object-among-translucent-ones.md)). `Flush` draws the groups left, prepares them first when nothing did, then clears the packets and the groups.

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
    C -->|PrepareGroups, DrawGroups| G[GPU]
```

- **Birth** (`ParticleEmitterProgram.Initialize`): `ParticleShapeSampler.Sample` gives a position and a direction; lifetime, speed, size, rotation and angular velocity are sampled; the start colour is `StartColor.Evaluate(0)` (D13: only t = 0). Size, colour, intensity and alpha are then those of the curves at t = 0, by `ApplyLifetimeCurves`, which the passes of the simulation match ([ADR-0460](../decisions/0460-a-particle-is-born-with-its-curves.md)). Only with `SimulationSpace == World` are the position, direction and added velocity transformed into world coordinates at birth.
- **Simulation** (`ParticleEmitterProgram`, compiled once from the definition, [ADR-0656](../decisions/0656-a-particle-emitter-is-a-stack-of-modules.md)): a step runs one pass per accelerating force into one reserved array, then a single loop (`Advance`) that ages, moves, meets the ground and kills, then one pass per later piece of work over the survivors, then the ribbons. There is one virtual call per pass and step, none per particle. The settings are read at each step; the pass of a size curve, a colour gradient, an alpha curve or a flipbook stays idle until its setting first changes something. Which force, motion, heading and mesh passes exist is decided when the emitter is built. The order for one particle is: age, kill at `Lifetime`, velocity += (`Gravity * GravityScale` + the attractions, vortices and directional forces) * dt, drag, position += velocity * `VelocityOverLifetime(t)` * dt, less the excess of the directional forces ([ADR-0548](../decisions/0548-a-directional-force-pushes-particles-the-same-way-at-any-step-rate.md)) (or a move against the ground plane when the emitter has a collision), the orbits and the radial forces ([ADR-0439](../decisions/0439-particle-forces.md), `ParticleForceField`, which keeps the strength of each particle beside it), per-axis damping, rotation (of a mesh on three axes: [ADR-0408](../decisions/0408-mesh-particles-rotate-on-three-axes.md), `ParticleMeshMotion`, whose state is kept beside the particle), size, colour (`StartColor` times `ColorOverLifetime(t)` per channel), alpha, flipbook frame (`ResolveFlipbookFrame`: `FramesPerSecond` times age when above 0, else `FrameOverLifetime`).
- **Extraction** (`ParticleRenderPacketExtractor.Extract`): clears the destination list, adds one `ParticleRenderPacket` per living particle with the tinted colour, the renderer module fields and `DistanceToCameraSquared`. The camera offset moves the drawn position toward the eye.
- **Stretched billboards** ([ADR-0409](../decisions/0409-particle-ribbons-and-stretched-billboards.md)): the extractor writes the four corners itself (`ParticleStretchedQuad`), as an explicit quad, from the heading kept beside the particle.
- **Ribbons** ([ADR-0409](../decisions/0409-particle-ribbons-and-stretched-billboards.md)): `ParticleRibbonExtractor` adds one packet per ribbon, before those of the particles. That packet names a range of explicit quads, one between two points, so the sort grows with the ribbons and not with their segments. `RibbonGeometry` finds the side of the ribbon and writes the corners, shared by neighbouring segments. With smoothing ([ADR-0418](../decisions/0418-smoothed-trails.md)), `RibbonGeometry.Smooth` makes the curve of one ribbon at a time in an array kept by `ParticleTrails`, at drawing only. The strongest intensity of the gradient goes to the packet and its share to the 8-bit corners.
- **Simulation space**: the position of a `World` particle is copied; the position of a `Local` particle is transformed by the world matrix of the instance, and that position is used for drawing, for the `Distance` sort and for the camera offset. `DrawPackets` sets the quad effect matrix to `frame.View * frame.Projection` with an identity world. `ParticleEmitterRuntime.UpdateBounds` transforms the bounds of a `Local` emitter by the same matrix. The defect D1 of the review no longer holds.
- **Groups** (`ParticlePacketGroup`, [ADR-0590](../decisions/0590-a-particle-effect-is-sorted-as-one-object-among-translucent-ones.md)): the packets submitted inside one `OpenGroup` scope (a particle system, a trail, a beam) or by one public `Submit`. A group is ordered by its draw order, then by the view depth of the middle of the box of its positions, then by submission; a middle that is not finite comes first.
- **Sort** (`ParticleRenderPacketSorter`): an insertion sort of compact keys of the packets of each group, which stay in place, comparing `RenderQueue`, then `Layer`, then, if either packet has `SortMode.Distance`, far to near. The comparison is not transitive when `Distance` and `None` packets share a queue and layer (D10). `ParticleSortMode.Layer` has no code of its own.
- **Quads** (`BuildBillboardVertices`): mesh packets are skipped; camera right and up from the view matrix, rotated by the particle rotation, four vertices per packet (or the corners of the explicit quads the packet names), flipbook UVs from `GetFlipbookTextureCoordinates`.
- **Draw** (`DrawPackets`): segments of consecutive packets sharing blend mode, depth test, depth write and texture id are drawn with one `DrawIndexedPrimitives` on a range of the vertex buffer, filled once for each view (`UploadQuads`), and an index buffer that only depends on the rank of a quad; a `Mesh` packet ends the segment and is drawn from the vertex and index buffers of its model (`DrawMesh`). `Sprite` is drawn like `Billboard`. `AlwaysVisible` is not read here: `ParticleSystemComponent` registers itself with its world, which adds the entity to what each view draws (`World.CollectAlwaysDrawnEntities`, ADR-0584). Nor is `Enabled` read here: a disabled emitter gives birth to nothing (`ParticleEmitterRuntime.EmitParticles`, `ParticleRuntimeInstance.DrainSubEmitterEvents`), so it has nothing to draw.

### Parameters

`ParticleRuntimeInstance` holds the current values (`ParticleParameterSet`). Each emitter reads the linked settings at the start of a step (`ParticleModuleBinder`) and writes into its own copy of them, so the asset stays shared and unchanged, and a step allocates nothing ([ADR-0657](../decisions/0657-a-particle-effect-declares-typed-parameters.md)). `ParticleSystemComponent` fills the values of a new runtime from `ParameterOverrides`, then from what the game had set on the runtime it replaces, when both play the same asset. A visual effect gives them once at its start (`VisualEffectRuntime`); a cutscene writes them through the component, and `CutsceneDirector` keeps the changes in progress to give them their final value when the play ends.

## Memory and ownership

- `ParticleEmitterRuntime` allocates, once, `Particle[MaxParticles]`, an alive-index array, a free-index array and a slot map. `Particle` is a struct; killing swaps the last alive slot into the freed one. Nothing is resized during `Update`; a full pool silently drops spawns.
- `ParticleTrails` allocates, once, a ring of `MaxPoints + 1` points per ribbon (two ribbons per particle when they outlive it). A step adds at most two points to a ring, so a render snapshot keeps the head of each ribbon and two point numbers, not the points: the ribbon of the step before stays readable. A ribbon born in a freed place goes on in the same ring for the same reason.
- `ParticleSystemComponent` keeps one `List<ParticleRenderPacket>` (initial capacity 64), cleared by `Extract`; it grows only when needed.
- `ParticleRendererComponent` keeps its own packet and group lists, a sort key array, a vertex array, and a dynamic vertex buffer and an index buffer of its size (sized by the capacities the components reserve, and grown when a frame needs more) and, per texture id, an `AssetHandle<Texture>` held for the life of the component and released in `Dispose` (ADR-0037). `_effect` is a clone of the content effect, disposed by the component.
- The effect asset is held by the component through `AssetHandle<ParticleEffectAsset>` when loaded by id, and not held when given directly.
- A texture load failure: `TryAcquireTexture` catches every exception, disposes the handle and returns null, which `ResolveTexture` stores in the dictionary. One warning with the texture id is logged and the fallback texture is drawn (D3). It is not retried, except when the editor preview calls `ForgetFailedTextures` (`ParticlePreviewResources.BeginPreview`).

## Threading

No `Task`, `Thread` or `Parallel` use found in `Framework/Particles/` and the two components. The only `lock` is in `ParticleRendererComponent.Dispose`, around `Game.RemoveGameComponent`. Everything runs on the update and draw thread.

## Events

No C# event declared in the system. Hot reload is a direct call: `CasaEngineGame.ReloadParticleAsset` resolves the asset (the one passed by the editor, or `AssetContentManager.LoadCopy`), caches it in the catalog entry, walks the entities of the current world and of every view world, calls `SetParticleEffectAsset` on each `ParticleSystemComponent` with the same asset id, invalidates the views and logs one line.

## Serialization

Writer: `ParticleEffectAssetJsonWriter.Save`; reader: `ParticleEffectAssetJsonSerializer.Load`. The key tables are in [../engine/particle-system-features.md](../engine/particle-system-features.md#serialization) and [../engine/particles.md](../engine/particles.md#the-particle-file). Facts about versions:

- `Save` writes `version` and `schema_version` 11, the module stack, or 12 when the effect has a parameter or a link (`ParticleEffectAssetJsonWriter.GetWrittenVersion`), whatever `asset.Version` is; it refuses a stack the reader would refuse. `schema_version` is never read.
- `Load` reads `version` (absent: `LegacyWriteVersion`, 2), asks `CanMigrate` (`0 < version <= CurrentVersion`, 12), throws `InvalidOperationException` naming the version, not the file, when it refuses, rewrites both headers of the `JObject` it is given to `max(version, 2)` (the caller's node is modified in place) and sets `asset.Version` to 12.
- Versions up to 10 have one fixed object per group of settings: `LoadFixedGroups` converts them into modules, adding a module only for a value that differs from what an absent one means, then lists the modules by section, the forces staying together in their order. Version 11 is read module by module from the settings each type describes (`EmitterModuleSettings`, [ADR-0656](../decisions/0656-a-particle-emitter-is-a-stack-of-modules.md)). A key that needs a higher version than the file declares throws `JsonSerializationException` with its path.
- Effect on files (silent version 1, absent version read as 2, default flipbook, D12): [../engine/particles.md#versions](../engine/particles.md#versions). The serializer tests (`ParticleEffectAssetJsonSerializerTests`) have changed since the review and were not reread.
- Most other keys fall back to their default without a message (the newer modules check theirs and throw with the path); an emitter that is not a JSON object is refused with its rank; a missing `emitters` array leaves the asset empty (D2).
- `GetEnum` of `JsonHelper` throws on an unknown enum name without the key (the review records this under the assets system, D1 of its review).

The component keys are written by `EditorEntityJsonSerializer.SaveParticleSystemComponent` and read by `ParticleSystemComponent.Load`.

## Asset pipeline

`.particle` files are listed in the project asset catalog. `AssetContentManager.LoadNew` finds the loader by type through the registry, and `ParticleEffectAssetLoader.LoadAsset` parses the file and calls `ParticleEffectAsset.Load`. The loader catches any exception, logs it wrapped with the file name and returns `null`; `LoadNew` turns that `null` into `InvalidOperationException` ("IAssetLoader can't load <path>"), and an id missing from the catalog throws "Asset not found with id". `ParticleSystemComponent.LoadParticleEffectAsset` calls `Acquire` inside its `try`: the exception is logged as one error with the asset id and the entity, and the world goes on loading (D15 of [the review](../audits/retrodoc-review-particles.md)). The asset is shared and reference counted (ADR-0037). The editor creates files from presets and saves through the editor writer; those paths are in the editor guide.

## Errors

- Loader: logs with the file name and returns null (the only particle read path that logs, X1). For the component the failure is not a null asset: `AssetContentManager.LoadNew` throws, and `LoadParticleEffectAsset` catches it (D15). The refused-version message is only in the log.
- `ParticleEffectAssetLoader` calls `ParticleEffectAsset.Validate()` and logs the problems once with the file; `Load` itself does not. The thumbnail renderer also calls it and logs the problems; `ParticleAssetInspectorPanel.TryLoadAsset` logs why a file does not open.
- Runtime: `ParticleEmitterRuntime` throws `ArgumentOutOfRangeException` for `MaxParticles <= 0`; for an asset loaded by id, `ParticleSystemComponent.LoadParticleEffectAsset` catches a failure of `Acquire` or of `RebuildRuntime`, logs one error with the asset id and the entity, drops the runtime and gives back its hold. An invalid collision or sub-emitter route throws `ArgumentException`, and `PrepareRendering` rethrows what preparing a mesh model throws. `SimulationSpeed` and `EmissionScale` throw on non-finite or negative values at the component, the instance and the emitter (X4). A mesh whose indices or ranges leave its buffers is refused when the mesh resources are built, as the static renderer never submits it.
- A null runtime (no asset) is tolerated: update, draw and play are no-ops.
- Rendering: a texture failure is warned about once per id and the fallback is drawn (D3).
- Extraction throws `InvalidOperationException` for a mesh emitter with living particles whose model was not prepared. Otherwise, nothing was seen thrown or logged per frame in the paths read.

## Extension points

None designed for contributors. The asset holds a stack of modules ([ADR-0656](../decisions/0656-a-particle-emitter-is-a-stack-of-modules.md)) whose list of types is closed (`EmitterModuleType.All`); `ParticleEmitterProgram` and its passes (`ParticlePass`) are `internal` and built from that stack when the runtime is built. There is no registry. A new asset type could be added through `AssetLoaderRegistry`.

## Performance constraints

Rules of `AGENTS.md` section 9.3, as the code stands:

- Followed (in the paths read): preallocated pools, arrays and `for` loops, `Particle` as struct, `ParticleRuntimeMetrics` as a `readonly record struct`, a retained packet list, buffers grown only on demand, no LINQ or lambda in the simulation or the flush, no string formatting in `Update` or `Draw` of the runtime.
- Costs: a mesh particle is at least one draw per model part; the insertion sort is quadratic in the worst case (packets of `Distance` emitters arriving in reverse order), without allocation (D10). The extractor builds one packet struct per living particle per frame. The draw call count follows the number of state segments.
- Open question: `DrawPackets` iterates the effect passes with `foreach`; whether MonoGame's `EffectPassCollection` enumerator allocates was not checked (D14).
- The CPU times are exposed (`ParticleRuntimeMetrics.SimulationCpuMilliseconds`, `LastExtractionCpuMilliseconds`, `FrameFlushCpuMilliseconds`); no figure was measured for this document.

## Patterns in use

- Three-layer split: authoring data (`Authoring/`), runtime state (`Runtime/`), render data (`Rendering/`).
- Object pool with a free list and an alive list (`ParticleEmitterRuntime`).
- Compiled passes, internal only: `ParticleEmitterProgram` turns the stack into `ParticlePass` arrays, one virtual call per module and per step, none per particle.
- Flushable renderer: `ParticleRendererComponent : DrawableGameComponent, IViewFlushableRenderer`, fed by `Submit` and drained by `Flush`.
- Counted asset handle (ADR-0037).
- Duplicates the review lists (before the merge of `main`), as facts: three readers of a `.particle` with different error handling (X1); `NormalizeOrFallback` copied in `ParticleShapeSampler` and `ParticleEmitterProgram` (X2); the same keyed linear interpolation three times in `FloatCurve.Evaluate`, `ColorGradient.EvaluateColor` and `EvaluateAlpha` (X3); validation of `SimulationSpeed` and `EmissionScale` and the elapsed-milliseconds helper copied at several levels (X4); two per-byte colour multiplications (X5); and a candidate overlap between `ParticleRenderPacketSorter` and `SortKeyGenerator` (C1). See [the review](../audits/retrodoc-review-particles.md).

## Related ADRs

- [ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md): counted asset handles (asset and texture holds).
- [ADR-0228](../decisions/0228-backfill-particle-system-implementation.md): backfill of the particle system implementation.
- [ADR-0256](../decisions/0256-an-inactive-component-is-neither-updated-nor-drawn-and-visibility-only-affects-rendering.md): an inactive component is neither updated nor drawn.
- [ADR-0257](../decisions/0257-components-register-in-onenable-and-ondisable.md): `OnEnable` and `OnDisable`.
- [ADR-0438](../decisions/0438-particles-blend-subtractively.md) to [ADR-0409](../decisions/0409-particle-ribbons-and-stretched-billboards.md): version 8 of the format, the subtractive blend, the forces, the rotation of meshes, the ribbons and stretched billboards.
- [ADR-0548](../decisions/0548-a-directional-force-pushes-particles-the-same-way-at-any-step-rate.md): version 10 of the format, the directional force.
- [ADR-0656](../decisions/0656-a-particle-emitter-is-a-stack-of-modules.md): the module stack and version 11.
- [ADR-0657](../decisions/0657-a-particle-effect-declares-typed-parameters.md): typed parameters and version 12.
- [ADR-0307](../decisions/0307-a-viewable-asset-opens-in-the-standard-viewport-with-its-details-in-the-inspector.md): the editor preview of a particle asset.

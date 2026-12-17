# ADR-0340: Background mesh render layer

- **Status**: Proposed
- **Date**: 2026-12-17
- **Source**: this chantier: [background-layer-tasks.md](../tasks/background-layer-tasks.md); the author requested an engine plan on 2026-12-17.

## Context

A 3D scene can contain a modeled backdrop that appears behind the actors even where its geometry lies closer to the camera. An opaque or masked backdrop writes scene depth today. A later mesh effect that uses `DepthRead` is hidden on those pixels, even where no actor is present. Disabling the test on the effect would also make it visible through nearer actors.

Static and skinned opaque meshes are flushed separately; their transparent draws are shared by the default view pipeline. A material queue position alone cannot draw a static and skinned background before both kinds of opaque mesh. A modern equivalent is Unity's [Background queue](https://docs.unity.com/en-us/engine/6000.0/manual/cameras/built-in-rendering-order) with [`ZWrite Off`](https://docs.unity.com/en-us/engine/6000.0/manual/materials-and-shaders/shaders/reference/sl-reference/sl-commands/sl-zwrite).

## Decision

- A static or skinned model component can opt into `Background` via `RenderLayer`, also exposed in the Inspector. Store `"render_layer": "background"` in the component's world or entity data. An omitted field means `Default` and preserves the existing path. The layer belongs to the instance, not to the shared model or its materials; generated static submeshes follow their owner.
- Draw these meshes after the view background/sky and before any ordinary opaque or masked mesh colour in the view, regardless of which mesh renderer submitted them. Keep material coverage and blending. Use `DepthStencilState.None`: no writes to the scene depth buffer and no dependency on pre-existing depth or stencil values. Sort background draw entries back to front by their view-space centre, with stable submission-order ties. Keep the same view/projection, clipping and culling.
- Background meshes do not enter the normal mesh transparency queue, its nearest-layer depth path (including implicit fades; [ADR-0316](0316-skinned-meshes-can-blend-their-nearest-layer-only.md)), the separate scene-depth pass, or the dynamic shadow atlas; they do not sample dynamic atlas shadows. This does not disable lighting or baked shading.
- The opaque foreground still writes depth. Transparent effects and projected subtractive meshes still read that foreground depth and compose over the background colour where unobstructed. The after-opaque hook stays before normal mesh transparency ([ADR-0339](0339-composite-the-editor-ground-grid-before-mesh-transparency.md)). A view without background meshes retains the existing pass order.

## Consequences

- There is no depth clear, extra render target or additional geometry pass for the layer. The enabled path needs a sorted list of background draws; buffers and GPU state objects are reused. Foreground batching and material state remain unchanged.
- The layer does not solve per-pixel ordering within the backdrop: crossing or overlapping background surfaces can look different from depth-tested geometry. Use ordinary models for parts that must participate in mutual depth occlusion and keep the backdrop suitable for ordered composition. Camera near/far clipping still applies.
- The optional field needs no asset migration. A custom view pipeline that bypasses shared mesh flushing does not gain cross-renderer ordering automatically.

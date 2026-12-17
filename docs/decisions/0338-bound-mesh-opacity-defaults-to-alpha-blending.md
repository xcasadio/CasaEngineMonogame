# ADR-0338: Bound mesh opacity defaults to alpha blending

- **Status**: Proposed
- **Date**: 2026-12-17
- **Source**: [VFX editor plan, D3 / T1.6 and T1.6a](../tasks/vfx-editor-tasks.md#décisions-verrouillées), the author's decision and preview feedback of 2026-12-17.

## Context

[ADR-0324](0324-visual-effect-assets.md) defines independent `opacity` and `blend` tracks. The runtime previously wrote only the properties with a track. Under [ADR-0295](0295-per-component-tint-and-blend-mode-override-for-skinned-meshes.md), reducing a skinned component's opacity made no visual difference to opaque or masked primitives without a blend override. The editor preview could start successfully while the intended fade remained invisible.

[`FadeEntity` (ADR-0319)](0319-a-cutscene-may-show-hide-and-fade-an-entity.md) already defaults to alpha when no mode is specified. In Godot Forward+, setting [`GeometryInstance3D.transparency`](https://docs.godotengine.org/en/stable/classes/class_geometryinstance3d.html#class-geometryinstance3d-property-transparency) above zero similarly routes the instance through the transparent pipeline.

Sorting by primitive centroid and reading depth without writing it lets the inside layers of an opaque character blend over one another as soon as the character becomes transparent. This can change the visible armour rather than only its opacity.

## Decision

- In `.vfx` playback, a `bound_meshes` element with an `opacity` track and no `blend` track supplies an `Alpha` override below opacity 1. At full opacity it does not add an override. If the fade returns to full opacity, it reinstates the override recorded when the element started.
- An explicit `blend` track takes precedence and still applies its selected mode even at opacity 1. As in ADR-0295, primitives imported as blended keep their own mode while receiving the track's opacity.
- For an implicit fade at a nonzero opacity below 1, use the [ADR-0316](0316-skinned-meshes-can-blend-their-nearest-layer-only.md) depth-only pass for the primitives that the fade moved out of the opaque or masked path. Already blended primitives do not join this pass by default. An explicit `layering` track still controls all blended primitives.
- The runtime restores the implicit override at the element's end or on stop, along with opacity, unless `keep_at_end` retains the last applied values.

## Consequences

- This amends only the playback contract of ADR-0324 for bound meshes: a track can now also supply a blend override. ADR-0295's component API, precedence for imported blend modes and renderer rules are unchanged. `.vfx` syntax and serialization are unchanged, and the same playback behavior applies in the runtime and the editor preview.
- Previously opaque or masked primitives move to the sorted transparent queue only while the implicit fade is below full opacity; they leave the scene depth prepass and stop casting shadows while blended. The nearest-layer pass writes only to the current view's depth during the transparent pass. At full opacity the prior render classification still applies. No new pass or shader is needed.

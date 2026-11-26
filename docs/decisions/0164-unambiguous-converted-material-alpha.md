# ADR-0164: Unambiguous converted material alpha

- **Status**: Proposed
- **Date**: 2026-11-26
- **Source**: this chantier: `ai-agent/tasks/skinned-pbr-transparency-tasks.md` on `feature/skinned-pbr`, decisions D10 and D11; author choices in the discussion. Delivery: [integration plan](../../ai-agent/tasks/archive/iris-fix-integration-tasks.md).

## Context

The editor converts non-glTF models to glTF through Assimp. Assimp can expose both a colour alpha and a material opacity. The relationship between these properties is not established for every source format; for glTF, Assimp copies the base colour alpha into opacity. `Convert` can also be called directly on glTF, although `EnsureGltf` normally leaves glTF files unchanged.

A DirectX X material can provide a diffuse alpha without an explicit glTF transparency mode. Assimp's glTF exporter can produce `OPAQUE` for this case and can overwrite an opacity-derived alpha when exporting a specular extension.

## Decision

- Stop conversion with a diagnostic identifying the source and material when colour alpha and opacity are both below 1 and their relationship is unknown. For a proven duplication, including glTF, keep the alpha once.
- If no transparency mode is explicit, export an alpha below 1 as `BLEND`. Preserve an explicitly supplied mode.

## Consequences

- Ambiguous inputs require correction or clarification rather than an invented opacity.
- Existing conversions may render a previously opaque material transparently when its source supplies alpha but no explicit mode.
- These rules apply to the converted material, not to a particular model, mesh or demo.

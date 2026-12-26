# ADR-0519: The unused instanced rendering is removed

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier, decided by the author; finding D8 of `docs/audits/retrodoc-review-render-pipeline.md`; supersedes ADR-0214 E14 and ADR-0436 D4, and amends ADR-0324 D7 and ADR-0394 D11.

## Context

The static renderer had a hardware instancing path (`InstanceBatcher`, `InstanceData`, `ShaderFeature.Instanced`, the `_Instanced`
technique names). No code set the flag, so it never ran. It was also wrong had it run: the batcher bound an identity world matrix
while no shader read the per-instance stream, and the passes skipped every flagged item, so a group under the threshold was drawn
by nothing. No game and no asset used it.

## Decision

- The path is removed, with no obsolete members: `InstanceBatcher`, `InstanceData`, `ShaderFeature.Instanced`,
  `RenderFeatureInput.IsInstanced`, `RenderFeatureResolver.AddInstancedFeature`, the `isInstanced` parameters of `Resolve` and
  `ResolveSkinned`, the `_Instanced` technique names and aliases, and the grouping in `StaticMeshRendererComponent`.
- The other `ShaderFeature` values keep their numbers; `1 << 4` stays free, because the values are part of the shader variant keys.

## Consequences

- One static mesh item is one draw call. The images are unchanged.
- This is a breaking change of the public API of the engine.
- Instancing, if wanted, is a new feature: shaders that read the instance stream, and a place for it in the pass order (shadow and
  scene depth included).

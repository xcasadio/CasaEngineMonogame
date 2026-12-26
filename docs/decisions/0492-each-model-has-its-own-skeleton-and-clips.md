# ADR-0492: Each model has its own skeleton and clips

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: `openspec/changes/fix-content-runtime-audit-majors/` (defect S13-D2), approved by the author on 2026-12-25. Amends ADR-0445.

## Context

The `RiggedModel` of a glTF is shared by every `.model` that names it. `SkinnedMesh.Initialize` replaced its skeleton and clips with the separated ones of the `.model`, and its clips with the ones carrying the model's `animation_events`, so the last model initialized won for everyone.

## Decision

- A `.model` that declares separated clips, or adds events, holds its own skeleton and clip list in its `SkinnedMesh` (`SkinnedMesh.SkeletonDefinition`, `SkinnedMesh.AnimationClips`). Any other model reads those of its `RiggedModel`.
- `SkinnedMesh.Initialize` no longer changes the `RiggedModel`. The joint check of separated clips is unchanged.
- The files share the geometry, the textures and the morph data as before.
- `RiggedModel.OverrideRuntimeAnimationAssets` keeps its effect: it gives clips to every model that has none of its own.

## Consequences

- Two models on one geometry keep their own animations and events, in any load order, and releasing one does not change the other.
- Code that read the clips of a `.model` through `SkinnedMesh.RiggedModel` must read `SkinnedMesh.AnimationClips`.
- The clips that ADR-0445 copies for the added events are per model, so the two sharing effects listed there are gone.

See also: ADR-0037, ADR-0445.

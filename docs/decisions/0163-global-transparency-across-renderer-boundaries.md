# ADR-0163: Global transparency across renderer boundaries

- **Status**: Proposed
- **Date**: 2026-11-26
- **Source**: this chantier: `ai-agent/tasks/skinned-pbr-transparency-tasks.md` on `feature/skinned-pbr`, decision D9; author choice in the discussion. Delivery: [integration plan](../../ai-agent/tasks/archive/iris-fix-integration-tasks.md).

## Context

[ADR-0160](0160-skinned-pbr-materials-and-shared-transparency.md) specifies one back-to-front transparent sequence per view for static and skinned submeshes. A view can supply another renderer between the static and skinned renderers. In that case, preserving the previous visual position of that renderer conflicts with globally ordering transparent meshes from both sides of it.

## Decision

Keep the global transparent ordering. Flush a renderer placed between mesh renderers in its supplied position, before the shared transparent sequence, which is drawn after the last mesh renderer.

## Consequences

- The relative order of non-mesh renderer flushes stays unchanged, but their visual composition relative to deferred transparent meshes can change.
- A renderer placed after all mesh renderers continues to run after their shared transparent sequence. The standard renderer order puts the static and skinned renderers next to each other.
- Sprites, particles and other non-mesh renderers do not join the shared sort. Transparent intersections and large or deformed submeshes remain approximate as described in ADR-0160.

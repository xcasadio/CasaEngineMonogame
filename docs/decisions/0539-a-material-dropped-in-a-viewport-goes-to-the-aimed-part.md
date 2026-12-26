# ADR-0539: A material dropped in a viewport goes to the model part under the pointer

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: `openspec/changes/improve-asset-picking/design.md` (D5, D6), approved by the author on 2026-12-26

## Context

The viewport accepted models, entities and particles only. Giving a material to one part of an object meant opening the Inspector of its parent model. A click selects an entity by its box, which cannot tell two parts apart.

## Decision

- The world view and the view of an entity asset accept one `.material` dropped on a Static Model. It goes to the part under the pointer, found against the triangles of the meshes (`StaticModelPartPicker`), and is the same override the Inspector sets. One history entry, of the view's history, holds the material and the selection.
- Each viewport says whether it accepts (`WorldViewportPanel.AcceptsMaterialDrop`); the other asset previews refuse.
- While the material is dragged the view boxes the part and names the object and the part, or says why nothing can be dropped.
- While a game plays, no asset is dropped, and the view says so during the drag.
- Dragged with a model, an entity or a particle, a material is ignored; several materials alone are refused.

## Consequences

- The part is found on the rest shape of a model with a morph clip, and both faces of a triangle are met.
- A skinned model does not take a material: nothing saves that choice today.
- The pick is recomputed at each move of the pointer: about 0.08 ms for 1152 triangles in a Debug build.

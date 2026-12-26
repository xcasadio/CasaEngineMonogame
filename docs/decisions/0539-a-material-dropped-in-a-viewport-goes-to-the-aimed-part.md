# ADR-0539: A material or a texture dropped in a viewport goes to the model part under the pointer

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: `openspec/changes/improve-asset-picking/design.md` (D5, D6, D7), approved by the author on 2026-12-26

## Context

The viewport accepted models, entities and particles only. Giving a material to one part of an object meant opening the Inspector of its parent model. A click selects an entity by its box, which cannot tell two parts apart.

## Decision

- The world view and the view of an entity asset accept one `.material` dropped on a Static Model. It goes to the part under the pointer, found against the triangles of the meshes (`StaticModelPartPicker`), and is the same override the Inspector sets. One history entry, of the view's history, holds the material and the selection.
- Each viewport says whether it accepts (`WorldViewportPanel.AcceptsMaterialDrop`); the other asset previews refuse.
- While the material is dragged the view boxes the part and names the object and the part, or says why nothing can be dropped.
- While a game plays, no asset is dropped, and the view says so during the drag.
- Dragged with a model, an entity or a particle, a material is ignored; several materials alone are refused.
- A dropped `.texture` goes the same way. The override holds a material, so one is made beside the texture and named after it: `lit-diffuse`, with the texture as its base colour (`TextureMaterialService`). A material of that name that already shows the texture is reused; a file is never written over, the next free name (`-2`, `-3`) is taken. Changing the texture of the material in place was rejected: it would change every object that uses it.
- A material that cannot be written is reported and nothing is applied. Undoing the drop gives the previous material back and keeps the file. Image files (`.png` and others) are not accepted, only the `.texture` asset.

## Consequences

- The part is found on the rest shape of a model with a morph clip, and both faces of a triangle are met.
- A skinned model does not take a material: nothing saves that choice today.
- The pick is recomputed at each move of the pointer: about 0.08 ms for 1152 triangles in a Debug build.

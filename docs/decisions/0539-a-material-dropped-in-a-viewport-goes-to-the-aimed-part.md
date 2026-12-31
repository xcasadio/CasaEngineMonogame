# ADR-0539: A material or a texture dropped in a viewport goes to the model part under the pointer

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: `openspec/changes/archive/2026-12-31-improve-asset-picking/design.md` (D5, D6, D7), approved by the author on 2026-12-26

## Context

The viewport accepted models, entities and particles only. Giving a material to one part of an object meant opening the Inspector of its parent model. A click selects an entity by its box, which cannot tell two parts apart.

## Decision

- The world view and the view of an entity asset accept one `.material` dropped on a Static Model. It goes to the part under the pointer, found against the triangles of the meshes (`StaticModelPartPicker`), and is the same override the Inspector sets. One history entry, of the view's history, holds the material and the selection; undo gives back the selected entity, its component and the whole selection of the gizmo.
- The part is the visible one. A face the renderer culls is not met: the rasterizer state of the material the part is drawn with decides, and a mirroring scale reverses the faces. Anything else that draws (a skinned mesh, a sprite, a tile map, particles) takes the pointer when its box is met before the triangle, and the drop is refused with its name. A skinned mesh is met by the boxes of its joints. What draws nothing in the game (a light, a camera, a volume, a sound, a sprite, tile map or particle system without its asset, a film behind the view), a lens flare, whose glow hides nothing, and a box that holds the origin of the ray do not take the pointer. Reading the pixels of the other objects, an identifier render, was rejected as too heavy for one gesture.
- Each viewport says whether it accepts (`WorldViewportPanel.AcceptsMaterialDrop`); the other asset previews refuse.
- While the material is dragged the view boxes the part and names the object and the part, or says why nothing can be dropped.
- While a game plays, no asset is dropped, and the view says so during the drag.
- Dragged with a model, an entity or a particle, a material is ignored; several materials alone are refused.
- A dropped `.texture` goes the same way. The override holds a material, so one is made beside the texture and named after it: `lit-diffuse`, with the texture as its base colour (`TextureMaterialService`). A material of that name that already shows the texture is reused, unless it is open with unsaved changes; a file is never written over, the next free name (`-2`, `-3`) is taken. Changing the texture of the material in place was rejected: it would change every object that uses it.
- A material that cannot be written is reported and nothing is applied. Undoing the drop gives the previous material back and keeps the file. Image files (`.png` and others) are not accepted, only the `.texture` asset.

## Consequences

- The part is found on the rest shape of a model with a morph clip.
- A box is wider than what it holds: the empty corner of a sprite or of an effect still refuses the drop on what is behind it.
- A single-sided mesh mirrored by its scale is picked on the side the renderer draws.
- A skinned model does not take a material: nothing saves that choice today.
- The pick is recomputed at each move of the pointer: about 0.08 ms for 1152 triangles in a Debug build.

# ADR-0607: A skinned mesh honours the unlit material of its file

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: `openspec/changes/add-skinned-unlit-material/` (decisions 1 to 6 of `design.md`). Completes [ADR-0157](0157-skinned-meshes-multiply-their-vertex-colour-and-draw-without-a-texture.md), whose chantier added no unlit mode, and [ADR-0298](0298-one-gltf-reader-for-the-game-and-the-editor.md), which left `KHR_materials_unlit` to later work.

## Context

- The rigged glTF reader reads the `KHR_materials_unlit` flag, uses it only to set the metallic factor to 0, and drops it. The extension is reported as not supported; a file that requires it is refused.
- `skinEffect.fx` has lit techniques only (Blinn-Phong and PBR), besides the debug views. The materials a skinned mesh component accepts are lit, and none is saved with the world. A skinned mesh that must keep its painted colours is therefore lit, with no setting to avoid it.
- The extension defines the colour as the product of the base colour factor, the base colour texture and the vertex colour, keeps alpha coverage and double-sided, and asks a PBR renderer not to "upgrade" to full shading ([KHR_materials_unlit](https://github.com/KhronosGroup/glTF/blob/main/extensions/2.0/Khronos/KHR_materials_unlit/README.md)).

How modern engines do it (official pages read on 2027-01-01): unlit is a property of the material. Godot: "The object will not receive shadows. This is the fastest to render, but it disables all interactions with lights" ([BaseMaterial3D](https://docs.godotengine.org/en/stable/classes/class_basematerial3d.html)). Unreal has an Unlit shading model ([Shading Models](https://dev.epicgames.com/documentation/unreal-engine/shading-models-in-unreal-engine)), Unity an Unlit shader ([URP](https://docs.unity.com/en-us/engine/6000.0/manual/materials-and-shaders/built-in/shaders-in-universalrp/reference/unlit-shader)).

## Decision

- **The flag of the file decides, per material.** The reader accepts the extension, optional or required, and keeps it as `RiggedModelMaterial.Unlit`. No component setting, no new engine format.
- **Two techniques, one per skinning mode**, with their own shader ids as the PBR ones have (ADR-0111). They run the steps of the lit pixel shader in the same order, without lights, ambient, reflections or received shadows. The colour is `texel * lerp(factor * vertex colour, base tint, amount)`, the rule of the PBR technique (ADR-0296). The lit techniques are not touched.
- **The base colour factor is applied**, encoded to a display colour, for unlit materials only.
- **An unlit mesh casts shadows** as `cast_shadows` says, and receives none.
- **The import of a static model warns**, for each marked material in use, that the model stays lit. A file that requires the extension is imported with that warning instead of being refused.
- **A material set on the component wins** over the flag, as it wins over the rest of the imported material.

Rejected:

- An `unlit` flag on the component: it covers the whole model, and the file would still look wrong everywhere else.
- A lit draw with a full ambient and no light: it pays for the lighting and depends on the environment of the world.
- The `Unlit` debug technique: it ignores tints and fog.

## Consequences

- A skinned `.glb` that carries the flag changes its look: it is no longer lit. A model without the flag is drawn bit for bit as before.
- The editor preview follows, since it draws what the runtime loads (ADR-0290). It shows a marked file unlit even when the file is then imported as a static model, which is lit.
- Full screen passes still apply: with SSAO in `LinearHdr`, an unlit mesh can be darkened, as an unlit static mesh already is.
- An unlit draw costs less than a lit one; the gain is to be measured by the chantier.
- Imported static models are still drawn lit. Their `unlit-texture` material needs vertex colours first; this is left to a separate change.

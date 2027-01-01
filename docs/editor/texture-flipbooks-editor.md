# Texture flipbooks asset editor

> **Status:** Implemented
> **Verified against:** `d3107dd65 with the change add-held-flipbook-image`
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** The document of a `.textureFlipbooks` asset: its flipbooks, their sequence and named images, with thumbnails read from a model, and undo, redo and save.
> **Code:** `TextureFlipbooksAssetInspectorPanel`, `TextureFlipbooksAssetEditing`, `TextureFlipbooksPreview`, `SkinnedMeshComponentEditor`, `TextureFlipbooksSourceCommand`, `GameEditor.TextureFlipbooks.cs`

An asset shares the flipbooks of a face between worlds ([ADR-0649](../decisions/0649-texture-flipbooks-can-be-shared-by-an-asset.md); format and runtime: [skinned-mesh-animation.md](../engine/skinned-mesh-animation.md#shared-flipbooks-the-textureflipbooks-asset)).

## Opening it

- **Create**: right-click a folder in the Content Browser, **Create Texture Flipbooks** (`NewTextureFlipbooks.textureFlipbooks`), or **Make asset from list** in the Inspector of a Skinned Mesh whose list is written in the world (the file goes in the project folder).
- **Open**: double-click the file, or **Open asset** in the Inspector of a Skinned Mesh that cites it: the model of that component is then the preview model.

## What it shows

- The document: a **preview model** picker and, for each flipbook, one thumbnail per named image, cut from the texture of that name of the model. A texture that the model lacks is marked `(missing)`, and a rectangle outside the texture is reported.
- The Inspector: one category per flipbook (texture, region, mode, holds, auto start, frames, named images) and the controls to add or remove flipbooks, frames and images.

Each change is one history entry. A value that the format refuses shows its reason and changes nothing; the last frame or image of a flipbook cannot be removed. Saving writes the file and gives the new list to the open worlds at once; during a Play session the worlds keep their list.

![The document of a texture flipbooks asset, with the thumbnails of its two named images](../images/editor/texture-flipbooks-editor-document.png)

## Limits

- The preview model is not saved with the asset.
- No animated preview of the sequence.
- Held images start over in the worlds that take a saved asset.

# ADR-0649: Texture flipbooks can be shared by an asset

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: `openspec/changes/add-held-flipbook-image/` (decisions 4, 7 and 7 bis of `design.md`, question O5). Completes [ADR-0425](0425-skinned-mesh-texture-flipbook-data-format.md).

## Context

- The flipbooks of a skinned mesh are written in its component, so in every world that holds the entity. In a game of several hundred worlds where a character comes back, moving one rectangle by hand means correcting each world.
- An entity placed from a `.entity` shares everything, but the world only saves its name, its enabled state and its transform: it cannot be given what one world needs.
- Unity keeps the named sprites of a character in a [Sprite Library Asset](https://docs.unity3d.com/Packages/com.unity.2d.animation@10.1/manual/SL-Asset.html) that a component cites. Godot keeps them in a [SpriteFrames](https://docs.godotengine.org/en/stable/classes/class_spriteframes.html) resource (pages read on 2027-01-01).

## Decision

- **Asset.** A `.textureFlipbooks` asset holds the key `texture_flipbooks`, in the format of ADR-0425 completed by [ADR-0648](0648-a-texture-flipbook-can-hold-a-named-image.md). A component cites it with `texture_flipbooks_asset_id`.
- **One source.** A component has a reference or its own list; both together are refused when it is loaded, and never saved. Choosing an asset in the inspector removes the list in the same history entry. Lists already written in worlds stay valid and are never converted unasked.
- **The seed stays on the component**: it belongs to one character, not to a face.
- **A texture the model lacks** shows nothing on that model, without a message, where a list of the component stays an error: a face without a mouth is a normal case, and adding a mouth to a shared asset must not stop its world from opening. A warning is logged only when the model has none of the textures of the asset.
- **An image asked for on such a texture** succeeds and shows nothing, from code and from a cutscene. A texture or an image the list does not declare stays an error.
- **Editor.** The asset has its own document: every field, one history entry per change, a thumbnail per image cut from the texture of a preview model. That model is a state of the tab and is not saved, as the stand-in of a `.vfx` ([ADR-0377](0377-visual-effect-preview-drives-a-stand-in-clip.md)). The inspector of the mesh shows the reference and the seed, opens the document, and can turn a list of the world into an asset.
- **After a save**, the instance kept by the asset manager is replaced first, by a copy the document no longer edits, so what is loaded next gets the new list; then the meshes of the open worlds that cite the asset take it at once, outside Play.

Rejected:

- a list in each world only: one correction per world;
- a list in the `.model`, as the events of its clips ([ADR-0445](0445-a-model-asset-adds-events-to-the-clips-it-shows.md)): a face shared by several models is repeated in each;
- a reference with overrides per entity: no known need.

## Consequences

- One correction reaches every world, and no world file changes.
- Existing files load, play and save unchanged. An older engine ignores the reference: the flipbooks do not play.
- One more asset type: a loader, a writer and a document.
- An asset changes every model that cites it. A face of its own needs its own asset.
- The asset is loaded when the component enters a world: before that, its list of flipbooks is empty.
- Renaming an image, or a material of the model, breaks what cites the name, as for clips and bones.
- A list kept in a world is read and saved, but its fields are not edited there.

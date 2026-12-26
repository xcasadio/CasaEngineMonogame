# ADR-0524: The world file keeps what the author chose

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: lost component settings (branch `fix/component-settings-leftovers`) and its review

## Context

The Inspector writes `StaticSpriteComponent.SpriteAssetId`. The component did not load the sprite when the id changed, and the save writes the name of the loaded sprite (`spriteDataName`) only, so the chosen image was neither shown nor saved. The asset catalog does not enforce unique names. `SkinnedMeshComponent.RootMotionMode` was not saved.

The world open in the editor is updated outside Play too: a `CharacterControllerRootMotionBridgeComponent` set the root motion mode there (no longer since [ADR-0531](0531-the-edited-world-moves-no-character.md)). A world refuses to be saved, and to be played, when a referenced entity no longer writes what it wrote when it was loaded. A saved value that the running world or the state of the catalog can change breaks that rule.

## Decision

- Setting `SpriteAssetId` on a component that is in a world loads the sprite of that asset; `Guid.Empty` removes it.
- `spriteDataName` stays the key of the sprite. The key `sprite_asset_id` is written for an asset chosen through `SpriteAssetId` or read from the file, whatever the catalog holds at the time of the save; on load it wins over the name when the catalog knows it. A file that only names its sprite keeps only the name. `TryLoadSpriteData` drops the choice.
- `SkinnedMeshComponent.RootMotionMode` is the author's choice: it is what the Inspector and the remote commands read and write, and what the file keeps (`root_motion_mode`). Setting it also puts the mode in force. A root motion bridge changes the mode in force only, through `IRootMotionDeltaSource`, and nothing writes it.

## Consequences

- Files written before this decision load and are saved as before, until an author chooses a sprite or a mode.
- A chosen sprite is found again after a rename, and among sprites of the same name.
- A file with `sprite_asset_id` read by an older version of the engine shows the asset found by name.
- API change: under a bridge, reading `SkinnedMeshComponent.RootMotionMode` gives the author's choice, no longer the `Apply` in force. A script reads the mode in force with `((IRootMotionDeltaSource)mesh).RootMotionMode`.
- When a bridge stops forcing (`ForceApplyRootMotionMode` unchecked), it puts the chosen mode back in force, once. The screen changes at that moment, in a game too, where `Apply` used to stay in force.

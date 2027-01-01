# ADR-0610: A texture flipbook can hold a named image

- **Status**: Proposed
- **Date**: 2027-01-01
- **Source**: this chantier: `openspec/changes/add-held-flipbook-image/` (decisions 1 to 6 and 8 of `design.md`). Completes [ADR-0425](0425-skinned-mesh-texture-flipbook-data-format.md), [ADR-0450](0450-a-skinned-mesh-texture-region-shows-flipbook-frames-by-uv-redirection.md) and [ADR-0451](0451-texture-flipbooks-advance-in-seconds-with-a-per-component-random-hold.md).

## Context

- A texture flipbook of a skinned mesh plays its frames and can be stopped on the current one. Nothing chooses an image: a character can blink, but not look surprised or keep its eyes closed.
- No cutscene action reaches a flipbook. The editor keeps `texture_flipbooks` when it saves and shows nothing of it.
- The renderer only reads the rectangle to show, so a held image needs no shader change.

How modern engines do it (official pages read on 2027-01-01):

- Unity names the sprites of a [Sprite Library](https://docs.unity3d.com/Packages/com.unity.2d.animation@10.1/manual/SL-Asset.html) with labels, and the [Sprite Resolver](https://docs.unity3d.com/Packages/com.unity.2d.animation@10.1/manual/SL-Resolver.html) picks one, with thumbnails.
- Unreal gives a fixed phase to the [Flipbook](https://dev.epicgames.com/documentation/en-us/unreal-engine/misc-material-functions-in-unreal-engine) material function and keys the parameter with one [Material Parameter Track](https://dev.epicgames.com/documentation/en-us/unreal-engine/animate-materials-in-unreal-engine-cinematic) per material element. [When Finished](https://dev.epicgames.com/documentation/en-us/unreal-engine/what-happens-when-my-cinematic-ends-in-unreal-engine) restores or keeps the state.
- Godot names the animations of a [SpriteFrames](https://docs.godotengine.org/en/stable/classes/class_spriteframes.html) and keys [any property](https://docs.godotengine.org/en/stable/tutorials/animation/introduction.html).

## Decision

- **Data.** A flipbook has an optional list `images` of `{ name, rect }`. A name is not empty, unique in its flipbook and compared exactly; a rectangle has the size of `source`. `frames` becomes optional when `images` is there: such a flipbook shows the texture of the model until an image is held, plays nothing, and draws no random number. An empty image is a named image over an empty part of the texture, not a special value.
- **State.** `ShowTextureFlipbookImage(index, name)` puts an image over the frames and holds it; the frames neither advance nor draw a hold meanwhile. `PlayTextureFlipbook` removes it and resumes where the frames were; `RestartTextureFlipbook` removes it and goes back to the first frame, without changing whether the flipbook plays; `StopTextureFlipbook` leaves it. The state belongs to one flipbook of one component, is not saved, and survives a reload of the model.
- **Unknown image name.** An error that lists the known names; the shown image does not change. For a texture the model lacks, see [ADR-0611](0611-texture-flipbooks-can-be-shared-by-an-asset.md).
- **Replacing the list.** `SetTextureFlipbooks` replaces the whole list and binds it to the meshes at once, so a world that is not updated shows it. It refuses a texture name the model lacks before it changes anything.
- **Cutscene.** `SetTextureFlipbook { entity, texture, image | play }` is instantaneous and takes the mesh `PlayClip` would take. The image stays after the play, however it ends, as a clip, a fade or the visibility of an entity does. With two plays, the last action wins.
- **Drawn with its step.** On a render clock a held image is kept at the two last steps with the material values ([ADR-0378](0378-visual-effects-drawn-at-the-render-time-of-their-clock.md), [ADR-0463](0463-a-cutscene-hides-a-render-group-and-shows-it-with-its-step.md)). The frames keep their present rate. It is a state of its own, next to the one of a fade: both can live on one mesh.

Rejected:

- several named sequences per region: it changes the format and the state of every flipbook, for no known need; a named image can receive durations later;
- holding a frame by index: the image would have to play in the sequence, and the index moves with it;
- replacing the flipbook from game code: the image is then neither in the data, nor in the editor, nor in a cutscene;
- a rectangle taken from a `.sprite`: the texture of a model often lives in its `.glb`, and a sprite names another image;
- a general property track: a much larger work.

## Consequences

- Existing files load, play and save unchanged. The public API only grows; `Frames` can be empty for a flipbook that declares images.
- Eyes and a mouth need one material each, with different names, since a mesh shows one region (ADR-0450). Both materials may use the same image.
- `PlayTextureFlipbook` also starts frames that were stopped before an image covered them.
- An older engine refuses a flipbook without `frames`, and the new action.
- Where the flipbooks are written and edited is [ADR-0611](0611-texture-flipbooks-can-be-shared-by-an-asset.md).
- A game that lets the player skip a cutscene resumes the flipbook itself when the play ends.
- Characters released together with `PlayTextureFlipbook` keep their own holds and do not blink together; with `RestartTextureFlipbook` they would.

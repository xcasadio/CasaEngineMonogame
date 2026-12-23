# ADR-0351: Texture flipbooks advance in seconds with a per-component random hold

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: this chantier: OpenSpec change `openspec/changes/add-mesh-texture-flipbook-and-bone-attachment/` (`design.md` decision 2, question Q3 answered (a) by the author on 2026-12-23), branch `chantier/mesh-flipbook-and-bone-attachment`.

## Context

- `SkinnedMeshComponent.Update(float elapsedTime)` advances the animation with the time of the world, time scale included (`GameManager` scales the frame time before `World.Update`).
- The engine rule of 2026-12-22 (`openspec/config.yaml`): every component advances with the elapsed time in seconds, and its state at a given instant does not depend on the update rate.
- A flipbook such as a blink plays its frames, then waits a random time before it plays again; two characters that share a model must not blink together.

How modern engines do it: the `Flipbook` nodes of Unreal and Unity Shader Graph pick the tile from a time given to them; a random wait between two plays is not a setting of these nodes, it comes from the time a script or a material parameter gives them. Godot 3 `AnimatedTexture` gives each frame its own delay.

## Decision

- **State per component.** `SkinnedMeshComponent` keeps the flipbook definitions and, per flipbook, its state: playing or not, current frame, time in the current cycle, hold drawn for this cycle.
- **Advance.** In `Update(elapsedTime)`, after the animation, each playing flipbook adds the elapsed seconds (in double precision) to its time in the cycle and finds the current frame from the cumulative frame durations. In `Loop` mode, a cycle is the frame durations plus a hold during which the last frame stays; when the time passes the end of the cycle, the length of the cycle is subtracted, a new hold is drawn and the next cycle starts. In `Once` mode the last frame stays after its duration and the flipbook stops playing.
- **Hold.** Drawn uniformly between `hold_min_seconds` and `hold_max_seconds` (0 and 0 by default), at the start of every cycle, from **one random generator per component** (`System.Random`), seeded by `texture_flipbook_seed` when the data gives one, otherwise by a seed drawn when the component is created. The flipbooks of one component draw in their declaration order.
- **Control API.** `PlayTextureFlipbook(index)` starts or resumes, `StopTextureFlipbook(index)` stops on the current frame, `RestartTextureFlipbook(index)` brings the first frame back with a time of 0 and draws a new hold, `GetTextureFlipbookFrame(index)` returns the current frame, `IsTextureFlipbookPlaying(index)` tells whether it plays, and `FindTextureFlipbook(textureName)` returns the index of a flipbook. A flipbook plays from its creation unless its data says `auto_start: false`.

## Consequences

- The frame shown at a given time is the same at 30 or 144 updates per second, and two components with the same seed draw the same holds.
- The game controls a flipbook by index without touching the renderer; the renderer only reads the current frame.
- `Update` allocates nothing: the states and the generator are created when the flipbooks are set.
- A pause of the world (time scale 0) stops the flipbooks, like the animations.

See also: ADR-0350, ADR-0352.

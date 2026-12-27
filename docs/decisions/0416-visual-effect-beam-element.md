# ADR-0416: Visual effect beam element

- **Status**: Proposed
- **Date**: 2026-12-24, revised 2026-12-27
- **Source**: this chantier: [OpenSpec change `add-visual-effect-beam`](../../openspec/changes/add-visual-effect-beam/design.md)

## Context

No element of a `.vfx` links two points at the same instant: a `trail` ([ADR-0380](0380-visual-effect-trail-element.md)) links the past positions of one. An electric arc between two hands or a bolt to a target needs game code. Niagara draws a beam with its ribbon renderer and a start and an end, and its documentation makes a lightning bolt of it with `Jitter Position` ([How to Create a Beam Effect](https://dev.epicgames.com/documentation/en-us/unreal-engine/how-to-create-a-beam-effect-in-niagara-for-unreal-engine)). The noise of a Unity particle system moves over time with a `Scroll Speed` ([Noise module](https://docs.unity3d.com/6000.0/Documentation/Manual/PartSysNoiseModule.html)).

Two plays of an effect are always the same unless the game supplies a `seed`. Unity has `Auto Random Seed` ([Main module](https://docs.unity3d.com/6000.0/Documentation/Manual/PartSysMainModule.html)).

## Decision

- A new element type `beam`: a camera-facing ribbon between two full anchors, `anchor` and `end_anchor`, under the rules of [ADR-0411](0411-effect-elements-travel-between-two-anchors.md): an anchor lost later keeps its last place, and both ends are drawn on one clock. An anchor in the frame of the camera is refused at both ends. It is a type rather than a mode of `trail`, since it has no history.
- The line is cut into equal segments. Each inner point is moved off the line by at most `jitter` metres, across axes that exist for every direction, a vertical beam included. The two ends never move.
- The shape is a pure function of the seed, the element, the point and the age, the time of the effect minus the declared start of the element, so that it does not depend on the rate of the steps: nothing is stored, and a replay gives the same shape. It is drawn again every `jitter_interval_seconds` (0 keeps one shape), all at once by default. `jitter_smooth` eases each point from one draw to the next, each with its own phase. `jitter_scroll_speed` moves the points along the beam, in beam lengths per second.
- On a render clock the shape is computed at the drawn time, between two steps, as the time of a morph clip is ([ADR-0410](0410-effect-meshes-play-morph-targets-read-from-gltf.md)).
- A track `visible_length`, 0 to 1, cuts the beam at that part of its length from its first end. A moving second anchor would stretch the shape, the branches and the texture instead of uncovering them. `path_progress` is not reused: its default is a progress over the life of the element, and a beam is whole by default.
- Up to 8 optional branches leave from the drawn line and taper to nothing. Their start keeps its part of the length while the shape scrolls. One level only.
- Width and colour along the beam, texture, `alpha`, `additive` or `subtractive`; tracks `color`, `opacity`, `blend`, `visible`, `uv_offset` and `visible_length`. `color` can go above 1 under the HDR law of [ADR-0397](0397-hdr-colours-for-effect-meshes-and-particles.md).
- The texture is stretched once, laid on each segment, or repeated every `texture_tile_length` metres (`tile`), as the `Tile` mode of the Unity [Line Renderer](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/LineTextureMode.html). The `uv_offset` track of a mesh ([ADR-0414](0414-effect-meshes-animate-their-texture-coordinates-and-take-a-run-time-texture.md)) scrolls it along the beam. No cell of an atlas is drawn per segment: a strip of images covers that need.
- `random_seed` on the asset draws a new seed for each play that supplies none, for the whole effect, below 2^24, which the `seed` parameter, a float, gives back exactly. A valid `seed` always wins. The seed in use can be read.
- A new seed is drawn from the seed of the play ([ADR-0544](0544-cutscenes-draw-branches-and-delays-from-the-seed-of-the-play.md)), so that replaying a cutscene replays its effects, in the game and in the editor preview. An effect started outside a cutscene takes a new seed when `CutsceneDirector.RandomSeed` is null; with a fixed one, it draws from it and from the number of such effects started since it was set, which gives a sequence of different effects that can be played again. There is no second source of seeds. The preview of a `.vfx` gives the seed of the file to its director.
- The beam and `random_seed` need `.vfx` version 15: 13 and 14 are taken by two other branches. Until they are merged, the reader refuses these two versions, because a key it does not know would be lost without a message. The branch that brings one of them removes its own number from the refusal.

## Consequences

- A straight ray is a beam without jitter.
- Ten plays of one asset give ten different bolts, and each can be replayed from its seed.
- A shape that jumps changes on its own instants, which no longer have to be steps of the logic.
- A beam whose direction wobbles around straight up can turn about itself: it is the one direction where the axes of the jitter are arbitrary.
- A beam does not stop on an obstacle and does not light the scene. It has no smoothing, no width track and no erasing from its first end.
- Files that use neither feature keep their version and their bytes.

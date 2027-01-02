# CasaEngine — Visual effect assets

> **Status:** Implemented
> **Verified against:** `097131b4e`; the captured images and the opaque surface against `ec91b32e2`; the shared order of the particle effects (ADR-0590) against `7488816f8` + this change (tests); the effect parameters (ADR-0657) against `b261046c0` + this change (tests, demo, editor)
> **Verification:** code, build, tests, manual check missing
> **Summary:** A `.vfx` asset composes timed elements (a static mesh, a particle system, the skinned meshes of an entity, a ribbon swept by a bone, a beam between two anchors), each with keyed property tracks in seconds; a cutscene action or a director method plays it on an entity, a bone or a position, on the time of the world or on the whole steps of a game-driven clock; the editor opens, edits and previews it. The document covers the format, the tracks, the time laws, the playing API, the particle and static model additions the effects rely on, the editor, the demo and the limits.
> **Code:** `CasaEngine/Framework/Effects/` (`VisualEffectAsset`, `VisualEffectElements`, `EffectTrack`, `VisualEffectValidator`, `VisualEffectRuntime`, `EffectTrailSamples`, `EffectTrailComponent`, `EffectBeamShape`, `EffectBeamComponent`, `Serialization/VisualEffectAssetJsonSerializer`), `CasaEngine/Framework/Cutscenes/` (`PlayEffectCutsceneActionData`, `CutsceneDirector`), `CasaEngine/Framework/Rendering/Models/StaticModelEffectDraw.cs`, `CasaEngine/Framework/Materials/Runtime/StaticEffectMaterial.cs`, `CasaEngine.EditorServices/Effects/`, `CasaEngine.Editor/Controls/VisualEffectAssetInspectorPanel.cs`, `CasaEngine.Demos/Demos/EffectAssetDemo.cs`

A visual effect is data that a game triggers and an editor opens, previews and edits: a mesh that grows and fades with an additive blend, a flipbook that plays once, a burst of sparks, a colour fade of a skinned model. The values (durations, scales, colours, step counts) live in the `.vfx` file, not in the game code. The decision is [ADR-0351](../decisions/0351-visual-effect-assets.md); it builds on the particle system ([particle-system-features.md](particle-system-features.md)), the run-time tint and blend of skinned meshes (ADR-0295, ADR-0296, ADR-0316), the game-driven clock of cutscene directors (ADR-0304) and the anchors of camera shots (ADR-0355).

## Architecture

```text
VisualEffectAsset (.vfx JSON: duration, seed, parameters, elements with tracks)
        | CutsceneDirector.PlayEffect(...)  or  the PlayEffect cutscene action
VisualEffectRuntime  (one entity per mesh / particles / trail / beam element, created at play, inactive and hidden)
        | advanced by the director: Step() on a game clock, the world update otherwise
StaticModelComponent.EffectDraw   ParticleSystemComponent.StepByOwner   SkinnedMeshComponent (tint, opacity, ...)
EffectTrailComponent, EffectBeamComponent (the ribbon of a trail or of a beam, drawn by the ParticleRendererComponent)
```

The asset holds no live state; several plays can share one asset. The runtime builds everything when the effect is played (entities, particle instances, tracks), so advancing a live effect allocates nothing. An element moves in the spatial index of the world at the step that moves it, after the entity loop of the update, so each view culls it with the box of where it is; a `camera` anchor is outside the index and drawn by every view.

## Asset

`VisualEffectAsset` (`ObjectBase`, `Id` and `Name`) has `Version` (`CurrentVersion` = 18), `DurationSeconds` (default 1), `Seed` (default 1), `RandomSeed` (default false), `DrawOrder` (default 0), `Parameters`, `BoneWalks`, `Captures` and `Elements`. The effect lives from 0 inclusive to its duration exclusive. Files use the extension `.vfx` (`Constants.FileNameExtensions.VisualEffect`), catalogue type `vfx`; `VisualEffectAssetLoader` is registered in `AssetLoaderRegistry`. The writer sets both version fields to the oldest schema that can represent the asset: 18 when a `particles` element has `parameters` ([ADR-0657](../decisions/0657-a-particle-effect-declares-typed-parameters.md)), otherwise 17 with a `trail` in mode `line`, a `source_element`, a `subtractive` trail ([ADR-0409](../decisions/0409-particle-ribbons-and-stretched-billboards.md)) or a trail with `smoothing` ([ADR-0418](../decisions/0418-smoothed-trails.md)), otherwise 16 with a `draw_order` ([ADR-0590](../decisions/0590-a-particle-effect-is-sorted-as-one-object-among-translucent-ones.md)), otherwise 15 with a `beam` element or `random_seed` ([ADR-0416](../decisions/0416-visual-effect-beam-element.md)), otherwise 14 with `captures`, `texture_capture`, a `capture` anchor or `surface: opaque` ([ADR-0568](../decisions/0568-an-effect-captures-the-scene-and-the-view-as-named-images.md)), otherwise 12 with any key marked v12 below, otherwise 11 with a curve on a key or an `accelerate` or `decelerate` track ([ADR-0437](../decisions/0437-cutscenes-animate-entity-transforms-from-keyed-tracks.md)), a `group_tint` element ([ADR-0436](../decisions/0436-render-groups-carry-a-tint.md)) or a `screen_veil` element ([ADR-0434](../decisions/0434-screen-fades-step-on-a-game-driven-clock-and-veils-are-independent.md)), otherwise 10 with a `color` track on a `particles` element ([ADR-0397](../decisions/0397-hdr-colours-for-effect-meshes-and-particles.md)), otherwise 9 with an anchor `axes` other than `bone` or a `position` track ([ADR-0396](../decisions/0396-effect-anchor-axes-and-mesh-position-tracks.md)), otherwise 8 with a dissolve track or `dissolve_noise_cells` on a `bound_meshes` element ([ADR-0386](../decisions/0386-skinned-meshes-dissolve-with-a-glowing-edge.md)), otherwise 7 with `bone_walks` or an anchor that takes the axes of its target root without a bone ([ADR-0385](../decisions/0385-effect-anchors-root-axes-and-bone-walks.md)), otherwise 6 with a `rotation` track or a mesh `flipbook` ([ADR-0384](../decisions/0384-effect-mesh-rotation-flipbook-and-particle-rows.md)), otherwise 5 with a `trail` element, otherwise 4 with `bone_pose_sample: "step_start"`, otherwise 3 with a `velocity_frame`, otherwise 2 with an extended anchor option, otherwise 1. Version 13 belongs to a feature this engine does not have: a file of this version is refused, since reading it would lose part of it. A v3 reader cannot open a v4 asset, nor a v4 reader a v5 asset, nor a v5 reader a v6 asset, nor a v6 reader a v7 asset, nor a v7 reader a v8 asset, nor a v8 reader a v9 asset, nor a v9 reader a v10 asset; a `trail` read under a version below 5 is refused, a `rotation` track or a `flipbook` under a version below 6, and `bone_walks`, `bone_walk` or a root-axes anchor under a version below 7, and `dissolve_noise_cells` or a dissolve track under a version below 8, `axes` or a `position` track under a version below 9 ("requires visual effect version 9."), and a `color` track on a `particles` element under a version below 10 ("on a particles element requires visual effect version 10."), with the path of the key. The version of a referenced `.particle` file does not affect the `.vfx` version.

| JSON key | Meaning | Default (not written when equal) |
|---|---|---|
| `id`, `name`, `type` (`VisualEffectAsset`), `version`, `schema_version` | identity; only `version` is read, `schema_version` is written with the same value and never read | |
| `duration_seconds` | length of the effect; it must cover the life of the particles it plays | 1 |
| `seed` | seed of the random draws (unsigned integer) | 1 |
| `random_seed` | true draws a new seed at each play that gives none (v15, see [Parameters, seed and failures](#parameters-seed-and-failures)) | false |
| `draw_order` | an integer: the order of the particles, trails and beams of the effect among the translucent objects of the view, before the distance (v16, see [particles.md](particles.md#order-among-the-translucent-objects)); its meshes do not read it | 0 |
| `parameters` | object: play parameter name to default value (a number); the names the effect reads | none |
| `bone_walks` | object: walk name to a bone walk, the laws that draw the bone of an anchor (see [Bone walks](#bone-walks)) | none |
| `captures` | object: image name to an image of the scene (v14, see [Captured images](#captured-images)) | none |
| `elements` | ordered list of elements, updated and drawn in this order | none |

The parameter name `seed` is reserved: it carries the seed of a play (see "Playing"). Names use ASCII letters, digits, `-` and `_`.

```json
{
    "id": "00000000-0000-0000-0000-000000000000",
    "name": "Crystal burst",
    "type": "VisualEffectAsset",
    "version": 1,
    "schema_version": 1,
    "duration_seconds": 1.6,
    "seed": 7,
    "parameters": { "size": 1 },
    "elements": [
        {
            "type": "mesh",
            "name": "Glow",
            "model": "00000000-0000-0000-0000-000000000000",
            "blend": "additive",
            "end_seconds": 0.9333,
            "tracks": {
                "scale": { "scale_by": "size", "keys": [ { "t": 0, "v": 0 }, { "t": 0.8667, "v": 3 } ] },
                "opacity": { "keys": [ { "t": 0, "v": 1 }, { "t": 0.8667, "v": 0 } ] }
            }
        },
        {
            "type": "particles",
            "name": "Sparks",
            "particle": "00000000-0000-0000-0000-000000000000",
            "start_seconds": 0.1333,
            "anchor": { "target": "$caster", "bone": "Hand", "offset": { "x": 0, "y": 0.2, "z": 0 } }
        },
        {
            "type": "bound_meshes",
            "target": "$caster",
            "keep_at_end": true,
            "tracks": {
                "tint_color": { "interpolation": "step", "keys": [ { "t": 0, "v": [1, 0.75, 0.75] }, { "t": 0.0667, "v": [1, 0.5, 0.5] } ] },
                "tint_amount": { "keys": [ { "t": 0, "v": 0.85 } ] },
                "visible": { "keys": [ { "t": 0, "v": true }, { "t": 0.9333, "v": false } ] }
            }
        }
    ]
}
```

Writing is additive: a key is written only when it differs from its default, so a file without the optional keys is written back as it was. Reading never throws: each malformed or out-of-range value (a text where a number is expected, a number beyond the range of a float, an unknown type) is kept in `VisualEffectAsset.LoadErrors` with the path of the key, and the validator reports it first.

## Elements

Every element has `type`, `name` (label), `start_seconds` (0 or more, default 0), `end_seconds` (after the start, not after the duration, default the duration) and `tracks`. An element lives from its start inclusive to its end exclusive.

| `type` | Keys | What it plays |
|---|---|---|
| `mesh` | `model` (asset id of a static model, required), `blend` (`alpha`, `additive`, `subtractive`; default `alpha`), `double_sided` (default false), `rotation_degrees` ({x,y,z}: X pitch, Y yaw, Z roll, added to the orientation of the model), `anchor`, `flipbook` (v6, see "Mesh flipbook"), `render_layer` and `background_priority` (v12, see "Background layer"), `morph` (v12, see "Morph clips"), `facing` (v12, see "Facing the camera"), `texture_capture` (v14, see [Captured images](#captured-images)), `surface` (v14, see [Opaque surface](#opaque-surface)), `end_anchor` and `path` (v12, see [Path between two anchors](#path-between-two-anchors)) | a static model drawn without lighting, with the vertex colours of its meshes and the effect material (see "Effect mesh") |
| `particles` | `particle` (asset id of a `.particle`, required), `camera_offset_parameter` (a play parameter that replaces the camera offset of the renderer), `parameters` (v18, see [Particle parameters](#particle-parameters)), `anchor`, `velocity_frame` (optional, v3), `end_anchor` and `path` (v12) | a particle system, advanced by the effect |
| `bound_meshes` | `target` (an entity name or a `$role`, required), `child_path` (optional), `component_filter` (only the skinned meshes whose component has this name), `keep_at_end` (default false), `dissolve_noise_cells` (v8, a number above 0, default 8, written only when it differs: the noise cells across the largest dimension of the bind box of the model; see "Dissolve") | the `SkinnedMeshComponent`s of the selected entity: those of its root and its child components, not those of its child entities. Its `visible` track sets the visibility of that entity, child entities included |
| `trail` | `anchor` (required), `base`, `tip`, `segment_lifetime_seconds` (required), `max_samples`, `texture`, `uv_rect`, `texture_mode`, `blend`, `age_color` (v5; see "Trail") | a ribbon swept by two points of a bone, drawn by the particle renderer |
| `beam` | `anchor`, `end_anchor` and `width` (required), `segments`, `width_over_length`, `color_over_length`, the `jitter` keys, `branches`, `texture`, `texture_mode`, `texture_tile_length`, `blend` (v15; see [Beam](#beam)) | a ribbon that faces the camera, drawn between two anchors at the same instant: a ray, an electric arc, a bolt |

A `mesh`, `particles`, `trail` or `beam` element is an entity created when the effect is played, disabled and hidden, activated at the start of the element and destroyed at its end or at the end of the effect. Its entity is named `Effect '<name>' element <index>` and is not saved with the world. A `bound_meshes` element creates nothing: at its start it records the opacity, base tint, blend mode, blend layering, dissolve values and visibility it will touch, and at its end it puts them back, unless `keep_at_end` is true (then each property keeps the value it reached). An `opacity` track can also change the blend mode as described below.

### Anchor

An `anchor` shares source and offset resolution with a camera shot point (ADR-0355), without the transition. An element anchor can also opt into rigid bone placement and ground projection (ADR-0371). It has exactly one source, `position`, `target`, `targets`, `camera` or `capture`:

| Key | Meaning |
|---|---|
| `position` | a fixed position of the world, {x,y,z} |
| `target` | an entity (name or `$role`) |
| `targets` | several entities; the anchor is the mean of their roots |
| `camera` | the frame of the camera of each view: `distance`, `unit` (v12, `mesh` and `particles` only, see [Camera anchor](#camera-anchor)) |
| `capture` | the frame of an image taken with the camera of the view, by its name (v14, `mesh` only, see [Captured images](#captured-images)) |
| `child_path` | with a single `target`: select a descendant of the target instead |
| `bone` | with `target`: the origin of this joint on the selected entity instead of its root; a skeleton bone or an attach point (an empty named glTF node under a bone, or a joint declared one, see [../editor/world-viewport-joints-and-attach-points.md](../editor/world-viewport-joints-and-attach-points.md)) |
| `bone_walk` | with a single `target`, in place of `bone`: the name of a walk of the effect, which draws the bone when the element starts (v7, see [Bone walks](#bone-walks)) |

and, optionally, `offset` ({x,y,z}, world axes, default zero), `follow` (default true: read at every update; false: read once when the element starts) and three keys that read play parameters, applied in this order: `offset_scale` (three parameter names, multiply the offset axis by axis), `offset_turn_degrees` (a parameter name: degrees that turn the offset about the up axis), `offset_add` (three parameter names, added). The root of a target is read where it is drawn, the scale of its parent entities included ([ADR-0459](../decisions/0459-an-effect-anchor-reads-the-place-its-target-is-drawn-at.md)); a sound on the same entity leaves that scale out. An effect written before this rule, whose offset made up for the scale of a parent, is now drawn elsewhere: take that correction out of its offset. The offset stays in metres of the world. An element without an `anchor` takes the anchor of the action or of the `PlayEffect` call. The anchor of an element can only name parameters the effect declares (the validator refuses any other), and a declared parameter always has a value: the one the play supplies, else its default. An anchor passed by the action or caller also fails at startup if it needs an undeclared parameter, even if the caller supplies that parameter.

| Optional v2 key | Meaning |
|---|---|
| `inherit_bone_rotation` | Apply the joint's rigid world rotation to the element; a mesh's own rotation is applied first. Needs a single `target`. With a `bone` (or a `bone_walk`) the axes are those of the joint; without one, those of the root of the target or of its `child_path` descendant (v7, [ADR-0385](../decisions/0385-effect-anchors-root-axes-and-bone-walks.md)). Default false. |
| `offset_in_bone_space` | Apply scale, turn and addition in the joint's axes, turn about its local +Y, then rotate the completed offset into world axes. Needs a single `target`; the axes are those of the joint, or of the root without a bone (v7). Default false (world axes and world up). |
| `ground_height` | Set the final world Y after adding the offset, in meters. Omit to leave Y untouched; `0` projects onto Y = 0. |
| `axes` | `bone` (default, not written), `root` or `root_yaw`: where the two options above take their axes, the position staying that of the bone (v9, see [Anchor axes](#anchor-axes)). `mesh` and `particles` only. |

The [catalogued particle contacts demo](demos-check-notes.md#catalogued-particle-contacts) uses a rigid hand pose for a casing, takes three independently projected dust positions from that same hand, and keeps two seeded strips on the horizontal plane. The `.vfx` anchor positions the element; only the `.particle` collision module counts contacts and drives sub-emission.

By default the anchor reads the logical joint pose, not the rendered pose. The joint's world transform determines the position; the rotation uses an orthonormal basis that preserves the joint's up axis and rejects collapsed or reflected transforms. At birth, world-space particles use this rotation without inherited scale or linear bone velocity. They keep their own pose and velocity after birth. A followed element samples once per advance before emitting. If it loses the source, it keeps the last complete placement and logs one warning. If an extended anchor is unreadable at startup, the effect reports an error. A delayed element with no valid sample is not drawn or advanced; it can still start on a later valid sample if it follows the source. These options do not add keys to cutscene actions.

### Bone pose sample

In `.vfx` v4, a `mesh` or `particles` anchor can select the sample published at the start of a driven clip step ([ADR-0376](../decisions/0376-visual-effect-anchor-step-start-poses.md)):

```json
"anchor": { "target": "$actor", "bone": "Hand", "bone_pose_sample": "step_start", "follow": false }
```

Use a single `target` with a named `bone`, optionally through `child_path`. Omit `bone_pose_sample` for the current logical pose. The choice affects only the bone sample, not the mesh's current world transform, the offset rules or the time of birth. A fixed anchor captures at its actual birth, immediate or delayed; a followed anchor reads again before placement and emission. `PlayEffect` also accepts `EffectAnchorData.BonePoseSample` on its fallback anchor; the `.cutscene` action has no such key.

Create the **clip** director with `sampleClipAnchorPoses: true` and advance it before the effect reads if the effect needs the sample from that same step. The engine does not reorder actions or directors or delay birth. Until the clip director advances again, a frozen driven state still supplies its last valid sample. When there is no valid sample (for example, a continuously played clip or a driven clip without sampling), the anchor uses the logical pose and logs one warning per element per effect instance. A different animation generation, state, pose revision, time or resumed playback, or the existing animation and post-processing guards, can invalidate the sample.

### Root axes

Without a `bone`, an anchor on a single `target` with `inherit_bone_rotation` or `offset_in_bone_space` reads the rigid axes of the root of the target, or of its `child_path` descendant ([ADR-0385](../decisions/0385-effect-anchors-root-axes-and-bone-walks.md)): the position and rotation of its world matrix, scale and shear removed, the computation `trail` and `velocity_frame` already use for a root. With `follow` (the default) the element turns with the root at every step; with `follow: false` it keeps the axes read at its start. The offset `{ "x": 0, "y": 1, "z": 0.5 }` with both options is a point one metre up and half a metre in front of the root (+Z of the root), whatever the turn of the entity.

### Anchor axes

An anchor with a bone (fixed or drawn by a bone walk) can take its position from the bone and its axes from the root of its target ([ADR-0396](../decisions/0396-effect-anchor-axes-and-mesh-position-tracks.md)): `axes: root` takes the rigid rotation of the root of the resolved entity (the target or its `child_path` descendant), scale and shear removed, as an anchor without a bone; `axes: root_yaw` keeps only its heading about the world up, the signed angle from the world forward to the forward of the root, both projected on the horizontal plane (an anchor whose forward projects shorter than 1e-6 is unreadable, with one warning). `inherit_bone_rotation` orients the element by those axes, `offset_in_bone_space` expresses the offset in them and turns it about their +Y. With `bone_pose_sample: step_start` the position is the bone at the start of the step and the axes those of the root at its current logic matrix.

```json
"anchor": { "target": "$actor", "bone": "Hand_L", "inherit_bone_rotation": true, "axes": "root", "offset_in_bone_space": true, "offset": { "x": 0, "y": 0, "z": -0.5 } }
```

is a point half a metre behind the hand in the axes of the body, turned with the body and not with the hand. Refused: `axes` on a `trail`, `axes` without either option ("has no effect"), `axes: root` without a bone (that is already the anchor without a bone), an unknown value; `root_yaw` is allowed without a bone. `velocity_frame` keeps its own axes.

### Camera anchor

An anchor with `camera` places its element in the frame of the camera of each view ([ADR-0412](../decisions/0412-effect-elements-face-the-camera-or-sit-in-its-frame.md)): it keeps its place in the image whatever the camera does, and every view shows it in its own frame.

```json
"anchor": { "camera": { "distance": 1.5, "unit": "view" }, "offset": { "x": 0, "y": 0, "z": 0 } }
```

`distance`, required and above 0, is in metres in front of the eye, between the near and far planes of the camera: the near plane of a camera is at 1 m unless it is told otherwise, and a nearer element is not drawn. `offset` is in the axes of the camera: x to the right of the image, y to its top, z towards the eye. `unit` says what a length of 1 is, for the offset, the `position` and `scale` tracks and the model:

| `unit` | A length of 1 |
|---|---|
| `meters` (default) | one metre, so the size in the image depends on the field of view |
| `view_height` | the height of the view at that distance, in every direction |
| `view` | the width of the view along x and its height along y and z: a card of 1 × 1 fills the view, at any format and field of view |

A `particles` element takes `meters` only, and every emitter of its `.particle` must simulate in `Local` space: a particle of the world has one place for every view. Otherwise the effect does not start and names the emitter. The element has the real depth of its distance: a nearer object of the world hides it. It is always drawn, wherever the camera is. The other keys of an anchor that name an entity, a bone or the ground do not go with `camera`, and a `trail` or a path refuses it.

### Bone walks

`bone_walks` names laws that draw the bone of an anchor ([ADR-0385](../decisions/0385-effect-anchors-root-axes-and-bone-walks.md)). An anchor cites one with `bone_walk` in place of `bone`; its `target` and `child_path` must be those of the walk. Only `mesh` and `particles` anchors take it; a `trail` anchor and a `velocity_frame` refuse it.

```json
"bone_walks": {
  "sparks": { "target": "$actor", "law": "walk", "step_max": 16 }
},
"elements": [
  { "type": "particles", "name": "Spark 1", "particle": "…", "anchor": { "target": "$actor", "bone_walk": "sparks" } }
]
```

| Key | Meaning | Default |
|---|---|---|
| `target`, `child_path` | the entity whose skeleton is walked, as an anchor names it | required, none |
| `law` | `uniform`: a rank drawn in [0, n − 1]; `walk`: `(previous + an integer drawn in [step_min, step_max]) mod n` | required |
| `step_min`, `step_max` | integers of 0 or more, `step_min ≤ step_max`; `walk` only | 1, required by `walk` |
| `initial` | the previous rank before the first draw, an integer of 0 or more; `walk` only | 0 |
| `bones` | `"skin"`: the skeleton bones, by increasing palette: the joints whose `SkinPaletteIndex` is 0 or more, without the declared attach points ([ADR-0395](../decisions/0395-declared-attach-points-are-not-skeleton-bones.md)); or a list of joint names, in that order (not empty, no duplicate), which may name an attach point | `"skin"`, not written |

A law draws a **rank** in the list of the candidates, not a palette or joint index. With the glTF reader of the engine, palette 0 is a dummy bone that is not a joint: rank r is the bone of palette r + 1, plus the number of declared attach points of lower palette. Declaring a joint an attach point therefore shifts the ranks after it and the draws of the walk. Each element that cites a walk draws one bone when it is activated, in the order of the activation steps, then of the element indices; the bones of every element of step 0 are drawn before the first placement. Elements on the same walk share its stream and its previous rank. A walk has its own stream, of seed `seed XOR ((walk index + 1) × 0x9E3779B9)` in 32-bit arithmetic (`VisualEffectRuntime.GetBoneWalkSeed`); the particle seeds do not change. A restart draws again from `initial`. Once drawn, the bone is read as a fixed bone: `bone_pose_sample`, `inherit_bone_rotation` and `offset_in_bone_space` apply. A walk without candidate, or a named joint the skeleton lacks, fails the start of the effect and names the element. `VisualEffectRuntime.TryGetDrawnBone` gives the bone an element drew.

### Child targets

For `bound_meshes` and single-target mesh or particle anchors, resolve the existing name or `$role` to a root and then follow the optional path ([ADR-0361](../decisions/0361-visual-effects-target-child-entities.md)). For example, `"anchor": { "target": "$actor", "child_path": "Rig/Lamp", "bone": "Tip" }` reads `Tip` on `Lamp`, a direct child of `Rig`. Each segment is an exact, case-sensitive name of a direct child. Do not use absolute paths, empty or whitespace-only segments, `.` or `..`; there is no escape for `/`. Omit the field for the old behavior; explicit JSON `null` and non-strings are invalid. The `PlayEffect` method also accepts `EffectAnchorData.ChildPath`; the cutscene action itself has no `child_path` field.

The preview entity can be a saved `.entity` hierarchy (ADR-0363), with the same child paths used at runtime. `Projects/SkinnedAnimationSample` includes `Entities/SoldierHierarchy.entity` and `Effects/SoldierFade.vfx` for a Play/Stop and missing-child check in the editor.

The path is resolved once at effect startup, including for delayed elements. Missing or ambiguous names fail startup and identify the effect, element, base target and path; the parent is never substituted. The child reference is not replaced if the child leaves the world. Followed anchors read the child's current world transform and the chosen bone pose, not the pose sampled for rendering. On a game-driven clock, an element anchored on a child drawn on a render clock is drawn on that clock with it ([render clock](#render-clock-adr-0378)).

### Initial particle velocity frame

For ordinary `World` emitters in a `particles` element, `velocity_frame` supplies the axes for the sampled initial direction and `velocity_add` only ([ADR-0373](../decisions/0373-independent-particle-spawn-velocity-frames.md)). `anchor` still determines the spawn transform, including the shape point, and the mesh orientation. Omit `velocity_frame` to use the historical axes from the emitter placement. Existing particles keep their trajectory, event births are unchanged, and standalone `.particle` assets have no such binding.

For example, place sparks on `$actor`'s hand but aim them along the root axes of `$aim`: `"velocity_frame": { "target": "$aim", "follow": false }`. `target` is one name or `$role`; the optional `child_path` and `bone` use the same resolution as a single-target anchor. If omitted, the bone is not used and the entity root supplies the rotation. The frame contributes a rigid rotation from the logical pose, not translation, scale or linear velocity. `velocity_frame.follow` (default true) reads the frame every step; false freezes it at activation. `anchor.follow` is independent.

Even on the same bone, an anchor can take its position at step start while `velocity_frame` takes its orientation at the logical time (the middle of a driven clip step). Invalid bindings and ordinary `Local` emitters fail play with the effect, element and reason. Both sources must be readable at activation: a failure at step zero rejects play; a delayed element remains hidden and does not advance until both are readable. Thereafter a followed source that becomes unreadable holds its last valid value and warns once; the other source can still update and the failed source resumes when valid again.

### Trail

A `trail` element ([ADR-0380](../decisions/0380-visual-effect-trail-element.md)) draws a ribbon at the successive steps of the effect. Its `mode` is `band` (the default), a ribbon between two points of a bone, `base` and `tip`: a hand or weapon trail that follows the clip being played; or `line` ([ADR-0409](../decisions/0409-particle-ribbons-and-stretched-billboards.md), v17), a ribbon of its own width behind one point: the tail of a projectile. The table below is that of `band`; see [Line mode](#line-mode) for `line`.

| Key | Meaning | Default |
|---|---|---|
| `anchor` | one `target` (a name or a `$role`), optional `child_path`, `bone` and `bone_pose_sample`. Every other anchor key (`position`, `targets`, `offset`, `inherit_bone_rotation`, `offset_in_bone_space`, `ground_height`, `follow: false`) is refused, and so is a trail without an anchor | required |
| `base`, `tip` | `{x,y,z}` in metres, in the rigid axes of the bone, or of the root of the entity without a bone (scale and shear removed). They cannot be equal: the width of the ribbon is their distance | required |
| `segment_lifetime_seconds` | a segment is drawn while the age of its newer sample is below this value (within 1e-6 s) | required, above 0 |
| `max_samples` | size of the ring of samples, 2 to 256 | 16 |
| `texture` | asset id of a texture; white without one | none |
| `uv_rect` | `{u0, v0, u1, v1}`: u runs along the ribbon, u0 at the newest sample; v runs from `base` to `tip`. A reversed rectangle flips the image | 0, 0, 1, 1 |
| `texture_mode` | `stretch`: u goes from u0 at age 0 to u1 at the lifetime; `repeat_per_segment`: u0 to u1 on each segment | `stretch` |
| `blend` | `alpha`, `additive` or `subtractive` (v17) | `alpha` |
| `age_color` | `{ "start": {r,g,b,a}, "end": {r,g,b,a} }`: the colour of a corner at age 0 and at the lifetime, interpolated by age | none |

- **Sampling.** At each active step of the effect (each advance on the time of the world), the runtime reads the rigid pose of the bone, the logic pose or the step-start pose (`bone_pose_sample`), and stores the world positions of `base` and `tip`. The first active step gives one sample and no segment. An anchor that cannot be read adds no sample and warns once. When the element ends, no sample is added; the ring is emptied when the element is released or the effect restarts.
- **Drawing.** Each living segment is one quad of the `ParticleRendererComponent`, and the trail is one object sorted at the middle of its segments ([ADR-0590](../decisions/0590-a-particle-effect-is-sorted-as-one-object-among-translucent-ones.md)): render queue 3000, layer 0, segments sorted by distance, depth test without depth write, no culling. The corners are in world coordinates: the root of the element entity is not applied. The colour of a corner is `age_color` at the age of its sample times the `color` and `opacity` tracks, so the gradient is continuous along the ribbon.
- **Tracks.** `color`, `opacity`, `blend` (`alpha`, `additive` or `subtractive`) and `visible` only.
- **Colour and blend.** The `color` track may exceed 1, with the law of [HDR colours](#hdr-colours), in both modes and whatever the version of the file; up to 1 the pixels are those of before. `subtractive` takes `colour × alpha` away from the background.
- **Origin shift.** The kept points move with the group of entities that carries the effect.
- **No allocation** per step, commit or draw: the ring and the renderer capacity are reserved when the element is built and given back at its release.

```json
{
    "type": "trail",
    "name": "Left hand",
    "anchor": { "target": "$actor", "bone": "mixamorig:LeftHand" },
    "base": { "x": 0.0, "y": 0.05, "z": 0.0 },
    "tip": { "x": 0.0, "y": 0.4, "z": 0.0 },
    "texture": "8938ef90-f488-4460-877b-d0f6b4f4b5a3",
    "segment_lifetime_seconds": 0.4,
    "blend": "additive",
    "age_color": { "start": { "r": 1.0, "g": 0.65, "b": 0.2, "a": 1.0 }, "end": { "r": 1.0, "g": 0.25, "b": 0.05, "a": 0.0 } }
}
```

#### Smoothing

A `trail` of either mode may carry `smoothing` ([ADR-0418](../decisions/0418-smoothed-trails.md), v17): `{"max_segment_length": 0.05, "max_subdivisions": 8}`, the defaults. The ribbon then follows a curve through its samples (centripetal Catmull-Rom) instead of straight segments. Each segment is cut into pieces of at most `max_segment_length` metres (above 0), at most `max_subdivisions` of them (2 to 16). Without the key the ribbon is drawn as before. With `jitter`, the head stays on what it follows: a sample closer to it than `jitter`, measured along the ribbon, moves in proportion less, and two samples of one place (the line rested there) stay together, so that the curve shows no piece of ribbon to the side of a resting or slow head.

- A smoothed ribbon is one packet of the particle renderer. Its capacity is `max_samples` times `max_subdivisions` quads.
- In `band` the two edges are smoothed with the same number of pieces. The living segments are drawn whole; the next sample only gives the direction of the curve.
- In `line` the oldest segment is cut on the curve at the end of the lifetime.

#### Line mode

A `line` ([ADR-0409](../decisions/0409-particle-ribbons-and-stretched-billboards.md), v17) keeps `segment_lifetime_seconds`, `max_samples`, `texture`, `uv_rect`, `texture_mode`, `blend`, `age_color` and the tracks. It refuses `base` and `tip` and has these keys, which a `band` refuses:

| Key | Meaning | Default |
|---|---|---|
| `anchor` | what the head follows: an anchor as a mesh has it, except `camera`, `capture` and `follow: false`. Exclusive with `source_element`; one of the two is required | none |
| `source_element` | the `name` of another `mesh` or `particles` element of the effect, followed at its entity. It must designate one element, not anchored to the camera | none |
| `width` | width of the ribbon in metres, above 0 | 0.1 |
| `width_over_trail` | factor of the width from the head (0) to the lifetime (1), keys of 0 or more | constant 1 |
| `min_vertex_distance` | a point is left each time the head has gone this far, in metres | 0.05 |
| `alignment` | `camera`: the width faces the view; `axis`: it follows `width_axis`, in the rigid axes of what is followed | `camera` |
| `width_axis` | used with `axis` | (0, 1, 0) |
| `jitter` | how far a point behind the head is moved sideways at most, in metres | 0 |
| `jitter_interval_seconds` | time between two shapes of the jitter; 0 keeps one shape | 0 |

- The head is what is followed; points stay behind it, every `min_vertex_distance` and where it stops or starts. While it rests, the line runs out. When the source element ends or is hidden, or the anchor cannot be read (one warning), no point is added and the line runs out.
- Inside a [render scope](#render-clock-adr-0378) the head is at the drawn place of what is followed, between two steps; the points are those of the steps.
- The lines are updated after the other elements of the effect: a followed element declared after the line adds no lag.

```json
{ "type": "trail", "name": "Ribbon", "mode": "line", "source_element": "Projectile", "width": 0.22,
  "jitter": 0.05, "segment_lifetime_seconds": 0.4, "blend": "additive" }
```

### Beam

A `beam` element ([ADR-0416](../decisions/0416-visual-effect-beam-element.md)) draws a ribbon between two anchors read at the same instant. Without `jitter` it is a straight ray; with it, an arc or a bolt.

| Key | Meaning | Default |
|---|---|---|
| `anchor` | the first end; without one, the anchor of the action or of the call | |
| `end_anchor` | the second end | required |
| `width` | width of the ribbon, in metres, above 0 | required |
| `segments` | equal parts the line is cut into, 1 to 64, at least 2 with `branches` | 16 |
| `width_over_length` | curve of `{time, value}` keys: a factor of the width, from the first end (0) to the second (1) | the same width |
| `color_over_length` | gradient along the beam: `color_keys` (`time`, `color`, `intensity`) and `alpha_keys` (`time`, `alpha`) | white |
| `jitter` | how far an inner point leaves the straight line at most, in metres. The two ends never move | 0 |
| `jitter_interval_seconds` | time between two shapes; 0 keeps one shape | 0 |
| `jitter_smooth` | false: the whole shape changes at once. True: each point eases to its next place, on its own phase | false |
| `jitter_scroll_speed` | how fast the bends travel along the beam, in beam lengths per second; below 0 towards the first end | 0 |
| `branches` | object: `count` (1 to 8, required), `length_min` and `length_max` (parts of the length of the beam, 0.2 and 0.4), `angle_degrees` (the largest angle with the beam, 30), `segments` (6), `width_scale` (part of the width of the beam at that place, 0.5) | none |
| `texture` | asset id of a texture; white without one. u runs along the beam, v across it | none |
| `texture_mode` | `stretch`: once along the beam; `repeat_per_segment`: once on each segment; `tile`: repeated every `texture_tile_length` metres | `stretch` |
| `texture_tile_length` | metres one texture covers, required by `tile` and refused in the other modes | |
| `blend` | `alpha`, `additive` or `subtractive` | `alpha` |

- **Ends.** Both ends take the sources and offsets of an [anchor](#anchor). Neither takes a `camera`, whose frame has no place in the world, nor the rotation of a bone; the end takes no `bone_walk`. An end that can no longer be read keeps its last place. Two ends at the same place draw nothing.
- **Shape.** It is computed from the seed of the play, the rank of the element and the time since its `start_seconds`; nothing is stored. The same seed gives the same shape at every step rate, after a pause or a seek. Ten beams of one effect are ten different bolts.
- **Drawn end to end.** The `visible_length` track cuts the beam at a part of its length, from the first end. Animate it from 0 to 1 to draw a bolt from the sky; a moving `end_anchor` would stretch the shape and the texture instead. A branch appears when the beam reaches it.
- **A shimmer that travels.** Use `tile` and a `uv_offset` track: x going from 0 to −1 slides the texture by one size towards the second end. The texture repeats in `tile` mode or with a `uv_offset` track, and stops at its edge otherwise. To show several images along the beam, put them end to end in one texture.
- **Drawing.** The quads go through the `ParticleRendererComponent`, one object sorted at the middle of the beam, depth-tested as those of a trail, and turn to the camera of each view. On a [render clock](#render-clock-adr-0378) the ends, the shape, the visible length and the texture offset are those of the drawn time, between two steps; `color`, `opacity`, `blend` and `visible` are drawn by step.
- **Tracks.** `color` (above 1 allowed, see [HDR colours](#hdr-colours)), `opacity`, `blend`, `visible`, `uv_offset` and `visible_length`.
- **No allocation** per step or draw: the quads are reserved when the element is built.

```json
{
    "type": "beam",
    "name": "Strike",
    "anchor": { "target": "$target", "offset": { "x": 0, "y": 12, "z": 0 } },
    "end_anchor": { "target": "$target" },
    "segments": 20,
    "width": 0.25,
    "jitter": 0.4,
    "branches": { "count": 3 },
    "blend": "additive",
    "tracks": { "visible_length": { "keys": [ { "t": 0, "v": 0 }, { "t": 0.3, "v": 1 } ] } }
}
```

### Path between two anchors

A `mesh` or a `particles` element with an `end_anchor` goes from its `anchor` to this second one ([ADR-0411](../decisions/0411-effect-elements-travel-between-two-anchors.md)): a projectile from a hand to a target, a charge held between two hands, an orb that lands on a group.

```json
"anchor": { "target": "$caster", "bone": "Hand" },
"end_anchor": { "target": "$target", "offset": { "x": 0, "y": 1, "z": 0 } },
"path": { "speed": 12, "at_arrival": "end", "orient": "along", "arc": { "up": 1.5 }, "wave": { "side": 0.3, "frequency_hz": 2, "taper": true } }
```

The place is `A + (B − A) × p`, A and B being the two anchors now, each with its own offset and `follow`: a target that moves is reached where it is. The progress p has one source:

- a `path_progress` track: a single key at 0.5 keeps the element midway between two hands;
- `path.speed`, in metres per second: the distance at the start over the speed gives the time of the arrival, which does not change when the target flees;
- otherwise the life of the element, from 0 at its start to 1 at its end.

| Key of `path` | Meaning |
|---|---|
| `speed` | above 0; not with a `path_progress` track |
| `at_arrival` | `hold` (default): the element stays at the arrival until its end. `end`: it ends on the first step where p is 1, and a `particles` element takes its living particles with it. To let them finish their life, keep `hold` and stop the emission at the arrival (an emitter that does not loop) |
| `orient` | `none` (default) or `along`: the forward of the model (−Z) follows the path, arc included, wave excluded. Not with `inherit_bone_rotation` nor `facing` |
| `arc` | `side` and `up` in metres, the distance to the line half way, zero at both ends (`4p(1 − p)`) |
| `wave` | `side` and `up` in metres, `frequency_hz`, `phase_degrees`: a sine of the age of the element. `taper` makes it zero at both ends |

`side` is to the right when one looks at the arrival, `up` its perpendicular nearest to the top of the world. `scale_by` on `arc` and on `wave` names a play parameter that multiplies them, to give each projectile its own curve. When the two anchors are at the same point or one above the other, the last valid axes are kept; without any, they are those of the world. The `position` track is added after, in the axes of the first anchor.

At the step where the element ends, its place is computed once more before it goes, so that on a render clock it glides to its target during the last interval. An element whose two anchors cannot be read at its start waits, hidden, for the first step where they can; an anchor lost later keeps its last place, with one warning. A `World` emitter leaves its particles behind as a wake; a `Local` one takes them along. `end_anchor` does not take `inherit_bone_rotation`, `bone_walk` or `camera`.

### Group tint

A `group_tint` element ([ADR-0436](../decisions/0436-render-groups-carry-a-tint.md)) tints every model of a [render group](render-groups.md) of the world, for example its scenery.

| Key | Meaning | Default |
|---|---|---|
| `group` | the name of the render group, compared exactly | required |

- **Tracks.** `tint_color` (display colours, 0 or more) and `tint_amount` (0 to 1), both required, and no other: the colour and the amount move apart. An amount of 1 gives `texel x colour`, and the added light stays, as for the tint of a skinned mesh.
- **No anchor, no entity.** The element creates nothing in the world. Its render clock is the one of the director that plays the effect.
- **End.** The tint leaves the group at the end of the element, whatever its last keys are; a stop removes it at once. A group that no entity names gives one warning.

```json
{
    "type": "group_tint",
    "group": "scenery",
    "end_seconds": 1.5,
    "tracks": {
        "tint_color": { "keys": [ { "t": 0, "v": [ 0, 0, 0 ] } ] },
        "tint_amount": { "keys": [ { "t": 0, "v": 0 }, { "t": 0.25, "v": 0.8 }, { "t": 1.25, "v": 0.8 }, { "t": 1.5, "v": 0 } ] }
    }
}
```

### Screen veil

A `screen_veil` element ([ADR-0434](../decisions/0434-screen-fades-step-on-a-game-driven-clock-and-veils-are-independent.md)) draws a colour over every view of the world of the effect: a flash, or a tint held while the effect plays. Several can overlap.

| Key | Meaning | Default (not written when equal) |
|---|---|---|
| `blend` | `alpha`, `additive` or `subtractive` | `alpha` |
| `layer` | `below_ui` or `above_ui`; ignored with a `sort_order` | `below_ui` |
| `sort_order` | an order among the screen-space layers of the view ([screen-effects.md](screen-effects.md#31-paths-and-order-among-the-screen-space-layers-adr-0391)) | none: the order follows from `layer` |

- **Tracks.** `color` (display colours, 0 to 1), required; `opacity` (0 to 1, 1 without the track) and `visible`. The opacity weighs the veil in the three blends. A series of flashes, or a hold, is a matter of keys.
- **No anchor, no entity.** The veil has no place in the world. On a director with a render clock it is drawn by step, with the bodies of the same step.
- **End.** The veil goes away with its element, whatever its last keys are.
- **Service.** The veils are those of `ScreenEffectService` ([screen-effects.md](screen-effects.md#203-independent-veils-screenveil)). A world without a running game has none: the effect plays without its veils and logs one warning.

```json
{
    "type": "screen_veil",
    "blend": "additive",
    "start_seconds": 0.2,
    "end_seconds": 0.8,
    "tracks": {
        "color": { "keys": [ { "t": 0.2, "v": [ 0.6, 0.65, 0.8 ] } ] },
        "opacity": { "keys": [ { "t": 0.2, "v": 1 }, { "t": 0.45, "v": 0 }, { "t": 0.5, "v": 1 }, { "t": 0.8, "v": 0 } ] }
    }
}
```

## Tracks

A track animates one property of an element. `tracks` is an object keyed by property name, one track per property:

| Property | Value of a key | `mesh` | `particles` | `bound_meshes` | `trail` | `beam` | What it sets |
|---|---|---|---|---|---|---|---|
| `scale` | a number (uniform) or `{x,y,z}`; the same kind in every key | yes | yes | no | no | no | the scale of the element entity |
| `color` | `[r, g, b]`; on `particles` (v10), `trail` and `beam` components 0 or more, above 1 allowed | yes | yes | no | yes | yes | the colour multiplier of the model (`ColorMultiplier`), the HDR colour factor of every particle of the element (see "HDR colours"), or the colour of the ribbon, HDR for a trail and a beam |
| `opacity` | number, 0 to 1 | yes | no | yes | yes | yes | `Opacity` |
| `tint_color` | `[r, g, b]` | yes | no | yes | no | no | `BaseTintColor` (ADR-0296) |
| `tint_amount` | number, 0 to 1 | yes | no | yes | no | no | `BaseTintAmount` |
| `blend` | `alpha`, `additive`, `subtractive` | yes | no | yes | yes (`subtractive` v17) | yes | the blend mode (`BlendMode` of the effect draw, `BlendModeOverride` of a skinned mesh, the blend of the ribbon) |
| `layering` | `all_layers`, `nearest_layer` | no | no | yes | no | no | `BlendLayering` (ADR-0316) |
| `visible` | `true` or `false` | yes | yes | yes | yes | yes | visibility of the element entity, or of the target entity for `bound_meshes` |
| `rotation` | `{x,y,z}`, degrees (v6) | yes | no | no | no | no | angles added axis by axis to `rotation_degrees` (see "Mesh rotation") |
| `position` | `{x,y,z}`, metres (v9) | yes | no | no | no | no | the pivot of the model, added to the anchor (see "Mesh position") |
| `path_progress` | number (v12) | yes, with an `end_anchor` | yes, with an `end_anchor` | no | no | no | the place of the element between its two anchors, 0 to 1, more to go past the arrival (see [Path between two anchors](#path-between-two-anchors)) |
| `uv_offset` | `{x,y}`, texture sizes (v12) | yes, without a `flipbook` | no | no | no | yes | added to the texture coordinates of the model (see "Texture offset") or of the beam, x along it |
| `visible_length` | number, 0 to 1 (v15) | no | no | no | no | yes | the part of the beam that is drawn, from its first end (see [Beam](#beam)) |
| `dissolve_amount` | number, 0 to 1 (v8) | no | no | yes | no | no | `DissolveAmount` (ADR-0386) |
| `dissolve_edge_color` | `[r, g, b]`, components 0 or more, above 1 allowed (v8) | no | no | yes | no | no | `DissolveEdgeColor` |
| `dissolve_edge_width` | number, 0 to 1 (v8) | no | no | yes | no | no | `DissolveEdgeWidth` |

A skinned mesh has no colour multiplier, only the base tint: a `bound_meshes` element refuses a `color` track and uses `tint_color` and `tint_amount`.

On `bound_meshes`, an `opacity` track without a `blend` track uses alpha blending for opaque and masked primitives whenever the evaluated opacity is below 1 ([ADR-0365](../decisions/0365-bound-mesh-opacity-defaults-to-alpha-blending.md)). At nonzero opacity, only the nearest layer of the newly blended primitives contributes by default. The `layering` track can override that choice. When opacity returns to 1, the prior override is restored, so normally opaque primitives stay out of the transparent queue at full opacity. An explicit `blend` track instead selects the mode even at opacity 1, without changing layering by default. Primitives imported as blended keep their own mode and still receive the animated opacity.

A track has:

- `keys`: a list of `{ "t": seconds, "v": value }`, `t` from 0 to the duration of the effect (a key at the duration only serves to interpolate: the effect never shows that time). Two keys cannot share a time.
- `interpolation`: `step` (the value of a key holds until the next), `linear` (default), `ease` (half cosine between two keys: slow at both ends), `accelerate` (`t²`: slow at the start) or `decelerate` (`1 - (1 - t)²`: slow at the end). It applies to the whole track. A key may have its own `interpolation` (v11, [ADR-0437](../decisions/0437-cutscenes-animate-entity-transforms-from-keyed-tracks.md)): the curve of the segment it opens, up to the next key; that of the last key has no effect. A jump is three keys: the first `decelerate`, the second `accelerate`. `visible`, `blend` and `layering` are always read as steps and take no `interpolation`.
- `scale_by` (optional): the name of a declared parameter; the value of the track is multiplied by the value the play gives that parameter (its default when none). `min` and `max` (optional numbers) clamp the value after the multiplication, per component. They do not apply to `visible`, `blend` and `layering`.

Before the first key the value is that of the first key, after the last that of the last.

### Mesh rotation

A `rotation` track ([ADR-0384](../decisions/0384-effect-mesh-rotation-flipbook-and-particle-rows.md)) turns a `mesh` element: at every step its value is added, axis by axis, to `rotation_degrees`, and the sum is composed again by the function that composes `rotation_degrees` alone, `Quaternion.CreateFromYawPitchRoll(Y, X, Z)`. In column vectors that is the matrix Ry · Rx · Rz: Z (roll) turns a vertex first, then X (pitch), then Y (yaw), each angle in degrees, any value (beyond 180 included). With `inherit_bone_rotation`, the rotation the anchor keeps (with `follow: false` too) is applied after that of the element, as without a track. A linear track of two keys gives a constant speed per axis, exact at each step; there is no integrated angular velocity. On a render clock the drawn orientation is the slerp of the two committed steps (ADR-0378).

```json
"tracks": { "rotation": { "keys": [{ "t": 0, "v": { "x": 0, "y": 0, "z": 0 } }, { "t": 2, "v": { "x": 180, "y": 720, "z": 90 } }] } }
```


### Mesh position

A `position` track ([ADR-0396](../decisions/0396-effect-anchor-axes-and-mesh-position-tracks.md)) places the origin of the model of a `mesh` element away from its anchor: at every step the root of the element is at the anchor plus R × the value of the track, R being the rotation of the anchor when `offset_in_bone_space`, the world axes otherwise. It is added after `ground_height`; the `scale` track, `rotation_degrees` and the `rotation` track do not move it, so the model grows and turns about this pivot. With `follow: false` the anchor keeps its placement and the track still applies at every step. While the anchor has never been read, the element keeps its place.

### Texture offset

A `uv_offset` track ([ADR-0414](../decisions/0414-effect-meshes-animate-their-texture-coordinates-and-take-a-run-time-texture.md)) slides the texture of a `mesh`: its value is added to the texture coordinates, in texture sizes, so 1 is one full turn. Two keys give a constant flow; a growing `y` moves the image towards the top of the texture. The value is not brought back to 0 to 1: let it grow past 1, because a jump back to 0 in a `linear` track is drawn as a fast flow backwards. Whether the texture repeats or stretches past its edge comes from its sampler, as for the model. A slide is a motion, so on a render clock it is interpolated between the two last steps, unlike the other values of an effect draw; where the curve is `step`, of the track or of a key, the offset jumps and is drawn by step.

```json
"tracks": { "uv_offset": { "keys": [ { "t": 0, "v": { "x": 0, "y": 0 } }, { "t": 2, "v": { "x": 0, "y": 4 } } ] } }
```

### HDR colours

A colour above 1 gives more light ([ADR-0397](../decisions/0397-hdr-colours-for-effect-meshes-and-particles.md)). For an HDR factor c (the `color` of a `mesh`, the factor of a particle), `k = max(1, max(c.r, c.g, c.b))` and the base `c / k` are computed on the CPU, and the pixel is `decode(texel × base × …) × k`: the intensity k multiplies the light after the decoding of the linear pipeline, so 2.0 gives twice the light in both pipelines. For c up to 1, k is 1 and every pixel is the one before, bit for bit. Since k is common to the three channels, a channel whose factor is 1 next to one above 1 is `k × decode(c / k)` in the linear pipeline, not `decode(c)`.

- `mesh`: the factor is the `color` track; the base tint moves the base towards its colour and k towards 1 by the same amount (`lerp(k, 1, tint_amount)`), so `tint_amount` 1 gives the tint colour, without intensity.
- `particles`: the `color` track multiplies, channel by channel, the intensity of every particle (the `intensity` of the colour keys of its `.particle`, see [particle-system-features.md](particle-system-features.md)); k comes from that factor alone, the 8-bit colour of the particle staying below 1. A quad and a `Mesh` particle of the same factor have the same value.
- The law comes before the blending, the same for every blend mode. On an 8-bit target each channel is clamped to 1 by the target; on the HDR target of the linear pipeline a value above 1 stays until tone mapping and bloom. The legacy pipeline never draws into the HDR target: it draws into the target of the view (the back buffer, or the render target of its surface, `SurfaceFormat.Color` by default), where a value above 1 is clamped. A trail follows the law of the factor above. The base tint, the edge of a dissolve and the tint of a particle component have no intensity.

### Dissolve

A `bound_meshes` element with a dissolve track erodes the skinned meshes of its target against a noise fixed to the body, with a band of colour on the eroding edge ([ADR-0386](../decisions/0386-skinned-meshes-dissolve-with-a-glowing-edge.md)). For each pixel, `n` is a 3D value noise in [0, 1) read on the bind position of the vertex, scaled so that `dissolve_noise_cells` cells span the largest dimension of the bind box of the model, and offset by the seed. With the amount `a` above 0: a pixel with `n < a` (or any pixel at `a` = 1) is discarded; a pixel with `a <= n < a + w`, `w` being the edge width, takes the edge colour; the others are unchanged. At `a` = 0 nothing changes. The discard applies to the lit draw, the shadow and the scene depth prepass, so an opaque body casts an eroded shadow.

```json
{
    "type": "bound_meshes",
    "target": "$actor",
    "keep_at_end": true,
    "tracks": {
        "dissolve_amount": { "keys": [ { "t": 0, "v": 0 }, { "t": 0.9333, "v": 1 } ] },
        "dissolve_edge_color": { "keys": [ { "t": 0, "v": [1, 0.45, 0.15] } ] },
        "dissolve_edge_width": { "keys": [ { "t": 0, "v": 0.08 } ] }
    }
}
```

- The edge replaces the final colour after the base tint and before the opacity: it is neither lit nor tinted, and the opacity of the body still applies to it. On an `additive` body it adds to the scene like the rest of the body.
- The seed is that of the play plus the index of the element, as for particles: the same seed gives the same dissolve. The noise cells and the seed are set at the start of an element that has at least one dissolve track, with the amount, colour and width it records; an element without a dissolve track leaves all five untouched.
- The dissolve tracks set no blend mode: an opaque body stays opaque while it dissolves.
- In code, `SkinnedMeshComponent` has `DissolveAmount` (0 to 1), `DissolveEdgeColor` (components 0 or more), `DissolveEdgeWidth` (0 to 1), `DissolveNoiseCells` (above 0, default 8) and `DissolveSeed`, not saved with the world, captured with the render pose like the tints (ADR-0378). See [skinned-mesh-animation.md](skinned-mesh-animation.md).

## Time

On a **game-driven director** (`CutsceneDirector` with a clock of `StepsPerSecond` steps per second, ADR-0304) an effect counts whole steps since it was played:

- At play time it shows its step 0 at once. Each `Step()` of the director then shows the next step, whatever the order of the directors in the step of the game. An effect started during a `Step()` of the same director (from a coroutine or an event handler) is not advanced by that `Step()`: it shows step 0 after it and step 1 after the next.
- The time of step `k` is `k / rate` as a double, never accumulated. A key or an instant within 1e-6 s of `k / rate` counts as step `k`.
- An element from `a / rate` to `b / rate` is alive at steps `a` to `b - 1`; a key placed at its end is never applied. The effect itself shows `max(1, ceil(duration * rate))` steps (the 1e-6 s snap applies), numbered from 0.
- The particles of the effect advance with the same count of steps (below).

Without a step clock (the director of the world, or a director whose rate is 0) the effect follows the time of the world: it is advanced after the world update with the elapsed time, and ends when its time reaches its duration.

## Playing

### Cutscene action

`PlayEffect` is an action of a `.cutscene` (the other actions are in [cutscene_commandes_sequentielles_async_coroutine.md](cutscene_commandes_sequentielles_async_coroutine.md#playeffect-and-live-visual-effects-adr-0351)):

```json
{ "type": "PlayEffect", "effect": "00000000-0000-0000-0000-000000000000", "entity": "$caster", "bone": "Hand", "offset": { "x": 0, "y": 0.5, "z": 0 }, "wait": true }
```

`effect` is the asset id (required); `entity` (name or `$role`), `bone`, `offset` and `follow` give the anchor of the elements that have none (without `entity`, `offset` is a position of the world); `wait` (default true) ends the action when the effect ends. The play parameters of the cutscene (`Play(asset, roles, parameters)`) go to the effect: a parameter the effect declares and the play does not supply takes its default, the others are ignored. An effect started by the action belongs to the play and stops with it.

### Director methods

When the choice of the effect depends on something else than a cutscene (an option of the player), the game plays it directly:

```csharp
var director = world.RuntimeSystems.CreateCutsceneDirector(15);
int id = director.PlayEffect(effectAsset, anchor, roles, parameters); // anchor, roles, parameters may be null
// once per step of the game:
director.Step();
// later:
director.StopEffect(id);   // or director.StopEffects()
```

`CutsceneDirector.PlayEffect(VisualEffectAsset, EffectAnchorData, IReadOnlyDictionary<string, Entity>, IReadOnlyDictionary<string, float>)` returns a positive identifier, or 0 when the effect cannot start (the reason is logged and kept in `LastEffectFailure`). The asset is not kept once the effect ended. Such an effect belongs to no play: it advances at each `Step()` even when the director plays nothing, survives a new `Play()` and the end of the play, and ends at its duration or by `StopEffect(id)` or `StopEffects()`. `IsEffectPlaying(id)` and `EffectCount` tell what is alive. `World.Clear` and `ReleaseCutsceneDirector` stop every effect of the director.

### Parameters, seed and failures

- A play supplies parameters by name; `scale_by`, `camera_offset_parameter` and the anchor parameters read them.
- The reserved parameter `seed` replaces the seed of the effect for this play: it is rounded and read as an unsigned integer (exact up to 2^24; a value outside 0 to 4294967295, or not finite, is ignored and the seed of the asset is kept). The seed of the particle instance of an element is the seed of the play plus the index of the element, so an effect is deterministic for a seed and two plays with the same seed draw the same sparks.
- With `random_seed` ([ADR-0416](../decisions/0416-visual-effect-beam-element.md)), a play that gives no valid `seed` draws a new one, below 2^24, for the whole effect: beams, particles and bone walks. A valid `seed` always wins. `VisualEffectRuntime.Seed` is the seed in use; give it back as `seed` to play the same effect again.
- **Where a new seed comes from.** An effect started by a `PlayEffect` action draws it from the seed of the cutscene ([ADR-0544](../decisions/0544-cutscenes-draw-branches-and-delays-from-the-seed-of-the-play.md)): the same `CutsceneDirector.PlayRandomSeed` gives the same effects at any update rate. It depends on the place of the action among the `PlayEffect` actions of the cutscene and on how many times it has run. An effect started by `director.PlayEffect(...)`, outside a cutscene, takes a new one when `CutsceneDirector.RandomSeed` is null. With a fixed `RandomSeed`, it draws it from that seed and from the number of such calls since the property was set, so the effects differ and setting the seed again gives the same ones in the same order. These calls do not change the draws of a cutscene.
- **In the editor.** The preview of a cutscene plays the same effects until `Restart`. The preview of a `.vfx` draws from the `seed` of the file, so it shows the same effect until **Seed** changes. The drawn seed is not **Seed** itself: turning `random_seed` on or off changes the picture of the preview, and a shape seen with it on is not kept when it is turned off.
- An effect that cannot start leaves nothing in the world: an invalid asset (`VisualEffectAsset.Validate()`), a missing role, entity or bone, an anchor given to the `PlayEffect` call or the action that names a parameter the effect does not declare, an element with no anchor when the play gives none, a `bound_meshes` target without a skinned mesh, a particle asset that cannot be loaded. The action then fails the play with a message that begins with `PlayEffect:`.
- At the end of an effect (its duration, `Stop`, the end of the play) the entities of the `mesh` and `particles` elements are destroyed, and each `bound_meshes` element puts back what it touched, unless `keep_at_end`. A target removed from the world during the effect is no longer written, without an error; an anchor that can no longer be read keeps its last place and writes one warning.

### Render clock (ADR-0378)

A host often draws its bodies on a `RenderInterpolationClock` (one step late, [render-interpolation.md](render-interpolation.md)) and leaves its directors without one. On a director with a game-driven clock, a `mesh` or `particles` element whose anchor is drawn on a clock is drawn on that clock with it, so that it appears with the pose it comes from ([ADR-0378](../decisions/0378-visual-effects-drawn-at-the-render-time-of-their-clock.md)):

- The clock is resolved once, when the effect starts: the clock of the anchor entity (its root, else up its parent entities), else the clock of the director (`CutsceneDirector.RenderInterpolationClock`); the clock of the director for a fixed position; the common clock of several targets, else the director's with one warning. A `velocity_frame` does not count. Without a clock, nothing changes.
- The root of the element is interpolated with the bodies; its visibility, the values of its effect draw and its particles are drawn by step. The particles drawn are those of the drawn step (the living particles are copied at each commit into buffers allocated with the element), placed by the drawn root: a `Local` emitter follows the interpolated body. Particles are not interpolated one by one; the place of an element in the spatial index, taken at each commit and held until the next one whatever the updates of the world between them, is the box of both the step before and the step after, so a view finds it where it is drawn between them, except for what its box leaves out: a wide turn in one step, and the edges of simple particle billboards (see [Limits](#limits)). An element born at step k appears at the commit after k, with the pose k of the body; an element whose logic ends stays drawn until the commit after its end (one more commit for its entity, which stays visible and in `World.Entities` until then), also when its play completes. `Stop`, `StopEffect(s)`, a stopped or failed play, `ReleaseCutsceneDirector` and `World.Clear` remove it at once.
- The logic does not change: dates, events, `StepIndex`, `EffectCount`, `IsEffectPlaying`. Commit the clock after the steps and the effect starts of the frame; an effect started after the commit appears one commit later.
- A `trail` whose anchor resolves a clock is drawn by step: the samples of the state before the last commit until `Alpha` reaches 1, those of the state after it then. There is no interpolation between two samples; the ring keeps one more sample than `max_samples` so that the state before stays drawable.
- A `bound_meshes` element writes on the body itself: a skinned body with a render pose draws its opacity, tints, blend and layering, and its entity its visibility, by step with its pose, whoever writes them and whatever the director; the restoration at the end is drawn at the next commit. A `child_path` target whose child entity is not attached keeps the logic rate.

## Validation

`VisualEffectAsset.Validate()` (`VisualEffectValidator`) returns errors with the path of the offending key, for instance `elements[1].tracks.scale.keys[2].t`. It refuses: a version of 0 or less; a duration that is not finite or not above 0; an effect without elements; an element start or end outside 0 to the duration or an end not after the start; a `mesh` without `model`, a `particles` without `particle`, a `bound_meshes` without `target`; an anchor without exactly one of `position`, `target` and `targets`, a `bone` without `target`; a malformed `$role` reference; a parameter that is not declared, declared twice, named `seed`, or with a default that is not finite; a property an element type cannot animate, two tracks for one property, a track without key, a key time outside the duration, an enum value that does not exist, `scale_by`, `min` or `max` on a boolean or choice track, `min` above `max`, a dissolve amount or edge width outside 0 to 1, a negative or non-finite edge colour component, a `dissolve_noise_cells` that is not finite or not above 0. The reader also refuses an `interpolation` on a key, and `accelerate` or `decelerate` on a track, under a version below 11, and a dissolve key under a version below 8 ("requires visual effect version 8.") and a dissolve key on another element than `bound_meshes`. The play checks the asset before it starts.

## Particles in an effect

The effects rely on four additions to the particle system (ADR-0351 P9), all additive: a `.particle` file that does not use them is read and written back as it was. They are described in [particle-system-features.md](particle-system-features.md).

- `seed` of the `.particle` asset, and a seed per instance (`ParticleSystemComponent.SetParticleEffectAsset(asset, seed)`).
- `flip` of an emitter: `x_probability` and `y_probability`, the chance that each particle is mirrored, drawn at its birth.
- `camera_offset` of the renderer, in world units: the billboard is drawn closer to the eye along the line from the eye to the particle. A `particles` element can replace it by a play parameter (`camera_offset_parameter`).
- `ParticleSystemComponent.OwnerDriven`: the world no longer advances the instance; its owner calls `UpdateByOwner(seconds)` or `StepByOwner(stepsPerSecond)`. A `particles` element sets it and advances its component each time the effect advances.

On a step clock the particles follow exact laws (`ParticleRuntimeInstance.Step`, `ParticleEmitterRuntime.Step`), with `c` the steps per second and `k` the step of the effect:

- an emitter of rate `r`, born at step 0, spawns at step `k` `floor((k+1)·r/c) − floor(k·r/c)` particles while `k < duration·c`; the start delay of the emitter counts in whole steps;
- a burst at emitter time `t` leaves at step `round(t·c)` (the burst at 0 at step 0, as soon as the element is activated);
- a particle is drawn at the age 0, with its curves at 0, for the whole step of its birth: one that grows from 0 or fades in shows nothing at that step ([ADR-0460](../decisions/0460-a-particle-is-born-with-its-curves.md));
- a particle of life `L` dies at the step `round(L·c)` of its age, after at least one step; a life of one step is drawn at the age 0 only, so that particle is never seen when its size or its opacity starts at 0: give the curve a first key above 0, or the particle a longer life;
- the frame of a flipbook is `floor(age·fps/c)` (1e-9 tolerance); the simulation speed of the component is not read.

### Particle parameters

A `particles` element gives values to the [parameters](particles.md#parameters) of its `.particle` once, when the effect starts:

```json
"parameters": {
  "density": { "parameter": "power" },
  "push":    { "parameters": ["", "power", ""] },
  "tint":    { "value": { "r": 0.3, "g": 0.6, "b": 1.0, "a": 1.0 } }
}
```

Each entry has exactly one of `value` (a number, `x`, `y`, `z`, or `r`, `g`, `b`, `a` from 0 to 1), `parameter` (the play parameter a number reads) or `parameters` (three or four play parameter names for the components of a vector or a colour, an empty name keeping the default of that component). A play parameter that is not supplied keeps the default. A constant equal to the default of the particle effect stays in the file and in force. A name the particle effect does not declare, or a value of the wrong size, fails the start of the effect with the path of the key (`elements[0].parameters.tint: ...`).

## Effect mesh

A `mesh` element needs, per instance, a blend mode, an opacity, a colour multiplier and a base tint on a static model, with the vertex colours kept and no lighting. `StaticModelComponent.EffectDraw` (a `StaticModelEffectDraw`, null by default, run time only, not serialized nor cloned) holds these values: `BlendMode` (`Alpha`, `Additive`, `Subtractive`), `Opacity` (0 to 1), `ColorMultiplier`, `BaseTintColor`, `BaseTintAmount` and `DoubleSided`, plus `ColorIntensity`, the HDR factor of a mesh particle kept apart from its 8-bit colour (ADR-0397). When it is set, the static mesh renderer replaces the material of each slot by a `StaticEffectMaterial` built from the original material (it keeps the texture, the colour factor, the sampler and the rasterizer), in the transparent queue, reading the depth without writing it, casting no shadow, and drawn by four added techniques (`UnlitEffect_Textured`, `UnlitEffect_Colored` and their `_VertexColor` variants) of `UnlitTexture.fx`. The additive and subtractive states are those of the skinned meshes (premultiplied colour); the subtractive result is bounded at 0 on a target that is not floating point. A model without `EffectDraw` is drawn as before.

### Mesh flipbook

A `mesh` element can show the cells of a texture atlas one after the other ([ADR-0384](../decisions/0384-effect-mesh-rotation-flipbook-and-particle-rows.md)). Its UV must cover one cell, 0 to 1. The `flipbook` object has `columns` and `rows` (the grid of the atlas, 1 by default), `frames_per_second` (required, finite, above zero), `cells_per_page` (C, `columns × rows` by default; `columns × rows` must be a multiple of it), `frames_per_page` (N, C by default) and `start_frame` (0 by default). The clock is the age of the element, from its activation: on a game-driven clock of c steps per second, the image of step k of the element is `f = start_frame + floor(k × fps / c)` (to 1e-9), on the world time `f = start_frame + floor(age × fps)`. The cell in the page is `f mod C`, the page `floor(f / N) mod (columns × rows / C)`, the cell of the atlas `page × C + cell`, read row by row from the top. The cell is drawn by `StaticModelEffectDraw.UvTransform` (scale `(1 / columns, 1 / rows)`, offset `(column / columns, row / rows)`), set on every textured slot of the model at every bind and kept before and after a commit by the render clock; the identity without a flipbook. The mesh particles of the particle renderer bind their own effect draw and stay at the identity.

```json
"flipbook": { "columns": 4, "rows": 2, "cells_per_page": 4, "frames_per_page": 8, "frames_per_second": 15.0 }
```

### Morph clips

A `mesh` element can play a morph clip of its model ([ADR-0410](../decisions/0410-effect-meshes-play-morph-targets-read-from-gltf.md)), a shape that turns into another, a waving surface, a burst baked in an authoring tool. The targets and the clips come from the glTF of the model (see [models.md](models.md#morph-targets-of-a-static-model)).

```json
"morph": { "clip": "burst", "speed": 1.5, "loop": false, "start_seconds": 0.2 }
```

`clip` is required and must be a clip of the model, else the effect does not start and says so. The clip is read at `start_seconds + age × speed` (defaults 0 and 1); with `loop` it plays again when it ends, without it the last shape is held. Each vertex is the base plus the sum of the deltas times their weights, positions without any clamp, colours brought to 0 to 1 after the sum. Two elements of the same model have each their own shape; the model does not change.

The blend is made on the CPU at most once per image and per mesh, whatever the number of views, into a vertex buffer of the element that every pass reads, so the depth and the colour have the same shape. Nothing is allocated by a step or a draw. On a render clock the time of the clip is interpolated between the two last steps and the clip is read at that time, so a loop shows its end then its start and a `STEP` key placed on a step shows when the interval ends. The box of the element holds every shape of the clip.

The model is loaded when the effect starts, on the calling thread. A game that plays a heavy one in the middle of the action acquires it beforehand (`AssetContentManager.Acquire<StaticModel>(id)`) and keeps the handle.

### Facing the camera

`facing` turns a `mesh` to the camera of each view ([ADR-0412](../decisions/0412-effect-elements-face-the-camera-or-sit-in-its-frame.md)). The side of the model that faces the camera is its +Z, its top is +Y; `rotation_degrees` and the `rotation` track apply in these axes, so a turn about Z is a turn in the plane of the image.

| `facing` | Orientation |
|---|---|
| `none` (default) | that of the element |
| `camera_plane` | the orientation of the camera, the same for every element of the view |
| `camera_position` | towards the eye |
| `camera_yaw` | towards the eye about the vertical of the world: the model stays upright |

The correction is made when each view is drawn: the entity of the element keeps its own orientation, and two views in the same image are each right. It is refused with `inherit_bone_rotation` and with a `camera` anchor, which already is in the axes of the camera. The law is `CameraFacing` in code, shared with the particles drawn as meshes.

### Run-time texture

`StaticModelEffectDraw.TextureOverride` replaces the texture of every slot of a model by an image the game makes while it runs ([ADR-0414](../decisions/0414-effect-meshes-animate-their-texture-coordinates-and-take-a-run-time-texture.md)). The colour factor, the sampler, the coordinates and the tracks still apply. Null, the default, gives the model its own textures back. The one who sets it owns it: the engine neither copies nor frees it, it must live as long as it is drawn, and it cannot be the target being drawn. A freed texture gives one warning and the textures of the model come back. It is read in display colours, as any base texture. It is for code that owns an image; an effect that shows a part of the scene declares it instead, see [Captured images](#captured-images).

### Captured images

An effect can take images of the scene while it plays and show them on its meshes ([ADR-0568](../decisions/0568-an-effect-captures-the-scene-and-the-view-as-named-images.md)): a ground raised or rippled whatever ground it is, a group of characters on a moving surface, an entity cut in two. `captures` names the images at the root of the effect; a `mesh` shows one with `texture_capture`, in place of the texture of its model. The game sets no texture and frees no target: `PlayEffect` gives the roles and the clock, and the end or the stop of the effect gives the target back.

```json
"captures": {
    "ground": {
        "source": "entities",
        "targets": [ "$ground" ],
        "camera": {
            "anchor": { "target": "$ground", "offset": { "x": 0, "y": 3, "z": 0 } },
            "rotation_degrees": { "x": -90, "y": 0, "z": 0 },
            "width": 3, "height": 3, "near": 0.1, "far": 5
        },
        "pixel_width": 512, "pixel_height": 512
    }
},
"elements": [
    { "type": "mesh", "model": "...", "texture_capture": "ground", "surface": "opaque", "anchor": { "target": "$ground" } }
]
```

| Key of a capture | Meaning |
|---|---|
| `source` | `entities`, always written: chosen entities, without the rest of the scene |
| `targets` or `group` | exactly one of the two: a list of entities or `$role`s, drawn with their descendants, or the name of a render group ([ADR-0436](../decisions/0436-render-groups-carry-a-tint.md)), whose members are read each time the image is drawn |
| `start_seconds` | when the image is taken (default 0). An element that shows it cannot start before |
| `update` | `once` (default) or `every_frame`: drawn again at every render until the last element that shows it ends. Prefer `once`; `every_frame` is for entities that move in the image |
| `transparent` | default false: the image is opaque, over `background` (`{ "r", "g", "b" }`, 0 to 1, black by default). True keeps the background transparent, and `background` is refused |
| `pixel_width`, `pixel_height` | the size of the image, 16 to 4096, required |
| `camera` | see below, required |

A named entity or a member of the group is drawn **even when it is hidden**; a descendant follows its own visibility. So the cutscene hides the original at the step where it plays the effect, by a `SetVisible` on the entity or on the group beside the `PlayEffect`, and shows it again at the end: on the render clock of the director both changes appear in the same image ([ADR-0463](../decisions/0463-a-cutscene-hides-a-render-group-and-shows-it-with-its-step.md)). In real time, without a render clock, an action that follows the `PlayEffect` runs after the last image of the effect, so the entity is missing from one image, or from two when the `PlayEffect` is in a `Parallel`: show it again just before the effect ends, or accept the gap. A member that must not be in the image is disabled or out of the group, not hidden.

**Camera.** `width` and `height` are in metres, and `anchor` is an [anchor](#anchor) without `bone_walk`, `camera`, `capture` or `bone_pose_sample`; `follow` is allowed with `every_frame` only.

| `type` | Image |
|---|---|
| `declared` (default) | an orthographic camera placed on the anchor, turned by `rotation_degrees`, then by the axes the anchor inherits. Without rotation it looks towards −Z with +Y up; at −90° about X it looks down and the top of the image is towards −Z. `near` and `far` are required. No shadow, fog, depth warp, sky, ambient occlusion, bloom or group tint |
| `view` | the camera of the view, on a frame: a rectangle centred on the anchor and parallel to the image plane. `rotation_degrees`, `near`, `far` and `inherit_bone_rotation` are refused. The fog, the depth warp and the group tint of the view are kept; no shadow, sky, ambient occlusion or bloom |

**A mesh on the frame.** With an image of the camera of the view, `"anchor": { "capture": "cut" }` puts a `mesh` on the frame: origin at its centre, x to the right, y up, z towards the eye, in metres. It stays where the image was taken when the camera moves; with `every_frame` it follows the last image. A still panel that fills the frame covers the very pixels of the entity, and a `position` track slides it in the plane of the image. `facing`, `end_anchor` and the other keys of an anchor are refused with it, except the four of the offset.

**Texture coordinates.** The author of the model writes them on the rest shape; a morph clip does not change them.

| Camera | Coordinates |
|---|---|
| looking down (−90° about X), vertex at (x, z) from the anchor | `u = 0.5 + x / width`, `v = 0.5 + z / height` |
| of the view, vertex at (x, y) in the frame | `u = 0.5 + x / width`, `v = 0.5 − y / height` |

To cut an entity in two, make two models that share the vertices of the cut, both anchored to the same capture, each with its own `position` track: there is neither a gap nor an overlap before they part. The frame has to hold the whole entity: what leaves it is cut.

**Quality.** An image always has its mipmaps; the sampler of the model decides how it is filtered: use a clamp address mode, or the opposite edge shows at the border. Choose about as many pixels per metre as the texture it replaces.

### Opaque surface

`surface` of a `mesh` is `transparent` (default) or `opaque` ([ADR-0568](../decisions/0568-an-effect-captures-the-scene-and-the-view-as-named-images.md)). An opaque element is drawn with the scenery: it reads and writes the depth, drops the pixels whose texture alpha is below 0.5, and receives the fog and the depth warp of the view, but still no light and no shadow. Use it for a mesh that stands for the ground, or for one that covers itself; it needs no capture. `blend`, an `opacity` or `blend` track and `render_layer: background` are refused with it, and so are a transparent image and an image of the camera of the view.

### Background layer

A `mesh` element can be drawn behind the whole scene ([ADR-0415](../decisions/0415-effect-meshes-draw-in-the-background-layer.md)): `render_layer: background` puts its model in the background pass of the model components ([ADR-0367](../decisions/0367-background-mesh-render-layer.md)), after the background of the view and before every ordinary mesh, however near the camera it is. `background_priority`, a signed integer, orders the backgrounds: the higher ones are drawn later, in front. Both are constant for the life of the element. An `opacity` track fades it: at 0 the background of the view shows, at 1 the element replaces it.

```json
{ "type": "mesh", "model": "...", "render_layer": "background", "background_priority": 1, "tracks": { "opacity": { "keys": [ { "t": 0, "v": 0 }, { "t": 0.6, "v": 1 } ] } } }
```

## Editor

The Content Browser opens a `.vfx` in `VisualEffectAssetInspectorPanel` (`CasaEngine.Editor/Controls/`), registered in `GameEditor` like the other asset documents (tab, history context, modified marker, save, save all, close). The edits are written by `VisualEffectAssetEditing` (`CasaEngine.EditorServices/Effects/`, no UI) and all go through `EditorHistoryService`, so they can be undone and redone.

- **Inspector.** Categories Effect (name, duration, seed, parameters), Elements (elements and their property tracks and keys), Problems and Preview. An edit that the format refuses leaves the effect unchanged and writes the reason in the status line. The viewport and Problems share the preview diagnosis: not checked, ready, degraded or blocked. Probe results identify the source element and resource or binding that failed. An effect with structural problems can still be saved; the preview does not play invalid data.
- **Bone pose sample.** Under a mesh or particles element's **Anchor**, choose **Current logical pose** (the default) or **Step start** when the anchor names one target and a bone. Removing that binding clears the choice in the same undoable edit. Without a **Preview clip** at a stepped cadence, the preview plays the effect on the stand-in's logical pose and reports why a step-start sample is unavailable; changing **Steps per second** alone does not make the stand-in drive a clip.
- **Anchor.** For mesh and particle elements, choose whether to inherit the named bone's rotation or express the offset in its axes. Either setting requires one target and one bone; both are off by default. To place the result on a fixed world Y, enable projection and enter the height in meters. Projection happens after the offset and does not change the orientation.
- **Initial Velocity Frame.** On a particles element, opt in and edit the target, child path, bone and **Follow** separately from the anchor, or disable the frame to restore inherited axes. An invalid anchor or frame on an opted-in element blocks preview rather than substituting a neutral position. The preview maps every role to the same stand-in: it can show different roots or bones within that hierarchy, but marks a preview with distinct role references as degraded and cannot reproduce two separate role entities.
- **System Overview (ADR-0364).** Next to Preview, the automatically laid-out graph shows the effect and its elements, not the order of track execution. Select a node or group to reveal it in the Inspector. The graph reflects selection from the Inspector, Hierarchy and Effect Timeline; selecting a timeline key highlights its element and Tracks row. Middle-drag to pan, scroll to zoom, or use **Frame** (or **F** while the graph has focus) to fit. The graph position, zoom and selection belong to the open document, not the asset or undo history.
- **Effect Timeline.** Select the contextual tab beside Content Browser. Lifetime bars show when each element is active; drag either edge to trim the lifetime. Drag a diamond to move a key, right-click empty space on a property row to add one at that time, or select a diamond and press Delete. Select a key to edit its typed value in the Inspector, or press Escape during a key drag to cancel it. The Inspector row **Curve to next key** of a key chooses the curve of the segment it opens; **Track** keeps the interpolation of the track. A lifetime's end is exclusive, but property keys use effect seconds and may sit at the exact effect duration. Each accepted edit can be undone; refused edits report their reason above the timeline.
- **Transport.** The [playback bar](../editor/timeline-playback.md) above the Effect Timeline is the only set of playback controls of the preview: start, previous step, play and pause, next step, end, loop, time and speed (x0.25 to x2, x1 on opening; the speed changes how fast the steps follow each other, not their size, and is not saved). The keys of the timeline do the same. Click or drag the ruler to seek; at a fixed cadence, the preview replays from the initial seed to the nearest step. A seek requested outside an active replay starts again from zero, even when its destination is ahead of the current time; a new forward destination during replay continues from the reached step. Seeking to the effect end goes to the step at which the effect ends. The timeline keeps its last confirmed position during replay, while the 3D view is hidden and the bar reports the progress of the seek. **Cancel seek** pauses on the step reached so far. A newer seek replaces the old destination. Seeking and transport never change the asset or its undo history. World-time seek uses reproducible 60 Hz updates plus a final fractional update when needed: the resulting frame is an approximation of variable-frame playback.
- **Referenced particle systems.** A particle reference in Resources names a separate `.particle` document; the effect graph does not show its emitters. Open that document for its own [System Overview and Particle Timeline](particle-system-features.md#editor). Lifetime curves remain normalized in its Inspector. For `bound_meshes`, targeting fields are under Binding rather than Resources.
- **Preview** (`VisualEffectPreviewViewport`, `VisualEffectPreviewPlayback`). Opening an effect advances it for at most two seconds, then pauses on the first frame with visible effect bounds or shows the origin and explains why no frame is available. The toolbar above the viewport holds **Frame effect**; the lines under it give the step (the time is in the playback bar) and the state of the preview. The problems of the preview are listed in the **Problems** category of the Inspector. The preview rate is 0 for world time, or 10, 12, 15, 20, 24, 30 or 60 steps per second (default 15); The loop button of the playback bar, on by default, restarts playback at the end. At a fixed cadence, the preview world and stand-in advance once per effect step, including during live playback. Rapid edits share one check after the last edit; the effect replays to the current time without changing whether playback is paused. `Preview entity` chooses an unsaved stand-in to which every `$role` is bound and on which elements without an anchor are placed (the origin without one). For a missing spatial anchor only, a mesh or particle element may play in a neutral position on an editor-only copy, with the original error reported. This never repairs a resource or substitutes a `bound_meshes` target, and does not change the runtime binding rules.
- **Preview clip (ADR-0377).** `Preview clip` plays one clip of the stand-in with the effect: "(none)", the default, then the clips of the stand-in, found the way `PlayClip` finds them (root skinned mesh, otherwise the first one among its components). `Clip speed` (strictly positive, default 1) and `Clip loop` (default off) are those of `PlayClip`. The clip runs as an in-memory `PlayClip` cutscene on a clip director of the preview. At a stepped cadence that director samples clip anchor poses and is stepped before the effect at every step, including step 0, as a game host must do (ADR-0376): a `step_start` anchor reads the start of the step, the logical pose its middle, and the preview shows the same placements whether played, stepped or reached by a seek. Every restart, seek and loop replays the clip from its beginning with the effect. On world time the clip advances with the world, the step-start notice stays, and a followed anchor reads the pose of the same world update (the world advances its effects after its entities, so there is no update of delay). A clip the chosen stand-in does not have stays selected, marked "(missing)", and degrades the preview, which plays on the stand-in's pose; a clip cutscene that fails at the start or later degrades it the same way, never blocking the effect. The three rows restart the preview at step 0, keeping pause, `Clip loop` included because the loop of a clip changes the poses of the steps after its end. They are not document edits (no undo entry, no modified marker) and, like the other preview settings, are not saved.
- **Mesh rotation and flipbook (ADR-0384).** A `mesh` offers **Animate rotation** among its tracks; its keys are `{x, y, z}` in degrees, on the Effect Timeline like every track. The **Flipbook** group turns the cells on or off (**Animate cells**, 10 images per second by default) and edits columns, rows, cells per page, images per page, images per second and start image; a page or an image count equal to its default goes back to the absent key. A value the format refuses leaves the effect unchanged, adds no history entry and shows the reason.
- **Path ([ADR-0411](../decisions/0411-effect-elements-travel-between-two-anchors.md)).** **Arrives on** adds or removes the end anchor; removing it also removes the path and its `path_progress` track, in one undoable edit. The **End anchor** and **Path** groups edit the rest, and **path_progress** is among the tracks when there is an end anchor and no constant speed. The preview binds the roles that only an end anchor names to a second entity, **End entity** (an empty place without one), at **End distance** in front of the first one (3 m by default). The two settings are not saved. The path of the selected element is drawn in the viewport, its line and its arc, not its wave.
- **Camera ([ADR-0412](../decisions/0412-effect-elements-face-the-camera-or-sit-in-its-frame.md)).** A `mesh` has **Facing**. The source of an anchor offers **Camera**, with **Distance (m)**, **Unit** (`mesh` only) and **Offset**; going from one source to another is one undoable edit. The preview has its own field of view, so a size in `meters` is not the one of the game: use `view_height` or `view` for a size given in the image.
- **Morph clip ([ADR-0410](../decisions/0410-effect-meshes-play-morph-targets-read-from-gltf.md)).** The **Morph** group of a `mesh` has **Clip**, a list of the morph clips of the model whose first entry, `(none)`, keeps the shape of the model, then **Speed**, **Loop** and **Clip start (s)**. A clip the model does not have stays chosen, marked `(missing)`.
- **Texture offset ([ADR-0414](../decisions/0414-effect-meshes-animate-their-texture-coordinates-and-take-a-run-time-texture.md)).** A `mesh` without a flipbook offers **Animate uv_offset** among its tracks, its keys labelled **Offset (texture sizes)**, on the Effect Timeline like every track. A flipbook and this track refuse each other, with the reason.
- **Background layer ([ADR-0415](../decisions/0415-effect-meshes-draw-in-the-background-layer.md)).** A `mesh` has **Render layer** (`Default`, `Background`) and, in `Background` only, **Background priority**. Going back to `Default` puts the priority back to 0 in the same undoable edit.
- **Captured images ([ADR-0568](../decisions/0568-an-effect-captures-the-scene-and-the-view-as-named-images.md)).** The **Captures** category adds, duplicates, renames, removes and edits the images; a renaming also renames them in the elements that show them, in one undoable edit, and removing an image still in use leaves an error in Problems. A `mesh` chooses its image in **Texture capture**, its **Surface**, and `capture` as the source of its anchor. Each image shows what the preview puts in it and a thumbnail, on a checkerboard when it is transparent. In the Preview category, **Captured stand-in** gives the captured roles and group the preview entity or the floor, and **Hide the original** (on by default) hides it from the first image on, as the cutscene would, until the effect is stopped or restarted. Neither is saved. Only the first captured group has a stand-in. After a seek, or several steps between two drawings, an image taken `once` is the one of its own step, with the pose and the camera of that step, in this preview and in the one of a cutscene: only the entities of the image are drawn on the way, and only at the steps where one is due.
- **Trail.** **Add trail** adds a `trail` on `$actor` without a bone, from (0, 0, 0) to (0, 1, 0), alive a tenth of a second. Its rows are under **Binding** (target, child path, bone, bone pose sample), **Ribbon** (base, tip, segment lifetime, max samples; in mode `line`, width, width over trail, min vertex distance, alignment and width axis, jitter and its interval in place of base and tip; in both modes, smoothing with its segment length and subdivisions), **Appearance** (texture, UV rectangle, UV mode, blend, age gradient and its two colours) and **Tracks**, where only `color`, `opacity`, `blend` and `visible` are offered. **Binding** also has **Mode**, and in mode `line` **Follows** (the name of an element) and **Offset**. Renaming the followed element changes the reference in the same undo entry; a name that would make it ambiguous is refused, and removing the element is reported in **Problems**. **Preview > Background** chooses a dark, medium or light backdrop, not saved. A value the format refuses leaves the effect unchanged, adds no history entry and shows the reason. A trail whose bone the preview entity does not have blocks its preview, without a neutral placement. The preview draws the ribbon with the renderer of the game; every restart, seek and loop starts it from an empty ring, and **Frame effect** counts the box of its living segments.
- **Beam ([ADR-0416](../decisions/0416-visual-effect-beam-element.md)).** **Add beam** adds a `beam` from the anchor of the call to `$target`, with a little jitter. Its rows are under **Anchor**, **End anchor** (**Ends on** has no empty choice), **Beam** (segments, width, width over length, the jitter rows, branches), **Appearance** (colour over length, texture, texture mode, tile length, blend) and **Tracks**. **Width over length** and **Color over length** use the curve and gradient editors of the particle inspector. Choosing `Tile` gives a tile length, and leaving it removes it, in one undoable edit. The preview binds the end target to **End entity**, as for a path. **New seed at each play**, in the Effect category, is `random_seed`; the preview draws from **Seed**, so change **Seed** to see another shape.
- **Draw order ([ADR-0590](../decisions/0590-a-particle-effect-is-sorted-as-one-object-among-translucent-ones.md)).** The row **Draw order** of the Effect category is `draw_order`.
- **Group tint.** **Add group tint** adds a `group_tint` on the group `scenery` with its two tracks, black at an amount of 0. Its rows are **Render group** (group) and **Tracks**; an empty name is refused with its reason. The preview shows a floor in the first render group the effect tints: **Group floor**, in the Preview category, hides it (not saved). The preview entity is in no group and keeps its colours.
- **Screen veil.** **Add screen veil** adds a white `screen_veil` at an opacity of 0.5. Its rows are **Appearance** (blend, layer, explicit order, order) and **Tracks**. The preview draws the veils over its own image only, in their order; it has no interface, so `above_ui` only puts a veil after the others. An effect made only of veils opens on the first frame with a drawn veil.
- **Anchor axes, mesh position and HDR colours ([ADR-0396](../decisions/0396-effect-anchor-axes-and-mesh-position-tracks.md), [ADR-0397](../decisions/0397-hdr-colours-for-effect-meshes-and-particles.md)).** A single-target anchor with a bone shows **Axes** (`Bone`, `Root`, `Root yaw`) next to the two axis options; a choice the format refuses leaves the effect unchanged with the reason, and an edit of the anchor that makes the axes unusable (both options off, `root` without a bone, more than one target) puts them back to `Bone` in the same undoable edit. A `mesh` offers **Animate position** among its tracks, keys labelled **Pivot (m)**, on the Effect Timeline like every track. The keys of the `color` tracks of `mesh` and `particles` elements use the HDR picker with an intensity (inspector key `hdr_color`, bounded to 100 per channel by the picker, not by the format); `tint_color`, the colour of a trail and `dissolve_edge_color` keep their rows.
- **Root axes and bone walks ([ADR-0385](../decisions/0385-effect-anchors-root-axes-and-bone-walks.md)).** The two axis options of an anchor read "bone or root": without a bone they take the axes of the root of the single target. The Effect category has **Bone walks**: **Add bone walk** creates `walk1`, `walk2`… on `$target`, law `walk` from 1 to 1, over the skeleton bones; each walk edits its name (renaming it renames the anchors that cite it), target and child path (given to the anchors that cite it), law (going `uniform` clears the `walk` fields), step bounds and initial rank, and bones (comma-separated names, empty for the skeleton bones of the skin). **Remove** is refused while an element cites the walk. A single-target anchor has **Bone source**: **Bone** (a fixed bone, or the root without one) or **Walk**, refused while the effect has no walk; with **Walk** the anchor lists the walks of the effect and shows **Drawn bone**, the bone the element drew at the step the preview is on, or `(not drawn yet)`. Selecting an element on a walk highlights the candidates of the walk on the stand-in, without the declared attach points when the walk takes the skin.
- **Joints (ADR-0381).** The **Bone** field of an anchor, of an initial velocity frame and of a trail's **Binding** is a drop-down list of the joints of the stand-in (or of its descendant at **Child path**) when the target is a `$role`: `(none)`, the bones by name, the attach points as `name (point)`, and the stored value marked `(missing)` when the stand-in lacks it. It stays a text box for a named target or without a preview entity. The joints the selected element cites are highlighted in magenta in the preview, and the preview draws all joints when the World Viewport "Joints" button is on. See [../editor/world-viewport-joints-and-attach-points.md](../editor/world-viewport-joints-and-attach-points.md).
- **Child paths.** Edit **Child path** next to **Target** on `bound_meshes` or on a single-target anchor. Clearing the field omits the key; choosing a fixed position or multiple targets also clears it. For a `$role` in the preview, the selected stand-in asset must already contain the expected hierarchy with the exact names. A stand-in without the descendant shows the resolution error in the bar; the preview does not create missing children. Renaming a child does not rewrite paths.
- **Cutscene editor.** The `effect` row of a `PlayEffect` action is a drop-down list of the `vfx` assets of the catalogue (the value is written as a GUID); the other rows are `entity`, `bone`, `offset`, `follow` and `wait`. See [../editor/cutscene-editor.md](../editor/cutscene-editor.md).
- **Not built.** No "create a visual effect" command in the Content Browser, no `--set-…` automation options for `.vfx`, no hot reload of a saved `.vfx` into a running preview, and no Inspector or preview of the project effect sources (`.fx`, a separate task, ADR-0351 D3).

## Demo and tests

`EffectAssetDemo` (title "Visual effect asset demo", `CasaEngine.Demos/Demos/EffectAssetDemo.cs`, launched with `CASAENGINE_START_DEMO="Visual effect asset demo"`) reads three shipped effect files (`CharacterFade`, `ExpandingGlow`, `ImpactSparks`, `CasaEngine.Demos/Content/Effects/`) and plays them on a director at 15 steps per second; what to look at is in [demos-check-notes.md](demos-check-notes.md#visual-effect-asset-demo). Limit: the models, textures and particle systems it names are made by the demo and exist only while it runs, so the editor can edit the `.vfx` files of the demo but cannot preview their mesh and particle elements.

The opt-in [catalogued particle spawn frames sample](demos-check-notes.md#catalogued-particle-spawn-frames) uses one asset in the demo and in the editor and compares the four follow combinations and a separate aim entity. The opt-in [catalogued trail sample](demos-check-notes.md#catalogued-trails) plays `Effects/HandTrail.vfx` of `Projects/SkinnedAnimationSample`, two ribbons on the hands of a running body, at 15 or 30 steps per second. The [mesh motion sample](demos-check-notes.md#mesh-motion-sample) `Effects/MeshMotion.vfx` turns a numbered card on three axes, shows its cells with a flipbook of two pages and draws particles of two rows. The [anchor draws sample](demos-check-notes.md#anchor-draws-sample) `Effects/AnchorDraws.vfx` keeps a marker in front of the root of its stand-in, turned with it, and draws the bones of three sparks from one walk. The [effect element samples](demos-check-notes.md#effect-element-samples) show the additions of version 12, one effect each: `Effects/BackgroundSky.vfx`, `TextureFlow.vfx`, `MorphShapes.vfx`, `CameraFrame.vfx`, `AnchorPath.vfx`. The opt-in [captured images sample](demos-check-notes.md#captured-images-sample) plays `CaptureGround.vfx`, `CaptureCut.vfx` and `CaptureGroup.vfx` from cutscenes that hide the original. The opt-in [catalogued dissolve sample](demos-check-notes.md#catalogued-dissolve) plays `Effects/SoldierDissolve.vfx` of the same project on three soldiers, opaque, `alpha` at opacity 0.6 and `additive` in `nearest_layer`, or holds them at one amount.

Tests (`CasaEngine.Tests/`): `Effects/EffectTrackTests`, `Effects/VisualEffectAssetSerializationTests`, `Effects/VisualEffectRuntimeTests` (values per step, lifetimes, restoration, anchors, ownership, particles, parameters, seed, zero allocation), `Effects/VisualEffectBeamFormatTests`, `Effects/EffectBeamShapeTests` and `Effects/VisualEffectBeamRuntimeTests` (the format, the shape and the drawing of a beam), `Editor/Inspector/VisualEffectBeamInspectorTests`, `Effects/VisualEffectRenderClockTests` and `Effects/VisualEffectRenderClockBaselineTests` (the render clock of ADR-0378 and the unchanged drawing without one), `Particles/ParticleRenderClockTests` and `Particles/ParticleRenderClockBaselineTests` (the particles of the drawn step and the unchanged packets without a clock), `Effects/SkinnedMaterialRenderClockTests` and `Effects/SkinnedMaterialRenderClockBaselineTests` (the values and the visibility of a body on a clock, and the unchanged drawing without one), `Effects/VisualEffectMeshMotionFormatTests`, `Effects/VisualEffectMeshRotationTests` and `Effects/VisualEffectMeshFlipbookTests` (the rotation track and the mesh flipbook, ADR-0384), `Effects/VisualEffectAnchorDrawFormatTests`, `Effects/VisualEffectRootAnchorTests` and `Effects/VisualEffectBoneWalkTests` (the root axes and the bone walks, ADR-0385), `Effects/VisualEffectAnchorAxesFormatTests`, `Effects/VisualEffectAnchorAxesTests` and `Effects/VisualEffectMeshPositionTests` (the anchor axes and the position track, ADR-0396), `Effects/VisualEffectParticleColorFormatTests` and `Effects/VisualEffectParticleColorTests` (the colour track of particles), `Particles/ParticleHdrColorFormatTests`, `Particles/ParticleHdrColorTests` and `Particles/ParticleHdrColorGpuTests` (the intensity of the colour keys and its pixels, ADR-0397), `Editor/Inspector/EditorHdrColorValueEditorTests` (the HDR picker of the inspector), `Effects/VisualEffectPathFormatTests`, `Effects/EffectPathTests` and `Effects/VisualEffectPathTests` (the path between two anchors, ADR-0411), `Effects/VisualEffectMeshFacingFormatTests`, `Effects/VisualEffectMeshFacingTests`, `Effects/VisualEffectCameraAnchorFormatTests`, `Effects/VisualEffectCameraAnchorTests` and `Effects/VisualEffectCameraParticlesTests` (the facing and the frame of the camera, ADR-0412), `Effects/VisualEffectMeshMorphFormatTests`, `Effects/VisualEffectMeshMorphTests`, `Graphics/GltfMorphReaderTests`, `Graphics/StaticMorphBlendTests`, `EditorServices/StaticModelMorphSerializationTests` and `EditorServices/StaticModelImportMorphTests` (the morph clips and their import, ADR-0410), `Effects/VisualEffectMeshUvOffsetFormatTests` and `Effects/VisualEffectMeshUvOffsetTests` (the texture offset, ADR-0414), `Effects/VisualEffectMeshLayerFormatTests` and `Effects/VisualEffectMeshLayerTests` (the background layer, ADR-0415), `Effects/VisualEffectTrailFormatTests`, `Effects/VisualEffectTrailLineFormatTests`, `Effects/VisualEffectTrailLineRuntimeTests`, `Effects/VisualEffectTrailLineDrawTests`, `Editor/Inspector/VisualEffectTrailLineInspectorTests`, `Effects/VisualEffectTrailSmoothingFormatTests`, `Effects/VisualEffectTrailSmoothingDrawTests`, `Effects/VisualEffectTrailRuntimeTests` and `Effects/VisualEffectTrailDrawTests` (the `trail` format, its samples, its quads and their pixels), `Cutscenes/PlayEffectSerializationTests`, `Particles/ParticleStepPlaybackTests` and `Particles/ParticleEffectAdditionsTests` (the step laws, the seed, the flip, the camera offset), `Rendering/StaticModelEffectDrawTests` and `Rendering/StaticModelEffectGpuTests` (the effect material and its pixels on a real device), `EditorServices/Effects/VisualEffectAssetEditingTests` and `VisualEffectPreviewPlaybackTests`, `Editor/Inspector/VisualEffectAssetInspectorPanelTests`, and `Editor/VisualEffectPreviewOpeningGpuTests` (the catalogued samples in the preview). Images across a seek: `Editor/VisualEffectPreviewCaptureGpuTests` and `Editor/CutscenePreviewCaptureGpuTests`. Dissolve: `Rendering/SkinnedMeshDissolveShaderGpuTests` and `Rendering/SkinnedMeshDissolveGpuTests` (pixels, shadow, depth, the four draw paths, zero allocation), `Rendering/RiggedModelBindDimensionTests`, `Animation/SkinnedMeshComponentDissolveTests`, `Effects/VisualEffectDissolveFormatTests`, `Effects/VisualEffectRuntimeDissolveTests`, `Editor/Inspector/VisualEffectDissolveInspectorTests`, and the catalogued sample in the preview by `Editor/VisualEffectPreviewOpeningGpuTests`.

## Limits

- An effect is a list of elements and tracks: no node graph, no Bezier tracks (steps, linear, half cosine, and a slow start or a slow end, per track or per key).
- No GPU particles, particle collisions or sub-emitters. The blend of the particles stays `Alpha`, `Additive` or `Multiply`; `subtractive` exists for the meshes only.
- No sound in an effect: it stays played by `PlaySound` or by the game.
- The element tracks are fixed by type (the table above): a particle element animates only `scale`, `color` and `visible`, and a skinned mesh has no colour multiplier.
- A `mesh` is in the transparent queue, even an `alpha` blend with an opacity of 1, unless its `surface` is `opaque`.
- Captured images ([ADR-0568](../decisions/0568-an-effect-captures-the-scene-and-the-view-as-named-images.md)): no dynamic shadow is in an image, so an entity that stands in a shadow brightens when its image takes over. An additive or subtractive glow outside the silhouette of a transparent image is exact in linear light only. A captured ground does not follow a tint of its group: use the `tint_color` and `tint_amount` tracks of its mesh. An entity of an effect cannot be captured, and an image of the interface or of the whole view is not available. An image of the camera of the view belongs to one view, the active one or the first drawn: in another view its panels are flat objects seen from the side. An image costs one drawing of its entities, two when it is transparent, at each render with `every_frame`.
- A `mesh` with `surface: opaque` that hands over to a transparent one changes place or colour in a view with a depth warp or fog, which the transparent one does not receive.
- The step laws hold on a game-driven clock; on the time of the world the effect follows elapsed time and the particles follow the usual playback.
- The `.vfx` of a project names assets by id: the models, particle systems and textures must be catalogued for the editor preview to load them.
- A `trail` links every sample to the one before: a wrong sample draws one or two long quads, not one wrong point. A teleported anchor, or a gesture of zero duration, draws a segment from the old place to the new one. With `bone_pose_sample: step_start`, at the step where the root moves while the pose compensates it, the sample combines the pose before and the root after, and the ribbon draws a segment to the shifted place and one back. The trail reads the logic or step-start pose, never the drawn joint. There is no method to empty a trail and no maximum distance between two samples ([ADR-0380](../decisions/0380-visual-effect-trail-element.md)).
- A `trail` has no tube, and without `smoothing` it draws straight segments between two samples. A `band` has no width curve and takes one sample per step of the effect; a `line` takes its points by distance, at most one per step.
- Dissolve (ADR-0386): the noise is read in the vertex space of each mesh and scaled by the bind box of the whole model, so a model made of meshes in different vertex spaces has a discontinuous noise between them. One octave of value noise; its eroded share is not linear in the amount, shape it with the keys and the interpolation of the track. The edge replaces the colour, it does not add an emission. A blended body (`alpha`, `additive`, `subtractive`) casts no shadow, dissolved or not; only an opaque body shows an eroded shadow. The noise is read on the position the vertex shader receives, after morph targets: it slides on the parts a morph moves.
- The particle renderer draws an `alpha` quad with `BlendState.AlphaBlend`, which expects premultiplied colours, while the colour of a quad is not premultiplied. An `alpha` trail whose `age_color` keeps its rgb while its alpha falls is drawn brighter than its alpha; fade the rgb with the alpha, or use `additive`. This predates the trail and is common to the particles.
- A `rotation` track exists on `mesh` elements only (not `particles`, `bound_meshes` or `trail`), without integrated angular velocity. A mesh `flipbook` is one per element, the same cell on every slot of the model; its pages are blocks of cells of one atlas, not separate textures; `bound_meshes` has no flipbook ([ADR-0384](../decisions/0384-effect-mesh-rotation-flipbook-and-particle-rows.md)).
- `axes` exists on `mesh` and `particles` anchors only; `root_yaw` turns about the world up, not about an axis chosen per anchor; with `step_start` the position and the axes are read at two instants, so at the step where the root jumps while the pose compensates it the element turns one step early relative to its position. A `position` track exists on `mesh` elements only; there is no `pivot` key in the space of the model ([ADR-0396](../decisions/0396-effect-anchor-axes-and-mesh-position-tracks.md)).
- On a render clock, an element that turns by a wide angle in one step can be culled at the edge of a view while a part of it is still inside: between the two steps it leaves its box by r × (1 − cos(θ / 2)) at most, θ being the angle of the step and r the distance from its pivot to its farthest point. For a panel that turns about its centre this is small (0.41 times its half size at 90° per step, 0.03 at 24°). For a blade whose pivot is at one end it is 0.29 times its length at 90°, half of it at 120° and all of it at 180°: put the pivot at the centre, or turn it in more steps ([ADR-0378](../decisions/0378-visual-effects-drawn-at-the-render-time-of-their-clock.md)).
- The edges of a simple particle billboard (render mode `Billboard` or `Sprite`, without `billboard_pivot`) can be culled at the edge of a view while they are still inside, on every clock and also for a particle component without an effect. Its box is a cube around the particle, as wide as the larger side of the billboard, and it leaves out three things. The scale of the root shrinks the box of a `Local` emitter but not the billboard: at a scale of 0.5, a billboard of 1 m leaves it by 0.25 m on each side. `camera_offset` moves the billboard towards the eye by that distance, not the box. A billboard turned by its own rotation or by a tilted camera puts its corners outside, by up to 0.21 times its larger side at a scale of 1. Together, on one axis, this is at most √(w² + h²) / 2 − s × max(w, h) / 2 + |`camera_offset`|, w and h being the sides of the billboard and s the smallest scale of the root (1 for a `World` emitter). Billboards with a pivot, stretched billboards, `Mesh` particles and ribbons have a box that counts the three.
- During the last interval of an element on a render clock, its texture offset and its morph shape keep the value of the last step ([ADR-0410](../decisions/0410-effect-meshes-play-morph-targets-read-from-gltf.md), [ADR-0414](../decisions/0414-effect-meshes-animate-their-texture-coordinates-and-take-a-run-time-texture.md)). A flipbook and a `uv_offset` do not go together: the offset would show the neighbouring cells.
- Without a render clock, the last image of an element that travels over its whole life is before its target: hold the arrival with a later end, or place the last key of `path_progress` before the end. For the same reason an element whose anchors are at the same point, with a `speed` and `at_arrival: end`, is never shown. At a low rate a fast arc is drawn in straight pieces. The arc and the wave are not in the distance of a `speed`. A path that passes over the vertical turns its `side` round. A `wave` has one phase, so it draws a line, straight or slanted: write a helix with a `position` track ([ADR-0411](../decisions/0411-effect-elements-travel-between-two-anchors.md)).
- The particles of a `World` emitter born in the same step are all born at the place of the emitter at that step: the wake of a fast element is in packets, one per step ([ADR-0411](../decisions/0411-effect-elements-travel-between-two-anchors.md)).
- With `unit: view` the width and the height of the view are two lengths, so an element that turns is skewed: use `view_height` for what turns. A `camera` anchor follows the axis of the camera, not the centre of the image, which differ with an off-centre projection. Flat panels side by side with `facing: camera_position` each turn to the eye and no longer line up: use `camera_plane` ([ADR-0412](../decisions/0412-effect-elements-face-the-camera-or-sit-in-its-frame.md)).
- An element that starts in the world and ends in front of the camera is made with two elements, one per anchor ([ADR-0412](../decisions/0412-effect-elements-face-the-camera-or-sit-in-its-frame.md)).
- A morph clip plays on a `mesh` only: not on a skinned model, nor on a model placed in the world without an effect. Normals are not deformed, since an effect is unlit. A hundred shapes of 480 vertices with colours make a `.staticModel` of about 2 MiB ([ADR-0410](../decisions/0410-effect-meshes-play-morph-targets-read-from-gltf.md)).
- A `mesh` in the background layer does not write its depth inside its priority group, so a shape that covers itself (a tunnel seen from the side) is not sorted: cut it into elements of growing priorities. Each distinct priority costs one depth clear. A view without a depth buffer refuses the layer, as for a model component ([ADR-0415](../decisions/0415-effect-meshes-draw-in-the-background-layer.md)).
- An HDR colour is a base colour and an intensity, not a free float colour per key: the colours of `.particle` keys stay 8-bit. A beam has both, in its gradient and its `color` track. No intensity for base tints, dissolve edges or the tint of a particle component ([ADR-0397](../decisions/0397-hdr-colours-for-effect-meshes-and-particles.md)).
- The elements of an effect are sorted one by one: a spark can pass behind the translucent flash of its own effect when the flash is nearer. A `draw_order` of 1 keeps the particles, trails and beams over the meshes ([ADR-0590](../decisions/0590-a-particle-effect-is-sorted-as-one-object-among-translucent-ones.md)).
- A `beam` does not stop on an obstacle and does not light the scene. It has no smoothing between its points, no width track, and is never erased from its first end. A ribbon much wider than its segments are long folds at its bends: use fewer segments or a smaller width. A jittered beam whose direction wobbles around straight up can turn about itself ([ADR-0416](../decisions/0416-visual-effect-beam-element.md)).
- A bone walk draws one bone per element, when the element is activated: no draw per particle and no new draw during the life of an element. Its candidates are the skeleton bones of the skin or a list of names, without weights; `trail` and `velocity_frame` cannot cite a walk ([ADR-0385](../decisions/0385-effect-anchors-root-axes-and-bone-walks.md)).

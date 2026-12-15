# ADR-0324: Visual effect assets

- **Status**: Proposed
- **Date**: 2026-12-15
- **Source**: this chantier: `docs/tasks/effect-assets-tasks.md` (decisions D1 to D5 from the author's answers of 2026-12-14 and 2026-12-15, choices P1 to P12 approved by the author on 2026-12-15). Builds on [ADR-0228](0228-backfill-particle-system-implementation.md), [ADR-0295](0295-per-component-tint-and-blend-mode-override-for-skinned-meshes.md), [ADR-0296](0296-per-component-base-colour-tint-for-skinned-meshes.md), [ADR-0304](0304-cutscene-directors-may-run-on-a-clock-the-game-advances.md), [ADR-0319](0319-a-cutscene-may-show-hide-and-fade-an-entity.md) and [ADR-0328](0328-cutscenes-drive-virtual-camera-shots.md).

## Context

A game that wants a visual effect today has to write it in code: a mesh that grows and fades, a flipbook that plays once, a burst of sparks, a colour fade of a skinned model. The values (durations, scales, colours, step counts) live in the game code, the editor cannot open or preview them, and a cutscene cannot trigger them. Widely used engines solve this with an effect asset (a particle or effect system made of elements with keyed property tracks) that the editor opens, previews and edits, and that the game only triggers. The author chose this form on 2026-12-14 and 2026-12-15 (D1).

Facts of the repository at `2dd0bc7e5` (base of the chantier), as recorded in the plan:

- A particle asset (`.particle`, ADR-0228) lists emitters with emission, shape, initial values, simulation curves and rendering (texture, flipbook, `Alpha`, `Additive` or `Multiply` blend). Its curves are linear on the normalised life. `ParticleRandom` is a xorshift32 and `ParticleSystemComponent` always builds its instance with the default seed; no per-particle random flip exists; the instance advances at world time and nothing ties it to a director step.
- `SkinnedMeshComponent` has run-time tint, base tint, blend override, opacity and blend layering (ADR-0295, ADR-0296, ADR-0316). `StaticModelComponent` keeps the vertex colours of the model (ADR-0299) but has no per-instance tint, opacity or blend mode.
- There is no generic property track or curve asset (property curves are deferred by ADR-0141 and ADR-0314). No cutscene action creates an entity or plays particles. The anchors of `CameraShot` (position, entity or role with a bone, offset, follow or read once) and the common bone helper exist (ADR-0328). A game-driven director poses camera shots and tracks in `Step()` after the coroutines (ADR-0325, ADR-0328).
- `World.SpawnEntity<T>(Guid)` clones an entity asset and `Entity.Destroy()` removes it.

## Decision

- **D1. An effect asset.** A visual effect is an editable, previewable asset played by the game with no constants in its code.
- **D2. First uses.** A step-by-step coloured fade of a skinned entity until it disappears; a mesh that grows and fades out with additive blending; a textured mesh, an impact flipbook and random sparks on a game clock.
- **D3. Out of scope.** The inspector and preview of project effect sources (`.fx`) are a separate task.
- **D4. Acceptance.** Random uses are accepted by numeric laws (values per step, instants, counts, bounds) plus a visual review by the author, with no pixel threshold.
- **D5. Branch and number.** Branch `chantier/effect-assets` from `main` at `2dd0bc7e5`; this record is ADR-0324.
- **P1. Asset.** A `.vfx` file (JSON, catalogued): `duration_seconds`, `seed`, `parameters` (names of the play parameters it reads, with a default value) and an ordered list of `elements`.
- **P2. Elements.** `mesh` (a static model plus an effect material: `blend` of `alpha`, `additive` or `subtractive`, `double_sided`, vertex colours, no lighting); `particles` (one `.particle`); `bound_meshes` (the `SkinnedMeshComponent`s carried by the entity its `target` names, an entity or a `$role`, without those of its children, with an optional filter by component name; its `visible` track sets the visibility of that entity, children included).
- **P3. Lifetime.** An element lives from `start_seconds` inclusive to `end_seconds` exclusive (default: the effect duration), and the effect from 0 inclusive to its duration exclusive: on a step clock an element from `a/c` to `b/c` is alive at steps a to b - 1, and a key placed at `end_seconds` is never applied. A `mesh` or `particles` element is created when the effect starts, inactive and hidden, activated at its start and destroyed at its end or at the end of the effect; the effect duration covers the life of its particles; `bound_meshes` puts back at its end the properties it touched, unless `keep_at_end` is true.
- **P4. Tracks.** `scale` (number or vector), `color` (multiplies the colour, rgb), `opacity`, `tint_color` and `tint_amount` (base tint, ADR-0296), `blend`, `layering`, `visible`. Keys `{ "t": seconds, "v": value }`, interpolation per track `step`, `linear` or `ease` (half cosine). Before the first key the value of the first, after the last that of the last. A track may multiply its value by a play parameter (`scale_by`), then clamp it (`min`, `max`, applied after `scale_by`).
- **P5. Time.** On a game-clock director the effect counts whole steps since it was played; at play time it applies its value at time 0 (step 0) at once, then each `Step()` of the director advances one step, whatever the order of directors in the game step. An effect started during a `Step()` of the same director (from a coroutine or an event handler) is not advanced by that `Step()`: it shows step 0 after it and step 1 after the next. Its time is `step / rate` in double precision, and a key or instant at `k / rate` is reached exactly at step k (an instant is rounded to the nearest step when within 1e-6 s of it). Otherwise the effect runs on world time. The particles of an effect advance on the same step count (P9).
- **P6. Anchor.** The anchor of an element is that of `CameraShot` (ADR-0328 P2 and P11), through the same resolution code; an element without an anchor takes that of the action. A `mesh` has the orientation of its model plus an optional `rotation_degrees` in world axes.
- **P7. Action and director method.** The cutscene action `PlayEffect`: `effect` (asset id), anchor (`entity` or `$role`, `bone`, `offset`, `follow`), `wait` (default `true`: the action ends at the end of the effect). The play parameters of the cutscene (`Play(asset, roles, parameters)`) are passed to the effect; a parameter declared without a value takes its default. The game can also play an effect through a public director method (`PlayEffect(asset, anchor, roles, parameters)`, returning an identifier), when the choice of asset depends on a player option, and stop it (`StopEffect(id)`, `StopEffects()`).
- **P8. Ownership.** Live effects are held by the director and updated in the same phase as camera shots (game clock: `Step()` after the coroutines; world director: after the world update). An effect started by the `PlayEffect` action belongs to the play: finishing or stopping the play stops it. An effect started by the public method is independent of the play: it advances at each `Step()` even when the director plays nothing, survives a new `Play()` and the end of the play, and stops only at its end or by `StopEffect`. Any stop destroys the elements and restores `bound_meshes`, except the properties of an element marked `keep_at_end`, kept at the reached value.
- **P9. Particles.** (1) A `seed` field on the asset and a seed per instance (the seed of the effect plus the element index); (2) a `flip` module: probability of flipping each particle in X and in Y, drawn at its birth; (3) a render `camera_offset`, a number in world units (default 0), that moves the billboard toward the eye; inside an effect a `particles` element may replace it by a play parameter (`camera_offset_parameter`); (4) an "advanced by its owner" mode where the world no longer advances the instance. On a step clock this mode is exact to the step: time and age are whole step counts converted to `step / rate` in double precision; an emitter of rate r born at step 0 spawns at step k `floor((k+1)*r/c) - floor(k*r/c)` particles while `k < duration*c`; a burst at emitter time t happens at step `round(t*c)` (the burst at t = 0 at step 0, as soon as the element is activated); a particle of life L dies at step `round(L*c)` of its age; the flipbook frame is `floor(age*fps/c)` to 1e-9. These are additive changes: an existing `.particle` reads and writes back identically.
- **P10. Effect mesh.** The tint, opacity and blend mode per instance are added to `StaticModelComponent` at run time, as ADR-0295 does for skinned models, with vertex colours and no lighting. If the material path cannot do it without a format change, work stops and the author is asked (rule "Arrêt avant T1.4" of the plan).
- **P11. Randomness.** An effect is deterministic for a seed; the game may pass the seed through the reserved play parameter `seed`.
- **P12. No allocation while updating.** Elements (entities, particle instances) and tracks are created when the effect is played (P3), lists are kept with `Clear()`. Playing itself may allocate.

Rejected alternatives:

- **An effect as an entity model (prefab) plus a cutscene of tracks (P1 b).** The editor would have no single asset to open and preview.
- **A node graph.** Out of scope: the effect is a list of elements and tracks.
- **Bezier tracks (P4 b).** Not needed by the first uses; `step`, `linear` and `ease` cover them.
- **Always world time (P5 b).** An effect would drift from the director step on a game clock and the exact laws of P9 could not hold.
- **An effect anchor of its own (P6 b).** Two anchor codes would diverge; the shot anchor is reused.
- **Every effect bound to the play (P8 b).** A game could not play an effect chosen by a player option outside a cutscene.
- **Nothing restored by `bound_meshes` (P3 b).** An entity would keep a tint or a hidden state after the effect.
- **Skinned path for effect meshes (P10 b).** Static models would stay without a per-instance tint, opacity or blend.

## Consequences

- A game describes its effects as data; the editor can open, edit and preview them, and a cutscene or the game triggers them with one action or one method call.
- Existing `.particle` and cutscene files are unchanged; new fields and actions are additive and default values are not written.
- The particle format gains a seed, a flip module and a camera offset, and the particle component an owner-driven mode; static models gain a run-time tint, opacity and blend mode.
- Effects are updated without allocation, LINQ or closures; GPU state changed for drawing is restored.
- Known limits: no node graph, no Bezier tracks (O3), no GPU particles, particle collisions or sub-emitters, no sound inside the effect (it stays played by `PlaySound` or by the game), soft blending of particles stays `Alpha`, `Additive` or `Multiply` (O2), and the inspector of project effect sources is a separate task (O1).
- The editor inspector with preview, a demo (`EffectAssetDemo`) and the documentation (`docs/engine/visual-effects.md`) follow in the same plan.

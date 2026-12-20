# ADR-0319: A cutscene may show, hide and fade an entity

- **Status**: Accepted
- **Date**: 2026-12-13
- **Source**: this chantier: `docs/tasks/cutscene-entity-presence-tasks.md` (plan approved by the author on 2026-12-13, D1 to D7)

## Context

A sequence often makes an entity appear, vanish or fade: a character that enters, an object that dissolves. Engines in wide use do it with the visibility of an object, and with a per-instance material parameter that the sequence animates (Unity Timeline activation and material tracks, Unreal Sequencer visibility and material parameter tracks, Godot AnimationPlayer on `visible` and on a material property).

CasaEngine had no cutscene action for it. Facts of the code at `80c28a241`:

- `Entity.IsVisible` only affects rendering (ADR-0256). `Entity.Draw` returns at once for an entity that is not visible in the hierarchy, so neither its root component, its other scene components, its children nor its gameplay proxy are drawn (`Entity.cs:1260-1263`). A skinned mesh reaches the renderer only through `SkinnedMeshComponent.Draw` calling `AddMesh`, which fills the lists that the colour pass, the transparent queue, the depth prepass and the shadow casters all read; those lists are emptied at each flush. A hidden entity therefore casts no shadow either, and its lights are not collected (`WorldLightCollector.cs:38`). Updates, animations, coroutines, physics, audio and the message bus go on.
- `SkinnedMeshComponent` has the runtime properties `Opacity`, `BlendModeOverride` (ADR-0295) and `BlendLayering` (ADR-0316), none serialized. `Opacity` multiplies the coverage of blended primitives and has no effect on an opaque primitive while `BlendModeOverride` is null. A blended component leaves the depth prepass and casts no shadow. With `AllLayers`, a translucent model is denser where it covers itself; `NearestLayer` blends the nearest surface only.
- `PlayClip` finds the mesh of an entity as the root `SkinnedMeshComponent`, else the first one found (ADR-0303). Interpolated gestures follow the play clock and write the exact final value (ADR-0303 D4). An entity is named or targets a `$role` (ADR-0302).
- The action factory is stateless per play, and the director belongs to another change.

## Decision

- **D1. `SetVisible { entity, visible }`.** It sets `Entity.IsVisible` at once and ends. `entity` is a name or a `$role`; both keys are required and each is saved only when it is given. An entity that is not in the world fails the play, with a message that names it.
- **D2. `FadeEntity { entity, opacity, seconds, blend, layering }`.**
  - `opacity` is required, from 0 to 1. `seconds` is 0 by default (the opacity is applied at once) and never negative.
  - `blend` is `Alpha`, `Additive` or `Subtractive` (the values of `RiggedMaterialBlendMode`), `Alpha` when absent. `layering` is `AllLayers` or `NearestLayer` (the values of `SkinnedBlendLayering`), `NearestLayer` when absent: it is the value that gives a fade the same intensity everywhere on the model (ADR-0316). Both are saved only when given, so a file without them loads and saves as written.
- **D3. The mesh.** The mesh is the one `PlayClip` would use. An entity without one fails the play, with a message that names the entity.
- **D4. Interpolation.** `Opacity` goes linearly from its value when the action starts to `opacity`, on the play clock, and the final value is exact (ADR-0303 D4). A play that is stopped leaves the component where it is. The loop allocates nothing.
- **D5. The blended state.** When the action starts, the component's `BlendModeOverride` is set to `blend` and its `BlendLayering` to `layering`. The values the component had are first kept, unless a fade already kept them. A fade whose `opacity` is exactly 1 gives them back at its end and forgets them, so no blend remains and the shadow is back. A fade that ends below 1 leaves the blend in place. The kept values live in a weak table of the action factory, keyed by the component, so a later play still finds them and nothing is kept alive.
- **D6. No arbitration.** Two fades on one entity are not arbitrated: the last writer wins, as for the gestures.
- **D7. Editor.** Both actions are in a new `Entity` category of the add list. `visible` and `opacity` are nullable fields (an absent key is a validation error that names it); `blend` and `layering` are nullable choices. `FadeEntity` declares its duration in `seconds` (a bar the sequence waits for, resizable); `SetVisible` is a marker on the row of its entity. The summaries read `SetVisible  entity → hidden` and `FadeEntity  entity → 0.5 over 2 s`.

Rejected alternatives:

- **`SetVisible` as an opacity of 0.** The entity would still be drawn in the blended queue, would keep its lights, and would need a blend mode. `IsVisible` stops drawing altogether, with its children, and is what the rest of the engine reads.
- **Keeping the state before a fade on the component.** A new property, or a pair of them, on `SkinnedMeshComponent` for the bookkeeping of one action. A table owned by the action factory keeps that detail out of a rendering component and out of its copy constructor.
- **`AllLayers` as the default layering.** A model faded with one opacity would look denser where an arm crosses the body, which reads as a defect in a fade.
- **A fade of every skinned mesh of the entity, or of a mesh chosen by name.** The mesh rule of `PlayClip` is the one the other actions already share; a different rule would need a field and its own validation.

## Consequences

- Existing files load, play and save as before. A file that uses either action is refused by an older engine, which sees an unknown action type.
- A fade switches the component to the blended path at its start: the shadow and the depth prepass contribution of the entity are lost at once, not progressively, and come back when a fade ends at exactly 1. Transparent sorting then applies to the entity (ADR-0295, ADR-0316).
- At an opacity of 0 the entity is still drawn, invisibly, and still costs its blended draw; a `SetVisible` that follows stops it.
- The kept state belongs to a component until a fade ends at 1. A game that writes `BlendModeOverride` or `BlendLayering` itself between two fades gets its values replaced by the kept ones at the fade that ends at 1; a game that does so should let the fade end, or set the properties again after it.
- The editor draws entities that are hidden (`World.Draw` with `drawHiddenEntities`), so a `SetVisible` that hides shows in the game view of the preview and not in the editor's world view.
- Not covered: static meshes, sprites (`TintSprite`) and interface elements; a fade of one primitive or one material; serialization of `Opacity` in a world.
- Consequence of [ADR-0351](0351-visual-effects-drawn-at-the-render-time-of-their-clock.md): on an entity whose root is drawn on a render clock, the appearances, disappearances and fades are drawn with its pose, one step late; a fade on the time of the world is drawn as a staircase at the rate of the clock. `OnVisibilityChanged` stays at the logic step.

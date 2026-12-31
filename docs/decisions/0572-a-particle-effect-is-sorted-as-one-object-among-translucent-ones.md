# ADR-0572: A particle effect is sorted as one object among the translucent ones

- **Status**: Proposed
- **Date**: 2026-12-31
- **Source**: this chantier: `openspec/changes/sort-particle-effects-with-translucent-objects/` (decisions 1 to 6 of `design.md`; questions P1 to P3 are open). The author asked on 2026-12-31 for a whole effect to be sorted as one object, right after ADR-0571. Would amend [ADR-0571](0571-blended-sprites-and-translucent-meshes-share-one-order.md).

## Context

- ADR-0571 sorts the translucent sprites and the translucent meshes of a view together and leaves particles, beams and trails after them. A smoke behind a blended sprite is therefore drawn over it.
- The particle renderer receives packets that do not name their system, and sorts all the packets of the view together: render queue, layer, then distance when asked.

How modern engines do it (official pages, 2026-12-31). Unity sorts a particle system as a whole with a sorting layer, an order in layer and a fudge ([Renderer module](https://docs.unity3d.com/6000.2/Documentation/Manual/PartSysRendererModule.html)). Unreal gives a Niagara component the sort priority and distance of any translucent primitive ([NiagaraComponent](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/NiagaraComponent?application_version=5.5)) and draws its emitters in their order in the system ([SortOrderHint](https://docs.unrealengine.com/4.27/en-US/API/Plugins/Niagara/UNiagaraRendererProperties/SortOrderHint/index.html)). Godot sorts the node by the centre of its box or by its position ([VisualInstance3D](https://docs.godotengine.org/en/latest/classes/class_visualinstance3d.html)).

## Decision

- **The sorted object is the component**: a particle system with all its emitters and ribbons, a trail, or a beam. A public call to `ParticleRendererComponent.Submit` is one object too.
- **Its rank follows the criteria of ADR-0571**: the default sort key, `draw_order`, then the view depth of the centre of the box of what it draws. At equal values: mesh, then sprite, then effect, as today.
- **`ParticleSystemComponent` gets `draw_order`**, an integer, 0 by default, absent from the file at 0.
- **Render queue, layer and sort mode of an emitter order the particles inside their system only.** The order inside a system does not change.
- **An effect nearer than every mesh and sprite of the shared order keeps its present place**, after the last sprite and before the 3D lines, so that a smoke in front of a video stays over it.
- **An authored visual effect is sorted element by element**, as its meshes already are.

Rejected:

- One object per emitter: a fire and its smoke could swap from one frame to the next.
- The position of the component as the sort point: wrong for a moving emitter that leaves its particles behind. `draw_order` gives the control by hand.
- Keeping the render queue of an emitter global: the effect would no longer be one object.

## Consequences

- A smoke behind a blended sprite or a translucent mesh is covered by it; the limit written in ADR-0571 is lifted.
- A system alone in a view keeps its picture pixel for pixel.
- Two systems are no longer interleaved particle by particle, and an emitter of a larger render queue no longer passes in front of nearer systems. A game that relied on it uses `draw_order`.
- An effect that surrounds an object is wholly in front of it or behind it. The centre moves with the births: an effect at the distance of another object can swap with it. `draw_order` is the remedy for both.
- With a video and a translucent object nearer than the effect, the effect is drawn before the video, which covers it, as a translucent mesh already is. A video that tests and writes depth would lift this.

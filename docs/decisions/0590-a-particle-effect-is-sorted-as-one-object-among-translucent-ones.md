# ADR-0590: A particle effect is sorted as one object among the translucent ones

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: `openspec/changes/sort-particle-effects-with-translucent-objects/` (decisions 1 to 6 of `design.md`; questions P1 to P3 were answered yes by the author on 2026-12-31). The author asked the same day for a whole effect to be sorted as one object, right after ADR-0571. Would amend [ADR-0571](0571-blended-sprites-and-translucent-meshes-share-one-order.md).

## Context

- ADR-0571 sorts the translucent sprites and the translucent meshes of a view together and leaves particles, beams and trails after them. A smoke behind a blended sprite is therefore drawn over it.
- The particle renderer receives packets that do not name their system, and sorts all the packets of the view together: render queue, layer, then distance when asked.

How modern engines do it (official pages, 2026-12-31). Unity sorts a particle system as a whole with a sorting layer, an order in layer and a fudge ([Renderer module](https://docs.unity3d.com/6000.2/Documentation/Manual/PartSysRendererModule.html)). Unreal gives a Niagara component the sort priority and distance of any translucent primitive ([NiagaraComponent](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/NiagaraComponent?application_version=5.5)) and draws its emitters in their order in the system ([SortOrderHint](https://docs.unrealengine.com/4.27/en-US/API/Plugins/Niagara/UNiagaraRendererProperties/SortOrderHint/index.html)). Godot sorts the node by the centre of its box or by its position ([VisualInstance3D](https://docs.godotengine.org/en/latest/classes/class_visualinstance3d.html)).

## Decision

- **The sorted object is the component**: a particle system with all its emitters and ribbons, a trail, or a beam. A public call to `ParticleRendererComponent.Submit` is one object too.
- **Its rank follows the criteria of ADR-0571**: the default sort key, `draw_order`, then the view depth of the centre of the box of what it draws. At equal values: mesh, then sprite, then effect, as today.
- **`ParticleSystemComponent` and the authored visual effect (`.vfx`) get `draw_order`**, an integer, 0 by default, absent from the file at 0. The one of a visual effect goes to its particles, trails and beams, which have no other place for it: trails and beams exist only in a visual effect. It does not apply to its meshes, since no mesh component has a priority.
- **Render queue, layer and sort mode of an emitter order the particles inside their system only.** The order inside a system does not change.
- **An effect nearer than every mesh and sprite of the shared order keeps its present place**, after the last sprite and before the 3D lines, so that a smoke in front of a video or a veil stays over it.
- **An authored visual effect is sorted element by element**, as its meshes already are.
- **The quads go to the graphics card once per view**, in a dynamic vertex buffer, and an object is a range of it. Today each draw call sends the vertices of the whole view again, which one call per object would multiply.
- **An effect whose centre is not finite is drawn first** among the objects of its `draw_order`, as a translucent sprite is.

Rejected:

- One object per emitter: a fire and its smoke could swap from one frame to the next.
- The position of the component as the sort point: wrong for a moving emitter that leaves its particles behind. `draw_order` gives the control by hand.
- Keeping the render queue of an emitter global: the effect would no longer be one object.

## Consequences

- A smoke behind a blended sprite or a translucent mesh is covered by it; the limit written in ADR-0571 is lifted.
- A system alone in a view keeps its picture pixel for pixel.
- Two systems whose emitters do not ask for a sort by distance (`sort_mode` `None`, the default), in the same queue and layer, were drawn in the order they were submitted in. They are now drawn from the farthest to the nearest: this is the most common change between two effects.
- Two systems sorted by distance are no longer interleaved particle by particle, and an emitter of a larger render queue no longer passes in front of nearer systems. A game that relied on it uses `draw_order`.
- An effect that surrounds an object is wholly in front of it or behind it. The centre moves with the births: an effect at the distance of another translucent object can swap with it from one frame to the next, for example an aura around a faded character whose submeshes each have their own centre. `draw_order`, on the system or on the visual effect, is the remedy for both. Around an opaque character nothing changes.
- Inside a visual effect, a particle was always over the translucent meshes; the distance now decides. A `draw_order` of 1 on the effect restores the former picture.
- Two particle elements of the same visual effect have no setting to order them against each other: `draw_order` is that of the whole effect, and a render queue does not leave its system. Emitters that need a fixed order go into one `.particle`, where the queue and the layer order them.
- A `translucent` sprite with a sort key above the default one, which a default `DepthSortable2DComponent` is, covers every effect, even a nearer one: the key comes before `draw_order` and an effect has the default key. Letting an effect read the sort key of its entity is left for later.
- With a video and a translucent object nearer than the effect, the effect is drawn before the video, which covers it, as a translucent mesh already is. A video that tests and writes depth would lift this.

## Realisation

The author accepted this decision on 2027-01-01. It is built and in `origin/main` (merge `3fea81a5f`). Checked on the code of `d3107dd65`:

- `ParticleRendererComponent` keeps the packets of each system, trail or beam as one group (`OpenGroup`), and the groups join the translucent order of the view (`PrepareGroups`, `DrawGroups`).
- `ParticleSystemComponent.DrawOrder` is read from `draw_order`; a visual effect has `draw_order` from version 16, edited in its inspector, and gives it to its particles, trails and beams.
- The work is tracked by the OpenSpec change [`sort-particle-effects-with-translucent-objects`](../../openspec/changes/sort-particle-effects-with-translucent-objects/tasks.md). Its task 2.1, the smoke of `TranslucentDrawOrderDemo`, still waits for the trial of the author.

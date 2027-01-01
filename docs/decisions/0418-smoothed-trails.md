# ADR-0418: Smoothed trails

- **Status**: Accepted
- **Date**: 2026-12-24
- **Source**: this chantier: [OpenSpec change `add-smoothed-trails`](../../openspec/changes/add-smoothed-trails/design.md)

## Context

A `trail` takes one sample per logic step and links the samples with straight segments ([ADR-0380](0380-visual-effect-trail-element.md): "No smoothing, subdivision or live head between two samples"). Behind a fast blade the arc is a broken line. The ribbon renderer of Niagara has a tessellation mode ([NiagaraRibbonRendererProperties](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/NiagaraRibbonRendererProperties)).

## Decision

- This amends ADR-0380. An optional `smoothing` setting applies to the `trail` element in both modes and to the ribbon of a particle ([ADR-0409](0409-particle-ribbons-and-stretched-billboards.md)).
- The ribbon follows a centripetal Catmull-Rom curve through every sample, cut so that no segment is longer than `max_segment_length` metres, within `max_subdivisions` pieces (2 to 16) per sample segment. In the band mode, the base and the tip follow one curve each.
- The curve is computed when the ribbon is drawn. The samples, their rate and their lifetime do not change. Age, width, colour and texture coordinates are interpolated between two samples.
- A smoothed ribbon is one packet; a ribbon without smoothing keeps its packets and its order.

## Consequences

- Ribbons without the setting keep their pixels.
- The curve approximates the gesture; the pose of the animation is not read between two steps.
- The newest segment changes a little when the next sample arrives, since its curve depends on it.
- Capacity is reserved for the largest number of pieces; the point budget of an emitter counts them.

## Not built at acceptance

The author accepted this decision on 2027-01-01. The acceptance covers the decision, not its realisation. Checked on the code of `d7474c7ac`:

- Nothing of it: no `smoothing`, `max_segment_length` nor `max_subdivisions` key and no curve exist. A trail and a ribbon draw straight segments.
- Carried by the OpenSpec change [`add-smoothed-trails`](../../openspec/changes/add-smoothed-trails/tasks.md). The smoothing of the `line` mode also waits for that mode ([ADR-0409](0409-particle-ribbons-and-stretched-billboards.md)).

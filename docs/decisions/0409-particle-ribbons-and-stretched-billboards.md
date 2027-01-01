# ADR-0409: Particle ribbons and stretched billboards

- **Status**: Accepted
- **Date**: 2026-12-24
- **Source**: this chantier: [OpenSpec change `add-particle-ribbons-and-stretch`](../../openspec/changes/add-particle-ribbons-and-stretch/design.md)

## Context

A quad cannot be stretched along its velocity, a particle cannot leave a ribbon, and the `trail` element of a `.vfx` ([ADR-0380](0380-visual-effect-trail-element.md)) only sweeps a band between two points of a bone: it has no width of its own, does not face the camera, does not subtract and cannot follow another element.

Unity has `Stretched Billboard` with `Speed Scale` and `Length Scale` ([Renderer module](https://docs.unity3d.com/6000.0/Documentation/Manual/PartSysRendererModule.html)), a trail per particle with a lifetime, a minimum vertex distance, a width and a colour ([Trails module](https://docs.unity3d.com/6000.0/Documentation/Manual/PartSysTrailsModule.html)), and trails that face the camera ([Trail Renderer](https://docs.unity3d.com/6000.0/Documentation/Manual/class-TrailRenderer.html)). The ribbons of Niagara face the screen or a custom side vector ([ENiagaraRibbonFacingMode](https://dev.epicgames.com/documentation/en-us/unreal-engine/API/Plugins/Niagara/ENiagaraRibbonFacingMode)).

## Decision

- **Stretched billboard.** A render mode `StretchedBillboard`: the quad turns around the actual velocity, forces included and from birth on, to face the camera, and its length is `size Y × length_scale + speed × speed_scale`, `speed_scale` in seconds. At birth, a particle without velocity takes the emission direction, so a still particle can be a radial line. A colour at the front and one at the back multiply the colour of the particle.
- **Ribbon of a particle.** An optional `trail` module of an emitter: point lifetime in seconds, minimum vertex distance, maximum number of points, width, width and colour from head to tail, texture, and whether the ribbon ends with its particle. The head is always on the particle and the tail is cut exactly at the lifetime. The position along the ribbon is the relative age of the point, the law of the existing `trail`. At most 65,536 points per emitter, reserved when the emitter is built.
- **Side and jitter.** The width of a ribbon faces the camera or follows a given axis. An optional lateral jitter moves each point but the head; it is computed from the seed, the absolute number of the point and the draw index, so nothing is stored and a replay gives the same ribbon.
- **`trail` element.** This amends ADR-0380. A `line` mode, beside the present band, takes a width and follows a full anchor or, with `source_element`, another `mesh` or `particles` element of the effect by its name. An anchor in the frame of the camera is refused, since it has no position in the world. Its head is at the drawn position of what it follows. Both modes accept `subtractive`. The points of a `trail` move with the group when the origin of the world shifts ([ADR-0323](0323-shifting-a-group-of-entities-is-an-origin-change.md)).
- **HDR.** This amends [ADR-0397](0397-hdr-colours-for-effect-meshes-and-particles.md), which says "No HDR for trails". An explicit quad follows the HDR factor of its packet: the ribbon of a particle takes the intensity of the particle, and the `color` track of a `trail` can go above 1 under the same law.
- **Drawing.** One geometry function serves both ribbons; neighbouring segments share their corners. A ribbon is one packet of several explicit quads, so sorting grows with the number of ribbons, not of segments. The band keeps one packet per segment, so its pixels do not change.
- **Formats.** `.particle` version 8 ([ADR-0438](0438-particles-blend-subtractively.md)) and one new `.vfx` version, shared with ADR-0416 and ADR-0418, each written only when one of its features is used.

## Consequences

- Existing particles and trails keep their pixels, versions and bytes, but for a `trail` whose `color` track already goes above 1: the format accepted it and the drawing clamped it to 1, it now gives more light.
- Deliberate difference from Unity: the width follows the age of the points, not the length of the ribbon. Both are the same at a constant speed.
- A wide ribbon folds in a tight turn. Smoothing is [ADR-0418](0418-smoothed-trails.md). No tube, and no ribbon that links particles to each other.
- Two crossing ribbons are sorted as wholes, which shows with `alpha`.

## Not built at acceptance

The author accepted this decision on 2027-01-01. The acceptance covers the decision, not its realisation. Checked on the code of `d7474c7ac`:

- The whole **`trail` element** part: no `line` mode, no width, no `source_element`, no `subtractive` (the validator refuses it), colours are still clamped to 1, and moving the points with an origin shift is not done.
- The stretched billboard and the ribbon of a particle are built.
- The rest is carried by section 3 of the OpenSpec change [`add-particle-ribbons-and-stretch`](../../openspec/changes/add-particle-ribbons-and-stretch/tasks.md).

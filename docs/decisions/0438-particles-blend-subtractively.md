# ADR-0438: Particles blend subtractively

- **Status**: Proposed
- **Date**: 2026-12-24
- **Source**: this chantier: [OpenSpec change `add-subtractive-particle-blend`](../../openspec/changes/add-subtractive-particle-blend/design.md)

## Context

An emitter is drawn `Alpha`, `Additive` or `Multiply` (`ParticleBlendMode`). Rigged and static effect meshes can also subtract their colour from the target ([ADR-0292](0292-a-rigged-material-declares-additive-or-subtractive-blending.md)); particles cannot. The standard particle shaders of Unity have a `Subtractive` rendering mode that subtracts the particle colour from the background ([Standard Particle Shaders](https://docs.unity3d.com/Manual/shader-StandardParticleShaders.html)).

The particle shader outputs a colour that is not premultiplied by its alpha, unlike the model shaders, so the blend state of the models cannot be reused for quads. The background of the particle preview is almost black, where a subtraction hardly shows.

## Decision

- `ParticleBlendMode` gets `Subtractive`, added last. The law is `destination − colour × alpha` per channel, the mirror of `Additive`; the alpha of the target is kept. The HDR intensity of [ADR-0397](0397-hdr-colours-for-effect-meshes-and-particles.md) applies before the blend, as for the other modes.
- `Mesh` rendering accepts it and gives the same value as a quad, through the subtractive blend of the models. `Multiply` stays refused there.
- `.particle` version 8, shared with the other decisions of this chantier (ADR-0439, ADR-0408, ADR-0409, ADR-0418) and written only when one of its features is used; the value is refused with its path under an older version.
- The particle preview has a choice of background (dark, medium, light). It is a state of the view: it is not saved in the asset and is not undoable. A thumbnail uses the light background when an emitter is `Subtractive` or `Multiply`.

## Consequences

- Existing files keep their version, bytes and pixels.
- On a floating-point target a channel can go below zero. Tone mapping clamps it, but bloom reads the target first, so a negative channel next to a very bright one can spread. This is the limit already accepted by ADR-0292.
- The `trail` element of a `.vfx` takes the subtractive blend with [ADR-0409](0409-particle-ribbons-and-stretched-billboards.md).

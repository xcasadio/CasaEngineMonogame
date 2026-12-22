# ADR-0363: HDR colours for effect meshes and particles

- **Status**: Proposed
- **Date**: 2026-12-22
- **Source**: this chantier: [plan](../tasks/effect-anchor-axes-hdr-tasks.md), phase 3, O10 to O19, reserves R1 to R4 and R6 of the plan review; approved on 2026-12-22 by the coordinator in the absence of the author

## Context

A game wants an additive burst brighter than white, channel by channel: a colour value above 1, where 2.0 means twice the light.

What the engine had at `0dbbce38d`:

- The `color` track of a `mesh` element of a `.vfx` ([ADR-0324](0324-visual-effect-assets.md)) is read as any three finite numbers; `StaticModelEffectDraw.ColorMultiplier` brings them to 0 or more with no upper bound. The effect techniques of `UnlitTexture.fx` compute `DecodeColor(texel × lerp(TintColor × vertex colour, EffectBaseTintColor, EffectBaseTintAmount))`, and `DecodeColor` raises the whole value to the power 2.2 in the linear colour pipeline ([ADR-0106](0106-display-colours-are-decoded-to-linear-light-for-a-view-that-really-renders-through-the-hdr-target.md)), leaving it unchanged otherwise. A colour of 2.0 doubles the colour in the legacy pipeline, but multiplies the linear light by about 4.6.
- The colour picker of the inspector stops at 1 (`ColorPickerConstraints.AllowHdr` is false by default in MGUI). [ADR-0359](0359-skinned-meshes-dissolve-with-a-glowing-edge.md) worked around it for `dissolve_edge_color` only, with a row of three numbers. The editor already has an HDR picker with an intensity, `Vector3ColorEditor`, used nowhere.
- Particle colours are 8 bits per channel at every stage: gradient keys of a `.particle`, the colour of a particle, the tint of the component, the render packet, the `VertexPositionColorTexture` vertices and the colour multiplier of `Mesh` particles. A `particles` element of a `.vfx` animates only `scale` and `visible`.
- The linear pipeline draws the scene into a `HalfVector4` target (falling back to `HdrBlendable`, then `Color`).

Modern engines (official documentation, read for this chantier):

- Unity: `ColorUsageAttribute.hdr`, "If set to true the Color is treated as a HDR color", and `GradientUsageAttribute.hdr`, "If set to true the Gradient uses HDR colors" ([ColorUsageAttribute](https://docs.unity3d.com/ScriptReference/ColorUsageAttribute.html), [GradientUsageAttribute](https://docs.unity3d.com/ScriptReference/GradientUsageAttribute.html)). The HDR colour picker accepts channel values above 1.0, "derives the Intensity value automatically from the value you set", and on its Intensity slider "each positive step along the slider provides twice as much light as the previous slider position" ([HDR color picker](https://docs.unity3d.com/Manual/HDRColorPicker.html)). The pages read do not say in which colour space an HDR colour is stored.
- Godot 4: a `Color` component is "usually ranging from 0.0 to 1.0. Some properties (such as CanvasItem.modulate) may support values greater than 1.0, for overbright or HDR (High Dynamic Range) colors" ([Color](https://docs.godotengine.org/en/stable/classes/class_color.html)).

## Decision

- **One HDR law.** For an HDR factor `c` (the colour of a `mesh`, or the factor of a particle), `k = max(1, max(c.r, c.g, c.b))` and `base = c / k` are computed on the CPU and given to the shader; a pixel is `DecodeColor(texel × base × …) × k`. The intensity `k` multiplies the light after the decoding, so 2.0 doubles the light in both pipelines, as the intensity of an HDR colour does. For `c ≤ 1`, `k = 1` and `base = c`: the computation is the one before this decision, bit for bit. Alpha does not change.
- **Base tint of a mesh.** The final factor of a `mesh` is `lerp(k, 1, EffectBaseTintAmount)`, so the base tint of [ADR-0296](0296-per-component-base-colour-tint-for-skinned-meshes.md) keeps its law: a full base tint is not multiplied by the intensity of the colour.
- **Particles.** `k` comes from the HDR factor of the particle alone (its intensity times the `color` track of its element), never from its product with the 8-bit colour; `base` is the 8-bit colour times the factor divided by `k`. The 8-bit colour stays in the vertex; each vertex also carries `factor / k` (three numbers) and `k`, read by a new technique of the particle shader (the technique the UI uses does not change). A `Mesh` particle gets the 8-bit colour in `ColorMultiplier` and the factor in an intensity of `StaticModelEffectDraw`, never their product, so a particle gives the same value as a quad and as a mesh. The explicit quads of trails pass the factor 1.
- **`.vfx`.** The `color` track of a `mesh` keeps its format and its validation (already unbounded; negative components are brought to 0 at run time). A `particles` element takes a `color` track (three finite numbers, 0 or more, above 1 allowed) that multiplies channel by channel the colour of every particle of the element, after the tint of the component. It is recorded at the start of the element and put back at its end, as the other tracks. Version 10 (`ParticleColorVersion`), written only when a `particles` element has a `color` track.
- **`.particle`.** A colour key of `start_color` and of `color_over_lifetime` takes `intensity`, a finite number of 0 or more with no upper bound, 1 by default and not written. The intensity of a gradient at t is the linear interpolation of the intensities of the colour keys around t. The intensity of a particle is `start_color` at t = 0, as its start colour, times `color_over_lifetime` at its relative age. No random draw is added. Version 7 (`HdrColorVersion`), written only when an intensity other than 1 exists.
- **Editor.** The editor key `hdr_color` registers `Vector3ColorEditor`, the HDR picker with an intensity, for the keys of the `color` tracks of `mesh` and `particles` elements and for the colour keys of the gradients of a `.particle` (colour and intensity, split by the largest channel). Edit bound: 100 per channel, the bound of `Vector3ColorEditor`; the formats have no upper bound. The three-number row of `dissolve_edge_color` does not change.
- **Targets.** The law applies before blending, the same for every blend mode. On an 8-bit target each channel is clamped to 1 by the target; on the HDR target a value above 1 stays until tone mapping and bloom. The legacy colour pipeline never takes the HDR target: it draws straight into the target of the view (the back buffer, or the render target of its surface, `SurfaceFormat.Color` by default), so its values above 1 are clamped there (`RenderPipeline.Render`, `ColorPipelinePlanner`). In the linear pipeline the intensity k is the same for the three channels, so a channel whose factor is 1 next to one above 1 is k × decode(c / k), not decode(c). The pipeline does not change.
- **No allocation** by step, by birth, by extraction or by drawing.

## Consequences

- **Deliberate differences from the modern engines.** An HDR colour is a base colour and an intensity, not a free float colour per gradient key: the 8-bit storage stays everywhere, and no existing pixel or byte changes. No HDR for trails, for the base tint, for the edge of a dissolve ([ADR-0359](0359-skinned-meshes-dissolve-with-a-glowing-edge.md), which keeps its decoded-as-a-whole law) nor for the tint of the particle component.
- **Changed rendering.** In the linear pipeline, a `mesh` whose colour already goes above 1 is drawn with the new law (2.0 gives twice the light instead of about 4.6 times). The editor could not write such a value before this decision.
- A game writes bursts brighter than white in its effects, per element or per particle, without duplicating a `.particle` per colour.
- Readers of version 9 (`.vfx`) and 6 (`.particle`) refuse the new files. The `.cutscene` format does not change.

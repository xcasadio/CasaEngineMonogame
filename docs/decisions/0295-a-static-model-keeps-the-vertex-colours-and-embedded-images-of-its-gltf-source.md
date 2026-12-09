# ADR-0295: A static model keeps the vertex colours and embedded images of its glTF source

- **Status**: Proposed
- **Date**: 2026-12-09
- **Source**: this chantier: [gltf-single-reader-tasks.md](../tasks/gltf-single-reader-tasks.md) (decisions D4, D8, D9 and D10 of the author, 2026-12-09)

## Context

Verified on `main` at `80f5b44c`:

- A `.staticModel` stores per mesh `vertices` (position, normal, texture coordinate) and an optional `tangents` array (ADR-0123); it has no vertex colour (`StaticModelMesh.cs:16-17`, `:175-176`). The import of a glTF file into a `.staticModel` drops `COLOR_0` and embedded images, while the runtime reader of the same file keeps both (ADR-0157, ADR-0286).
- Shader variants follow the vertex buffer: a `Color` element in the declaration adds `ShaderFeature.VertexColor` (`RenderFeatureResolver.cs:59-73`, `:166-168`).
- `LitForward.fx` already has `_VertexColor` techniques that multiply the diffuse colour by `DecodeColor4` of the vertex colour, except its normal map and reflection techniques. `LitPbr.fx` reads no vertex colour.
- ADR-0294 makes the import build the `.staticModel` from the `RiggedModel` that the runtime reader returns; that model already holds the vertex colours as display colours and the bytes of the embedded images.

## Decision

Taken by the author on 2026-12-09:

- **A mesh of a `.staticModel` may carry an optional `colors` array**: one `[r, g, b, a]` entry (bytes, display colour) per vertex, in the order of `vertices`. Without it, the mesh loads and draws exactly as before; existing files need no migration. A count that differs from the vertex count is refused when the file loads.
- **`LitForward.fx` and `LitPbr.fx` multiply the base colour by the decoded vertex colour**, alpha included, as `COLOR_0` multiplies the base colour in glTF 2.0, in every technique a static mesh can take. Shadow and depth passes ignore it.
- **The import writes the vertex colours of a glTF mesh into `colors`**, and **writes each embedded image to a PNG or JPEG file next to the model**, declared as a `.texture` like an external image.

## Consequences

- A static model imported from a glTF file looks as the same file does through the runtime reader, for vertex colours and embedded images.
- Additive format change: old `.staticModel` files are unchanged; a file with `colors` cannot be read by an engine older than this change.
- Two new vertex types and up to ten new shader techniques (four in `LitForward.fx`, six in `LitPbr.fx`); shader compilation time and the variant count grow.
- An import now writes image files that did not exist before, next to the model.
- Tests: JSON round trip with and without `colors`, refusal of a wrong count, technique names, GPU pixel tests (white vertex colour gives the same pixels as no colour), import reference outputs. A demo shows the feature.

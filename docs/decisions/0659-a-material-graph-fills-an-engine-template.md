# ADR-0659: A material graph fills an engine template

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: [OpenSpec change `add-material-graph`](../../openspec/changes/add-material-graph/design.md), D1, D4, D5, D7 to D13; the author chose the template, the unlit start, the generated `.fx` in version control and the blocking texture limit, then approved the plan with its stop limits, the regeneration on demand and the group tint rule, on 2027-01-01
- **See also**: ADR-0658 (project material types), ADR-0297 (project effects), ADR-0656 (particle module stack)

## Context

Every object effect of the engine must handle the colour pipeline, the fog, the depth warp, the camera occlusion and the group tint. A graph that writes a whole effect would have to repeat them, and would break when the engine changes. `mgfxc` compiles to `ps_3_0`, with 16 textures. The project effect cache does not follow an include outside the project.

## Decision

- A graph writes one function, `EvaluateSurface`. An engine template holds the rest. The first template is unlit, for static models.
- The template separates the surface from its host. Another host, such as particles, is added to the same template: there is no second node system.
- A graph is a `.materialgraph` asset (JSON, version 1, its own format, not the one of MGUI). It produces a complete `.fx`, with the template and its includes copied in, and a `.matdef`.
- The generated files are project assets kept in version control. They are written only when they compile, and a hand-edited one is not overwritten without asking.
- The engine never rewrites them when a project opens; a command regenerates them for a newer template.
- More than 16 textures block the generation. Instructions and parameters only warn.
- There is no static switch and no code node in the first scope.
- The editor uses `MGGraphView` of MGUI. Rules about materials stay out of MGUI, which gets generic extension points.
- Work stops if the template fails its measured limits: compile time, instruction count, or one pixel of difference with `UnlitTexture`.

## Consequences

- One or two programs per graph, whatever the number of materials.
- The generated effect is readable, goes through the existing cache and publication, and keeps working when the engine changes.
- A custom lighting or several passes still need a hand-written `.fx`.
- A tinted render group multiplies the colour of a graph; a built-in material blends its tint factor instead. Both agree when that factor is white.
- Until masked shadows are done, a cut-out surface casts a full shadow.

# ADR-0658: A project file can define a material type

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: [OpenSpec change `add-material-graph`](../../openspec/changes/add-material-graph/design.md), D2, D3, D6, D14
- **See also**: ADR-0297 (project effects), ADR-0324 (animated UV transform), ADR-0527 (the runtime does not save assets)

## Context

A material type is C# code: a list of properties, a runtime class and a factory given to `MaterialDefinitionRegistry`. A project effect set on a material only receives the values its built-in type knows. An unknown property key makes the `.material` unreadable.

## Decision

- A `.matdef` asset (JSON, version 1) lists the parameters of a material type, names its effect, and may fix its surface mode (`Opaque`, `Masked`, `Transparent`, `Additive`) and its faces.
- `definition_id` of a `.material` holds the name of a built-in type or the asset id of a `.matdef`. The `.material` format does not change.
- The registry loads a `.matdef` on demand through the asset catalogue. Project types are not indexed by runtime class.
- One runtime class, `ParameterMaterial`, serves every project type and writes all its parameters at each draw.
- For a project type only, an unknown key or a value of the wrong type is ignored with a warning. Built-in types stay strict.
- A parameter has a stable key and a free display name.
- The surface mode of the `.matdef`, when present, wins over the render states of the `.material`.

## Consequences

- A hand-written `.fx` gets its own settings, in the Inspector and per object, without C#.
- A variant is a `.material`: nothing is compiled.
- A `.matdef` is shipped with a published game; an older engine reports such a material as an unknown type.
- Static models only. Shadows and the scene depth ignore what the effect cuts out.
- A value whose parameter was removed is lost when its material is saved.

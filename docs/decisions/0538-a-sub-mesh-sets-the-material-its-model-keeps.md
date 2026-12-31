# ADR-0538: A sub-mesh sets the material its model keeps

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: `openspec/changes/archive/2026-12-31-improve-asset-picking/design.md` (D4), author answer Q3 of 2026-12-26

## Context

A generated sub-mesh component showed its material, fallback texture and import material index as read-only rows. The only place to
choose a material was the collapsed "Materials" category of the parent Static Model, a detour from the part one selects. The
generated sub-mesh is rebuilt at each load and never saved; the chosen materials are kept in `StaticModelComponent.MaterialOverrides`
([ADR-0239](0239-backfill-staticmodel-component-material-overrides.md)).

## Decision

- The Inspector of a sub-mesh sets the material of each part of its mesh through the overrides of the model that generated it: the
  same editor, history entry and reset as the model's own category. The sub-mesh keeps nothing.
- The fallback texture, the material index and the sub-material count are removed from the Inspector. The data stays in the
  `.staticModel` and is used as before.
- The storage place of ADR-0239 does not change; only where one can act does.

## Consequences

- Two nodes of a model that draw the same mesh share its material slots: choosing on one changes both.
- A sub-mesh that no model generated has no material to set.
- Undo of a material choice goes through `StaticModelComponent.RestoreMaterialOverrides`, a public method that puts the whole
  list back, the settings of each entry included. `HasMaterialOverride` says whether clearing a slot would remove anything.

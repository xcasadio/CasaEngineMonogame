# ADR-0541: Material overrides find their part by name before number

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: task of 2026-12-26, agreed by the author

## Context

[ADR-0239](0239-backfill-staticmodel-component-material-overrides.md) addresses a slot by its name, then by its number. The overrides of
a component were matched one part after the other, name then number for each. An override stored for `Wall` (number 0), on a model that
now lists `Door` (number 0) before `Wall`, was taken by `Door` through its number and renamed to it: `Wall` lost its material.

## Decision

- The names of all the parts are matched first. The overrides left go by their number, only to parts that nothing took. An override
  goes to one part at most (`StaticModelMaterialSlots.Match`). The same rule gives the list of stored overrides without a part.
- A choice made on a part writes the override found by name, else by number, and removes the others that carry its name (or carry no
  name and its number). An override stored under another name stays. Clearing a part still removes every override with its name or number,
  so that the part shows the material of the model again.
- The number stays the fallback, also for a part with another name. A renamed part that a reimport recognises keeps its number
  ([ADR-0514](0514-a-reimport-follows-the-source-and-keeps-what-the-author-changed.md)), and only the number carries its override.

## Consequences

- An override without a name, or whose name no part has, goes to the free part with its number, also on another model chosen on the
  component. A choice still never rewrites the stored overrides ([ADR-0533](0533-a-model-chosen-in-a-world-is-loaded-at-once.md)).
- Two parts never share a name: the model gives a second one a suffix. Two overrides with the same name: the first takes the part.
- An override whose number is taken by a named one is now listed as stored without a part; before, it was not listed and drew nothing.
- The file format does not change.

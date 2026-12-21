# ADR-0308: The editor inspector uses the MGUI inspector control

- **Status**: Proposed
- **Date**: 2026-12-11
- **Source**: this chantier: [inspector-control-tasks.md](../tasks/inspector-control-tasks.md) (decisions D1 to D11), [inspector-control-analysis.md](../audits/inspector-control-analysis.md); MGUI ADR-0042. Numbered ADR-0301 until origin/main was merged on 2026-12-12 (see the renumbering note of the index).

## Context

The entity, component and asset inspectors of the editor are built by hand: `EntityDetailsPanel` and `ComponentEditors/` lay out two-column grids with a fixed 160 pixel label, each asset inspector has its own row builder and label width, only the material inspector can reset a value, and no inspector keeps its collapsed sections or offers search. MGUI gains `MGInspector` (MGUI ADR-0042). Some display information (slider range, step, advanced section) has no `System.ComponentModel` attribute.

## Decision

- The entity inspector, the component editors and the material inspector are rebuilt on `MGInspector`; the other asset inspectors follow in a later plan, after the branch `chantier/asset-preview-standardization` is merged.
- Every property edit goes through `EditorHistoryService`: one history entry per committed value, none when the value does not change.
- The collapsed state of groups and the label column width are saved per user and per project in a settings file under the project's `.casaeditor/` folder.
- The runtime gains three neutral attributes in `CasaEngine/Core/Inspection/` (namespace `CasaEngine.Core.Inspection`): `InspectorRangeAttribute(min, max)`, `InspectorStepAttribute(step)` and `InspectorAdvancedAttribute`. They reference neither MGUI nor the editor, change no serialized format, and are read by the editor only.
- Multiple selection stays out of scope; the property bindings report a single value.

## Consequences

- One row layout, one label width and one reset behaviour across the migrated inspectors; per-panel row helpers disappear as panels migrate.
- The runtime public API grows by three attributes (additive).
- Until the later plan, unmigrated asset inspectors keep their own rows.

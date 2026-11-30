# ADR-0202: Material inspector stability, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan undated)
- **Source**: `docs/tasks/archive/material-inspector-stability-plan.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/material-inspector-stability-plan.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-05.md`

## Context

The plan stabilises the material inspector of the editor (no more rebuilding of the rows at each edit, no more reload after a save initiated by the inspector). The summary states that its five tasks are done and the editor Debug build is OK; the merge is not stated. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E1**: The property controls of `MaterialAssetInspectorPanel` are built only once per loaded asset; the full rebuild of the rows at each value change is removed.
- **E2**: Stable editor bindings encapsulate `MGCheckBox`, `MGSlider`, `NumericField`, `ColorEditor`, `Vector3Editor`, `AssetSelector`, `MGComboBox` and `MGTextBox` to update a value without feedback loop or loss of state.
- **E3**: Only the modified property is refreshed (badge, Reset button, source text, preview through `MaterialPreviewViewport`), without rebuilding the whole UI tree.
- **E4**: A save initiated by the inspector no longer reloads the panel from disk (`EditorAssetWriterService`, `Game1`, `CasaEngineGame`), and the global scan of the material dependencies is replaced by a reusable index, `MaterialDependencyIndex` (`CasaEngine/Framework/Materials/MaterialDependencyIndex.cs`).

## Consequences

- The inspector panel builds its controls once per asset and refreshes only the modified property.
- The material dependencies are read from `MaterialDependencyIndex` instead of a global scan.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/material-inspector-stability-plan.md`.

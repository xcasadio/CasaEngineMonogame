# ADR-0200: Material property editing in the editor, decisions of the plan (backfill)

- **Status**: Superseded by [ADR-0213](0213-backfill-material-system-modernization.md) and [ADR-0224](0224-backfill-new-editor.md)
- **Date**: 2026-11-30 (backfill; plan undated)
- **Source**: `docs/tasks/archive/editor-material-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/editor-material-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-04.md`

## Context

The plan covers a WPF material inspector (ViewModels, UserControls, save, reload, change and creation of materials). It declares itself archived, a historical trace of the initial need, replaced by the generated MGUI material inspector. The summary does not say that any task was executed: its seventeen tasks have no status. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E2**: Planned conventions: ViewModels in `CasaEngine.EditorUI/Controls/EntityControls/ViewModels/`, XAML UserControls in `CasaEngine.EditorUI/Controls/EntityControls/`, inheritance from `NotifyPropertyChangeBase`, `AssetSelectorControl` for textures and assets, `ColorEditor` for colours, `Vector3Editor` for vectors, `ComboBox` for enums with the keys of `MaterialBase` (`BlendStateMap`, `DepthStateMap`, `RasterizerMap`, `SamplerMap`), `#if EDITOR` blocks if needed, MVVM pattern.
- **E3**: Planned ViewModel hierarchy: `MaterialViewModel` (common properties of `MaterialBase`, render states exposed by key name, static lists `AvailableQueues`, `AvailableBlendStates`, `AvailableDepthStencilStates`, `AvailableRasterizerStates`, `AvailableSamplerStates`), `UnlitTextureMaterialViewModel`, `LitDiffuseMaterialViewModel`, `PbrMaterialViewModel` (eight texture slots of `Material`), `MaterialViewModelFactory.Create(MaterialBase?)`; the dictionaries of `MaterialBase` would change from `private static readonly` to `internal static`.
- **E4**: `StaticModelSubMeshComponentViewModel` would expose `MaterialVM`, `MaterialTypeName` ("None" if null) and `MaterialAssetId`, the material being read from `_subMesh.ModelMesh?.Material`.
- **E5**: Planned XAML controls: `MaterialBaseControl`, `UnlitTextureMaterialControl`, `LitDiffuseMaterialControl`, `PbrMaterialControl`, `MaterialControlTemplateSelector` (four templates, one of them a default that shows only `MaterialBaseControl`), integrated into the `staticModelSubMeshComponentTemplate` template of `EntityComponentControl.xaml`; `.texture` validation on the texture selectors.
- **E6**: Planned save and reload: `MaterialViewModel.SaveMaterial()` through `material.Save(JObject)` and `AssetSaver` (file resolved by `AssetCatalog.Get(material.Id)`), a "Save Material" button, then reload of the textures through an `AssetContentManager?` property injected into the ViewModel.
- **E7**: Planned material change of a sub-mesh: `AssetSelectorControl` on `MaterialAssetId`, loading by `AssetContentManager.Load<MaterialBase>`, assignment to `ModelMesh.MaterialAssetId` and `ModelMesh.Material`, re-creation of the `MaterialVM`.
- **E8**: Planned material creation from the content browser: "Create Material" option, `CreateMaterialWindow` dialog (name and type among `UnlitTextureMaterial`, `LitDiffuseMaterial`, `Material`), writing of the `.material` and entry in `AssetCatalog`.

## Consequences

- These decisions are plans: the summary does not say that any of them was executed, and the plan was superseded by the generated MGUI material inspector.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/editor-material-tasks.md`.

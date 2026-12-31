# ADR-0207: Opaque glTF alpha and failed probe assets, decisions of the plan (backfill)

- **Status**: Accepted
- **Date**: 2026-11-30 (backfill; plan dated 2026-11-17)
- **Source**: `docs/tasks/archive/known-defects-gltf-alpha-probe-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/known-defects-gltf-alpha-probe-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-05.md`

## Context

The plan makes a glTF material of alpha mode `OPAQUE` imported as opaque, and makes a reflection probe referenced by asset id allocate nothing per frame, with an asset that fails being tried and logged only once. Tasks T0, T1, T2, T2b and T3 are done. The summary reports it merged into `main` by `e8d65a6fa` and pushed on 2026-11-17 (source: triage report). These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **D1**: Defect 1 fixed at import, not at rendering: for a material of mode `Opaque`, the importer writes `base_color` with an alpha of 1; the rendering rule "colour alpha under 255 = transparent" does not change (hand-written materials may depend on it); `Mask` and `Blend` keep the alpha of the factor (the plan judges, by D4, that no ADR is necessary).
- **D2**: D1 applies to `CreateLitPbrMaterial` and to `CreateLitDiffuseMaterial` (which writes `DiffuseColor` with its alpha); condition `importedMaterial.AlphaMode == StaticModelAlphaMode.Opaque`, never the presentation queue (queue of the `lit-diffuse` path coming from inherited hints).
- **D3**: Defect 2: an identifier whose acquisition threw an exception is remembered, per asset manager, next to the handle cache; the following resolutions return `null` without retrying or logging; failure logged once; an identifier absent from the catalogue is not remembered.
- **D3b**: Panorama path: id of the generated cube computed without allocation (buffer on the stack), identical byte for byte to the old one; a failure (missing file or exception at creation) is remembered per asset manager for this identifier, the exception logged once, the missing file not logged; limit: a panorama fixed on disk is only picked up again at restart of the game or of the editor (the asset manager is created only once); a panorama absent from the catalogue is not remembered.
- **E2**: T2: `AcquiredAssetHandleCache<T>` and `GeneratedAssetHandleCache<T>` gain a second `ConditionalWeakTable` per asset manager (`FailedIdsByManager`, a `HashSet<Guid>`) with `HasFailed` and `RememberFailure`; `EnvironmentAssetLookup.TryLoadAsset` consults `HasFailed` after the handle cache and before the catalogue; `CreateGeneratedCubemapAssetId` writes its bytes on the stack (`stackalloc`, `TryWriteBytes`); identifier test function guarded by hard-coded values.
- **E3**: T2b, F1 (P2): the creation of the cube (lambda and `Acquire`) moves into `BuildCubemap` of `PanoramaEnvironmentGenerator.GetOrCreateCubemap`, called only after the failure of the cache and of the `HasFailed` check, so that a cached cube no longer allocates anything (40 bytes per call before).
- **E4**: T2b, F2 (P3, introduced by T2): a panorama absent from the catalogue is no longer remembered as a failure; only a catalogued panorama whose file is missing or whose creation throws is remembered.

## Consequences

- The alpha of an `Opaque` glTF material is fixed at import, and the rendering rule on colour alpha is left unchanged.
- A failed asset identifier is remembered per asset manager, so a panorama fixed on disk is only picked up again at restart of the game or of the editor.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/known-defects-gltf-alpha-probe-tasks.md`.

## Amendment of 2026-12-31: what the code does

- **Source**: the author's acceptance, on 2026-12-31, of a comparison of this record with the code.

- **D3b, a missing panorama file is logged.** `PanoramaEnvironmentGenerator` writes one warning when a catalogued panorama has no file on disk, then remembers the failure (commit `93c5daebf`).

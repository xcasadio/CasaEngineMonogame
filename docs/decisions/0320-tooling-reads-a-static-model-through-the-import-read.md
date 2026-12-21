# ADR-0320: Tooling reads a static model through the import read

- **Status**: Proposed
- **Date**: 2026-12-14
- **Source**: RacingGame plan `ai-agent/tasks/rgce-engine-single-gltf-reader-tasks.md`, decisions D1 to D4 of the author (2026-12-14)

## Context

- ADR-0298 removed the public `GltfStaticModelReader`: the editor import into a `.staticModel` reads a model source with `GltfRiggedModelReader` and converts it with `RiggedModelToStaticModelConverter`. That read was `EditorAssetImportService.ReadStaticModelForImport`, internal, so only `CasaEngine.Tests` could call it.
- RacingGame's asset cooker (`scripts/RgceAssetCooker`, which references `CasaEngine.EditorServices`) read its converted `.gltf` models with `GltfStaticModelReader.ReadWithMetadata` and cooks them into `.staticModel` and `.material` assets. Without the class it no longer builds, and no public entry point gave the same output.

## Decision

- `EditorAssetImportService.ReadStaticModel(string sourceFilePath, ILegacyMaterialImportProfile? legacyMaterialImportProfile)` is public: the former internal `ReadStaticModelForImport`, renamed, unchanged. It returns the static model and the imported materials the import builds, before any asset is written, or null when the runtime reader refuses the file.
- It lives in `CasaEngine.EditorServices`: tooling and the editor read model sources through it; the runtime keeps loading assets, and no runtime project needs to reference the editor services.

## Consequences

- Tooling outside the engine reads a static model exactly as the editor import does, through the one glTF reader of ADR-0298, with no second reader to keep in step.
- The method is public API: its signature and its output follow the stability rules of public engine API. Changes to the conversion (ADR-0298, ADR-0299) reach the tools that cook from it; a tool that needs byte-stable output checks it after an engine update.

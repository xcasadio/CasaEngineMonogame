# ADR-0633: The asset catalog is written sorted by name

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: author's answer of 2027-01-01 on defect P13 of `docs/audits/assets-and-packaging-audit.md`

## Context

`EditorAssetCatalogService` wrote `AssetInfos.json` in the enumeration order of a dictionary. The order could change without a change of content, and two branches that added assets conflicted at the end of the file.

Names are not unique. `AssetCatalog.Get(name)` gives the homonym listed last in the file, and `CutsceneDialogueLines.FindAsset` can take the first dialogue of that name.

## Decision

- The editor writes the entries sorted by `name` with `StringComparer.OrdinalIgnoreCase`, which does not depend on the culture.
- The sort is stable and uses no second key: entries whose names are equal, case ignored, keep their relative order.
- The reader accepts any order. The format does not change, and no catalog is rewritten by a migration.

## Consequences

- A look-up by name finds the same asset as before.
- New assets are spread over the file instead of appended at its end.
- The first save of a project whose catalog is in another order rewrites most of the file, once.
- Between homonyms the order still comes from the history of the file: two catalogs with the same entries can differ there. Two entries with the same `file_name` under different names mean the catalog is already abnormal; `GetByFileName` gives the one read last, and since the sort ignores file names, a save and a reload can change which one that is.
- Renaming an asset moves its entry.

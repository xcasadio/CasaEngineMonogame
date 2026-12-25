# ADR-0513: An imported model remembers its source in two files

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: `openspec/changes/add-model-reimport/design.md` (D1) and the author's answer Q2 of 2026-12-25

## Context

Reimporting a model needs the file it came from and the assets the import produced. The catalog ignores every unknown key when it reads and writes back four keys only, so a key added there would be erased by an older editor. The full path of the original file holds personal folders and is wrong on another computer. `.casaeditor/` is not ignored by git by itself.

## Decision

- `ImportSources.json`, next to `AssetInfos.json`, is shared with the project: per source copy, its asset id, the material template and each product with its asset id, role, name in the source and the SHA-256 of what the import left in its file. A product of role `part` is the material the import gave to a part (name = slot name, no hash). Everything is found by asset id.
- `.casaeditor/import-sources.editor.json`, local to the computer, maps the id of a source copy to the full path of the original file.
- Before writing that path, the editor creates `.casaeditor/.gitignore` or adds the single line `import-sources.editor.json` to it, keeping its other lines and line ending. When the `.gitignore` cannot be written, the import succeeds with a warning and the path is not recorded.
- A record may hold `next_slot_index`: the material slot number a new part of a static model takes, so that the number of a part that is gone is not given to another (ADR-0514). It is written only when it is higher than the highest number of the model plus one; without it, a reimport starts after the highest number of the model.
- The editor writes both files at the end of a successful import of the Content Browser. `EditorAssetImportService.ImportFile` called by code writes neither.
- A file that cannot be read, or whose `version` is newer than the editor knows, is never written over; the import succeeds with a warning.

## Consequences

- Renaming or moving a file of the project keeps the link; another computer asks for the source once.
- An undone import leaves its record, so a redo finds it again.
- Importing the same file twice may give two records that hold a reused asset; a reimport must not guess between them.
- If `import-sources.editor.json` was already added to git, the editor cannot take it out: the author has to remove it from the index.
- A temporary `import-sources.editor.json.tmp` is exchanged with the file; an editor killed between the two may leave it, and it is not ignored by git.

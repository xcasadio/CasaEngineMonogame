# ADR-0528: A project file is written beside the old one, then exchanged with it

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: `openspec/changes/separate-saving-from-runtime/` (design D3), approved by the author on 2026-12-26

## Context

`FileReplacement` (the model reimport) and `ImportSourceStore` each had their own copy of "write beside, then exchange", with two temporary names, and neither forced the content to disk before the exchange. The temporary suffix of `FileReplacement`, `.reimport-tmp`, was not hidden by the Content Browser. The save of an asset writes the final file in place.

## Decision

`CasaEngine.EditorServices` has one internal class for it, `SafeFileWrite`:

- The new content goes to `<name>.<guid>.tmp` beside the file and is forced to disk, then takes the place of the file by one move. The Content Browser hides `.tmp`.
- A content that cannot be written or cannot take the place of the file leaves the old file whole and no temporary file.
- `FileReplacement` and `ImportSourceStore` use it. `FileReplacement` keeps its own order (every content staged before the first exchange) and its kept copies.

Rejected: a second brick independent of `FileReplacement`, which would make two rules for one need; `File.Replace`, which needs a file that already exists; `FileReplacement` for every save, which would keep copies that pile up.

## Consequences

- An editor stopped during a write can leave a `.tmp` file beside the file; the old content is whole.
- The exchange fails on a read-only file or on a file another program holds; the save fails instead of writing part of it.
- The writes of assets, of the catalog and of the project file do not use this class at this date; tasks 6.2 and 6.3 of the change move them to it and complete this record.

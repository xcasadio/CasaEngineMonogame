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

`File.Replace` was studied: on NTFS it keeps the creation date, the file's own permissions and its attributes, but not a hard link. It was refused because Windows documents a failure (1176, without a backup file) that leaves no file under its name, and the guarantee "old content or new, never nothing" comes before the date and the permissions.

## Consequences

- An editor stopped during a write can leave a `.tmp` file beside the file; the old content is whole. Nothing deletes it. Exactly `<name>.<32 hexadecimal digits>.tmp` is recognised as such a rest: it is never catalogued, and a folder copy or import leaves it behind. Any other `.tmp` file is the author's and is treated as any file.
- A save replaces the file by a new one, where a write in place kept the file. What is lost (measured on Windows 11, NTFS):
  - the creation date becomes the date of the save;
  - permissions set on the file itself are dropped, it takes those of its folder;
  - attributes are dropped, such as "not indexed";
  - a hard link is cut: the other name keeps the old content. A symbolic link is a link of the same kind and is expected to be replaced by a real file; not tried, this machine may not create one.
  - a hidden file is now replaced and is no longer hidden; the write in place refused it.
- The exchange fails on a read-only file or on a file another program holds; the save fails instead of writing part of it.
- The writes of asset documents (`SaveAsset`, `SaveDocument`), of the catalog, of the project file, of collision meshes and of screen XAML use this class (task 6.2).
- A content the caller composes itself (camera tracks upgraded remotely, UI screens saved by the preview panel or rewritten by a trash restore) goes through `EditorAssetWriterService.SaveContent`, which writes it the same way and raises `AssetSaved` only after a successful write (task 6.3). A reimport keeps its own grouped writes and reloads and announces no file.
- A file another program holds is reported as an `IOException`, as a write in place reported it: the move itself says "access denied". A read-only file is still an `UnauthorizedAccessException`. Whatever fails, the message names the file that was being saved, not the temporary one, and the error of the system is kept as the inner exception.

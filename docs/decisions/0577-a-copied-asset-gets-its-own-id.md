# ADR-0577: A copied asset gets its own id

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: `openspec/changes/archive/2026-12-31-protect-editor-documents` (D10, author's decision; review defect S31-D18)

## Context

Duplicating or copying a file in the Content Browser added a new catalog entry, but the copied file kept the id of the original in its `"id"` key. An editor tool that reads the id from the file then acts on the original asset.

## Decision

A copy made by the Content Browser gets the id of its own catalog entry in its content. This applies to every copied file that is a JSON object with a GUID under `"id"`, whatever its asset kind. Only the values of `"id"` that hold that id are rewritten; the rest of the file is unchanged.

## Consequences

- Saving a copy, or an entity that uses it, no longer touches the original.
- References inside a copied folder to other assets of that folder still name the originals.
- A file whose id cannot be written is reported and the whole copy is taken back.
- A file that is not UTF-8 is not rewritten, because writing it back would replace the bytes that could not be read: the copy keeps the id of the original, with a warning.

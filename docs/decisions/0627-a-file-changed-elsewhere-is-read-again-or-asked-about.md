# ADR-0627: An open file changed by another program is read again, or asked about before it is overwritten

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: `openspec/changes/fix-everyday-editor-annoyances/design.md`, D2, answered by the author (question Q2).

## Context

The UI screen documents already read their files again when another program changes them, and ask before overwriting
(`UIScreenPreviewPanel`, `GameEditor`). An entity asset document read its file only when its tab was first opened and saved
over whatever was on disk. An asset preview read its file only when it was created.

## Decision

The rule of the screens applies to entity asset documents and to asset previews:

- an unmodified document reads the file again, and its undo history is cleared;
- a modified document keeps its edits, logs a warning, and File > Save asks "Yes / No" (default "No") before overwriting;
- a save that cannot ask (closing under automation, remote control, save after a refused answer) does not write the file and
  says why.

The comparison is on the content of the file, not its date. A write made by the editor is not an external change.

## Consequences

- A document reads its file again as soon as the change is reported by the file system, while its tab is open.
- The other asset documents (material, texture, sprite and so on) keep their own rules; this record does not change them.
- A file that cannot be read or parsed (being written) leaves the shown content; the next report tries again.

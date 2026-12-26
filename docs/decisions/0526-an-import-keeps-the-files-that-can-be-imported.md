# ADR-0526: An import of several files keeps those that can be imported

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: the correction approved by the author on 2026-12-26, branch `fix/import-continues-after-failure`

## Context

A model the reader of the runtime refused was already left out alone, but a file that raised an exception (a conversion that cannot read its source, a Tiled map whose second image is missing) took back the whole import of the Content Browser, including the files that had been imported.

## Decision

The import of the Content Browser (the Import File button and the drop) fails file by file. A file or folder that fails takes back only what was written for it: the files it created, the catalog entries it added and its import record. What it reuses or shares with another file of the selection stays. One message box gives each reason, then what was imported and what was refused. The history entry holds exactly what was imported; when everything is refused there is none.

A failure of the import itself, such as a catalog that cannot be saved, still takes back everything. Cancel in the question about a model that is already there still imports nothing. The remote control has no command that imports files.

## Consequences

- A partly imported selection is a normal outcome: undo removes what was imported, redo puts it back.
- An existing file that a failing file overwrote is not restored, as before.
- A file the failed import wrote and that changed since is kept, with its catalog entry, and named.

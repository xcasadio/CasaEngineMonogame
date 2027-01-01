# ADR-0602: A published game is a folder assembled from its project

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: `openspec/changes/add-game-publishing/design.md`; the separate `publish.json` confirmed by the author on 2026-12-31

## Context

No tool assembled a game that could be given to someone: the launcher was published, then the project copied by hand with its sources and editing files (`docs/audits/assets-and-packaging-audit.md`, P2 and P5).

## Decision

- A published game is a folder: the launcher with .NET and the engine, and a cleaned copy of the project under `Game/` (ADR-0601).
- The settings of a publication are in an optional `publish.json` beside the project file, not in the project file: the runtime does not need them and must load nothing that serves editing only, and the project writer keeps a fixed list of keys. Keys: `Name`, `Icon` (an `.ico` of the project), `Include` and `Exclude` (patterns with `/`, `**`, `*`, `?`, whatever the case). An unknown key stops the publication.
- A file is published when the catalogue names it, when `Include` in `publish.json` names it, or when its type is one the engine reads; the list is in one place (`PublishExclusions`). What usually holds a key or a password is never published, whatever names it. Everything left out for its type or as a secret is reported, in the command and in the editor. This replaces "everything except what is known to be useless", which published private files (review of 2027-01-01). Copying only what is cited would still lose the assets a script finds by a built name.
- An output folder is replaced only when it is empty, or when its `publication.json` names the same game and everything in it is in the list of files that marker records, with the content that marker records (a hash per file). Only listed entries are deleted, one by one; links are never followed; the previous publication stays on disk until the new one is in place. A marker that only has the right file name proves nothing.
- Effects are compiled at publication time only, and catalogued by their `.mgfxc`; the project is not changed and the runtime format is the one it already reads.

## Consequences

- A data file a script reads by its path, of a type the engine does not read, is left out until the author names it in `Include`.
- A forgotten work file of an engine type (an old image) is still published; the report lists the published files the catalogue does not name.
- A secret written in a file of an ordinary name is not found.
- A fixed exclusion may drop a file a game reads by its path; the report lists what was left out.
- An asset type that gains a source extension of the list would be dropped: a test compares the list with the loaders of the runtime.

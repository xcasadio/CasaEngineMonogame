# ADR-0602: A published game is a folder assembled from its project

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: `openspec/changes/add-game-publishing/design.md`; the separate `publish.json` confirmed by the author on 2026-12-31

## Context

No tool assembled a game that could be given to someone: the launcher was published, then the project copied by hand with its sources and editing files (`docs/audits/assets-and-packaging-audit.md`, P2 and P5).

## Decision

- A published game is a folder: the launcher with .NET and the engine, and a cleaned copy of the project under `Game/` (ADR-0601).
- The settings of a publication are in an optional `publish.json` beside the project file, not in the project file: the runtime does not need them and must load nothing that serves editing only, and the project writer keeps a fixed list of keys. Keys: `Name`, `Icon` (an `.ico` of the project), `Exclude` (patterns with `/`, `**`, `*`, `?`, whatever the case). An unknown key stops the publication.
- Everything of the project is published except what is known to be useless, written in one place (`PublishExclusions`). The other way round, copying only what is cited, would lose the assets a script finds by a built name.
- An output folder is replaced only when it is empty, or when its `publication.json` names the same game and everything in it is in the list of files that marker records. Only listed entries are deleted, one by one; links are never followed; the previous publication stays on disk until the new one is in place. A marker that only has the right file name proves nothing.
- Effects are compiled at publication time only, and catalogued by their `.mgfxc`; the project is not changed and the runtime format is the one it already reads.

## Consequences

- A forgotten work file is published until the author adds it to `Exclude`; the report lists the published files the catalogue does not name.
- A fixed exclusion may drop a file a game reads by its path; the report lists what was left out.
- An asset type that gains a source extension of the list would be dropped: a test compares the list with the loaders of the runtime.

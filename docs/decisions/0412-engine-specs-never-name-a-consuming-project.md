# ADR-0412: Engine specs never name a consuming project or its game

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: this chantier: decision of the author of 2026-12-23, branch `chantier/generic-specs`.

## Context

- CasaEngine is a generic engine. Several game projects use it from their own repositories and bring needs to it: screens, animations, audio, character motion, save games and others.
- The OpenSpec configuration (`openspec/config.yaml`) asked every proposal to cite the origin of a need by the repository and the change of the project that raised it. Proposals, designs, task lists, plans, ADRs and engine, editor and architecture pages followed that rule or named the consuming project and its game in their own words, with paths into its repository and names of its source files.
- The engine repository is public, and a name of a consuming project tells a reader nothing about what the engine does.

## Decision

- A proposal, design, task list, spec, plan, ADR, architecture page, engine or editor guide, tutorial, or the OpenSpec configuration never names a consuming project repository or its game, nor cites a path, a file or a code identifier of that repository which carries those names.
- The need is stated by what the engine must do. When the origin matters, it is written generically: "a consuming project", "a project port", "a project converter".
- `openspec/config.yaml` carries the rule for proposals in place of the former rule that asked to cite the origin change.
- The existing documents outside `docs/audits/` are rewritten under this rule, without dropping technical content.

## Consequences

- Audits under `docs/audits/` are read-only and keep their wording.
- Identifiers of the engine code and tests (test names, fixture files), comments of the engine code, and file names of this repository are not renamed by this rule; a document may still cite them as they are. Renaming them is separate work.
- The rule covers every project that uses the engine from its own repository, whatever its genre. Branch names recorded in this repository's history are kept like file names.
- A citation of a public third-party source of knowledge, such as a public decompilation from which a format was understood, is not a consuming project and stays.
- A consuming project that depends on an engine change links to the engine change from its own repository; the engine side does not link back.

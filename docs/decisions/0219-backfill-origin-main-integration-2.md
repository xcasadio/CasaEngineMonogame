# ADR-0219: Second integration of origin/main and creation folder checks, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-11-19)
- **Source**: `docs/tasks/archive/origin-main-integration-2-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/origin-main-integration-2-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-08.md`

## Context

The plan merges `origin/main` (`760734aea`, 197 commits from elsewhere) into the local engine line, renumbers two local ADRs, refuses creation folders written with dot segments, rechecks engine, editor and game, then pushes the engine `main` and the game `remaster`. It is done on 2026-11-19: tasks T0.1 to T4.2 done, push checked by `git ls-remote`, independent check CONFIRMED. The plan produced no ADR of its own; it renumbered ADR-0144 and ADR-0145. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **D3**: The creation commands refuse a folder written with `..`, and this task is part of this plan.
- **P6**: Alignment with ADR-0143 (security code, `security-executor`): in the control host, the entity branch of `TrySaveAsset` calls `TrySaveEntityDocument` and the "modified" state of an entity panel reads `IsEntityDocumentModified` (one save method per kind of document); control rules unchanged; on failure, error `'<catalog file>' was not saved: see logs.read`, answer `failed`, panel left modified.
- **P7**: When the folder is not the root, `EditorRemoteAssetCreation.Prepare` refuses, before any disk access, a folder with a segment that is empty or ends with a dot or a space (covers `..`, `.`, `...`, `Entities.`, `Entities `, `Entities//Cars`); the root stays `''`, `.`, `/`, `//`; behavior change of the four creation commands, documented (`docs/editor/editor-remote-control.md`); documented residues not fixed: 8.3 short name or other case in the folder, asset reference and catalog file name not normalized (`Entities/../Entities/Box.entity` answers `not_found`).
- **S4-1**: P2, existing: a segment ending with a dot or a space let the same defect through and a possible bypass of the link check (junction `Entities ` next to a real `Entities`): FIX by P7 (extended rule), T1.4 (tests, trial of the hypothesis, afterwards confirmed as a real exit from the project for `material.create` and `entity_asset.create` before the fix, refused after). Defect also present on `origin/main` for `material.create`, `particle.create` and `sound.create`; it requires a junction of that name to already exist in the project.
- **S4-2**: P2, introduced by P6: the contract of T1.3 did not set the case of a write failure: FIX, body of `TrySaveEntityDocument` re-read and quoted (the history is marked only after a successful write), clarifications of P6, trial in T2.1 (read-only file).
- **S4-9**: P4: `//` is the root today; an existing non-normalized catalog entry keeps its defect: FIX by P7 (the rule applies only outside the root, residue documented).
- **E3**: T1.3: the failure message names the path loaded by the panel (which `OpenAsset` checked equal to the catalog file); the tab check stays at the three places of the host.

## Consequences

- The four creation commands refuse a non-root folder with an empty segment or a segment ending with a dot or a space; the residues listed in P7 are documented and not fixed.
- In the control host, entity assets are saved by `TrySaveEntityDocument`, and a failure answers `failed` with the panel left modified (P6).
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/origin-main-integration-2-tasks.md`.

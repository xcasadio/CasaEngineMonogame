# ADR-0536: An asset that left the project is not saved, and does not fail the save

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: author's approval of 2026-12-26 (branch `fix/removed-shared-asset-save`); completes ADR-0398 and ADR-0077

## Context

A shared asset edited from a world (through viewport handles, ADR-0398, or a game mode edited in the world inspector, ADR-0077) is written with the project save. When the asset was deleted, or its creation undone, before that save, the handle edits could not be written ("it is not in the asset catalog"): every project save failed.

## Decision

- A pending change of an asset that is no longer in the asset catalog is not written and does not fail the save; each such save says so in the log, with the name of the asset. It is kept in memory and written by a later save if the asset comes back before the world is left.
- The world is shown as modified, for the save prompts, while a save would write a pending asset, so that a change that came back is not dropped without a question.
- A real write failure (file held, read-only) is still reported and keeps the change.
- A reload of the plugins does not wait for a removed asset: its original content is put back and the change is dropped, because the reload empties the histories.

## Consequences

- A change that came back after a save counts as a modification of the world for the save prompts and the remote control, and the next save writes it; the tab of the world shows no ` *` for it.
- Changing the world drops the pending change of a removed asset, also after the answer "Save": undoing the deletion afterwards gives the old content back. A reload of the plugins, which Play can trigger, drops it too, without a message.
- Open asset documents (material, particle, entity and so on) are not concerned: they keep their tab and say that the asset is no longer in the project.

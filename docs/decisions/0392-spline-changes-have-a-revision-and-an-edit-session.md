# ADR-0392: Spline changes are read through a revision and an edit session, and components share the asset

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/add-spline-asset/design.md` (decisions 7, 8 and 10)

## Context

- A game may build something heavy from a curve (a road, its collision). While a point is dragged, the author wants a light preview, and the full rebuild on release.
- `AssetContentManager.Acquire` returns one shared, counted instance per asset. `Replace` changes the cached instance, but its holders keep the old one.
- Play in the editor loads the played world in the same game as the edited one, so both use the same asset instances (deduced from the code, not run).

## Decision

- A curve has a `Revision` that moves with every effective change, and an `IsEditing` flag. A reader compares the revision once per update, builds a preview while the curve is being edited and everything otherwise. It remembers that its last build was a preview, and builds everything once the curve is no longer edited, even if the revision did not move: a session that changed nothing reports nothing.
- `BeginEdit` opens an edit session, one at a time. Changes inside it are previews. `Commit` keeps them, `Cancel` restores the content bit for bit, and `Dispose` cancels a session left open. The end of a session that changed the curve moves the revision again, otherwise a reader of the last preview would not know it is over.
- The `Changed` event reports a preview, a commit or a cancellation after the curve is up to date. It may come several times per frame: it raises a flag, it does not rebuild. A handler that changes the curve is refused. A handler that throws does not hide the change from the next ones: all are called, then the caller gets the exception, or all of them together.
- `SplineComponent` holds the shared instance of the asset and never copies it: an edit is seen by every component that places the asset. It listens to the curve from its entry in a world to `Detach`.
- `SplineComponent.RuntimeSpline`, never saved, takes precedence over the asset. A game that changes its curve sets a `Clone` there.
- An asset that is missing or invalid is logged once with the entity and the identifier; the component then has no curve.
- A curve is read and changed on the game thread. A background computation works on a `Clone`.

## Consequences

- The same reader works in a game and in the editor, by polling or by event.
- A script that changes the shared curve during Play also changes the edited one: `RuntimeSpline` is the documented way.
- A forgotten handler on `Spline.Changed` keeps its owner in memory, a plugin context included. Polling the revision avoids it.
- A gesture that comes back to its start and commits still reports a commit. The editor compares the contents to decide whether to record it in its history.
- Reloading a file changed on disk goes through `CopyFrom` on the shared instance rather than `Replace`.

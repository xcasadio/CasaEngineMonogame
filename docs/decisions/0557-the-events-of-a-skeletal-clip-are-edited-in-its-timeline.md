# ADR-0557: The events of a skeletal clip are edited in its timeline, and only they are saved

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: [edit-clip-events-on-timeline](../../openspec/changes/archive/2026-12-31-edit-clip-events-on-timeline/design.md) (D1 to D3, D5, D6, questions Q1 to Q5, answers of the author of 2026-12-31)

## Context

The events of a `.skeletonAnim` (ADR-0444, ADR-0545) were shown read only in the editor: they were edited by hand in the file. The same file holds the motion keys that a reimport of the model writes again (ADR-0515).

## Decision

- The clip document owns the working list of the events and the selection. The Clip Timeline and the Inspector show that state; an edit is one entry of the editor history, which puts the list and the selection back.
- The edits are those of the Animation2D timeline: add, move, delete, duplicate, copy and paste, on one event or several.
- Saving reads the file again and replaces its `events` key only. The motion keys and the keys of the file the editor does not know stay, even when the file changed since it was opened.
- Before writing, every event is checked as the game loads it. When one would be refused, nothing is written and the message names the event and the key.
- The models open in the editor take the saved events (ADR-0515), after the Play session when one runs.
- A reimport is refused while the clip has unsaved changes.

## Consequences

- No format change and nothing to migrate.
- A key that the engine does not know inside one event is not kept: the events are written from what was loaded.
- The Animation2D document and this one do not share their editing code.

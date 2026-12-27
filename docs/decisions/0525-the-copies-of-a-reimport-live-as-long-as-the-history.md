# ADR-0525: The copies of a reimport live as long as the history

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: the author's approval of 2026-12-26 (deletion of the reimport copies on a normal close), task of the coordinator

## Context

A reimport keeps the former and new content of every file it changes in `.editor-trash/reimport/<id>/` for undo and redo (ADR-0513 to ADR-0515, ADR-0523). Nothing emptied that folder. The history is in memory only: closing the editor loses it, and loading a project clears it (`EditorHistoryService.ClearAll`), the Content Browser history included.

## Decision

- The editor deletes the copies when it exits, past the question that may cancel the exit, and when a project is loaded. Nothing is deleted when the editor starts: after an abrupt stop the copies are what the author has.
- An editor deletes only the copies of the replacements it made, which it knows in memory. Those of another editor open on the same project, and those left by an earlier one, stay.
- Copies that a message gave the author as the way back (a file that could not be put back, former files that could not be restored) are never deleted.
- Only `.editor-trash/reimport/<id>/` folders are touched: the files written there, then the folder when it is empty. A link on the way from `.editor-trash` to the folder stops the deletion. A file that cannot be deleted is logged and left; the exit goes on.
- A copy whose content changed since it was written is left, and so is every copy of a replacement whose exchange of files started and did not end.
- A project whose loading fails deletes nothing: the copies wait for the next load or the exit. When the former project had plugins, its history is already cleared as it closes, before the load that fails.

## Consequences

- Copies of crashed sessions accumulate until the author deletes them.
- The deletion has no setting.

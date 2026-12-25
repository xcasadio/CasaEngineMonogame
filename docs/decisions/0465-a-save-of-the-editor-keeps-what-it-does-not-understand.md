# ADR-0465: A save of the editor keeps what it does not understand

- **Status**: Proposed
- **Date**: 2026-12-25
- **Source**: this chantier: the OpenSpec change [`fix-editor-keeps-unknown-keys`](../../openspec/changes/fix-editor-keeps-unknown-keys/design.md), decisions 1 to 10.

## Context

- The editor writes an asset from its model in memory. A key that the loader does not know is not in the model, so the next save removes it from the file without a message. A trial on 2,164 files found this in all 18 formats tried, and in the asset catalog and the project file.
- Some data is already kept, by separate means: a component of unknown type (ADR-0119), the unknown fields of typed data (ADR-0388), the other keys of a screen whose attachments are edited (ADR-0435).
- [ADR-0134](0134-cutscene-assets-are-edited-in-the-editor-on-their-action-tree.md) chose the opposite for cutscenes: a save drops unknown keys, and is refused for an action of an unknown type. [ADR-0404](0404-a-spline-is-control-points-with-free-data-in-an-exact-file.md) records the loss of unknown keys for splines.
- Unity and Godot document that they keep the data of an object whose type is missing. Unreal documents that a removed field is ignored on load and is gone from the file saved afterwards. What Unity and Godot do with an unknown field of a known type was not verified.
- Undo recreates the model objects of several asset types from a JSON snapshot, so data attached to these objects would not survive an undo.

## Decision

- **A save keeps, in place, what the editor did not understand.** It compares the file on disk, what a save of that file would write without any edit, and the document to write. What is only in the file is kept. What the author changed or removed always wins.
- **A known value that the loader refused or rewrote keeps its text** until the author changes it.
- **Retired names do not come back.** A table gives the keys that were removed on purpose or renamed, with the object they belong to. Retiring a key of a format adds a line to it.
- **Kept data never changes what the engine reads.** The merged document is read again before it is written; data that would change the result is treated as a loss.
- **Data follows its element**, found by `id`, then by content, then by place. A copied entity or component carries it. A deleted element takes it away, and undoing the deletion brings it back.
- **Keys that a script does not write are kept and reported**, because the editor cannot save a change made to them.
- **A loss that cannot be avoided is said before writing**: a question names it, and without anyone in front of the screen the save is refused with an error.
- **One path for every format.** A table describes each format by its reader and its writer together. A general test adds an unknown key to every object of a sample of each format and fails if a save loses one.
- **Only the editor does this.** The loaders of the runtime keep nothing more, and a game pays nothing.

This changes earlier records:

- ADR-0134: "unknown keys dropped" no longer holds, and an action of an unknown type is written back as it is instead of refusing the save. The canonical form of known keys stays.
- ADR-0404: a save no longer loses the unknown keys of a spline.
- ADR-0388 is extended to every format. ADR-0119 is unchanged.

## Consequences

- A file written by a newer engine, a tool or a game keeps its data when an older editor saves it.
- A file without unknown data is saved with the same bytes as before, with one exception: a default value written explicitly, or a value the editor used to rewrite, now stays as it was. This was the case of 73 of the 2,164 files.
- A save reads the file and loads it again. The trial measured a few milliseconds for most files.
- A throwaway instance of a game script is created and loaded during a save, never initialized.
- The old keys of a game stay in its files until someone removes them. The log names those a script does not write.
- Deleting an element deletes its unknown data without a question; the log names it.
- JSON comments are still lost; the log says so.

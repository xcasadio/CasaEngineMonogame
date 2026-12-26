# ADR-0536: A script keeps the saved state it does not write

- **Status**: Proposed
- **Date**: 2026-12-26
- **Source**: this chantier: the OpenSpec change [`fix-editor-keeps-unknown-keys`](../../openspec/changes/fix-editor-keeps-unknown-keys/design.md), decisions 1 to 5; the author's choice of the short version, 2026-12-26.

## Context

- The editor creates the script of a world or an entity when it opens the world, gives it the loaded state, then saves only what `Save` writes. A script that reads a key and does not write it loses the key at the first save, and may not load again. The same serializer builds the Play copy and the copy used by a code reload, which fail too.
- Choosing another script class in the Inspector saved the state of the old class under the name of the new one.
- In the other files, a save drops any key the loader does not know, without a message. Trials on 2,165 files of 18 formats found no such key in an asset, and one in a sample project file.

## Decision

- **The saved state of a script is what `Save` writes, completed by the keys of the loaded state it did not write**, nested objects included. What the script writes wins. A list the script writes is not completed. The log names each such key once per session.
- **A state belongs to the class that saved it.** Another class neither receives it nor saves it. A class that cannot be found keeps its whole state, as before.
- **An exception in the `Save` of a script refuses the save** with an error that names the script.
- **Any other key that a save removes is named in the log when the code does not know its name.** A name is known when it is a string literal of the engine or of the editor services, or the name of a `[SerializedProperty]`. The save goes on: no question, no refusal, no merge.

Rejected:

- Merging every saved file with the one it replaces: it has to guess which list element is which, for a loss no asset file shows today.
- Comparing with the output of `Save` taken right after `Load`: it needs one more hook and one more call into the code of the game, and only changes the result for a script that writes a key under a condition and changes its own state while the world is open in the editor.
- Reporting every key that disappears: 96 of the 2,165 files would be reported for an explicit default or a converted name.

## Consequences

- A script without a `Save` loses nothing. Its old keys stay in the file until someone removes them; the log names them.
- A script class renamed in the code, then chosen again in the Inspector, starts without its state. Renaming `script_class_name` in the file keeps it.
- `Entity` and `World` remember the class of the loaded state. The runtime still saves nothing (ADR-0527).
- An unknown key whose name is used elsewhere in the engine disappears without a line. The log helps; it proves nothing.
- Two short lists have to be kept: the names removed on purpose, and the dictionaries whose keys the author chooses.
- [ADR-0134](0134-cutscene-assets-are-edited-in-the-editor-on-their-action-tree.md) is unchanged: a cutscene still drops unknown keys, and the log now names them.

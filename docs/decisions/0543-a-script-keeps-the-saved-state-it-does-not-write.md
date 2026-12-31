# ADR-0543: A script keeps the saved state it does not write

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: the OpenSpec change [`fix-editor-keeps-unknown-keys`](../../openspec/changes/archive/2026-12-31-fix-editor-keeps-unknown-keys/design.md), decisions 1 to 5; the author's choice of the short version, 2026-12-26.

## Context

- The editor creates the script of a world or an entity when it opens the world, gives it the loaded state, then saves only what `Save` writes. A script that reads a key and does not write it loses the key at the first save, and may not load again. The same serializer builds the Play copy and the copy used by a code reload, which fail too.
- Choosing another script class in the Inspector saved the state of the old class under the name of the new one.
- An entity and its copies share the loaded state, and the script was given that same node.

## Decision

- **The saved state of a script is what `Save` writes, completed by the keys of the loaded state it did not write**, nested objects included. What the script writes wins. The log names each such key once per session.
- **A list the script writes is not completed.** A key that no element has any more is not kept, and the log names it. A key lost in some of the elements is not named.
- **A state belongs to the class that saved it.** Another class neither receives it nor saves it. A class that cannot be found keeps its whole state, as before.
- **A script is given its own copy of the state**, so nothing it does to the node reaches the file or a copy of the entity.
- **An exception in the `Save` of a script refuses the save** with an error that names the script.

Rejected:

- Comparing with the output of `Save` taken right after `Load`: it needs one more hook and one more call into the code of the game, and only changes the result for a key the script stops writing while the world is open in the editor.
- Completing the first level only: a nested key the script does not write would be lost.

## Consequences

- A script without a `Save` loses nothing.
- An entry that a script removes from a dictionary it saves as an object comes back with the loaded value: nothing tells it from a key the script does not write. A script that needs to remove entries saves a list.
- An optional key that `Save` leaves out comes back too. A script always writes such a key, with its default value when there is nothing to save.
- After a key is renamed, both names stay in the file. The script reads the new name first, and someone removes the old key from the file; the log names it.
- A script class renamed in the code, then chosen again in the Inspector, starts without its state. Renaming `script_class_name` in the file keeps it.
- A game that replaces the script class of a loaded entity no longer gives the old state to the new script.
- `Entity` and `World` remember the class of the loaded state. The runtime still saves nothing (ADR-0527).

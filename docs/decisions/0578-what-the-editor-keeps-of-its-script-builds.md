# ADR-0578: What the editor keeps of its script builds, and how it knows they are current

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: `openspec/changes/repair-editor-script-builds/design.md` (D2, D3), approved by the author on 2026-12-31; the reuse of `EditorScratchFolder` was decided by the coordinator of the chantier during task 1.2

## Context

Each build of the gameplay scripts left a folder in `<project>/.casaeditor/script-build/`, and each load a copy of the assembly in `<temp>/casaeditor-scripts/`. Nothing removed them. A copy whose assembly is loaded is locked, and a second editor can be running.

Play decided whether to build by comparing the dates of the sources that exist with the date of the loaded assembly, so a deleted or renamed source was not seen.

`EditorScratchFolder`, which already holds the copies of the plugin modules (ADR-0406), marks a temporary folder with a file kept open: the next editor deletes the folders nobody holds.

## Decision

- After a successful build, the editor keeps that build folder and the folder of the loaded assembly. It deletes the older folders whose name is a date in the format it writes; a folder started after the build is left, and so is one whose build still runs: a build holds a marker file open in its folder, which the system deletes when the build ends. The marker is judged by opening it, not by its presence: one left by a power cut is held by nobody and does not keep its folder. A file in use is left, without error, and the other files of its folder are deleted.
- The copies of the script assembly go to an `EditorScratchFolder`, one per editor process. No process number is written in their names.
- The copies made before this decision have no marker. They are deleted when they are more than seven days old and look like one: a GUID name, no folder inside, only `.dll`, `.pdb` and `.deps.json` files.
- After a successful build (for plugins, once it is installed), the sorted list of the sources is written to `.casaeditor/script-build/<assembly name>.sources.txt`, with the date of the assembly it describes. Nothing is written beside the assembly, which a game ships with. The editor reads the list when it loads the assembly and keeps it in memory, as it keeps its date. The code is out of date when a source is newer than the loaded assembly, or when the sources differ from that list. An assembly without list for its date (built before, or by an IDE) is built again once.

## Consequences

- The disk no longer grows with each build. The copies of the current session stay until the next editor starts and loads scripts.
- A build of another editor that has ended and is not loaded yet can still be deleted, if it started before: the window is the time between the end of its build and the load.
- A second editor on the same project can lose an older build folder. It runs from its own copy, and builds by the other editor do not make its code out of date. For the modules of plugins, an editor still rebuilds when another one replaced the DLL: that comes from the date of the file, as before this decision.
- The list does not follow an assembly copied to another machine: that costs one build.
- Emptying the folders at startup was set aside: a second editor may be running.
- Unloading the assemblies is not guaranteed by this decision.

## Amendment (2027-01-02)

- The name of a build folder is the date of its start followed by eight hexadecimal characters, drawn again when a folder already has them (short, because build paths are already long): a date alone is shared by two builds of the same millisecond. The date still says which build is older; folders named by the date alone are cleaned as before. Two builds of the same date are both kept.
- A folder of a plugin build is named by the eight characters alone: its cleaning reads the marker, not the name.
- A build that ends without its assembly (failed, cancelled, interrupted by an exception) deletes its own folder at once. A file in use stays, for the cleaning of a later successful build.
- Source: the author agreed to cover the compilation of the game code; the coordinator asked for this change.

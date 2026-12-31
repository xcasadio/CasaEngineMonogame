# ADR-0389: Documentation categories, verification line and coverage tracker (amends ADR-0173)

- **Status**: Accepted
- **Date**: 2026-12-22
- **Source**: this chantier: `openspec/changes/retrodocument-engine-and-editor/design.md` (author decisions D6, D18, D22, D24, D25; proposals P2, P3, P5, P6, P8, P9, approved by the author on 2026-12-22)

## Context

[ADR-0173](0173-documentation-layout.md) lists the folders of `docs/`, asks for one `README.md` index per folder, splits folders by nature only, and gives each document of `docs/engine` and `docs/editor` a header block of four lines: `Status`, `Verified against`, `Summary`, `Code`.

The audit of 2026-12-22 (`docs/audits/retrodoc-audit.md`), measured at `a9ee85c17`, found the following.

- `docs/engine` and `docs/editor` hold 114 documents for 34 systems read in the code. Five systems have no document.
- Every document names a commit in `Verified against`, but none says how it was verified: code read, solution built, tests run, demo launched or editor tool handled.
- `docs/` has no folder for tutorials, for architecture documents or for screenshots, and no file says which system is documented and to which level.
- 36 documents are cited by code and 7 by a spec of `openspec/specs/`.
- `docs/editor/ui-screen-editor/` is a sub-folder by theme holding 7 files. ADR-0173 says themes are sections of the `README.md`, not sub-folders, and does not name this folder.

## Decision

This record amends ADR-0173 on six points and adds three rules. Everything else in ADR-0173 stays in force.

Amendments to ADR-0173:

1. **Three folders are added to the list of the folders of `docs/`**: `docs/architecture` (how a system is built, for contributors and AI agents), `docs/tutorials` (step by step examples on an existing demo or sample) and `docs/images` (screenshots). `docs/engine` holds the guides for the developers who make a game, `docs/editor` the guides of the editor tools. Each new folder has a `README.md` that cites each of its files.
2. **The header block is also required in `docs/architecture` and `docs/tutorials`**, not only in `docs/engine` and `docs/editor`.
3. **The header block has a fifth line, `Verification`**, placed after `Verified against`. It lists, separated by commas, the checks that were really done: `code` (code read), `build` (solution built), `tests` (tests of the system run), `demo` (demo or sample launched), `editor` (tool handled through the remote control or the automation). `manual check missing` is added when a point of the document could not be checked by any of these means; the document says which one in its limits. A check that was not done is never listed.
4. **`docs/images` has three sub-folders by nature of document**, `engine`, `editor` and `tutorials`. They hold image files only, named `<system slug>-<name>.png`, with no sub-folder per system. Their index is the table of `docs/images/README.md`, which gives for each screenshot the file, the sample that was copied, the launch command, the driving commands, the date and the commit, so that a screenshot can be taken again.
5. **The coverage tracker `docs/documentation-coverage.md` lives at the root of `docs/`**. It is a living file with one row per system: implementation state, state of the engine guide, of the editor guide, of the architecture document and of the tutorial, verification level, associated spec, PSX imitation mark, review audit, manual screenshots left to take, known limits.
6. **`docs/editor/ui-screen-editor/` is named as an existing exception that is kept**: it stays a sub-folder by theme. No other sub-folder by theme is created.

Added rules:

- **`Verified against` names a commit that exists**: the short SHA of `HEAD` when the document was verified, never the commit to come. When a later change modifies the code and its document in the same commit, the line reads `<parent sha> + this change`.
- **The existing documents keep their path**: none of the 114 documents of `docs/engine` and `docs/editor` is moved, merged or renamed. Each one receives a role (guide, linked page, architecture reference, reference, design notes, journal or note) and the new guides link to them.
- **The audits written by the retrodocumentation work are in French**: the initial audit, the review audit of each system and the two global reports. The guides, the architecture documents, the tutorials and the ADRs stay in English.

`Tools/check-docs.sh` follows these rules: its header check and its check of cited document paths cover the two new document folders, and a check of the `Verification` line is added behind an option until every document carries the line, then joins `--strict`.

## Consequences

- A reader knows from the header how far a document can be trusted, and the tracker says at any time which system is documented, verified, partial or missing.
- A document written or updated from now on must carry the `Verification` line; the existing ones receive it system by system, so the check of that line cannot be strict before the end of the work.
- Architecture references that already live in `docs/engine` and `docs/editor` stay there: `docs/architecture` only receives new files, and the architecture of one system may be read in two folders. The new document links to the old ones.
- `docs/images` is the only folder of `docs/` whose sub-folders have no `README.md` of their own; a screenshot that is not in the table of `docs/images/README.md` cannot be taken again.
- The exception of `docs/editor/ui-screen-editor/` is recorded, not extended: a new theme is a section of a `README.md`.
- French audits are an exception to the rule that the documents of `docs/` are in English (`AGENTS.md` §5); it is limited to the audits of this work.
- This record stays `Proposed` until the author has reviewed the final report of the work.

## Amendment of 2026-12-31: what the code does

- **Source**: the author's acceptance, on 2026-12-31, of a comparison of this record with the code.

- **Screenshot names.** The first part of `<slug>-<name>.png` is the slug of the system, or the name of the page that shows the image. The existing screenshots are not renamed.

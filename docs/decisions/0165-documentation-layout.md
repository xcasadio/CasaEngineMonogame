# ADR-0165: Documentation layout, one index per folder, finished plans kept as summaries

- **Status**: Proposed
- **Date**: 2026-11-30
- **Source**: this chantier: `docs/tasks/docs-restructure-tasks.md` (decisions D1 to D12, proposals P2 to P7, P10)

## Context

AI agents read the documents of the repository to find a fact, and pay for every line they read. At `98ac0f57` the documents lived in two trees, `docs/` and `ai-agent/`. Only three folders had an index, and the index of `ai-agent/` weighed 96 670 bytes for 200 lines. The plans of `ai-agent/tasks` and its archive held about 6 MB out of 8.6 MB, most of it the history of finished work. The engine and editor documents mixed what the code does with design notes and dated journals.

## Decision

- All documents live under `docs/`: `docs/engine`, `docs/editor`, `docs/decisions`, `docs/tasks`, `docs/tasks/archive`, `docs/audits`, and the plan template `docs/plan-template.md`. The `ai-agent/` folder no longer exists.
- Every folder of `docs/` has a `README.md` that cites each file of the folder on one short line. An agent reads the index, then one file.
- Folders are split by nature only. Themes are sections of the `README.md`, not sub-folders, and a document of `docs/engine`, `docs/editor` or `docs/decisions` keeps its path, because code comments cite these paths.
- There is no file size limit.
- A finished plan is replaced by a summary of about forty lines in `docs/tasks/archive/`: subject, dates, branch, merge commits, ADRs produced, result, remaining work and open points copied in full, and the `git show <sha>:<path>` command that returns the complete plan. Git keeps the history.
- A plan is finished only when a source says so and neither the plan nor its index row names remaining work. Otherwise it stays whole in `docs/tasks/`.
- A decision of a finished plan about architecture, an asset format, a public API or a backend that has no ADR receives one before the plan is reduced.
- Each document of `docs/engine` and `docs/editor` starts with a header block: `Status` (`Implemented`, `Partial`, `Design only`), `Verified against` (commit), `Summary`, `Code`. The document describes what the code contains; what the code does not contain moves to a sibling `<name>-design-notes.md` marked `Design only`.
- Audits of `docs/audits/` stay read-only, and an existing ADR is never rewritten. Replacing the path of a moved document is allowed in both.
- `bash Tools/check-docs.sh --strict` checks the layout: one `README.md` per folder, every file indexed, relative links, cited document paths, header blocks.

## Consequences

- An agent finds a document through at most two indexes, and a finished plan costs about forty lines instead of several hundred.
- The detail of a finished plan is no longer in the working tree: it is read with `git show`.
- Every new document must be added to the `README.md` of its folder, or the check fails.
- The submodule `MGUI` still cites `ai-agent/...` paths of this repository in its own documents; they are stale until fixed there.
- The user-level rules (`~/.claude`, `~/.codex`) name `docs/tasks/` as well, for every repository.

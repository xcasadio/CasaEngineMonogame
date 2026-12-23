# ADR-0413: A data-driven screen declares the parameters it is opened with

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/add-ui-screen-open-parameters/design.md` (decisions 1, 3, 4 and 7) and `proposal.md` (questions Q1 and Q2), approved by the author on 2026-12-23

The number is provisional: open branches also add records.

## Context

- A data-driven screen (ADR-0078) was the same each time it opened. Two screens that differ only by a title and a player setting, or by the way they arrive, needed two `.uiscreen` and two XAML files.
- The envelope is checked as a whole when the screen loads, and an error names the field. A free text inserted in the fields would escape that check.
- The same asset instance can serve two open screens.

## Decision

- **The screen declares its parameters** (`parameters`): a name, a closed list of at least two values, and a default. A value can name XAML elements (`markers`) that show for it only and keep their place when hidden. Free text was refused (Q1).
- **A closed list of fields takes a text per value**, written `{ "parameter", "values" }`: `default_focus`, `on_open_command`, the `setting` of `input_binding_rows` and of a selector, and the `target` of `reset_setting`. Every value has its text, and every text is checked at load, whatever value the screen was opened with.
- **The caller gives values**: `parameters` on the `open_screen` action and on the `OpenScreen` cutscene action. A parameter left out takes its default. A screen that gives a wrong name or value is refused when it loads itself; only the declaration of the other screen is read, so two screens can open each other. A cutscene checks when the action runs, and the play fails.
- **The values are fixed** before the open command and the first frame, and live in the screen, not in the asset.
- **`remember_state` keeps one state per set of values.**
- **`change_world` transmits nothing** (Q2). A world that starts with a screen in a given state opens it from its startup cutscene.

## Consequences

- A file without these fields reads, behaves and is written as before. The new members of `UIScreenActionContext` are optional: a host without them refuses at load only the screens that give parameters.
- A version of the engine from before this change refuses a file that uses the new form in one of the five fields.
- More fields can take the form later without breaking a file. Beyond a few variants, two screens stay easier to read.
- A wrong value in a cutscene shows only when the action runs. The cutscene editor offers the declared values.
- Reading the declaration of the target costs a load of its envelope when the caller loads. This cost was not measured.

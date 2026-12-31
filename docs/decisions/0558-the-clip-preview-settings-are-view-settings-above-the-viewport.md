# ADR-0558: The clip preview settings are view settings above the viewport

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: [edit-clip-events-on-timeline](../../openspec/changes/archive/2026-12-31-edit-clip-events-on-timeline/design.md) (D4, question Q2, answer of the author of 2026-12-31); amends [ADR-0315](0315-every-inspector-view-uses-the-inspector-control-and-the-editor-history.md)

## Context

The animation clip document showed Apply Root Motion and Blend Weight in a Playback category of the Inspector, and ADR-0315 recorded them in the editor history although nothing of them is saved. The document is going to edit the events of the clip: the Inspector will then show the selected event, and a history entry will mark the clip as modified.

## Decision

- Root Motion and Blend Weight are in the toolbar of the clip document, above its viewport, next to the Mode button. Blend Weight is shown in the blend mode only.
- They are view settings, like the loop and the speed of the playback bar (ADR-0550): not saved, not in the editor history, and they never mark the clip as modified.
- This replaces, for the animation clip preview, the part of ADR-0315 that recorded its playback settings in the history.

## Consequences

- The settings stay reachable while an event is selected, and they are set while looking at the character.
- Ctrl+Z no longer puts a preview setting back.
- The history of the clip document is left for the data of the clip.

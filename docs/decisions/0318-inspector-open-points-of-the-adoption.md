# ADR-0318: The open points of the inspector adoption

- **Status**: Accepted
- **Date**: 2026-12-13
- **Source**: this chantier: [inspector-open-points-tasks.md](../tasks/archive/inspector-open-points-tasks.md) (decisions D1, D3 to D7, answers of the author of 2026-12-13); follows [ADR-0315](0315-every-inspector-view-uses-the-inspector-control-and-the-editor-history.md); MGUI ADR-0046.

## Context

The adoption of the inspector control by every Inspector view (ADR-0315) left open points. A slider writes on every step of a drag, so one drag makes as many undo entries as steps. An optional cutscene number shows its default value while it is unset. The inspector settings are only saved by the entity panel's `Update`, and not when the editor closes. A write refused during Play logs nothing when the refusal happens before `EditorHistoryService.Execute`. The max distance of a sound has no way to come back to "no limit" (`float.MaxValue`), and saving the mixer rebuilds the sound inspector tree. The animation 2D history snapshots carry the modified flag, so undo then redo after a save leaves the document marked modified.

## Decision

- **Slider gesture.** `EditorHistoryService` has a gesture (`BeginGesture`, `EndGesture`). During a gesture the first `Execute` on a context opens a transaction there; `EndGesture` commits every transaction it opened, one entry per context. The editor slider opens the gesture when its thumb drag starts and closes it when the drag ends, when it is unbound, or when the button is released outside it. A click on the track stays a single write.
- **Optional cutscene numbers.** An optional cutscene property of kind Number, Integer or Byte shows empty while unset, through an editor-side optional number editor registered for `float?`, `int?` and `byte?`. Reset or an empty committed text clears it. Other optional kinds keep their display. The cutscene document commits the pending edit before it loads another asset.
- **Inspector settings.** `GameEditor.Update` saves the shared inspector settings after the same one-second delay, and `OnExiting` saves them once the close is accepted; the entity panel no longer saves them.
- **Refusal during Play.** An Inspector write refused because the history is suspended logs the same warning as `EditorHistoryService.Execute`, through `EditorHistoryService.RefuseWhileSuspended`. `DocumentInspectorHistory` is unchanged: it applies the change during Play without recording it and logs nothing.
- **Sound max distance.** A "No limit" check box is true when `MaxDistance == float.MaxValue`; checking writes `float.MaxValue`, unchecking writes 100000. The number is enabled only when the box is unchecked. Refreshing the bus choices refreshes the values without rebuilding the tree.
- **Animation 2D modified mark.** History snapshots no longer carry the modified flag; the panel's own flag only counts changes made outside the history, and the modified mark follows the editor dirty state.

## Consequences

- One drag, one undo entry, for every property that uses the editor slider (material, animation clip), without change to the callers.
- An unreadable number shows a message under its row (MGUI ADR-0046); an unset optional cutscene number is visibly unset.
- The inspector settings survive an editor session that never opens an entity panel, and a close within the delay.
- No asset format changes.
- Out of scope: +/- buttons on numbers, an empty display for other optional cutscene kinds, gestures for other controls (colour, vector drag), the play locks of the mixer and the cutscene timeline.

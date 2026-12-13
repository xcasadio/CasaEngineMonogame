# ADR-0314: The cutscene timeline has a row per role

- **Status**: Proposed
- **Date**: 2026-12-13
- **Source**: this chantier: `docs/tasks/cutscene-role-tracks-tasks.md` (decisions D1 to D6, choices P1 to P9 approved by the author on 2026-12-13)
- **Amends** (without rewriting them):
  - ADR-0141 P16, "No move of a clip from one row to another: the row comes from the entity of the action.", and its Deferred list ("moving a clip to another row, multiple selection").
  - ADR-0280 Resize (P1, P2, P3), "The bar of the main item of an action with a declared duration (the eight types above) is resized by its right edge only. [...] Measured bars [...] are not resized.", for `PlayClip` only; and P21, "Not done: changing row, [...] Multiple selection [...] will have their own plans".
  - ADR-0313 Preview, "When its world binds the cutscene, the preview plays it with those roles and parameters", for when the binding is resolved; and its Deferred list ("a timeline row per role"), done here.

## Context

Verified on `main` at `e53cec11e`:

- A timeline row of an entity action is keyed by the raw text of its `entity` field (`CutsceneTimelineProjection.Builder.Add`). An action on a role (`$self`, ADR-0302) gets an entity row named "$self", and a declared role that no action uses has no row. The projection does not receive the roles of the asset.
- A `PlayClip` bar has the length of its clip when `CutsceneClipDurations.Find` finds the clip on the entity of that name in the preview world; for a `$role` the lookup is skipped and the bar is measured by a play, or estimated at 1 s before.
- The preview resolves the binding of its demo world only when a play is launched (`CutscenePreviewSession`), so the timeline never sees it.
- Labels come from `CutsceneActionSummary.Describe`: "PlayClip  {entity}: {clip}", "Event  {Name}".
- A drag in the generic timeline control reads only the horizontal position and commits a new time (`TimelineViewport`, `TimelineControl.CommitDraggedItemTime`, which returns early on an unchanged time and validates against the item's own track). The control also serves the Animation2D editor.
- Only actions with a declared duration are resized; a `PlayClip` resize is refused (`CutsceneActionDuration`). Selection is a single item (`TimelineViewState.SelectedItemId`, one `SelectedAction` in the document). `Add here` does not read the row under the cursor.
- Engine editors show one track per bound object and clips at their length, named by their animation, and let a clip move from one track to another: the Timeline of Unity and the Sequencer of Unreal. The engine keeps its action tree as the saved model (ADR-0135, ADR-0141).

## Decision

- **The tree stays the model (D1).** The timeline is a projection of the action tree; the `.cutscene` format does not change. Every gesture writes existing fields (`entity`, `seconds` of an `At`, `speed`) through the existing commands, one history entry per gesture.
- **Role rows (D2, P1).** The projection receives the declared roles. There is one row per declared role, in declaration order, before the named entity rows, labelled by the role name ("self"), shown even when no action targets it. An action on an undeclared `$x` keeps its own row, labelled "$x (undeclared)".
- **Bound entity in the row (P2).** When the preview world binds the cutscene, a role row reads "self → Hero"; otherwise "self". A change of binding changes a row label, so the timeline is rebuilt (ADR-0310 rebuilds on a changed label).
- **Binding resolved with the world (P3).** The preview session resolves the binding of its demo world when its world is loaded or changes, not only when a play is launched, and keeps it. Its clip length lookup translates a `$role` into the bound entity, so every caller of the projection (the timeline and the document's placement) computes the same starts. Without a binding, a role clip keeps the measured or estimated duration.
- **Labels (D3, P4, P5).** A `PlayClip` bar is labelled by its clip alone; an `Event` marker by its event name alone, on the Flow row. Tooltips keep the full summary.
- **Changing row (D4, P6).** An action with an `entity` field (semantic `Entity`) dropped on another role row or named entity row has its `entity` set to `$role` or to the entity name, and its time placed by the same drop, in one composite command. A drop on a kind row (Flow, Screen, Audio...) or of an action with no `entity` field is refused, with a message in the diagnostics; `toward` does not change. The generic control lets a drag target another track only when an option is set: with it, a release on another track is committed even at an unchanged time, and validated against the target track; without it, nothing changes, for Animation2D included. An action that no drag places in time but that has an `entity` field changes row by a vertical drag with its time locked: the generic item says it can change track without moving in time (O4, answered by the author on 2026-12-13).
- **Clip resize changes speed (D5, P7).** The bar of every `PlayClip` that does not loop has a right edge (the flag depends on the type and `loop`, which are structure, not on the clip length, which is a time). On release the duration is aligned on the frame, then `speed` = (clip length − `start_seconds`) / duration; the release is refused when the clip length is unknown. A looping clip has no right edge.
- **Multiple selection (D6, P8).** Ctrl+click adds or removes an item; the Inspector shows the last clicked; the selection survives a rebuild while its actions exist. Dragging a selected item moves every selected item in time by the same offset, in one history entry: the targets are computed on one projection taken before the move, and the composite command is tried on the live tree outside the history (execute, project again with the same measures, undo). It is recorded only if every final start equals its start before plus the offset; otherwise it is refused with a message that names the action. With several items there is no change of row. Delete removes every selected action in one entry; an action inside a selected container goes with it. Multiple selection is an option of the generic control, off for Animation2D.
- **Add here on a row (D6, P9).** On a role or entity row, the created action has its `entity` set to `$role` or to the entity name when its type has that field. The catalogue already offers the gestures and `Event`: no new type.

## Consequences

- A cutscene with roles reads as in Unity or Unreal: one row per role, clips at their length and named, events named, and the bound entity in the row when the preview world binds the cutscene.
- Changing a role, a clip speed or a group of times is a mouse gesture with one undo step; the saved file is the same `.cutscene` as before.
- The generic timeline control gains two options, off by default; the Animation2D editor does not change.
- A binding edited in the Inspector of its component, without a reload of the preview world, updates the role rows at the next reload (as the binding of ADR-0313).
- Not done: changing the row of a group, resizing by the left edge or resizing a looping clip, rectangle and Shift selection, changing `toward` by mouse, property curves (R4).

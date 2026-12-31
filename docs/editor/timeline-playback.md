# Playback bar of the timelines

> **Status:** Implemented
> **Verified against:** `2a27c14d5` + this change
> **Verification:** code, build, tests, manual check missing
> **Summary:** The playback bar above a timeline and its keys (ADR-0550). Used by the 2D animation, the particles, the visual effects, the cutscenes and the skeletal clips.
> **Code:** `CasaEngine.Editor/Controls/Timeline/Playback/` (`ITimelineTransport`, `TimelineTransportBar`, `TimelineTransportCommands`, `TimelineViewportKey`), `CasaEngine.Editor/Controls/Timeline/TimelineControl.cs`, `CasaEngine.Editor/Controls/WorldViewportPanel.cs`

## What the bar holds

From left to right: **Start**, **Previous image**, **Play or Pause**, **Next image**, **End**, **Loop**, the current **time** (a field), its **unit** (`s` or `frames`, a button), the **duration**, the **speed** (x0.25, x0.5, x1, x2), then what one document adds, then the **state** and, during a long move, **Cancel seek**. When the panel is narrow the bar takes several lines.

- The buttons are greyed, and the state says why, when there is no document or its preview cannot be driven.
- A preview with no end shows no duration and greys **End**.
- Type a time, or an image number when the unit is `frames`, and press Enter: the preview goes there, within 0 and the end, and pauses. An unreadable value moves nothing. Escape puts the shown time back. Playback does not replace what is being typed.
- **Play** at the end starts again from 0.

## Keys

With the focus on the timeline: Space plays or pauses, Left and Right move one image, Home and End go to the bounds, Escape cancels a drag, then a move in progress. A text field keeps its keys. Clicking a button of the bar gives the focus back to the timeline, so Space does not press the button again.

With the focus on the preview view of a document (click it), Space plays or pauses too, and starts an ended preview again. It works with the timeline closed. The other keys stay with the camera. A text field, a menu or a dialog keeps its keys, and in Play mode the keys of the game view stay with the game.

## Limits

- In the timeline of a skeletal clip, a speaker button (the sound of the event sounds, off at opening) and **+ Event** sit in the bar, at the height of its buttons, and the other keys of the timeline edit the events: see [skeletal-animation-editor.md](skeletal-animation-editor.md).
- In the cutscene timeline, Alt with an arrow also moves the selected action, and **Loop** starts again a play that completes: see [cutscene-editor.md](cutscene-editor.md). **Play** on a paused cutscene never starts again from 0, since a play may go on past the duration the timeline knows.

# ADR-0550: One playback bar and one set of keys for every timeline

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: `openspec/changes/archive/2026-12-31-unify-timeline-transport/design.md` (D1 to D5 and D7), approved by the author on 2026-12-26 with the answers Q1 to Q6 of its proposal

## Context

Each editor document with a preview had its own playback buttons, at another place and with other keys: the cutscene above its viewport, the 2D animation in its timeline with other keys, the visual effect and the particles twice (viewport and timeline), the skeletal clip above the viewport with no timeline. `ITimelinePlaybackController` had one user and an empty `Update`.

## Decision

- One interface, `ITimelineTransport` (`CasaEngine.Editor/Controls/Timeline/Playback/`), gives a read-only state (availability, status, time, duration, length of an image, seek progress, loop, speed) and the requests (play or pause, start, seek, one image, cancel, loop, speed). Each document implements it with its own preview. `ITimelinePlaybackController` is removed.
- One control, `TimelineTransportBar`, above the ruler of the timeline, on the left: start, previous image, play or pause, next image, end, loop, time (editable), unit, duration, speed, state with a cancel button. It wraps when the width is missing and allocates nothing while nothing changes. Its buttons give the focus back to the timeline.
- No Stop and no Restart button: Start pauses at 0 (the cutscene also puts its preview world back).
- Loop and speed are view settings of the open document: not saved, not in the history. The speed multiplies the elapsed time given to the preview; the size of the simulation steps does not change. The speeds are x0.25, x0.5, x1 and x2 (`CutscenePreviewTransport.SupportedSpeeds`).
- The keys belong to the timeline (`TimelineControl`): Space, Home, End, Left, Right, and Escape during a move. In the viewport of a document, only Space is taken.
- The skeletal clip gets a read-only timeline: its duration and its events.

## Consequences

- A document with a preview only brings its transport; the buttons and the keys cannot differ.
- Particle speeds lose the range 0 to 3 of the former slider.
- A preview that is blocked (a missing resource) greys the whole bar, so there is no button left that checks the resources again: an edit of the document or **Reload** does.
- A preview with no end (looping particles) has no duration and no End.

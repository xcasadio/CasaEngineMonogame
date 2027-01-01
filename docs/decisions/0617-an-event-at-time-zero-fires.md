# ADR-0617: An animation event at 0 s fires

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: the author's correction of 2027-01-01 to the questions of the animation plans; replaces the author's answer of 2026-12-31 for the skeletal clips

## Context

An event fired when its time was after the start of a step and at or before its end, so an event at 0 s never fired: silent, in
2D and 3D, with its sound. The 2D branch `xcasadio/animation2d-event-at-zero` (`d74579341`) had a fix for the 2D player.

## Decision

An event at 0 s fires, with one rule for 2D and for skeletal clips.

- Forward: when the clip starts playing, then once at each new turn. The start is the first update that moves a skeletal clip, and
  the first update after a start or a restart of a 2D animation.
- Backward: each time the playback reaches the start, once per turn. Starting a backward playback does not fire it.
- Never twice for one passage. A pause and resume, a `Seek` and a stopped preview do not fire it.
- An event at 0 s and one at the duration each fire once per turn. Forward, the one at the duration comes first; backward, the one
  at 0 s.
- The layers follow the rule. A clip that starts while muted (weight 0) or as the target of a cross-fade owes no start event
  afterwards, like its other events.

The 2D fix of `d74579341` was taken over by hand, not merged.

## Consequences

- **Breaking for content** that has an event at 0 s: it now fires, sounds included.
- A one-shot clip faded in by a cross-fade still does not raise its start event.
- The skeletal clip editor no longer warns about a time of 0. A dragged, added or pasted event can be placed at 0 (decided
  2027-01-01); it used to stop at the first image (1/60 s) because such an event never fired. The Animation2D editor never had that
  limit.

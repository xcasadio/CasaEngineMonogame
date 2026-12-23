# ADR-0347: The dialogue box can follow a world point, with a tail

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: this chantier: [openspec/changes/add-world-anchored-dialogue-and-screen-input-policy](../../openspec/changes/add-world-anchored-dialogue-and-screen-input-policy/design.md), branch `chantier/world-dialogue-mesh-flipbook-bone-attachment` (Q1 to Q6 of `proposal.md` approved by the author with their recommendations on 2026-12-23), design decision 5 (Q3 (a)).

## Context

- `DialogueScreen` is between 320 and 720 pixels wide, centred and bottom-anchored, its height following its content (`OnWindowLoaded`, `ResizeToFitContent`).
- Its elements are looked up tolerantly by name, a missing one being simply not shown, so a replacement `.uiscreen` may leave any of them out.

How modern engines do it: Unity `Camera.WorldToScreenPoint` then a `RectTransform` placed with its `pivot`; Godot `Camera3D.unproject_position` and a `Control` placed in `_process`; Unreal `ProjectWorldToScreen`, or `UWidgetComponent` in `Screen` space. The side of a speech bubble tail is game data in these engines; none chooses it for the game.

## Decision

- `DialogueScreen.Anchor` (`DialogueAnchor`, null by default: the placement before this record): an entity plus a world offset (`DialogueAnchor.OnEntity`), or a fixed world point (`DialogueAnchor.AtPoint`), with an optional camera (the camera of the view of the screen otherwise, ADR-0346).
- Each update the window puts its `Pivot` (fractions of its size, `(0.5, 1)` by default: the middle of its bottom edge) on the projection of the point, then is kept inside the valid bounds of the desktop with `ScreenMargin` pixels (8 by default). A point that does not project keeps the last valid place of the pivot, even when the box changes size (a new line, an anchor set while the point is behind the camera). Placement and screen bounds use the size the box is drawn at, its layout size times the `Scale` of its markup.
- An anchored box is as wide as its full text, between `MinWidth` and `MaxWidth` (320 and 720 by default, in pixels of the box before the `Scale` of its markup), measured once per line.
- `TailSide` (`DialogueTailSide.None` by default, `Left`, `Right`) is chosen by the game (Q3 (a)). The markup may declare `imgTailLeft` and `imgTailRight`, looked up tolerantly; only the element of the chosen side is visible, a missing one is not shown and is no error. While the box is anchored and its point projects, the visible tail is moved along its row (left aligned, its left margin set) so that its tip stands under the projected point, within the width of the box, a box held at the edge of the screen included. Its tip is the lowest point of a `Polygon` or `Polyline`, the middle of any other element. Without an anchor, and for the hidden tail, the margin and alignment of the markup are given back. As in Unity, where a bubble's tail is a child `RectTransform` the game positions, the box keeps one rule: the tail points at the speaker.

## Consequences

- A game puts its line over the character who speaks and it follows them.
- No rule chooses the side or flips the box: that stays with the game.
- One box at a time, in screen space only; a bubble in 3D space is out of scope.

See also: ADR-0345, ADR-0346, ADR-0348.

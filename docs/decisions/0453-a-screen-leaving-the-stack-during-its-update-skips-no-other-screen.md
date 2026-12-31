# ADR-0453: A screen leaving the stack during its update skips no other screen

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: this chantier: OpenSpec change `openspec/changes/archive/2026-12-31-fix-screen-stack-removal-during-update/` (`design.md`, decisions 1 and 2), fix approved and launched by the author on 2026-12-23, branch `chantier/screen-stack-removal-during-update`; risk noted in `openspec/changes/add-world-anchored-dialogue-and-screen-input-policy/design.md`. Amends ADR-0082.

## Context

- `ScreenStack.Update` updated the screens by index and read the count of the list on every turn (`CasaEngine/Framework/UI/ScreenStack.cs:181-182` at `59e3f0065`). `Remove` and `Pop` take a screen off the list at once. A screen that left the stack during its own update shifted the screens above it down by one, and the loop stepped over the one that followed it for that frame. A screen that removed a screen below it did the same.
- `close_screen` removes its screen from inside that screen's update (`DataDrivenScreen.cs:1226-1227`, wired to `view.RemoveScreen` in `GameManager.cs:454`), and the animated dialogue box asks to close from its update.
- ADR-0082 records the skip as a known limit: a screen opened by `open_screen` in the same list as a `close_screen` got its first `Update` on the next frame, and a `close_screen` from a screen not at the top made the screen just above it skip one frame.
- A screen pushed during the loop is appended and reached on the same frame; `DataDrivenScreen` relies on it (`DataDrivenScreen.cs:441-445`).

## Decision

- The loop keeps its index in a field. Every removal goes through one private method; a removal at or below that index steps it back by one, so the screen that followed the removed one is updated on this frame. A removal above the index does not touch it: a screen removed before the loop reaches it is not updated. The index is reset in a `finally`; nothing is allocated.
- A removal stays immediate (`Hide`, windows off the desktop, `Top` and `Screens` up to date at once), and a screen pushed during the loop is still updated on the same frame.
- Rejected: iterating over a copy of the stack, which would stop updating a screen pushed during the loop on its frame and update a removed screen after its `Hide`; deferring the removals asked during the update to the end of the loop, as engines defer destructions asked during an update, because leaving the stack is not a destruction (the screen can be pushed again) and deferring would change what `Pop`, `Remove`, `Top` and `Screens` report during the loop.

## Consequences

- The two limits of ADR-0082 above are gone: the new screen of an `open_screen` and `close_screen` list gets its first `Update` on the frame of the action, in either order, and no screen above a closing one skips a frame. This record does not change when the new window is first drawn: the frame with neither window that ADR-0082 describes was not measured again.
- A screen removed and pushed again during the same loop is updated a second time on that frame, as before.
- `ScreenStack.NotifyScreenBounds` iterates the same way; a screen that removed itself in `OnScreenBoundsChanged` would still make the next one miss that call. No screen of the engine does so; not changed.
- A nested `ScreenStack.Update` of the same stack, which nothing in the engine does, is not supported.
- Tests: `CasaEngine.Tests/UI/ScreenStackUpdateTests.cs`.

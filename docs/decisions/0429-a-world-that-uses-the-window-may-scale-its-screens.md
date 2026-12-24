# ADR-0429: A world that uses the whole window may scale its screens

- **Status**: Proposed
- **Date**: 2026-12-24
- **Source**: the battle heads-up display of a consumer project (branch `xcasadio/window-world-ui-scale`); decided by the coordinating session under the autonomy mandate of 2026-12-23, to be confirmed by the author

## Context

- A world may declare `"virtual_resolution": { "mode": "Window" }` (ADR-0300 D1): it has no active virtual resolution and its view takes the whole window.
- The design resolution of the data-driven screens (ADR-0079) is read from the active virtual resolution, so it is null in such a world. A screen written at 320 x 240 is drawn there at scale 1, 320 x 240 pixels in a 960 x 720 window, while the same screen takes factor 3 in the other worlds of the project.
- Another project already uses the `Window` mode. A new default would change the size of its screens.

## Decision

- **D1. A key of the world.** `"virtual_resolution": { "mode": "Window", "scale_ui": true }`. The key is a JSON boolean, false when absent (`World.ScalesUIInWindow`). Any other type, or the key in another mode, fails at load, naming the world and the key: in the other modes `ScaleUI` comes from the project (ADR-0087).
- **D2. Only the screens change.** The view, the camera, the bands and the resize rules still read the active virtual resolution, which stays null. The screens take the project's (`WorldVirtualResolutionState.ForScreens`) at the largest whole factor that fits in the window, and follow its resizes. A screen with `fill_view` covers the whole window at that factor, without bands (ADR-0278).
- **D3. The project must have a design resolution.** Without a `VirtualResolution` with `ScaleUI`, the load of the world fails, naming the world and the key. The check runs when the game manages its own views; the editor, which ignores the block when it renders, still opens the world.
- **D4. The editor keeps the key.** `EditorEntityJsonSerializer` writes `scale_ui` when it is true and leaves it out otherwise, so existing worlds keep their file unchanged.

Alternatives not chosen: scaling the screens of every `Window` world, which changes existing projects; `NativeFit`, which scales the screens but adds bands around the scene.

## Consequences

- One set of screens can serve the menus and a full-window 3D world of the same project.
- A `.world` without the key is read, drawn and written as before.
- An engine without this record ignores the key silently: its screens are drawn at scale 1.

See also: ADR-0079, ADR-0087, ADR-0278, ADR-0300.

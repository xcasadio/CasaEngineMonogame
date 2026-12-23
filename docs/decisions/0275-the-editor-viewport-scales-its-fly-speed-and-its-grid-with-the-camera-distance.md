# ADR-0275: The editor viewport scales its fly speed and its grid with the camera distance

- **Status**: Proposed
- **Date**: 2026-12-01
- **Source**: this chantier: `docs/tasks/editor-camera-scale-tasks.md` (decisions D1 to D3, settled with the author on 2026-12-01; proposals P1 to P7, approved by the author on 2026-12-01), branch `chantier/editor-camera-scale`, based on `chantier/editor-hidden-entities-up-axis`. Follows ADR-0089 (the viewport camera navigation), ADR-0091 (the editor preferences file) and ADR-0273 (the up axis of the viewport).
- Renumbered from ADR-0172 on 2026-12-04 when origin/main was merged (its ADR-0172 is another decision)
- Amended on 2026-12-23, on a decision of the author: the grid (3D and 2D) and the axis triad are hidden during Play, pause included, and come back after Stop (commits bc14c0072 and 650e463a7). The rest of the decision is unchanged.

## Context

- In the navigation shared by the editor and the demos (`ViewportCameraNavigation`, ADR-0089), the wheel step and the pan are proportional to the distance to the pivot, but the fly speed (right button and keys) is a fixed number of units per second (10 by default, 0.1 to 1000). In a world with large units the fly is very slow, also right after a frame (F) on a large object.
- The 3D grid of the editor (`GridComponent`) has a fixed spacing of 1 over a square of 100 units centred on the world origin, so it is tiny in such a world and does not follow the camera.
- `WorldViewportPanel` also serves the asset previews (material, entity asset, cutscene, 2D animation), which apply the same preferences and draw the grid through the same method. In Play the view shows the camera of the game and the state of the editor controller is frozen. The front 2D previews derive their distance from the pixels per unit.

## Decision

- **The fly speed can follow the pivot distance (runtime).** `ViewportCameraNavigation.FlySpeedReferenceDistance` (float, 0 by default, a negative or NaN value is refused). When it is positive, the fly moves by `FlySpeed * (Distance / FlySpeedReferenceDistance)` per second. `FlySpeed`, its bounds and the adjustment by the wheel with the right button are unchanged. At 0 the behaviour is the previous one, so the demos and `ScriptArcBallCamera` are unchanged.
- **A preference sets it in the editor.** `camera_3d.fly_speed_follows_distance` (boolean, true by default, read tolerantly, written). True: the controller sets the reference distance to its starting distance (10), so at that distance the speed is the one of before. False: 0. A check box in the "Editor Preferences" panel, applied at once like the other settings.
- **The grid spacing follows the distance, by powers of 10.** Spacing = 10 to the power floor(log10(max(distance, 1) / 10)), at least 1: 1 up to a distance of 100, 10 up to 1000, 100 up to 10 000, and so on. It is computed by a loop over exact powers of 10, so the edges of a decade do not depend on a rounding of a logarithm. At the starting distance the grid is the one of before.
- **The grid follows the pivot.** The existing lines (spacing 1, from -50 to +50, built once per up axis) are drawn with a world matrix that is the scale of the spacing times a translation. The origin is the pivot projected on the horizontal plane of the up axis (Z = 0 for Z up, Y = 0 for Y up), rounded to the nearest multiple of 10 times the spacing (`MidpointRounding.AwayFromZero`), so that the major lines stay fixed in the world while the camera moves. No vertex array is added, and nothing is allocated per frame. The centre lines no longer mark the world axes once the origin moves; they already had the colour of the major lines.
- **Which views scale.** A pure function `GridComponent.ComputeGridPlacement(isPlayModeActive, usesFront2dCamera, usesCamera2d, distance, pivot, upAxis)` gives the spacing and the origin. In a front 2D view and in a 2D view the placement is the previous one (spacing 1 at the origin), and the function also returns it in Play, where no grid is drawn; every other view, previews of material and of entity asset included, scales and follows its camera. The entity asset preview frames its entity when it opens, so its grid and its fly speed follow the size of the entity from the start.
- **No grid and no axis triad during Play.** During Play, pause included, the view shows the game: it draws neither its grid (3D and 2D) nor its axis triad (`GridViewRules.ShouldDrawAxis`). Both come back after Stop, and the preference `viewport.show_grid` is not changed.
- **A button shows or hides the grid.** A toggle button "Grid" (`EditorIcons.Grid3x3`) in the toolbar of the main view, on by default, hides or shows the 3D and the 2D grid. The choice is kept in `viewport.show_grid` (boolean, true by default, read tolerantly, written). The rule `GridViewRules.ShouldDrawGrid(showGizmoToolbar, showGrid, isPlayModeActive)` is `!isPlayModeActive && (!showGizmoToolbar || showGrid)`: outside Play, a view without the toolbar (a preview) always draws its grid.

## Consequences

- After F on a large object, and in a world with large units, the fly is at the right scale at once, and the grid shows a spacing that fits the view and follows the camera. The wheel with the right button still adjusts the fine speed on top.
- Preference files stay compatible: the two new keys are additive and a missing key takes its default.
- Not done: a world scale (units per metre) declared by the world or the project, an acceleration of the fly while a key is held, a speed multiplier in the toolbar, clipping planes, a spacing for the 2D grid (in pixels) and a "Grid" button in the asset previews.
- The spacing changes by a factor 10 at each decade of distance, with no fade between two spacings. The major lines at 10 times the spacing stay in the world while the camera moves.
- The grid has a finite extent (100 spacings across), so at a large distance, or at a grazing angle, it can end in the view. This was not measured.
- The status stays Proposed until the author has looked at the fly after F on a large object, at the grid in a large world and in the previews, and at the "Grid" button and the preference check box in the editor.

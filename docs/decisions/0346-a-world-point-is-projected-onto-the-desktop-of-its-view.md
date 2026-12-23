# ADR-0346: A world point is projected onto the desktop of its view

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: this chantier: [openspec/changes/add-world-anchored-dialogue-and-screen-input-policy](../../openspec/changes/add-world-anchored-dialogue-and-screen-input-policy/design.md), branch `chantier/world-dialogue-mesh-flipbook-bone-attachment` (Q1 to Q6 of `proposal.md` approved by the author with their recommendations on 2026-12-23), design decision 4.

## Context

- The desktop of a view is the rectangle of that view, local: `ViewRenderHost.GetBounds` gives `(0, 0, width, height)` of `surface.ViewportRect`, and the 3D of the view is drawn into that same rectangle with `camera.ViewMatrix` and `camera.ProjectionMatrix` (`RenderPipeline`, `RenderFrameFactory`). No scale is applied to the desktop. In every virtual resolution mode the desktop and the 3D share that rectangle (ADR-0087, ADR-0300, ADR-0333).
- `PerspectiveCameraComponent.PictureOffset` and `PictureScale` are in its projection matrix.
- `CameraComponent.Viewport` carries the near and far planes in `MinDepth` and `MaxDepth`, so it is not a 0..1 viewport.
- Nothing gives a screen the place of a world point: `UIRoot` does not know its view.

How modern engines do it: Unity `Camera.WorldToScreenPoint`; Godot `Camera3D.unproject_position` (and `is_position_behind`); Unreal `UGameplayStatics::ProjectWorldToScreen`, which returns false behind the camera. Common: one call of the camera, a screen position or none.

## Decision

- `UIWorldProjection` (`CasaEngine/Framework/UI/`), static, allocation-free: `TryProject(Matrix view, Matrix projection, Rectangle uiBounds, Vector3 worldPoint, out Vector2 uiPosition)` and `TryProject(CameraComponent camera, Rectangle uiBounds, Vector3 worldPoint, out Vector2 uiPosition)`. Position = `uiBounds.X + (ndc.x + 1) / 2 * width`, `uiBounds.Y + (1 - ndc.y) / 2 * height`, from `clip = (point, 1) * view * projection`.
- It answers false when the point is behind the camera (`clip.w <= 0`) or outside its near and far planes (`ndc.z` outside `[0, 1]`).
- `UIRoot.View` gives the render view that shows a UI root (set by the game when it creates the root of a view), so a screen can use the camera of its view by default; a game may pass another camera.

## Consequences

- Any screen can put a label over a world object, the way `UWidgetComponent` in screen space does.
- A desktop that a future change scales or offsets from its view would need that change to update this conversion.

See also: ADR-0347.

# ADR-0411: Every screen can follow the design scale of its view

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: this chantier: [openspec/changes/add-dialogue-continue-and-code-screen-ui-scale](../../openspec/changes/add-dialogue-continue-and-code-screen-ui-scale/design.md), branch `chantier/dialogue-continue-and-ui-scale` (O1 to O9 of `design.md` approved by the author with their recommendations on 2026-12-23), design decisions 5 and 6. Accepted by the author on 2026-12-23 after the demo captures ("recette ok echelle ui").

## Context

- `ScaleUI` gives a design resolution (`GameManager.DesignResolutionOf`) that only reached a `DataDrivenScreen`, through its action context; it sets `MGWindow.Scale` to the whole factor of `VirtualResolutionLayout.Compute` on its desktop bounds and multiplies its position (ADR-0079). ADR-0079 left `XamlUIScreenBase` and its subclasses unchanged.
- In the modes whose target has the presented size (`NativeFit`, `LayeredIntegerFit`, ADR-0300, ADR-0333), the desktop is in native pixels: a screen written in code, the dialogue box included, was drawn at scale 1 next to a scene drawn at k.
- `MGDesktop.EffectiveDpiScale` is not a drawing transform: it feeds the responsive layout factors of elements, which are not whole.

How modern engines do it:

- Unity [Canvas Scaler](https://docs.unity3d.com/Packages/com.unity.ugui@1.0/manual/script-CanvasScaler.html): "This scaling affects everything under the Canvas, including font sizes and image borders"; Scale With Screen Size works from a reference resolution.
- Godot [Multiple resolutions](https://docs.godotengine.org/en/stable/tutorials/rendering/multiple_resolutions.html): the integer scale mode rounds the factor down to a whole number; `content_scale_factor` adds a factor on top of the stretch.
- Common: the scale belongs to the canvas or the window and reaches every piece of UI; it is recomputed when the window changes size.

## Decision

- `ScreenStack.DesignResolution` holds the view's design resolution; `UIRoot` sets it from the active virtual resolution of the game, at construction and every frame (null without `ScaleUI`, and in the editor).
- `XamlUIScreenBase` computes `DesignScale` (k, 1 without a design resolution) at build and whenever `ScreenStack.NotifyScreenBounds` brings other bounds or another resolution, frozen screens included, in the update only.
- A screen chooses to follow it by overriding `FollowsDesignScale` (false by default, O7 (a)): its window is then drawn at `MarkupScale * k` (O8 (a)), and its `Left`/`Top`, read as design pixels at build, are multiplied by k, as for a data-driven screen; a window placed by alignment is refused. `PlaceAtDesignScale` can be overridden by a screen that places itself.
- `DataDrivenScreen` keeps its own code and source (its context), with no change of behaviour.
- `DialogueScreen` follows the scale: its widths, top and bottom margins, unanchored place, pivot, tail and animation are in pixels of the box (design pixels times the markup scale), drawn at `MarkupScale * k`; the margin of an anchored box to the edges of the screen (`ScreenMargin`) is in design pixels, `ScreenMargin * k`, as it ignored the markup scale before; it lays itself out again when the bounds or k change.

## Consequences

- A screen written in code matches the scene of a pixel-art view; existing screens are unchanged unless they opt in.
- The unanchored dialogue box now accounts for the scale it is drawn at, markup scale included, and follows a resize of the view; at scale 1 its place is the one it had.
- A whole-desktop transform (O4 (b)) is not done: each screen scales its window. A screen that opts in and places children in screen pixels must convert them itself.

See also: ADR-0048, ADR-0079, ADR-0300, ADR-0333, ADR-0393, ADR-0410.

# Screen transitions (ADR-0456, ADR-0542)

> **Status:** Implemented
> **Verified against:** the commit that adds ADR-0542
> **Verification:** code, build, tests, demo build
> **Summary:** `ScreenTransitionService` and `ScreenTransitionComponent` draw a full-screen transition described by data: blocks that gather, fall or shrink, shaken or stretched lines, a window that opens or closes.
> **Code:** `CasaEngine/Framework/Rendering/ScreenTransitions/`, `CasaEngine/Framework/Application/Components/ScreenTransitionComponent.cs`

A screen transition covers the whole active view, interface included. **Engine = mechanism, game = policy**: the game chooses the transition, owns the clock
and pushes the moment to show; the engine draws that moment.

| Data | What is seen | Image |
|---|---|---|
| `BlockTransition` + `GatherMotion` | Blocks of the picture fly to one point and shrink on the way (cut, not scaled) | kept image |
| `BlockTransition` + `FallMotion` | Blocks jump a little, then fall out of the view | kept image |
| `BlockTransition` + `ShrinkMotion` | Blocks stay in place and shrink to their own centre (cut, not scaled) | kept image |
| `LineShakeTransition` | The lines of the picture shake sideways, more and more | kept image |
| `LineStretchTransition` | The picture is stretched downwards: a front climbs from the bottom, and everything under it repeats its line | kept image |
| `WindowTransition` | The scene is seen through a rectangle that grows (arrival) or shrinks (departure) | live view |

Sizes and speeds are parts of the view, times are seconds: the same data works at any resolution. `BackdropFrom` and `BackdropTo` give the opaque colour that
the blocks uncover, or that surrounds the window; `BackdropSeconds` gives the change its own length. Fades of colour stay the work of [the screen veil](screen-effects.md).

`BlockOrder` gives which blocks leave first: `CentreFirst`, `EdgesFirst`, or `AlternatingColumns` (from both sides to the centre, one column upwards and the next one
downwards; `ColumnSpreadSeconds` is the delay of the centre, `StartSpreadSeconds` the time along a column). `StartDelaySeconds` keeps the whole picture first.

## Example

```csharp
private static readonly BlockTransition Leave = new()
{
    Seconds = 1.8f, Columns = 20, Rows = 15, Order = BlockOrder.CentreFirst, StartSpreadSeconds = 0.6f, StartJitterSeconds = 0.4f,
    TrailSeconds = 0.5f, BackdropFrom = Color.SkyBlue, BackdropTo = Color.White,
    Motion = new GatherMotion { MinSeconds = 0.4f, MaxSeconds = 0.8f, Scatter = 1f },
};

// RetainLastFrame has been on since the world was installed. At the start:
game.FrozenFrameComponent.Service.RequestCapture();
game.FrozenFrameComponent.Service.ShowBase();

// At each step of the logic of the game:
game.ScreenTransitionComponent.Service.Show(Leave, elapsedSeconds, seed);

// Once the new world is ready:
game.ScreenTransitionComponent.Service.Clear();
game.FrozenFrameComponent.Service.Release();
```

## Rules

- **The image** of the transitions that need one is the one of [the frozen frame](frozen-frame.md): the game requests it and releases it. Without an image the
  live view stays shown; a `BlockTransition` that has ended shows its backdrop in any case.
- **The end**: nothing stops by itself. After `Seconds` the last state stays until `Clear`, across a change of world.
- **The length** of a `BlockTransition` has to hold the last flight: `StartSpreadSeconds + StartJitterSeconds + MaxSeconds` for a gathering. A block still in
  flight at `Seconds` disappears.
- **Refused data**: a negative delay or length throws when the record is made. `Show` throws for a new transition whose delays, shrinking or climb do not fit in `Seconds`,
  and for a `ColumnSpreadSeconds` with another order than `AlternatingColumns`.
- **The random choices** come from the seed: the same seed gives the same picture at each moment.
- **Draw order** (post-UI overlays): a transition made of the kept image is above the frozen frame (-100) and below the veil (0), which colours it (`PostUIOverlayOrder.ScreenTransition`, -50). A window is above the veil, which colours the view inside only (`PostUIOverlayOrder.ScreenTransitionFrame`, 50).

## Limits

- One transition at a time, over the active view only.
- The transitions made of the kept image do not work where [the frozen frame](frozen-frame.md) has no image: the editor, a view drawn into a target, a view without colour clear, the first frame and the frame of a resize. The live view stays shown, then, for a `BlockTransition` that has ended, its backdrop alone. A `WindowTransition` needs no image.
- A trail redraws the past places of the blocks every 0.04 s: 20 x 15 blocks and 0.5 s of trail cost up to 13 passes of 300 sprites and as many full-screen fades.
- `LineStretchTransition` goes downwards only.
- Tests: `CasaEngine.Tests/Rendering/ScreenTransitions` (geometry without a device, pixels on a real device). Demo: "Screen transition demo".

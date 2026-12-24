# ADR-0455: An upright free quad shows the texel of each PSX pixel, and no quad leaves its window

- **Status**: Accepted
- **Date**: 2026-12-24
- **Source**: defects R2 and R3 of the parent repository (`ai-agent/tasks/recette-effets-tasks.md`): lines between the images of an explosion and in the middle of a dome, seen by the author in the game. Amends ADR-0068.

## Context

- ADR-0068 draws a free quad at the resolution of the screen: at the factor k, each screen pixel takes the texel of its own point.
- A large image is made of several quads that touch or overlap. Their data is drawn for the PS1, which reads one point per PS1 pixel. Between two of these points the images do not have to join.
- First case: the halves of a dome overlap and end with transparent columns. One takes over from the other between the PS1 pixels 160 and 161. At the factor 4, the point 160.875 falls on the transparent columns of both: a vertical line of one screen pixel shows the background.
- Second case: a quad larger than its window has screen pixels after its last PS1 point. Their coordinate runs past the last texel of the window by up to half a texel, into the neighbour in the texture: a line at the joint.

## Decision

- **Upright quads** (rectangles whose edges are parallel to the axes) choose their texel at the PS1 pixel that holds the screen pixel, counted from the top-left corner of the quad. `SpriteRendererComponent` gives the shader the texel of that corner and its change for one PS1 pixel, so the choice does not depend on the derivatives.
- **The other quads** (turned, sheared, arbitrary) keep the rule of ADR-0068, and so their smooth edges.
- **Every quad** keeps the chosen texel inside its window: `clamp(floor(t), first, last)`. A mirrored axis names its window one texel back (ADR-0068), so its bounds start one texel later.

## Consequences

- An upright quad shows the picture of the PS1 pixels enlarged: quads that join on the PS1 join on the screen. At a whole factor, with its corners on whole PS1 pixels, it is exactly the picture of the factor 1, and a quad drawn at its own size does not change, with the exception of the quarter turns below.
- At a factor that is not a whole number, or with corners between two PS1 pixels, a quad drawn at its own size does not keep the texel choice of ADR-0068: part of its screen pixels show the neighbouring texel, a shift of at most one screen pixel.
- A quarter turn with an axis of the texture running up or left is the exception. The producer of ADR-0068 names a window one texel back from the first and third corners of the data (X1 > X2, Y1 > Y3), so it does not step such a window back, and the PS1 then reads the texel just past the window on that axis. The clamp keeps the quad inside its window and shows the last column or row of it twice, at every factor, the factor 1 and the own size included. Keeping the PS1 texel and never leaving the window cannot both hold there: the window wins.
- A scaled upright quad loses the texel edges on quarters of a PS1 pixel that ADR-0068 gave it: its texels are whole PS1 pixels, as on the console.
- From an enlargement of 2, the PS1 itself could show the texel next to the window. The clamp hides it, on purpose.
- Two turned quads that join on the PS1 may still leave a thin gap.
- The shader has new parameters: a project that carries its own compiled copy has to compile it again with the engine.
- `PsxQuadGpuTests` reads the pixels of a real device: the picture of the factor 1 at the factors 3 and 4, no texel outside the window, no background between joined quads.

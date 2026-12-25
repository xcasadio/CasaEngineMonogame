# ADR-0518: The seen side of a double-sided skinned face comes from its geometry

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: study of double-sided lighting (option C2), approved by the author

## Context

`skinEffect.fx` flips the normal of a double-sided mesh on its back face, in the four lit techniques (Blinn-Phong and PBR, linear blend and dual quaternion). It told the back face by `VFACE`.

On the MonoGame DesktopGL backend (3.8.5.1), `RasterizerState.CullNone` only disables culling: the front face convention of OpenGL stays as the last culling state set it, and MonoGame sets it the other way round for a render target and for the back buffer. `VFACE` therefore depended on what had been drawn before the mesh, and a face seen by the camera could get the ambient light only.

## Decision

The pixel shader reads the seen side from the surface it is drawing: the cross product of the screen derivatives of the world position, oriented by the handedness of the screen derivatives of the clip position, compared with the interpolated normal. No state of the `GraphicsDevice` is added.

Alternatives rejected:

- Applying `CullCounterClockwise` before each double-sided draw: relies on an internal behaviour of MonoGame, stays wrong under a mirrored world scale, and leaves every other caller order dependent.
- A shader constant holding the winding: MonoGame does not expose the winding in effect.
- Turning the normal towards the camera: differs from the true face on silhouettes with smoothed normals.
- Two passes with opposite culling: doubles the draws.

## Consequences

- The lighting of a double-sided face no longer depends on the previous draw, the kind of render target, an orthographic projection or a mirrored world scale.
- The face follows the geometry and the vertex normal, not the order of the vertices: reversing the indices of a mesh without changing its normals changes nothing.
- A camera whose view matrix is mirrored (negative determinant) would invert the test. The engine has no such camera.
- A few more instructions per pixel on double-sided meshes. Measured on one GPU with a pixel-bound load, the median frame time rose by about 1.5 % (Blinn-Phong) and 11 % (PBR), with noisy runs.
- The four colour reference images of the dissolve shader test held the flipped image and were recorded again.

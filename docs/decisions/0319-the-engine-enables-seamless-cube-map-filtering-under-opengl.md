# ADR-0319: The engine enables seamless cube map filtering under OpenGL

- **Status**: Proposed
- **Date**: 2026-11-23
- **Source**: this chantier: the author's request of 2026-11-23 in a consuming project's repository (lines of pixels along the edges of the race sky cube in the game captures), first fixed in the game, then moved into the engine on the author's answer
- Renumbered from ADR-0157 on 2026-12-14 when origin/main was merged (its ADR-0157 is another decision)

## Context

- The engine runs on MonoGame DesktopGL (OpenGL). MonoGame never enables `GL_TEXTURE_CUBE_MAP_SEAMLESS`, so each cube face is filtered as a separate 2D texture and its edge texels follow the wrap mode of the texture. Direct3D 10 and later always filter cube maps across their faces.
- In the consuming project the race sky cube is also the cars' reflection cube. The reflection draws leave it bound to another texture slot with a `LinearWrap` sampler state. Under OpenGL, MonoGame writes a sampler state into the texture object (`SamplerStateCollection.PlatformSetSamplers`, one slot after the other, cached in `Texture.glLastSamplerState`), so the Wrap state of that slot overwrote the Clamp set on the sky's slot. Measured in the game's reference captures: `PointClamp` and `LinearClamp` on the sky draw gave the same pixels; the edge texels of the side faces blended with their own bottom edge, a dotted line of ground-coloured pixels along the edges between the top face and the side faces.
- `SkyCubemapRenderer` sets `SamplerState.LinearClamp` for the same reason, and is exposed to the same overwrite when its cube is bound to another slot.

## Decision

- `CasaEngineGame.Initialize` calls `OpenGlSeamlessCubeMaps.Enable()` (internal, `CasaEngine/Framework/Rendering`) first, while the device and its context exist: MonoGame creates the device before `Initialize`, and the editor's hosted game receives the device of the editor.
- `Enable` calls `glEnable(GL_TEXTURE_CUBE_MAP_SEAMLESS)` from `opengl32.dll` (the engine targets Windows) and checks it with `glIsEnabled`. When the context does not support it, or the entry point cannot be found, it writes a warning at load time and the engine runs as before.

## Consequences

- Every cube map sampled in the context is filtered across its faces, whatever the wrap mode left in the texture: the skies (`SkyCubemapRenderer`, a game's own sky pipeline) and the reflections. Images that show cube map edges change by a few pixels along those edges.
- It is a state of the OpenGL context, set once; nothing in the engine disables it. A game that creates its own context outside `CasaEngineGame` must call `Enable` itself.
- A GPU test checks that the state is on after the call in the context of the test device. The visual check is the consuming project's reference capture of the sky corners: about 390 wrong pixels per corner view before, none after.
- Bound to Windows by `opengl32.dll`, like the engine's target framework. A port to another platform would load `glEnable` through `SDL_GL_GetProcAddress`.

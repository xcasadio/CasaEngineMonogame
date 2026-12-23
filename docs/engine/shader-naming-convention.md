# Shader Naming Convention

> **Status:** Implemented
> **Verified against:** `b254d97dd`
> **Verification:** code, build, tests
> **Summary:** Naming rules for engine shaders (material-facing, debug, 2D utility, includes) and the names the shipping content list `CasaEngine/Content/Content.mgcb` follows today.
> **Code:** `CasaEngine/Content/Shaders/`, `CasaEngine/Content/Content.mgcb`, `BuiltInShaderCatalog`

This convention keeps material shaders, debug utilities, 2D/blit shaders, and shared includes clearly separated in CasaEngineMonogame.

## Categories

| Category | Naming rule | Current examples | Notes |
| --- | --- | --- | --- |
| Material-facing shaders | PascalCase semantic name | `LitForward.fx`, `UnlitTexture.fx`, `skinEffect.fx` | Use names that describe the rendering role, not legacy engine analogies. |
| Debug/utility shaders | `Debug` prefix + explicit role | `DebugPrimitiveColor.fx`, `DebugSolidColor.fx` | Shared colored-primitive helpers stay outside the material architecture. |
| 2D/blit utility shaders | PascalCase role name | `SpriteBatch.fx`, `TexturedPrimitive.fx` | Name the rendering function directly rather than the historical file casing. |
| Shared includes | `.fxh` + semantic role | `Macros.fxh`, `Lighting.fxh`, `Structures.fxh` | Favor role-driven names; broader include renames can happen separately when churn is justified. |
| Legacy/archived shaders | remove from shipping content when unused | none in `CasaEngine/Content/Shaders` (`axisComponent.fx` and `simple.fx` are not in `Content.mgcb`) | Do not keep dead utility shaders in MGCB unless a compatibility need is explicit. |

Decisions: see [ADR-0010](../decisions/0010-shader-naming-convention.md).

## Current state

- The static lit effect is `LitForward.fx`, a name distinct from MonoGame `BasicEffect`.
- The 2D utility shader is `SpriteBatch.fx`, cased like the other utility effects.
- `TexturedPrimitive.fx` follows the 2D/blit rule rather than the `Debug` prefix: it is a shipping UI and particle rendering path, not a tooling helper.
- `skinEffect.fx` keeps a lower-case first letter: it is the one material-facing shader that does not follow the PascalCase rule.
- Other effects of `Content.mgcb` follow the same rules: `LitPbr.fx`, `ShadowDepth.fx`, `SceneDepth.fx`, `SkyCubemap.fx`, `LegacySkyCube.fx`, `PsxQuad.fx`, `ScreenTexelSprite.fx`, `ScreenTransitionMask.fx`, `Tonemap.fx`, `Bloom.fx`, `Fxaa.fx`, `Ssao.fx`, `IblConvolution.fx`.

## Practical rules

1. Introduce new material shaders with a semantic PascalCase name tied to the render family or pass.
2. Introduce new debug shaders with the `Debug` prefix only when they are renderer/tooling helpers rather than materials.
3. Prefer removing dead shader assets from MGCB over keeping ambiguous legacy names around.
4. Only rename shared include files when the benefit exceeds the churn across all consumers.

# Environment System V1

> **Status:** Implemented
> **Verified against:** `5dce7cc7`
> **Summary:** Per-world environment (`WorldEnvironmentSettings`), its per-view resolution with an optional override, the shader bindings, the editor authoring and the `EnvironmentShowcaseDemo`; also lists the environment sources and the limits that remain for `lit-diffuse`.
> **Code:** `CasaEngine/Framework/Rendering/Environment/` (`WorldEnvironmentSettings`, `EnvironmentResolver`, `EnvironmentShaderBinder`), `CasaEngine.Demos/Demos/EnvironmentShowcaseDemo.cs`

## Vue d'ensemble

Le systeme d'environnement fournit un environnement global par world, avec une resolution par vue et un override optionnel pour les previews editor.

Source principale:
- `World.EnvironmentSettings` (`WorldEnvironmentSettings`)

Resolution runtime:
- `EnvironmentResolver.Resolve(RenderView view)`
- priorite: `view.EnvironmentOverride` -> `view.World.EnvironmentSettings`; les valeurs absentes retombent sur le comportement historique (`EnvironmentBackgroundMode.LegacyClearColor`, ambient `EnvironmentResolver.LegacyAmbientColor`)

Bindings shader:
- `EnvironmentShaderBinder` (`Bind`, `BindImageBasedLighting`)
- `Lighting.fxh`
- `LitForward.fx`, `LitPbr.fx`, `skinEffect.fx`

## Environnement global du world

Le world expose `WorldEnvironmentSettings` comme source d'authoring et de runtime.

Parametres (cles JSON de `WorldEnvironmentSettings.Save`):
- `type` (`EnvironmentType`: `None`, `Cubemap`, `PanoramaHdr`, `Procedural`, `PhysicalAtmosphere`)
- `background_mode` (`LegacyClearColor`, `SolidColor`, `Environment`) et `background_color` (fallback)
- `environment_asset_id` (`EnvironmentAsset`)
- `panorama_asset_id`, `panorama_cubemap_size`
- `procedural_sky`, `physical_atmosphere`
- `background_cubemap_asset_id`, `specular_cubemap_asset_id`
- `ambient_color`, `ambient_intensity`, `specular_intensity`
- `ambient_source` (ecrit seulement si different de `Auto`, voir `lit-ambient-and-ambient-source.md`)
- `shadows` (voir `shadow-settings.md`)
- `color_pipeline` (omis tant que tous les champs ont leur valeur par defaut, voir `color-pipeline.md`)
- `fog` (omis tant que tous les champs ont leur valeur par defaut, voir `fog.md`)
- `depth_warp` (omis tant que tous les champs ont leur valeur par defaut, voir `depth-warp.md`)

Les cubemaps peuvent aussi etre des `TextureCube` runtime affectees directement (`BackgroundCubemap`, `SpecularEnvironmentCubemap`).

Le runtime resout ces donnees depuis les ids d'assets (`EnvironmentAsset`, `TextureCube`), depuis un panorama (`PanoramaEnvironmentGenerator`, un `.hdr` donne une cube lineaire), ou depuis un producteur procedural (`ProceduralSkyEnvironmentGenerator`, `PhysicalAtmosphereEnvironmentGenerator`). Les reflection probes du world (`World.ReflectionProbes`, `ReflectionProbe`) sont selectionnees et melangees par `ReflectionProbeResolver` a chaque appel, sans cache.

Le resultat est stocke sous forme de `ResolvedEnvironmentSettings` et mis en cache par vue via `ResolvedEnvironmentCache`.

## Overrides par vue

Chaque `RenderView` peut definir `EnvironmentOverride`.

Usage actuel:
- le viewport world principal de l'editor suit l'environnement du world courant
- les previews (material, modele, particules, clip d'animation, entite) utilisent un override dedie pour ne pas heriter visuellement de l'environnement du world principal

Implementation concrete:
- `PreviewEnvironmentFactory.CreateNeutralPreview(...)`
- `WorldViewportPanel.SetEnvironmentOverride(...)`
- `GameEditor.GetOrCreateMaterialViewportPanel(...)` (`CasaEngine.Editor/GameEditor.cs`)

## Authoring editor

L'editor supporte:
- selection du `WorldRoot` dans la hierarchie (`EditorSelectionKind.WorldRoot`)
- inspecteur world (`EntityDetailsPanel`) pour les parametres d'environnement
  (dont les sections `Fog` et `Depth Warp`, voir `fog.md` et `depth-warp.md`)
- undo/redo et dirty state via l'historique editor world
- persistance des parametres dans le serializer du world editor

## Demo de validation

`EnvironmentShowcaseDemo` (titre `Environment showcase`, `CasaEngine.Demos/Demos/EnvironmentShowcaseDemo.cs`) fournit un cas de validation minimal dans `CasaEngine.Demos`.

Objectif:
- montrer qu'un cubemap global peut piloter la contribution ambient/specular
- montrer que le fond visible peut etre bascule independamment du lighting

Controles (actions de `demos-input.buttonsMapping`):
- `B` (`Environment.Background`) : fond cubemap <-> fond couleur unie
- `E` (`Environment.Cubemap`) : change de preset de cubemap
- `L` (`Environment.Lighting`) : active/coupe la contribution ambient/specular de l'environnement

## Limites pour `lit-diffuse`

- Le diffuse environment de `LitForward.fx` echantillonne directement le cubemap global par normale monde (`Lighting.fxh`, `SAMPLE_CUBEMAP(EnvironmentCubeTexture, normalize(worldNormal))`), sans convolution.
- Le specular environment de `LitForward.fx` echantillonne le cubemap global selon le vecteur de reflexion (`SampleEnvironmentReflection`), mele aux cubes bruts des deux probes locales retenues, sans prefiltrage par roughness.
- L'environnement alimente l'ambient et le specular globaux ; la lumiere directe forward vient des lumieres collectees du world via `LightingContext` et `ForwardLightBinder`.
- Les materials `lit-pbr` (et les techniques PBR de `skinEffect.fx`) utilisent en plus la convolution IBL (irradiance, atlas de roughness, table BRDF, generes une fois par cube source, `IblCubeGenerator`, `IblCache`), le pipeline de couleur lineaire (`color-pipeline.md`) et les probes prefiltrees ; voir `pbr-rendering.md` (ADR-0110).

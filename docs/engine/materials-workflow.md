# Material Workflow

> **Status:** Implemented
> **Verified against:** `5dce7cc7`
> **Summary:** How a `.material` asset becomes a drawn material: authoring types, compilation, render-state and shader resolution, per-object overrides, hot reload, and the `MaterialDemo` check.
> **Code:** `CasaEngine/Framework/Materials/`, `CasaEngine/Framework/Rendering/Shaders/`, `CasaEngine/Framework/Rendering/Draw/`, `CasaEngine.Demos/Demos/MaterialDemo.cs`

Ce document decrit le workflow des materials dans CasaEngineMonogame, de l'asset authoring au draw.

## Principes

- La source de verite authoring est `MaterialAsset` + `MaterialDefinition`; le runtime ne maintient pas de chemin legacy material/shader parallele.
- `CompiledMaterial` est la representation compilee partagee entre cache, inspection runtime et draw path (etats de rendu, features et shader effectif via `RenderItem.CompiledMaterial`) ; le binding des parametres au draw reste porte par `MaterialBase` (voir `materials-sources-of-truth.md`).
- Les renderers runtime CasaEngine n'instancient pas `Microsoft.Xna.Framework.Graphics.BasicEffect` (aucune reference dans le code); les besoins debug/outillage passent par des effects CasaEngine explicites.
- Le pipeline forward utilise un plafond fixe de 8 directional lights avec `ActiveDirectionalLightCount`, compatible MonoGame/mgfxc.
- Les shaders utilitaires actifs sont separes de l'architecture material et documentes a part via l'inventaire des effects et la convention de nommage.

## Pieces du pipeline

- `MaterialDefinition` / `MaterialPropertyDefinition`
  - definissent le schema d'un type de material: cles, types, valeurs par defaut, metadata editoriales et flags.
- `MaterialAsset`
  - represente l'asset editable `.material`.
  - stocke `DefinitionId`, l'heritage (`ParentMaterialAssetId`), les valeurs persistantes et les hints de render state (`Queue`, blend/depth/rasterizer/sampler, transparence).
- `CompiledMaterial`
  - snapshot runtime compile contenant le shader effectif, les features materials, les valeurs compilees, les textures resolues et les etats GPU prets a l'emploi.
  - utile pour le cache, l'inspection et le hot reload.
- `MaterialBase` et ses derives (`LitDiffuseMaterial`, `UnlitTextureMaterial`)
  - objets runtime bindables par le renderer.
  - ils poussent les parametres shader dans `Bind(...)` et, si necessaire, choisissent une technique dans `SelectTechnique(...)`.
- `MaterialInstanceData`
  - overrides authoring par objet / par slot.
  - persiste des `MaterialValue` types sans dupliquer l'asset material.
- `MaterialPropertyBlock`
  - overrides runtime appliques juste avant le draw.
  - reserve aux modifications locales qui ne doivent pas reconfigurer le pipeline.

## Flux authoring vers rendu

1. Un `MaterialAsset` est charge depuis le content system.
2. `MaterialCompiler` resolve:
   - la definition,
   - les valeurs locales + heritage parent,
   - les textures,
   - les valeurs non-texture compilees.
3. `MaterialRenderStateResolver` centralise la traduction authoring -> etats runtime:
   - queue opaque / alpha-test / transparent,
   - blend state,
   - depth state,
   - transparence derivee des proprietes (`alpha`, alpha du tint, alpha du diffuse, etc.).
4. `MaterialCompiler` produit:
   - un `CompiledMaterial`,
   - un `MaterialBase` runtime concret.
5. `MaterialRuntimeResolver` charge le runtime material via `MaterialCache` quand il est disponible.
6. Au draw:
   - `RenderFeatureResolver` combine structure du material et capacites du mesh,
   - `EffectiveShaderResolver` choisit le shader effectif,
  - `ShaderVariantLibrary` route vers la permutation canonique,
  - la policy canonique couvre explicitement les dimensions draw-path stables (`BasColorTexture`, `AlphaTest`, `Transparent`, `Skinned`, `VertexColor`, `Instanced`),
  - les variantes material-specifiques (`NormalMap`, `Reflection`, specialisation `OneLight`) restent sous le controle explicite du material quand elles ne sont pas partagees par toutes les familles de shaders,
   - le renderer applique les render states,
   - `MaterialBase.Bind(...)` pousse les parametres,
   - le `MaterialPropertyBlock` est applique en dernier pour les overrides par instance.

## Draw order

`StaticMeshRendererComponent.Flush` sorts its items by a 64-bit `SortKey` (queue, then shader, material and mesh for the opaque and alpha-test queues; queue, then reversed distance, shader, material and mesh for the transparent ones), then by `RenderItem.SubmissionIndex`, the rank in which the item was added (ADR-0125). The order is therefore fully determined by what is submitted and in which order: the sort is not stable, but equal keys cannot tie. The material and mesh parts of the key are ids given by order of first appearance in the frame (`RenderItemOrder`), not identity hashes or the random `MaterialBase.Id` of a generated material, so two runs that submit the same things in the same order draw in the same order.

### Background mesh layer

On a Static Model or Skinned Mesh component, open **Properties > Rendering** in the Inspector. **Render Layer** switches between **Default** and **Background** immediately, without reimporting the model. **Background Priority** is a signed 32-bit integer used only in **Background**; higher priorities draw later. Both fields support undo and redo. Generated static submeshes follow their owner rather than exposing separate settings, and neither shared models nor materials are modified.

In `.world` and `.entity` files, an omitted `render_layer` means `Default`. If supplied, it must be `"default"` or `"background"`. The editor writes `"render_layer": "background"` for the opt-in and adds `background_priority` only when it is nonzero; an omitted priority is `0`.

Each background priority group keeps its own depth for opaque and cutout geometry. The renderer resets depth between groups and before normal geometry, preserving colour and stencil. A view must have a depth attachment and must not require preserving its previous depth. Background meshes do not contribute to scene depth or dynamic shadows. Depth-tested effects, including projected subtractive discs, still test foreground depth but no longer test against the background floor.

The editor's 3D grid draws over background meshes, but nearer `Default` opaque meshes still hide it. The 2D grid is unchanged. Viewport picking still uses the nearest eligible bounding box on the CPU: a nearer backdrop can win a click even where an actor appears in front of it. Select the actor in the hierarchy when the backdrop overlaps it. See [ADR-0367](../decisions/0367-background-mesh-render-layer.md).

## Overrides par objet

- `StaticModelComponent` persiste les `MaterialSlotOverride` par slot.
- Un slot override peut:
  - remplacer le material asset du slot,
  - ajouter un `MaterialInstanceData` pour des variations locales.
- `StaticModelMaterialResolver` et `StaticModelComponent` resolvent ces overrides vers:
  - un material runtime par slot,
  - un `MaterialPropertyBlock` par slot.
- `MaterialInstancePropertyBlockMapper` ne mappe que les overrides sûrs:
  - `diffuse_color`, `specular_color`, `specular_power` pour `lit-diffuse`,
  - `tint_color` et `alpha` pour `unlit-texture`, quand le chemin unlit le permet (`alpha` n'est applique que si `CanApplyUnlitAlphaOverride` l'accepte),
  - `base_color`, `metallic`, `roughness`, `emissive_color`, `clear_coat`, `clear_coat_roughness` pour `lit-pbr`.
  - Les mappers sont enregistres par id de definition (`RegisterOverrideMapper`) ; une definition sans mapper ne produit aucun override.
- Regle importante:
  - un override par instance ne doit pas muter les defaults de l'asset ni changer implicitement la queue, le blend state ou la permutation shader du material source.

## Editeur, preview et hot reload

- `MaterialAssetInspectorPanel` genere l'UI de proprietes depuis `MaterialDefinitionEditorRegistry`.
- `MaterialPreviewViewport` compile directement le `MaterialAsset` courant avec `MaterialCompiler` et l'affiche sur sphere / cube / plane.
- Dans le runtime principal, `CasaEngineGame.ReloadMaterialAsset(Guid)` fait quatre choses:
  - met a jour `MaterialDependencyIndex` puis calcule l'ensemble des assets material affectes (asset modifie + enfants qui heritent de lui),
  - invalide `MaterialCache` pour tous les materials affectes,
  - met a jour ou invalide `MaterialAuthoringAssetCache` pour garder une source authoring coherente pendant le refresh,
  - appelle `RefreshResolvedMaterials(...)` sur les `StaticModelComponent` deja charges puis invalide toutes les `RenderView` pour forcer un redraw.
- Consequence pratique:
  - la preview editeur est isolee et immediate,
  - les vues runtime repassent par le cache, le refresh des modeles charges et l'ensemble des materials affectes plutot que par un chemin ad hoc fragile.

## Notes de compatibilite pipeline

- Transparence:
  - la queue pilote le routage opaque / transparent.
  - les proprietes marquees `AffectsTransparency` peuvent faire basculer automatiquement vers le pipeline transparent quand l'asset reste sur les defaults.
- Alpha-test:
  - `alpha_cutoff` est une propriete material explicite.
  - le clipping n'est actif que quand le material est route dans `RenderQueue.AlphaTest`.
- Normal map:
  - la simple presence d'une normal map dans le material ne suffit pas.
  - le mesh doit fournir un layout tangent-compatible pour que `RenderFeatureResolver` conserve `ShaderFeature.NormalMap`.
  - cette regle vit dans `RenderFeatureResolver.AdjustToMesh`, utilisee pour un material compile (a partir de `CompiledMaterial.Features`) comme pour un material construit en code ; `RenderItem.Features` porte le resultat.
- Reflexion (`lit-diffuse`):
  - `reflection_texture` (cubemap `.dds`) ou `use_scene_reflection_cube` (cubemap speculaire de l'environnement du monde) choisissent les techniques `*_Reflection` de `LitForward.fx`.
  - `reflection_add_amount` (1), `reflection_multiply_base` (1) et `reflection_multiply_factor` (0) dosent la reflexion ajoutee et multipliee ; ces valeurs par defaut sont celles du runtime, un `.material` qui ne les ecrit pas garde son rendu.
- Lighting forward:
  - `LightingContext` expose un plafond fixe de 8 directional lights pour rester compatible avec MonoGame/mgfxc.
  - `ActiveDirectionalLightCount` pilote le sous-ensemble actif sans reconfigurer les shaders ni les materials (`LightingContext.ClampActiveDirectionalLightCount`, `ForwardLightBinder`).
- Pas de chemin legacy:
  - le runtime ne contient pas d'ancien type `Material` ni d'adaptateur de compatibilite legacy.
  - les utilitaires runtime/debug n'utilisent pas `BasicEffect` MonoGame; ils passent par `DebugPrimitiveColor.fx`, `DebugSolidColor.fx`, `SpriteBatch.fx` ou `TexturedPrimitive.fx` selon le besoin.
  - `TexturedPrimitive.fx` couvre le cas `VertexPositionColorTexture` (position + couleur de vertex + texture) que les autres utilitaires ne traitaient pas.

## Validation manuelle de reference

Build minimal:

```powershell
dotnet build CasaEngine.Editor.MonoGame.sln -c Debug --no-restore
dotnet build CasaEngine.Demos/CasaEngine.Demos.csproj -c Debug --no-restore
```

Lancer directement `MaterialDemo`:

```powershell
Set-Location CasaEngine.Demos
$env:CASAENGINE_START_DEMO = 'Material system demo'
dotnet run --project CasaEngine.Demos.csproj -c Debug --no-build
```

Points a verifier dans `MaterialDemo`:

1. Les spheres partagent bien le meme material de base et changent de tint via `MaterialPropertyBlock`.
2. Le panneau `AlphaTest` a une silhouette decoupee et n'apparait pas comme un simple rectangle transparent.
3. Le cube `Glass` passe dans la queue transparente et reste visible.
4. Le `NormalMapBox` montre une reponse lumineuse differente du simple checker albedo.
5. La touche `T` (action `Material.Tint`, `demos-input.buttonsMapping`) fait defiler les teintes par instance des spheres.

Nettoyage optionnel:

```powershell
Remove-Item Env:CASAENGINE_START_DEMO
```

## lit-pbr material

The `lit-pbr` material (`LitPbrMaterial`, ADR-0109) complements `lit-diffuse` without replacing it: same `MaterialAsset` to `MaterialCompiler` to `CompiledMaterial` chain, but the `LitPbr` family resolves the `LitPbr` shader and the material names its own technique (`LitPbr[_NormalMap][_AlphaTest|_Transparent]`). Eighteen keys (two of them the clear coat, ADR-0115, two the detail texture, ADR-0117, one the shadowed emissive, ADR-0126, one the flat ambient of the material, ADR-0154), six per-instance overrides (`base_color`, `metallic`, `roughness`, `emissive_color`, `clear_coat`, `clear_coat_roughness`), glTF import as `lit-pbr` on request through the API (ADR-0112). Details, IBL and limits: `docs/engine/pbr-rendering.md`.

## Documents associes

- `docs/engine/effect-file-inventory.md` pour la cartographie effect -> consumers et la separation material/debug.
- `docs/engine/shader-naming-convention.md` pour la convention de nommage appliquee aux shaders actifs et aux shaders archives.
- `docs/tasks/shader-source-hot-reload-tasks.md` pour le backlog du hot reload des sources `.fx` / `.fxh`.
- `docs/engine/pbr-rendering.md` for PBR rendering (`lit-pbr`, IBL, bloom, limits).
- `docs/engine/material-depth-bias.md` for the depth bias of a material (`depth_bias`, `slope_scale_depth_bias`, ADR-0329).

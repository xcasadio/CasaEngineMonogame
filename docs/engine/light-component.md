# LightComponent

> **Status:** Implemented
> **Verified against:** `5dce7cc7`
> **Summary:** `LightComponent` authors directional, point and spot lights for the forward renderer, with the shadow flags of lights and rendered components and the single directional shadow map the pipeline supports.
> **Code:** `CasaEngine/Framework/Scene/Entities/Components/LightComponent.cs`, `IRenderLightSource`, `WorldLightCollector`, `LightingContext`, `ForwardLightBinder`, `ShadowPass`

`LightComponent` est le composant d'auteuring des lumieres de scene pour le rendu forward.

## Authoring

- Ajouter `Light` depuis `Add Component` dans l'editeur.
- `Type` expose les trois modes supportes: `Directional`, `Point`, `Spot`.
- `Directional` et `Spot` utilisent l'orientation du composant pour leur direction.
- `Point` et `Spot` utilisent la position du composant.
- Regler `Color`, `SpecularColor` et `Intensity` pour tous les types.
- Regler `Range` pour `Point` et `Spot` (defaut 10 ; un `Point` ou `Spot` de `Range` 0 n'est pas ajoute au contexte de lumiere).
- Regler `InnerConeAngleDegrees` (defaut 20) et `OuterConeAngleDegrees` (defaut 35, borne a 89) pour `Spot` ; l'angle interieur est borne a l'angle exterieur.
- Une lumiere d'`Intensity` 0 (defaut 1) n'est pas ajoutee au contexte de lumiere.
- Regler `CastShadows` pour indiquer si la lumiere doit produire une shadow map runtime.
- `CastShadows` est `false` par defaut sur `LightComponent` pour preserver la compatibilite des scenes existantes et eviter un cout GPU surprise.

## Flags shadows des composants rendus

- Les composants derives de `PrimitiveComponent` exposent `CastShadows` et `ReceiveShadows`.
- `StaticModelComponent` et `SkinnedMeshComponent` sauvegardent et restaurent ces deux flags via la serialisation editeur/runtime.
- Les deux flags valent `true` par defaut cote composants rendus, ce qui conserve le comportement historique si aucune scene ne les surcharge.

## Regle effective composant + material

Le rendu applique la regle suivante avant chaque draw call :

```text
effectiveCastShadows = component.CastShadows && material.CastShadows
effectiveReceiveShadows = component.ReceiveShadows && material.ReceiveShadows
```

Cela permet de desactiver le casting ou la reception soit au niveau instance, soit au niveau material, sans casser le reste du pipeline.

## Serialisation et runtime

- Le composant est sauvegarde par `EditorEntityJsonSerializer` dans les worlds / entities.
- Le chargement runtime passe par `LightComponent.Load(JObject)`.
- Quand le world est selectionne dans l'editeur, le panneau de details du world (`EntityDetailsPanel`, section `Directional Shadows (V1)`) expose les reglages de scene `Shadows` ; ils sont decrits dans [shadow-settings.md](shadow-settings.md).
- Le JSON du composant utilise les cles `light_type`, `color`, `specular_color`, `intensity`, `range`, `inner_cone_angle_degrees`, `outer_cone_angle_degrees`, `cast_shadows`.
- Le `RenderPipeline` ne depend pas directement de `LightComponent`.
- La collecte runtime passe par `IRenderLightSource` puis `WorldLightCollector`.
- `LightingContext` transporte uniquement les lumieres visibles; le binding GPU forward passe par `ForwardLightBinder`.

## Limites du workflow shadows

- Le pipeline forward supporte une shadow map directional : celle de la premiere lumiere directionnelle active dont `CastShadows` vaut `true` (`ShadowPass`), si `Shadows.Enabled` est vrai.
- La shadow map directional suit la camera par pas entiers de texel (`ShadowPass.BuildDirectionalShadowViewProjection`) : les bords des ombres statiques ne rampent pas quand la camera bouge. L'ombre d'un objet en mouvement change toujours de texel avec lui.
- La shadow map stocke la profondeur en `SurfaceFormat.Single` pour eviter la quantification 8 bits visible sous forme de bandes d'auto-ombrage; le fallback `Color` ne doit servir qu'aux materiels qui ne supportent pas ce format.
- Les materials lit forward et les meshes skinnes peuvent recevoir cette shadow map si leurs flags effectifs l'autorisent.
- Par defaut (`ShadowMode.OccludeDirectLight`), l'ambient global et l'environnement ne sont pas shadowes ; seule la lumiere directe directional est attenuee (voir [shadow-settings.md](shadow-settings.md) pour `MultiplyLitColor`).
- `CastShadows` des lumieres `Point` et `Spot` est porte par `PointLight` / `SpotLight` mais `ShadowPass` ne rend pas de shadow map pour elles : aucune ombre point ou spot.
- Les casters d'une queue transparente sont ignores par la passe d'ombre.

## Validation rapide

- Build runtime: `dotnet build .\CasaEngine.MonoGame.sln -nologo -p:WarningLevel=0`
- Build editor: `dotnet build .\CasaEngine.Editor\CasaEngine.Editor.csproj -t:Compile -nologo -p:WarningLevel=0`
- Build demos: `dotnet build .\CasaEngine.Demos\CasaEngine.Demos.csproj -nologo -p:WarningLevel=0`

Validation statique dediee :

```powershell
Push-Location .\CasaEngine.Demos
try {
    $env:CASAENGINE_START_DEMO = 'Static shadow validation demo'
    $env:CASAENGINE_CAPTURE_SCREENSHOT_PATH = 'artifacts/validation/static-shadow-validation-demo.png'
    $env:CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS = '2000'
    dotnet run --project .\CasaEngine.Demos.csproj --no-build
}
finally {
    Pop-Location
}
```

Validation skinned :

```powershell
Push-Location .\CasaEngine.Demos
try {
    $env:CASAENGINE_START_DEMO = 'Skinned mesh demo'
    $env:CASAENGINE_CAPTURE_SCREENSHOT_PATH = 'artifacts/validation/skinned-shadow-demo.png'
    $env:CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS = '2000'
    dotnet run --project .\CasaEngine.Demos.csproj --no-build
}
finally {
    Pop-Location
}
```

Les captures automatisees produites par ces commandes sont stockees dans `CasaEngine.Demos/artifacts/validation/static-shadow-validation-demo.png` et `CasaEngine.Demos/artifacts/validation/skinned-shadow-demo.png`.
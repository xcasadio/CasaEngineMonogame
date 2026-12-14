# Render Stats Demo Workflow

> **Status:** Implemented
> **Verified against:** `5dce7cc7`
> **Summary:** Manual checklist that validates the per-view `RenderStats` shown by `DebugOverlay` with `SplitScreenDemo` and `ViewManagerSandbox`, including build and launch commands.
> **Code:** `CasaEngine/Framework/Rendering/RenderStats.cs`, `CasaEngine/Framework/Rendering/DebugOverlay.cs`, `CasaEngine.Demos/Demos/SplitScreenDemo.cs`, `CasaEngine.Demos/Demos/ViewManagerSandbox.cs`

Ce document decrit le workflow de validation de reference pour les `RenderStats` affichees dans `DebugOverlay`.

## Demos de reference

- `SplitScreenDemo` : verification rapide de l'overlay par vue sur deux viewports backbuffer.
- `ViewManagerSandbox` : verification des overlays avec ajout/retrait de vues et changement de `UpdateMode`.

## Build minimal

```powershell
dotnet build CasaEngine.Editor.MonoGame.sln -c Debug --no-restore
dotnet build CasaEngine.Demos/CasaEngine.Demos.csproj -c Debug --no-restore
```

Le premier build valide le moteur principal. Le second est necessaire quand le harness de demos evolue.

## Lancer directement une demo cible

La variable d'environnement `CASAENGINE_START_DEMO` accepte soit :

- un titre ou un fragment de titre, insensible a la casse (a preferer : le titre est stable)
- un index numerique dans la liste `_demos` de `DemosGame` (instable : c'est la place de la demo dans le parcours du menu, ADR-0090)

Exemple PowerShell pour lancer directement `SplitScreenDemo` :

```powershell
Set-Location CasaEngine.Demos
$env:CASAENGINE_START_DEMO = 'Split-screen demo (2 views)'
dotnet run --project CasaEngine.Demos.csproj -c Debug --no-build
```

Exemple avec un fragment de titre :

```powershell
Set-Location CasaEngine.Demos
$env:CASAENGINE_START_DEMO = 'Split-screen'
dotnet run --project CasaEngine.Demos.csproj -c Debug --no-build
```

Nettoyage optionnel apres fermeture :

```powershell
Remove-Item Env:CASAENGINE_START_DEMO
```

## Checklist SplitScreenDemo

Attendus minimaux :

1. Le titre de fenetre devient `Split-screen demo (2 views)`.
2. Les deux moities de l'ecran affichent chacune un `DebugOverlay` en haut a gauche de leur viewport.
3. Chaque overlay affiche `Cam:`, `Draws`, `FX`, `Tex`, `State`, `O`, `T` (champs `DrawCalls`, `EffectBinds`, `TextureBinds`, `StateChanges`, `OpaqueItems`, `TransparentItems` de `RenderStats`), puis d'autres lignes de `DebugOverlay`.
4. La vue gauche affiche `View 1 (stats heavy)` et la vue droite `View 2 (stats light)`.
5. Les positions camera affichees dans `Cam:` different entre la vue gauche et la vue droite.
6. Les compteurs `Draws` et `O` de la vue gauche sont strictement superieurs a ceux de la vue droite.
7. Le compteur `T` de la vue gauche est strictement positif alors que la vue droite reste sur un cas plus leger sans transparence visible.

## Checklist ViewManagerSandbox

Lancement direct :

```powershell
Set-Location CasaEngine.Demos
$env:CASAENGINE_START_DEMO = 'ViewManager v2 Sandbox'
dotnet run --project CasaEngine.Demos.csproj -c Debug --no-build
```

Controles utiles :

- `F5` : toggle du debug overlay sur la vue 1
- `F6..F9` : cycle `UpdateMode` des vues 1 a 4
- `Tab` : ajoute une vue (jusqu'a 4)
- `Backspace` : retire la derniere vue
- `Space` : invalide les vues `OnDemand`

Points a verifier :

1. `F5` affiche ou masque l'overlay sans decalage hors viewport.
2. `Tab` et `Backspace` changent le nombre de vues sans fuite evidente du `RenderTargetPool`.
3. `F6..F9` modifie les modes affiches et permet de verifier que les stats restent bien scopees par vue.
4. `Space` force le rafraichissement des vues `OnDemand` et les overlays se mettent a jour ensuite.

## Notes d'interpretation

- Les stats sont stockees par `RenderView` et remises a zero (`RenderStats.Reset`) au debut de chaque rendu de vue par `RenderPipeline`.
- `Draws` (`DrawCalls`) compte les draws executes par la vue (passes de rendu, `ShadowPass`, `SceneDepthPass`).
- `Tex` (`TextureBinds`) compte les affectations de textures envoyees aux shaders (materials, `MaterialPropertyBlock`, renderer de particules).
- `O` et `T` comptent les items opaques et transparents routes vers la vue courante.
- `SplitScreenDemo` est volontairement asymetrique: il sert de scene de regression pour verifier que les stats sont bien scopees par vue et pas mutualisees globalement.
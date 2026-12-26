# Plan agent IA — Voile d'écran au-dessus de l'UI sous une caméra perspective

Correction d'un défaut constaté en lançant un jeu dont la vue a une caméra perspective : un fondu `AboveUI` ne couvre qu'un rectangle au centre de l'écran. Travail sous le seuil d'un commit, exécuté directement à la demande de l'auteur (autonomie donnée le 2026-11-27), plan écrit pour la trace.

## Objectif

Le voile `ScreenEffectLayer.AboveUI` couvre toute la vue, quelle que soit sa caméra. Hors périmètre : le voile `BelowUI` sous une caméra autre que 2D (voir « Points ouverts »).

## État vérifié du dépôt (2026-11-27)

- `ScreenEffectComponent.Draw` (`CasaEngine/Framework/Application/Components/ScreenEffectComponent.cs`) soumet un quad centré par `ResolveOverlayCentre(view.Camera as Camera2dComponent)` et dimensionné par `TryGetCameraViewSize`, puis vide le `SpriteRendererComponent` avec le `RenderFrame` de la vue.
- Sans `Camera2dComponent`, le centre vaut (0, 0, 0) et la taille celle de l'écran en unités du monde ; la vue et la projection de la caméra perspective dessinent alors ce quad comme un objet du monde : mesuré dans une fenêtre 960 × 672, il ne couvre qu'environ x 275-668, y 230-425.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | (agent) Pour une vue sans caméra 2D, le quad est vidé avec un `RenderFrame` propre : projection orthographique de la taille du quad, vue depuis `Camera2dComponent.DefaultDistance` devant l'origine ; viewport, environnement, éclairage, ombres, IBL et profondeur de scène du cadre de la vue conservés. Une vue à caméra 2D garde exactement son chemin. Pas de nouvelle API publique, donc pas d'ADR. |

## Règles d'exécution pour l'agent

Celles de `docs/plan-template.md`. Branche `chantier/screen-effect-perspective-camera`.

## Légende des statuts

⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked.

## Tâches

### ✅ T1 — Voile `AboveUI` en espace écran sous une caméra non 2D

- `ScreenEffectComponent.ResolveScreenSpaceFrame` (interne, pur) et son usage dans `Draw` quand la caméra de la vue n'est pas une `Camera2dComponent`.
- Test : `ScreenEffectComponentViewSizeTests.ResolveScreenSpaceFrame_MapsTheOverlayQuadToTheWholeViewport` (les coins du quad tombent sur les coins de l'espace de découpe, profondeur dans [0, 1], viewport conservé).
- Doc : `docs/engine/screen-effects.md`, limites.
- Validation : builds des deux solutions, `dotnet test`, lancement d'un jeu à caméra perspective : le fondu d'entrée de 32 images couvre tout l'écran (capture à mi-fondu uniformément sombre, puis image complète).
- Commit : `fix(screen-effects): cover the view above the UI under any camera`.

## Points ouverts

- O1 : le voile `BelowUI` est soumis dans `Update` à la file partagée, vidée avec le cadre de la vue : sous une caméra perspective, il garde le défaut. Non corrigé faute de cas d'usage ; à traiter dans un chantier à part. Repris par [screen-effect-belowui-coverage-tasks.md](screen-effect-belowui-coverage-tasks.md) (ADR-0391) : voile en espace écran, à son ordre parmi les couches d'écran de la vue, sous toute caméra.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tout passe.

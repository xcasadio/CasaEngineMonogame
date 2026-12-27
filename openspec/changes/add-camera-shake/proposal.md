# Proposal

## Why

Un choc, une explosion ou un tremblement de terre secoue la caméra. Unity le fait avec Cinemachine Impulse, Unreal avec Camera Shake : un décalage additif, posé par-dessus la caméra déjà pilotée, qui s'amortit puis disparaît.

CasaEngine ne l'offre pas. Une séquence ne peut secouer la caméra qu'en réécrivant ses clés de piste, ce qui ne marche pas avec un plan qui suit une entité.

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

### Faits vérifiés (`b59012862`)

- Le seul tremblement du moteur est celui des couches de fond (`ScrollingLayerService.cs`). Aucune caméra n'en a.
- `CameraComponent.ViewMatrix` donne la vue, à la pose présentée quand une horloge de rendu existe (`CasaEngine/Framework/Scene/Entities/Components/CameraComponent.cs`).
- `RenderFrameFactory.From` prend `camera.ViewMatrix` pour la vue et `camera.Position` pour l'œil (`CasaEngine/Framework/Rendering/RenderFrameFactory.cs`). `ViewManager.ViewToWorldRay` prend aussi `ViewMatrix`.
- `CameraOccluderSystem.BeginView` lit `frame.CameraPosition` et passe `frame.View` à la recherche du point visé (`CasaEngine/Framework/Scene/CameraOcclusion/CameraOccluderSystem.cs:200-215`, `:452`). Sans correction, le décor qui s'efface verrait la caméra secouée.
- Une piste, un plan ou un comportement de caméra écrit la transformation de la caméra. Un plan repart de sa position et de sa dernière cible (ADR-0355 P5).
- `CameraShot` désigne sa caméra par la clé `entity`, et porte `wait`.

## What Changes

- **Couche de décalage sur la caméra** : une somme de secousses, en repère caméra, appliquée à la vue seulement. La transformation de la caméra n'est jamais écrite.
- **Action de cutscene `CameraShake`** : amplitude en position et en rotation, fréquence, forme, montée, amortissement et durée en secondes.
- **API de jeu** : la même secousse, lancée par le code.
- **Éditeur** : édition, timeline, annulation, enregistrement et aperçu.
- **Démo, documentation et ADR-0417** (`Proposed`).

Aucun changement incompatible : sans secousse, la vue est identique au bit près.

### Hors périmètre

- Une secousse qui part d'un point du monde et s'atténue avec la distance.
- Une secousse du champ de vision, ou d'une caméra 2D.
- La vibration de la manette.
- Un réglage global d'accessibilité. Il serait utile, mais personne ne l'a demandé : il est noté ici, pas implémenté.

## Capabilities

### New Capabilities

- `camera-shake` : couche additive, action, API, rendu.

### Modified Capabilities

- `cutscene-actions` : le type `CameraShake` rejoint le jeu d'actions reconnues.

## Impact

- **Runtime** : `CameraComponent.cs`, `PerspectiveCameraComponent.cs`, `RenderFrame.cs`, `RenderFrameFactory.cs`, `CasaEngine/Framework/Scene/CameraOcclusion/CameraOccluderSystem.cs`, `WorldRuntimeSystems.cs`, nouveau dossier `CasaEngine/Framework/Scene/CameraShakes/`.
- **Cutscenes** : nouvelle classe de données, sérialiseur, validateur, fabrique de coroutines, `CutsceneDirector.cs`.
- **Éditeur** : catalogue, propriétés, durée, résumé, timeline et document des cutscenes.
- **Tests** : `CasaEngine.Tests/Cutscenes/`, tests des caméras et de l'éditeur.
- Aucune nouvelle dépendance.

## Documentation Impact

- **Engine** : `docs/engine/cameras-and-views.md`, `cutscenes.md`, `cutscene_commandes_sequentielles_async_coroutine.md`, `render-interpolation.md`.
- **Editor** : `docs/editor/cutscene-editor.md`.
- **Architecture** : `docs/architecture/cameras-and-views.md` (le décalage de la vue).
- **Tutorials** : aucun ; les pages moteur portent l'exemple.
- **ADR** : ADR-0417, `Proposed`, et l'index.
- **Screenshots** : aucun ; une secousse ne se voit pas sur une image fixe. La démo la montre.
- **Examples** : la démo « Camera shake ».
- **Documentation validation** : `python -I Tools/check_docs.py --strict` ; lignes des caméras et des cutscenes de `docs/documentation-coverage.md`.

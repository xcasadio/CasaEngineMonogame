# Proposal

## Why

Un effet a parfois besoin de l'image que le joueur voit : la faire onduler ou se décaler, ou la figer et la poser sur des maillages qui se brisent ou s'envolent. L'interface, elle, ne doit pas bouger.

La passe plein écran du moteur (ADR-0288, ADR-0289, ADR-0294) lit l'image finale, interface comprise, et seul du code de jeu la pilote. Aucune image de la vue ne se donne comme texture à un maillage.

Équivalents modernes : le Full Screen Pass Renderer Feature d'Unity, avec son point d'injection ([documentation](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@17.0/manual/renderer-features/renderer-feature-full-screen-pass.html)), et les shaders de Godot qui lisent l'écran depuis un `CanvasLayer` ([documentation](https://docs.godotengine.org/en/stable/tutorials/shaders/screen-reading_shaders.html)).

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

### Faits vérifiés (`8741947ee`)

- `ScreenFeedbackPass` tourne après la composition de la vue, sur la vue active, au rythme de `Step()` (`ScreenFeedbackPass.cs:80`).
- `DefaultUICompositionService.ComposeScreen` dessine les couches d'écran dans leur ordre, l'interface parmi elles (`DefaultUICompositionService.cs:25`, ADR-0391). Les pipelines par défaut, à deux résolutions et de l'éditeur y passent.
- En `LinearHdr`, la composition a lieu après la courbe de tons (`RenderPipeline.cs:1228-1241`), sauf dans le pipeline de l'éditeur.
- Une vue dessinée droit dans le tampon d'affichage ne se relit pas. `FrameCapturePlanner.Plan` sait déjà forcer une cible intermédiaire pour l'ADR-0288.
- Les cibles de scène, retenue, de surface et de la réserve sont en `PreserveContents`.
- `EffectLoader` charge un effet de projet, `.fx` compris (`EffectLoader.cs:15`, ADR-0297).
- Le chemin du voile est choisi à la mise à jour, pas au rendu (`ScreenEffectComponent.cs:151-161`).
- `PlayEffect` joue un `.vfx` depuis une cutscene, sur les deux horloges (ADR-0351).

## What Changes

- **Source `view` d'une capture** : l'image de la scène, sans l'interface, prise une fois et montrée par un `mesh` comme toute autre capture.
- **Élément `post_process` du `.vfx`** : un effet du projet redessine l'image de la vue sous l'interface, avec des paramètres animés par des pistes.
- **Déformation fournie** : `preset: distortion`, avec force, échelle et défilement en pistes, sans shader à écrire.
- **Déclenchement par une cutscene** : `PlayEffect`, sans nouvelle action.
- **Éditeur** : édition, annulation, enregistrement et aperçu.
- **Démo, documentation et ADR-0568** (`Proposed`, commun avec `add-visual-effect-scene-captures`).

Aucun changement incompatible. L'ADR-0288 et son service ne changent pas.

### Hors périmètre

- Un effet qui relit sa propre sortie : `ScreenFeedbackService` le fait déjà, au rythme du jeu.
- La profondeur ou les normales de la scène comme entrées.
- La déformation d'une partie seulement de la vue ; l'effet peut la calculer.
- Un effet au-dessus de l'interface.
- Une image nommée donnée au shader, et une capture qui contiendrait la déformation d'un `post_process`.

## Coordination

Mêmes fichiers `.vfx` partagés et même ordre de fusion que `add-visual-effect-scene-captures`, qui passe avant. S'y ajoutent, avec le chantier de la scène, les couches d'écran : `ScreenLayerOrder.cs` et `ScreenEffectComponent.cs`. Le `screen_veil` de ce chantier se dessine au-dessus d'un `post_process`, sauf ordre contraire. `chantier/world-attached-ui`, fusionné avant, modifie `DefaultUICompositionService.cs` : la prise en `Legacy` se place sur sa version.

L'ancre `camera` du chantier des éléments d'effet, avec l'unité `view` (son ADR-0412), couvre exactement la vue avec l'image capturée.

## Capabilities

### New Capabilities

- `visual-effect-post-process` : effet plein écran d'un `.vfx`, sous l'interface.
- `visual-effect-captures` : ce changement y ajoute la source `view` (la capacité est créée par `add-visual-effect-scene-captures`).

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `CasaEngine/Framework/Rendering/Captures/`, nouveau `Rendering/PostProcess/EffectPostProcessLayer.cs`, nouveau shader `ScreenDistortion.fx`, `RenderPipeline.cs`, `FrozenFrames/FrameCapturePlanner.cs`, `DefaultUICompositionService.cs`, `ScreenLayerOrder.cs`, les fichiers `.vfx`.
- **Éditeur** : `VisualEffectAssetInspectorPanel.cs`, `VisualEffectPreviewViewport.cs`, `CasaEngine.EditorServices/Effects/`.
- **Tests** : `CasaEngine.Tests/Effects/`, `CasaEngine.Tests/Rendering/`, `CasaEngine.Tests/EditorServices/Effects/`.
- Aucune nouvelle dépendance.

## Documentation Impact

- **Engine** : `docs/engine/visual-effects.md`, `docs/engine/screen-feedback-pass.md` (quand choisir l'un ou l'autre), `docs/engine/screen-effects.md` (ordre des couches), `docs/engine/cutscenes.md` (exemple).
- **Editor** : la section de l'éditeur de `docs/engine/visual-effects.md`.
- **Architecture** : `docs/architecture/render-pipeline.md`, `docs/architecture/backdrop-layers-and-screen-effects.md`.
- **Tutorials** : aucun ; la page moteur porte l'exemple.
- **ADR** : [ADR-0568](../../../docs/decisions/0568-an-effect-captures-the-scene-and-the-view-as-named-images.md), `Proposed`, et l'index.
- **Screenshots** : la vue déformée sous une interface intacte, la vue figée sur des maillages.
- **Examples** : `EffectAssetDemo`, avec `preset: distortion` et un `.fx` de projet.
- **Documentation validation** : contrôles de `Tools/check-docs.sh` ; lignes S10 et S18 de `docs/documentation-coverage.md` et celle des effets visuels.

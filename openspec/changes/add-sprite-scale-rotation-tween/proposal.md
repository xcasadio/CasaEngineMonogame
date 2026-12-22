# Proposal

## Why

Aucune action de cinématique ne sait aujourd'hui animer l'échelle ni la rotation d'un sprite. Les seules actions de sprite sont ShowSprite, HideSprite, MoveSprite (position) et TintSprite (couleur) : voir la spec `cutscene-actions` et `CasaEngine/Framework/Cutscenes/CutsceneActionTypes.cs`.

Pourtant, le rendu applique déjà l'échelle et l'orientation de l'entité, autour de l'`Origin` de l'asset sprite (`StaticSpriteComponent.Submit` avec `WorldMatrixWithScale`, `SpriteRendererComponent.DrawSprite` avec `SpriteData.Origin`). Il ne manque que le moyen de les faire varier dans le temps, depuis les données.

Le besoin vient de l'analyse des écrans de menu de DRAGON BALL Z LEGENDS (dépôt dbz-legends-decomp, session du 2026-12-22). Ces écrans enchaînent des zooms anisotropes (échelle X de 2,0 à 1,0 pendant que l'échelle Y passe de 0 à 1,0), des dépassements (×1 → ×3 → ×1) et des rotations, toujours avec un pas constant par frame ; ces pas par frame seront convertis en durées par le convertisseur DBZ. Le besoin est formulé ici de façon générique : rien de propre à DBZ n'entre dans le moteur.

## What Changes

- **Deux nouvelles actions de cinématique**, sur le modèle de MoveSprite et TintSprite (elles démarrent l'animation, puis la séquence continue dans la même mise à jour) :
  - `ScaleSprite` : échelle X et Y cibles, durée en secondes ;
  - `RotateSprite` : angle cible en degrés, durée en secondes.
- **Pilotées par le temps, jamais par le nombre de frames**, comme un moteur moderne : décision de l'auteur du 2026-12-22, qui vaut pour tous les composants. Le résultat à un instant donné ne dépend pas de la cadence d'affichage. Il n'y a pas de variante en frames ; WaitFrames et FadeScreenFrames existent déjà et ne sont pas touchées par ce changement.
- **Interpolation linéaire uniquement**, de la valeur courante vers la cible. La cible est posée exactement à la fin, et une durée nulle l'applique tout de suite.
- **Pas de pivot dans les actions.** L'échelle et la rotation tournent autour de l'`Origin` de l'asset sprite, comme le dessin et les collisions (décision de l'auteur du 2026-12-22).
- **Échelle X et Y indépendantes.** L'échelle Z n'est pas touchée.
- **ShowSprite et HideSprite** arrêtent aussi une animation d'échelle ou de rotation en cours, comme elles arrêtent déjà le déplacement et la teinte.
- **Comme MoveSprite et TintSprite**, ces actions suivent le temps du monde. Elles sont donc refusées sur l'horloge avancée par le jeu (ADR-0304).
- **Éditeur de cinématiques** : les deux actions dans le catalogue (catégorie Sprites), l'édition de leurs champs, leur résumé, leur barre dans la timeline et leur lecture dans l'aperçu.
- **Sample** : une démonstration des deux actions dans `Projects/SpriteCutsceneSample`.
- **Documentation et ADR** : la doc des cinématiques et de l'éditeur de cinématiques, et un ADR pour le format des nouvelles actions et pour le principe « temps, pas frames ».

Aucun changement incompatible : un fichier `.cutscene` existant se lit à l'identique.

## Capabilities

### New Capabilities

Aucune.

### Modified Capabilities

- `cutscene-actions` :
  - le jeu d'actions reconnues passe de 32 à 34 types ;
  - l'exigence « aucune action n'anime l'échelle ni la rotation d'un sprite » est retirée ;
  - les actions de sprite gagnent ScaleSprite et RotateSprite, pilotées par le temps, et ShowSprite et HideSprite arrêtent aussi ces animations ;
  - les actions refusées sur l'horloge avancée par le jeu incluent les deux nouvelles.

## Impact

- **Runtime** :
  - `CasaEngine/Framework/Cutscenes/` : deux classes `*CutsceneActionData`, `CutsceneActionTypes`, `CutsceneActionCoroutineFactory`, `CutsceneValidator`, `CutsceneDirector.GetWorldTimeReason` et `Serialization/CutsceneAssetJsonSerializer` ;
  - `StaticSpriteComponent` : état et avance des animations d'échelle et de rotation, et arrêt par ShowSprite et HideSprite.
- **Éditeur** : `CasaEngine.EditorServices/Cutscenes/` (`CutsceneActionCatalog`, `CutsceneActionPropertyEditor`, `CutsceneActionSummary`, `CutsceneTimelineProjection`, `CutsceneReadOnlyDocumentBuilder`, `CutsceneRoles` si les rôles s'appliquent) et l'aperçu `CasaEngine.Editor/Runtime/CutscenePreviewSession.cs`.
- **Tests** : `CasaEngine.Tests/Cutscenes/` et `CasaEngine.Tests/EditorServices/Cutscenes/`.
- **Sample** : `Projects/SpriteCutsceneSample`.
- **Docs** : `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md`, `docs/editor/cutscene-editor.md`, un ADR dans `docs/decisions/`.
- Aucune nouvelle dépendance.

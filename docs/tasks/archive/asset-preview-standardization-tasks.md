# Asset Preview Standardization Tasks — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show f24ae8e48:docs/tasks/asset-preview-standardization-tasks.md`.

- **Sujet** : ouvrir chaque asset visualisable de l'éditeur dans la vue standard (`WorldViewportPanel`, caméra éditeur pilotable), ses informations et paramètres dans l'Inspector, comme les documents Entity et World.
- **Période** : 2026-12-11.
- **Branches** : `chantier/asset-preview-standardization` (T0.1 à T4.1, T3.2, T3.3), `docs/adr-0300-accepted`, `chantier/asset-preview-finish` (T5.1, T5.2, correctif de T1.3).
- **Fusion** : `1d8cd0903`, `0e6d343c3` (locales, non poussées) ; `chantier/asset-preview-finish` reste à fusionner, sur demande de l'auteur.
- **ADR produites** : [ADR-0300](../../decisions/0300-a-viewable-asset-opens-in-the-standard-viewport-with-its-details-in-the-inspector.md) (`Accepted`).
- **Documents** : [asset-documents.md](../../editor/asset-documents.md), [viewport-camera-controls.md](../../editor/viewport-camera-controls.md), [editor-workspace-layouts.md](../../editor/editor-workspace-layouts.md), [audio-system.md](../../engine/audio-system.md).

## Résultat

Toutes les tâches sont ✅. Dans la vue standard, avec les détails dans l'Inspector :

- aperçus `.glb`/`.gltf` ;
- documents `.staticModel`, `.skeletonAnim` et `.particle` ;
- sprite, `.texture`, images, cube maps et polices bitmap en front 2D ;
- `.sound` et aperçus `wav`/`ogg` avec forme d'onde.

Un seul son d'écoute à la fois dans tout l'éditeur (`EditorAudioPreviewPlayer`). Les vues propres des aperçus ont été supprimées.

T1.3 a été recettée sur le nouveau sample `Projects/SkinnedAnimationSample`, ce qui a révélé deux défauts antérieurs au chantier :

- le mode Clip jouait le clip sur le contrôleur du `RiggedModel`, que le composant n'utilise plus ; le clip passe maintenant en graphe sur le `SkinnedMeshComponent` ;
- l'aperçu était réduit à l'échelle 0,1 et cadré sur des bornes non skinnées ; il est maintenant à l'échelle 1 et cadré sur les articulations, au démarrage et sur F (`FocusBoundsOverride`).

Nouvelle option d'automation `--animation-clip-blend`. Recette de l'auteur le 2026-12-11 : aperçus, caméra, Inspector, sauvegarde, sons et son des cutscenes.

Validation finale :

- build de `CasaEngine.Editor.MonoGame.sln` sans erreur ;
- 11186 tests réussis ;
- `check-docs.sh --strict` : 0 violation ;
- vérificateur CONFIRMED.

## Décisions

- D1 à D9 (réponses de l'auteur aux questions Q1 à Q9), D10 (calque MGUI de la vue front 2D pour le sprite), D11 (forme d'onde des `wav`/`ogg`), D12 (un seul son d'écoute) : reprises dans ADR-0300.
- Exceptions à la règle : tile map, écran d'UI, `.audioMixer`, aperçus texte et binaire.

## Restes à faire et points ouverts

- Aucun dans ce chantier.
- Hors chantier, notés à la clôture :
  - `SkinnedMeshComponent.GetBoundingBox` part des sommets non skinnés. Les bornes sont beaucoup trop grandes pour un squelette en centimètres, ce qui gêne F dans la vue du monde et l'index spatial.
  - Un onglet de document restauré par une disposition de dock affiche « Panel unavailable » (O1, comportement général d'ADR-0120).
  - Le dernier événement de clip ne se met pas à jour en lecture par graphe.
  - La ligne de métriques du clip se reconstruit presque à chaque image pendant la lecture.

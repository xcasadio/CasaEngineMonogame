# Plan agent IA — Démos lisibles par un nouvel utilisateur — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/demos-onboarding-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-04.md).

- **Sujet** : faire de `CasaEngine.Demos` le point d'entrée d'un nouvel utilisateur (fiches, panneau d'aide, parcours « Getting started », monde de l'éditeur, interactivité, démos manquantes).
- **Période** : écrit, approuvé et terminé le 2026-11-14.
- **Branche** : `chantier/demos-onboarding`, créée depuis `chantier/unreal-viewport-camera` (D10).
- **Fusion** : non précisé dans le plan (le rapport de tri note une fusion locale dans `main` le 2026-11-14, push à faire par l'auteur).
- **ADR produites** : [ADR-0090](../../decisions/0090-demos-carry-a-sheet-and-follow-a-learning-path.md) ; amendement d'[ADR-0044](../../decisions/0044-runtime-save-games.md) (`SaveGameService(string folderPath)` public).
- **Documents** : [demos-main-menu.md](../../engine/demos-main-menu.md), [demos-check-notes.md](../../engine/demos-check-notes.md), [render-stats-demo-workflow.md](../../engine/render-stats-demo-workflow.md), [sprite-psx-semi-transparency.md](../../engine/sprite-psx-semi-transparency.md), [save-games.md](../../engine/save-games.md).

## Résultat

Toutes les tâches T0.1 à T6.2 sont ✅. `Demo` porte `Controls`, `Highlights`, `DocumentationPath` (type `DemoControl`) ; fiche du menu et panneau d'aide `DemoHelpOverlay` (F1 ou Start). Thèmes « Getting started » et « Engine validation ». Démos neuves : Hello world, Moving an entity, Loading a model, World made in the editor (`Demo.CreateWorld`, `Content/EditorWorld/`), Player input, Coroutines, Layers 2D, Save game ; Collision 2d et 3d rendues interactives. Entrées lues par `Content/demos-input.buttonsMapping` et `DemoInput`. Validation : build 0 erreur, `CasaEngine.Tests` 5137/5137, cycle des démos PASS (33 démos), passe `verifier` CONFIRMED, recette de l'auteur acceptée.

## Décisions

- D1 à D11 : périmètre en quatre lots, titres stables et index libres (ADR-0090), panneau d'aide commun (ADR-0090), `.world` chargé par une démo (sans ADR), contrat `Demo` additif (ADR-0090), entrées par la configuration moteur (ADR-0090), sauvegarde dans le dossier de l'exécutable (ADR-0090), branche partie de la branche caméra, monde copié de SampleProject (sans ADR).
- P1 à P7 : F1 / Start, thèmes Getting started et Engine validation (ADR-0090) ; nouvelles démos, Scene management, langue, allègement des grosses démos (sans ADR).
- O2 : `SkinnedMeshDemo` active les ombres (sans ADR). O3 : `SaveGameService(string)` public (ADR-0044). O4 : boutons seulement pour les actions principales des trois grosses démos (ADR-0090).
- E1 à E22 : API et écarts de tâches (voir le rapport) ; sans ADR sauf E14 et E16 (ADR-0090), E15 en partie.

## Restes à faire et points ouverts

- A3 (passe `verifier`) laissée sur décision de l'auteur : une action de démo est vue une image plus tard.
- A2 corrigée mais non vérifiée par un appui réel.
- Menu pause modal de `UIOverlayDemo` : la touche D de la démo ne répond plus, non corrigé.
- Hors configuration d'entrées : caméra par défaut (pas de manette), navigation de l'arbre du menu, noms de touches écrits à la main dans `AudioDemo` et `AnimationBlendDemo`.
- D11 : donner à l'éditeur le moyen de créer le monde de la démo (chantier à part).
- Hors périmètre : modification de `CasaEngine/` (hors O3), de l'éditeur, de MGUI, des formats d'assets ; vignettes ou vidéos par démo ; démos d'effect quads et bitmap fonts ; traduction ; `Projects/` et Launcher.
- Push de `main` à faire par l'auteur (rapport de tri).

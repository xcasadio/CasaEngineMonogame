# Plan agent IA — Distance d'affichage infinie des caméras de l'éditeur — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/editor-infinite-view-distance-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-04.md).

- **Sujet** : donner une distance d'affichage infinie aux caméras de l'éditeur (vue du monde et aperçus d'assets), sans changer les caméras du jeu.
- **Période** : demande de l'auteur du 2026-10-09 ; tâches validées le 2026-10-09.
- **Branche** : `chantier/rgce-editor-project`.
- **Fusion** : non précisé dans le plan (le rapport de tri note : non fusionnée).
- **ADR produites** : [ADR-0121](../../decisions/0121-editor-cameras-have-an-infinite-far-plane.md).
- **Documents** : [rendering-2d-3d-spaces.md](../../engine/rendering-2d-3d-spaces.md) (section « Caméra 3D sans plan lointain (éditeur) »).

## Résultat

T1.1 à T1.3 ✅. `EditorCameraFactory` (`ApplySettings`, `CreateCameraEntity`, `InitializeWithWorld`) règle `FarPlane = +∞` sur la caméra d'édition et les cinq aperçus ; `MaxDistance` passe à 100 000. Rayons de sélection en espace vue (`RayHelper`, `GizmoRay.FromScreen`), `SkyCubemap.fx` sans division par w, `TryGetFrustumSlabBounds` faux sur un coin non fini. Tests `InfiniteFarPlaneTests`, `EditorCameraFactoryTests`, `GizmoRayTests`. Builds 0 erreur, `CasaEngine.Tests` 4 357 sur 4 357, export de scène du projet consommateur identique, vérification indépendante à deux angles CONFIRMED.

## Décisions

- D1 à D4 : éditeur à distance infinie, `MaxDistance` 100 000, aperçus aussi, fabrique de l'éditeur sans nouvelle propriété de caméra (ADR-0121).
- P1 à P3, P5 à P7 : `FarPlane = +∞`, culling par plans et par coins, `EditorCameraFactory`, ADR, ciel, rayons en espace vue (ADR-0121). P4 : branche et pointeur du projet consommateur (sans ADR).
- E1 à E3, E7, E9, E10 : retour arrière et budget, règles, chaînage sans relecture, précision du ciel, doc, pointeur du projet consommateur (conduite de chantier, sans ADR).
- E4, E5, E8 : fichiers et tests de T1.1 et T1.2, sélection du runtime plus précise (ADR-0121). E6 : aperçu de modèle sans son lointain de 50 (sans ADR).

## Restes à faire et points ouverts

- Contrôle manuel de l'auteur : molette jusqu'à voir toute la piste, double-clic de cadrage, axes du gizmo près et loin de l'origine, aller-retour en mode Play.
- Avis reportés : P3, vignettes hors fabrique (voulu) ; P3, commentaire de `Gizmo.ActiveViewport` (`GizmoTool/Gizmo.cs:202`) qui parle d'`Unproject` ; P4, `BoundingFrustum.Contains` ne rend jamais `Contains` avec un plan lointain NaN (octree : chaque objet testé) ; P4, sélection du runtime changée.
- Non exécuté : aperçu de clip d'animation (pas d'asset `.skeletonAnim`) ; changement de monde dans l'éditeur.
- Hors périmètre : vignettes, caméras de jeu, caméras de scène à `+∞`, caméra 2D, culling tuile par tuile, plan proche, grille, distance de cadrage des aperçus, push, fusion, pull request.

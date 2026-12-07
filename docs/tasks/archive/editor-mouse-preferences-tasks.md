# Plan agent IA — Préférences souris et caméra de l'éditeur — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/editor-mouse-preferences-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-04.md).

- **Sujet** : panneau dockable « Editor Preferences » réglant la souris et la caméra des viewports 3D et 2D, avec un fichier JSON par utilisateur.
- **Période** : demandé, approuvé et terminé le 2026-11-14.
- **Branche** : `chantier/editor-mouse-preferences`, dans le worktree `D:\development\repo\CasaEngineMonogame-prefs`, depuis `e3617e1f`.
- **Fusion** : non précisé dans le plan (le rapport de tri note : non fusionné, non poussé).
- **ADR produites** : [ADR-0091](../../decisions/0091-editor-user-preferences-file.md).
- **Documents** : [editor-preferences.md](../../editor/editor-preferences.md), [viewport-camera-controls.md](../../editor/viewport-camera-controls.md) (renvois).

## Résultat

Toutes les tâches T0.1 à T3.2 sont ✅. Types `EditorPreferences`, `Camera3dPreferences`, `Camera2dPreferences`, `EditorPreferenceBounds`, `EditorPreferencesSerializer`, `EditorPreferencesStore` (écriture différée d'une seconde) et `EditorPreferencesPanel` dans l'éditeur ; `ViewportCameraNavigation.InvertY` dans le moteur ; `ApplyPreferences` sur les contrôleurs de caméra 3D et 2D ; fichier `%APPDATA%/CasaEngine/editor.preferences.json`. `CasaEngine.Tests` 5141/5141, trois passes de vérificateur neuf (REFUTED, REFUTED, CONFIRMED), recette de l'auteur acceptée.

## Décisions

- D1 à D5, P1 à P5, P8 : fichier par utilisateur, panneau en direct, éditeur seulement, chemin, format et bornes, application et écriture séparées, `InvertY`, magasin unique (ADR-0091).
- P6 : emplacement du modèle et du sérialiseur (sans ADR). P7 : worktree séparé (conduite de chantier, sans ADR).
- E1, E7, O2 : précondition et commits, barre de défilement, numéro d'ADR (conduite de chantier, sans ADR).
- E2, E3 : API du modèle et du magasin, fichier temporaire en automatisation (sans ADR). E4 à E6, R1 : caméra 2D, panneau, lecture tolérante, risque AppData (ADR-0091).

## Restes à faire et points ouverts

- Smoke éditeur de T1.1, T1.2 et T2.1 reporté à la recette de T3.2 (acceptée le 2026-11-14).
- Avis P4 reportés : `zoom_steps_per_notch` arrondi sans avertissement, `version` non entière lue comme 1, avertissement `invert_y` sans le nom du bloc, `version` infinie entre guillemets, extensions Newtonsoft acceptées.
- Désabonnement des panneaux non couvert par un test du panneau (fenêtre MGUI requise).
- O2 : vérifier les numéros d'ADR à l'intégration ; ADR-0091 à revérifier si `demos-onboarding` arrive après (rapport de tri).
- Non fusionné, non poussé (rapport de tri).
- Hors périmètre : lecture par le runtime ou les démos, raccourcis clavier et autres préférences, préférences par projet.

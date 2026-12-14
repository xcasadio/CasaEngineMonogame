# Plan agent IA — Caméra de viewport style Unreal (éditeur et démos) — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/unreal-viewport-camera-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-10.md).

- **Sujet** : donner au viewport 3D de l'éditeur et à `ScriptArcBallCamera` des démos les contrôles du viewport perspective d'Unreal, par une logique de navigation partagée.
- **Période** : 2026-11-14.
- **Branche** : `chantier/unreal-viewport-camera` (depuis `main` `778f6aa8`) ; correctifs sur `chantier/viewport-camera-notices`.
- **Fusion** : non précisé dans le plan (le rapport de tri indique : non fusionné, non poussé).
- **ADR produites** : [ADR-0089](../../decisions/0089-viewport-camera-navigation-follows-unreal.md).
- **Documents** : [viewport-camera-controls.md](../../editor/viewport-camera-controls.md) (nouveau) ; [audio-system.md](../../engine/audio-system.md) (touche d'`AudioDemo`).

## Résultat

Toutes les tâches (T0.1, T0.2, T1.1 à T1.3, T2.1, T3.1, T3.2) sont ✅. Classe pure `ViewportCameraNavigation` (avec `ViewportNavigationInput`, `ViewportCameraState`, `ViewportNavigationResult`) dans `CasaEngine/Framework/Scene/Cameras/`, 29 tests ; `EditorViewportCameraController` et `ScriptArcBallCamera` lui délèguent (le pivot ne bouge plus à la molette dans les démos) ; sélection au clic relâché et modes du gizmo sur W/E/R dans l'éditeur ; `ScriptArcBallCamera.FocusPoint`. Vérificateur CONFIRMED, recette de l'auteur acceptée (« recette ok »), `CasaEngine.Tests` 5111/5111 puis 5167/5167 après les correctifs A2 à A5.

## Décisions

- D1 à D10 : schéma complet d'Unreal, glisser gauche = caméra et sélection au relâchement, molette par crans, anciens raccourcis remplacés, `ArcBallCameraComponent` inchangé, classe pure partagée, table de contrôles, sélection Ctrl/Shift, vues 2D inchangées, gizmo sur W/E/R, ADR-0089.
- P1 à P8 : seuil de 4 pixels, F sur l'origine dans les démos, valeurs par défaut de l'existant, propriétés publiques de `ScriptArcBallCamera`, propriété de l'état et champ de vision hors navigation, F et vol, ordre par image dans l'éditeur, ADR-0089 (P2 remplacé par D10).
- E1 à E3 : constantes et signature de la navigation, comportement du contrôleur de l'éditeur, `ScriptArcBallCamera` et `FocusPoint`, sans ADR.
- E4 : la touche de fondu d'`AudioDemo` passe de F à U, sans ADR.
- E5 à E7 : documentation, correctifs A1 à A5 du vérificateur, règles d'exécution, sans ADR.

## Restes à faire et points ouverts

- O2 : le glisser gauche sur une entité déjà sélectionnée mais hors poignée bouge-t-il la caméra (proposition : oui, comme Unreal) ; aucune réponse écrite dans le plan.
- Limites acceptées : survol du gizmo en retard d'une image ; réglage Z/C du champ de vision perdu au redimensionnement et non sauvegardé par le mode Play.
- Hors périmètre : vues orthographiques ; sélection rectangle en perspective, magnétisme aux sommets, déplacement temporaire du pivot, mode jeu (G), plein écran (F11), Magic Mouse et trackpad ; Espace et Q d'Unreal ; tout changement d'`ArcBallCameraComponent`.
- Suite demandée le 2026-11-14 : panneau de réglages souris et caméra de l'éditeur, enregistré dans un fichier JSON, pour un plan à part.

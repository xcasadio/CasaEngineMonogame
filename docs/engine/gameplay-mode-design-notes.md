# GameplayMode: design notes

> **Status:** Design only
> **Verified against:** `81ab6c5be`
> **Verification:** code
> **Summary:** Proposals around `GameplayMode` that the code does not contain: an editor view of the active mode and its state, and migration options for the player startup configuration.
> **Code:** none yet; related code is described in [gameplay-mode.md](gameplay-mode.md)

## Éditeur : afficher le mode actif

Rien dans `CasaEngine.Editor` ni `CasaEngine.EditorServices` ne lit `GameplayState`, `GameplayModeRunner` ou `GameplayPhase` (hors les lignes d'inspecteur de `gameplay-mode.md`). Étape proposée :

- Afficher le mode actif et le `GameplayState` courant.
- Afficher `Phase`, `Result`, `ElapsedTime`, `Score` et `Lives`.
- Ajouter les objectifs uniquement après l'étape objectifs.
- Préparer l'édition d'assets seulement après stabilisation du format asset.

## Migration de la configuration de démarrage joueur : options

Le `.gameMode` ne contient pas de règles de gameplay mais la configuration de pawn/controller par défaut. Options de migration envisagées :

1. Conserver temporairement une classe de compatibilité chargée depuis `.gameMode` pour alimenter `World.InitializePlayerControllers()` (c'est la situation actuelle : `PlayerStartupSettings`).
2. Déplacer ces champs vers la sérialisation du `World`, puisque le `World` les consomme déjà directement pour initialiser les players. Non réalisé.
3. Créer plus tard un asset séparé pour la configuration de démarrage joueur.

La configuration de démarrage ne doit pas être cachée dans `GameplayMode` : elle ne décrit ni le résultat, ni les objectifs, ni la pause, ni les règles du mode.

## Éléments restants proposés

- Contrainte proposée pour les objectifs et événements à venir (le bus `GameplayEventBus` existe, voir `gameplay-mode.md`) : éviter les scans coûteux du `World` dans `Update` et le LINQ dans les chemins `Update`.
- Corriger ou migrer la clé `hud_classClass` du fichier `RpgGameMode.gameMode` si le HUD devient réellement utilisé.

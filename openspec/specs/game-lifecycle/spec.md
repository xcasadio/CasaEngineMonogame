# game-lifecycle Specification

## Purpose

Décrire l'objet de jeu qui vit du démarrage à l'arrêt d'un jeu, les appels qu'il reçoit, et ce que le moteur lui donne : vues, contrôleurs de joueur, écrans et demande d'arrêt.

## Requirements

### Requirement: Objet de jeu déclaré par le projet

Le moteur SHALL créer un seul objet `GameInstance` par session de jeu, de la classe que nomme la clé de projet facultative `GameInstanceClass`. Sans cette clé, le moteur SHALL se comporter comme avant ce changement. Un hôte SHALL pouvoir fournir l'objet par `EngineRuntimeContext.GameInstanceFactory`, qui passe avant la clé.

Source : `CasaEngine/Framework/Assets/ElementFactory.cs:61` (création par nom complet, ADR-0075)

#### Scenario: Projet sans objet de jeu

- **WHEN** un projet existant, sans `GameInstanceClass`, est lancé
- **THEN** aucun objet de jeu n'est créé, et `FirstWorldLoaded` puis `FirstScreenName` s'ouvrent comme avant

#### Scenario: Classe introuvable

- **WHEN** `GameInstanceClass` nomme une classe absente des assemblies de gameplay
- **THEN** le démarrage échoue avec une erreur qui nomme la classe et la clé

#### Scenario: Enregistrement d'un projet sans la clé

- **WHEN** un projet sans `GameInstanceClass` est enregistré par l'éditeur
- **THEN** le fichier écrit ne contient pas la clé

### Requirement: Démarrage

Le moteur SHALL appeler `OnStart` une fois, après l'initialisation des services du jeu et avant le chargement du premier monde. L'appel SHALL donner le jeu, les arguments de lancement, le dossier du projet, le mode de départ et la présence de l'éditeur.

#### Scenario: Arguments du launcher

- **WHEN** le launcher est lancé avec `project.json --track 2`
- **THEN** `OnStart` reçoit les arguments `--track` et `2`, dans cet ordre, et le mode `FullGame`

#### Scenario: Premier monde choisi par le jeu

- **WHEN** `OnStart` demande un monde par `SetWorldToLoad`
- **THEN** ce monde est le premier chargé, à la place de `FirstWorldLoaded`

### Requirement: Monde prêt

Le moteur SHALL appeler `OnWorldLoaded` à chaque monde chargé, y compris le premier. À cet appel, le monde a fini son `BeginPlay` et les vues du jeu montrent ce monde par une de ses caméras. Le moteur SHALL appeler `OnWorldResumed`, avec les mêmes garanties sur les vues, quand un monde endormi est repris.

Source : ordre actuel de `CasaEngine/Framework/Application/GameManager.cs:203-216`

#### Scenario: Deux mondes

- **WHEN** le jeu charge le monde A puis le monde B
- **THEN** le même objet reçoit `OnWorldLoaded(A)` puis `OnWorldLoaded(B)`, et ses champs gardent leurs valeurs entre les deux

#### Scenario: Vue prête

- **WHEN** `OnWorldLoaded(B)` est appelé
- **THEN** chaque vue principale de `GameViews` a B pour monde et une caméra de B, ou la caméra par défaut de B

### Requirement: Mise à jour

Le moteur SHALL appeler `OnUpdate` une fois par mise à jour du jeu, après le monde, les composants du jeu et l'interface. L'appel SHALL donner le temps mis à l'échelle et le temps réel de l'image.

#### Scenario: Jeu en pause

- **WHEN** l'échelle de temps vaut 0
- **THEN** `OnUpdate` est encore appelé, avec un temps mis à l'échelle nul et un temps réel non nul

### Requirement: Arrêt

Le moteur SHALL appeler `OnShutdown` une seule fois par objet démarré, après avoir vidé le monde courant et avant de libérer les services. Une exception pendant l'arrêt SHALL être écrite dans le log et ne pas empêcher la suite de l'arrêt.

#### Scenario: Fermeture de la fenêtre

- **WHEN** le joueur ferme la fenêtre du launcher
- **THEN** les scripts du monde courant reçoivent `OnEndPlay`, puis l'objet reçoit `OnShutdown`

#### Scenario: Démarrage en échec

- **WHEN** `OnStart` lève une exception
- **THEN** `OnShutdown` est appelé sur cet objet, et l'exception de départ est celle qui est rapportée

### Requirement: Contrôleurs de joueur publics

Le monde SHALL offrir l'ajout, le retrait et le vidage de ses contrôleurs de joueur. Un contrôleur ajouté SHALL recevoir son entrée et sa vue comme un contrôleur créé par le moteur. Un contrôleur retiré SHALL quitter son pion.

Source : `CasaEngine/Framework/Scene/World/World.cs:906-927`

#### Scenario: Contrôleur ajouté après le chargement

- **WHEN** un jeu ajoute dans `OnWorldLoaded` un contrôleur du joueur 1
- **THEN** ce contrôleur est dans `PlayerControllers`, lit les entrées du joueur 1 et a une vue assignée

#### Scenario: Contrôleur en double

- **WHEN** le même contrôleur est ajouté deux fois
- **THEN** le second ajout est refusé par une exception

### Requirement: Vues du jeu

Le moteur SHALL donner dans `GameViews` les vues qui montrent le jeu, et seulement elles. Un jeu SHALL pouvoir y poser un pipeline, une couleur de fond et l'affichage de débogage. Ces réglages SHALL revenir à leurs valeurs par défaut à chaque monde. Une vue créée par `CreateGameView` SHALL être retirée par le moteur au monde suivant et à la fin de la session.

Source : `GameManager.cs:197-208` (le launcher vide et recrée ses vues à chaque monde)

#### Scenario: Pipeline de ciel

- **WHEN** un jeu pose son pipeline sur les vues de `GameViews` dans `OnWorldLoaded`
- **THEN** l'image suivante est dessinée par ce pipeline, avec le launcher comme en Play

#### Scenario: Vues de l'éditeur

- **WHEN** un jeu tourne en Play pendant qu'un aperçu d'asset est ouvert
- **THEN** `GameViews` ne contient pas la vue de l'aperçu

### Requirement: Écrans faits en code

Les transitions d'écran sans vue désignée SHALL viser les vues du jeu. Le moteur SHALL oublier l'état et les fabriques d'écran à la fin de la session. Une fabrique SHALL pouvoir être retirée.

Source : `CasaEngine/Framework/UI/GameScreenManager.cs:89-127`

#### Scenario: Même écran à la session suivante

- **WHEN** une session finit sur l'écran `Splash`, puis une nouvelle session demande `Splash`
- **THEN** l'écran `Splash` s'ouvre

### Requirement: Demande d'arrêt

`RequestExit` SHALL fermer le jeu dans son propre processus, et SHALL arrêter la session de Play dans l'éditeur, à la fin de la mise à jour en cours. L'action `quit` d'un écran piloté par les données SHALL utiliser cette demande.

#### Scenario: Quitter depuis un menu en Play

- **WHEN** un menu du jeu appelle `RequestExit` pendant Play
- **THEN** la session s'arrête, le monde édité revient et l'éditeur reste ouvert

### Requirement: Fenêtre et focus du jeu

Le moteur SHALL donner au jeu la fenêtre qui reçoit réellement le texte et la souris, son état actif, et le rectangle du jeu dans cette fenêtre.

#### Scenario: Saisie d'un nom en Play

- **WHEN** un écran s'abonne à la saisie de texte de `HostWindow` pendant Play
- **THEN** il reçoit le texte tapé dans la fenêtre de l'éditeur

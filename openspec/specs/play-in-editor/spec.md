# play-in-editor Specification

## Purpose

Décrire comment l'éditeur joue un projet dans son viewport : le monde ouvert ou le jeu complet, les options de départ, le changement de monde et le retour à l'édition.

## Requirements

### Requirement: Choix du mode de Play

L'éditeur SHALL proposer deux modes : le monde ouvert (`Open world`) et le jeu complet (`Full game`). Le choix SHALL être gardé par projet. Sans choix, le mode SHALL être le monde ouvert.

#### Scenario: Monde ouvert

- **WHEN** l'auteur lance Play en mode `Open world`
- **THEN** la session joue une copie du monde édité, quel que soit le premier monde du projet

#### Scenario: Jeu complet

- **WHEN** l'auteur lance Play en mode `Full game`
- **THEN** la session charge le monde demandé par l'objet de jeu, sinon `FirstWorldLoaded`, et ouvre `FirstScreenName` s'il est défini

#### Scenario: Jeu complet sans premier monde

- **WHEN** ni l'objet de jeu ni le projet ne donne de premier monde
- **THEN** Play est refusé avec une erreur qui nomme `FirstWorldLoaded`, et le monde édité reste utilisable

### Requirement: Modifications non enregistrées visibles

Une session SHALL jouer le monde édité avec ses modifications non enregistrées, chaque fois qu'elle charge ce monde, dans les deux modes. Les autres mondes SHALL venir du disque.

Source : `CasaEngine.EditorServices/PlayMode/EditorWorldPlaySnapshot.cs`

#### Scenario: Retour au monde édité

- **WHEN** un monde édité et non enregistré est chargé par son nom, quitté, puis chargé de nouveau
- **THEN** les deux chargements montrent l'état édité au lancement de Play, sans trace de la première partie

### Requirement: Objet de jeu en Play

L'éditeur SHALL démarrer l'objet de jeu du projet dans les deux modes, avec le mode et les arguments de Play. En mode `Open world`, le premier monde SHALL rester le monde ouvert, même si l'objet de jeu en demande un autre au démarrage. L'éditeur SHALL ne jamais démarrer l'objet de jeu hors d'une session.

#### Scenario: Deux sessions de suite

- **WHEN** l'auteur lance Play, l'arrête et le relance
- **THEN** la seconde session a un nouvel objet de jeu, et le premier a reçu `OnShutdown`

#### Scenario: Échec au démarrage

- **WHEN** `OnStart` lève une exception
- **THEN** Play est refusé avec l'erreur dans les logs, et l'éditeur est dans l'état d'avant Play

### Requirement: Vue refaite à chaque monde

L'éditeur SHALL lier la vue à la caméra de chaque monde chargé ou repris pendant la session. Il SHALL retirer les écrans du monde précédent et remettre l'habillage par défaut de la vue avant `OnWorldLoaded`. Pendant la session, le jeu SHALL pouvoir changer la caméra de la vue.

#### Scenario: Changement de monde par le jeu

- **WHEN** le jeu passe du monde A au monde B pendant Play
- **THEN** le viewport montre B par une caméra de B, sans écran de A

#### Scenario: Caméra désactivée

- **WHEN** la caméra de la vue devient inactive pendant Play et qu'une autre caméra du monde est active
- **THEN** la vue passe à la caméra active, comme avec le launcher

### Requirement: Retour à l'édition

À l'arrêt, l'éditeur SHALL vider chaque monde courant de la session, quel que soit son mode de chargement, puis arrêter l'objet de jeu, puis rendre aux services du moteur leur état d'avant Play, puis rétablir le monde édité et la vue de l'éditeur. Chaque étape SHALL être tentée même si une autre échoue. La fermeture de l'éditeur pendant Play SHALL faire les mêmes étapes de vidage et d'arrêt.

#### Scenario: Monde chargé par son nom

- **WHEN** Stop est demandé alors que le monde courant a été chargé par son nom
- **THEN** ses scripts reçoivent `OnEndPlay` et ses composants sont détachés

#### Scenario: Volume changé par le jeu

- **WHEN** le jeu baisse le volume d'un bus pendant Play, puis Stop
- **THEN** le bus reprend le volume d'avant Play

#### Scenario: Vue de l'éditeur

- **WHEN** le jeu a posé un pipeline et une couleur de fond, puis Stop
- **THEN** le viewport reprend la grille, le gizmo, la couleur et la caméra de l'éditeur

### Requirement: Affichage simulé

En Play, un changement de résolution, de plein écran, de synchronisation verticale ou de cadence SHALL ne modifier ni la fenêtre de l'éditeur, ni le périphérique graphique, ni les réglages du projet. `GetDisplaySettings` SHALL rendre la dernière valeur demandée par le jeu, et au départ les réglages du projet.

#### Scenario: Écran d'options

- **WHEN** le jeu demande 1280 × 720 en plein écran pendant Play, puis lit ses réglages
- **THEN** il lit 1280 × 720 en plein écran, l'éditeur garde sa fenêtre, et le fichier projet enregistré ensuite est inchangé

### Requirement: Touche F5 pendant une session

`F5` SHALL lancer Play dans le mode choisi, et SHALL ne rien faire pendant une session.

#### Scenario: Scripts modifiés pendant Play

- **WHEN** `F5` est pressé pendant une session et que des scripts ont changé
- **THEN** la session continue et aucun message d'annulation n'est écrit

### Requirement: Play à distance

`play.start` SHALL accepter un `mode` (`open_world` ou `full_game`) et des `arguments`, tous deux facultatifs. Sans `mode`, il SHALL lancer le monde ouvert. `play.status` SHALL donner aussi le mode de la session et le nom du monde courant.

#### Scenario: Ancien client

- **WHEN** un client appelle `play.start` sans paramètre
- **THEN** le monde ouvert est lancé, comme avant ce changement

#### Scenario: Mode inconnu

- **WHEN** un client appelle `play.start` avec un `mode` inconnu
- **THEN** la commande est refusée avec les valeurs permises, et aucune session ne démarre

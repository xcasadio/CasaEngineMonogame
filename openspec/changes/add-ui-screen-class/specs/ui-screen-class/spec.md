## Purpose

Permettre à un écran décrit en données de nommer une classe du jeu, qui porte ses règles pendant que l'enveloppe garde la mise en page, les commandes et les animations.

## ADDED Requirements

### Requirement: Classe nommée par l'écran

Le moteur SHALL créer l'écran avec la classe que nomme le champ facultatif `screen_class_name` de l'enveloppe. La classe est cherchée par son nom complet dans les DLL de jeu inscrites, comme `mode_class_name`, et dérive de `DataDrivenScreen`. Tous les chemins qui ouvrent un écran en données MUST suivre cette règle.

#### Scenario: Ouverture par une commande

- **WHEN** une action `open_screen` vise un écran qui nomme `Game.ModeSelectScreen`
- **THEN** l'écran ouvert est une instance de cette classe, avec les commandes et les animations de l'enveloppe

#### Scenario: Écran sans classe

- **WHEN** l'enveloppe n'a pas de `screen_class_name`
- **THEN** l'écran s'ouvre et se comporte comme avant

### Requirement: Classe fausse refusée

Le moteur SHALL faire échouer l'ouverture quand la classe est absente, n'est pas instanciable ou ne dérive pas de `DataDrivenScreen`. L'erreur MUST nommer `screen_class_name`, la classe et le fichier de l'écran. L'asset retenu pour l'ouverture MUST être rendu.

#### Scenario: Classe absente

- **WHEN** aucune DLL de jeu ne contient la classe nommée
- **THEN** l'ouverture échoue avec une erreur qui nomme la classe et le fichier

#### Scenario: Mauvais type

- **WHEN** la classe nommée existe mais ne dérive pas de `DataDrivenScreen`
- **THEN** l'ouverture échoue avec une erreur qui nomme la classe et le type attendu

### Requirement: Ce que la classe reçoit

La classe SHALL être appelée une fois après le contrôle de l'enveloppe, avant la commande d'ouverture et la première image. Elle MUST pouvoir y lire les paramètres d'ouverture et y choisir le focus de départ.

#### Scenario: Paramètre d'ouverture

- **WHEN** l'écran est ouvert avec `arrival` = `back`
- **THEN** la classe lit `back` avant la première image

#### Scenario: Focus choisi

- **WHEN** la classe choisit un élément que `default_focus` ne nomme pas
- **THEN** cet élément reçoit le focus de départ

### Requirement: Échanges de commandes

La classe SHALL être prévenue du nom de chaque commande de son écran qui commence, avant ses actions, et SHALL pouvoir lancer une commande de l'enveloppe selon la règle d'un clic.

#### Scenario: Bouton sans action

- **WHEN** le joueur choisit un bouton dont la commande n'a aucune action
- **THEN** la classe reçoit le nom de la commande

#### Scenario: Écran qui attend

- **WHEN** la classe lance une commande pendant l'attente d'un fondu
- **THEN** la commande est refusée et la classe en est informée

### Requirement: Animations jouées par la classe

La classe SHALL pouvoir jouer et arrêter une animation déclarée dans `ui_animations`, sans passer par une commande et sans bloquer l'entrée. Des animations qui visent des éléments ou des propriétés différents MUST pouvoir jouer ensemble. Un nom non déclaré MUST être une erreur qui nomme l'écran et l'animation.

#### Scenario: Deux animations ensemble

- **WHEN** la classe joue deux animations d'éléments différents dans la même image
- **THEN** les deux avancent ensemble, et l'écran accepte toujours une commande

#### Scenario: Second appel pendant qu'elle joue

- **WHEN** la classe joue une animation déjà en cours
- **THEN** elle repart du début, et son `completed_command` part une seule fois, à la nouvelle fin

#### Scenario: Fin de l'animation

- **WHEN** une animation jouée par la classe se termine et déclare un `completed_command`
- **THEN** cette commande part selon la règle d'un clic : elle est perdue si l'écran attend, et une seule part si deux animations finissent dans la même image

#### Scenario: Arrêt

- **WHEN** la classe arrête une animation en cours
- **THEN** ses propriétés reprennent leur valeur d'avant, son `completed_command` ne part pas, et elle peut être jouée de nouveau

#### Scenario: Fermeture de l'écran

- **WHEN** l'écran se ferme pendant que des animations jouent
- **THEN** elles s'arrêtent, aucun `completed_command` ne part, et un appel ultérieur est sans effet

#### Scenario: Nom inconnu

- **WHEN** la classe joue une animation que `ui_animations` ne déclare pas
- **THEN** l'appel échoue avec une erreur qui nomme l'écran et l'animation

### Requirement: Classe non exécutée par l'éditeur

L'éditeur SHALL afficher l'aperçu d'un écran qui nomme une classe sans créer cette classe, même si elle est absente. Un écran fermé MUST NOT empêcher le déchargement de la DLL du jeu.

#### Scenario: Aperçu

- **WHEN** l'éditeur affiche un écran dont la classe a un constructeur qui échoue
- **THEN** l'aperçu se construit sans erreur

#### Scenario: Déchargement

- **WHEN** un écran d'une DLL de jeu a été ouvert puis fermé, et que la DLL est déchargée
- **THEN** la DLL est libérée

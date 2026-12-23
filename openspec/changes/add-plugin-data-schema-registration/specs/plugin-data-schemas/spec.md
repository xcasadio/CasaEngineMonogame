# Spec Delta

## Purpose

Permet au plugin de jeu de déclarer une fois ses types de données, avant tout chargement de contenu, avec le même comportement dans le launcher, l'éditeur et les tests.

## ADDED Requirements

### Requirement: Déclaration par le plugin
Le moteur SHALL donner au plugin qui reçoit un contexte d'initialisation le registre des schémas de données du projet. Un schéma déclaré pendant cette initialisation MUST être utilisable par tout chargement de contenu du même projet.

#### Scenario: Premier monde du launcher
- **GIVEN** un plugin qui déclare le schéma `my-game.rules` version 1
- **WHEN** le launcher ouvre le projet et qu'un script du premier monde charge un document de ce schéma
- **THEN** le document se charge sans qu'aucun script n'ait enregistré de schéma

#### Scenario: Premier projet de l'éditeur
- **GIVEN** un éditeur qui vient de démarrer et n'a pas encore créé son gestionnaire de contenu
- **WHEN** l'auteur ouvre un projet dont le plugin déclare un schéma
- **THEN** les documents de ce schéma se chargent dans le monde d'édition

#### Scenario: Test sans fenêtre
- **WHEN** un test initialise le plugin avec le registre d'un contexte d'exécution, puis charge un document par un gestionnaire de contenu lié à ce contexte
- **THEN** le document se charge comme dans le jeu

### Requirement: Registre propre au projet
Le registre SHALL appartenir au contexte d'exécution du projet et MUST NOT être global au processus. Le gestionnaire de contenu lié à un contexte MUST montrer le registre de ce contexte, y compris pour une copie du contexte.

#### Scenario: Deux contextes indépendants
- **WHEN** deux contextes d'exécution existent et qu'un schéma est déclaré dans le premier
- **THEN** un document de ce schéma se charge avec le premier et est refusé par le second comme non enregistré

#### Scenario: Copie d'un contexte
- **WHEN** un contexte est copié et qu'un schéma est déclaré dans l'original
- **THEN** la copie voit ce schéma

### Requirement: Play répété
Les déclarations du plugin SHALL rester valables pendant toute la session de l'éditeur tant que le plugin n'est pas rechargé. Démarrer ou arrêter le Play MUST NOT les répéter ni les retirer.

#### Scenario: Trois Play de suite
- **GIVEN** des scripts qui n'ont pas changé
- **WHEN** l'auteur lance et arrête le Play trois fois
- **THEN** les documents se chargent à chaque fois, sans erreur de doublon

### Requirement: Rechargement du plugin
Avant de charger une nouvelle version du plugin, le moteur SHALL retirer les schémas déclarés par la version précédente, puis prendre ceux de la nouvelle. Les schémas enregistrés par un hôte en dehors de l'initialisation du plugin MUST rester.

#### Scenario: Type modifié
- **GIVEN** un plugin qui déclare `my-game.rules` version 1
- **WHEN** l'auteur modifie la classe de données et que l'éditeur recharge les scripts
- **THEN** les documents sont lus avec la nouvelle classe, sans erreur de doublon

#### Scenario: Schéma abandonné
- **WHEN** la nouvelle version du plugin ne déclare plus un schéma
- **THEN** un document de ce schéma est refusé comme non enregistré

#### Scenario: Compilation en échec
- **WHEN** la compilation des scripts échoue
- **THEN** l'ancien plugin et ses schémas restent en place

#### Scenario: Schéma d'un hôte
- **GIVEN** un schéma enregistré par l'hôte avant l'ouverture du projet
- **WHEN** le plugin est chargé puis rechargé
- **THEN** le schéma de l'hôte est toujours enregistré

### Requirement: Documents déjà en mémoire
Un document chargé avant un rechargement SHALL rester lisible après, avec le type que le plugin courant associe à son schéma. Il MUST NOT garder de référence vers un type de la version précédente.

#### Scenario: Document encore tenu
- **GIVEN** un document tenu pendant le rechargement
- **WHEN** il est lu avec la nouvelle classe de données
- **THEN** la lecture réussit si son contenu convient à cette classe

#### Scenario: Schéma retiré
- **WHEN** un document tenu est lu alors que son schéma n'est plus enregistré
- **THEN** la lecture échoue avec un message qui nomme le schéma et sa version

### Requirement: Déchargement de l'ancienne version
Après un rechargement, les schémas et la lecture des documents MUST NOT retenir l'ancienne version du plugin au-delà de la lecture suivante d'un document par le nouveau plugin, quand cette lecture a lieu plus d'une seconde après la dernière utilisation de l'ancienne version. Sans document lu, ils MUST NOT la retenir du tout.

#### Scenario: Aucun document chargé
- **GIVEN** un plugin qui a déclaré un schéma dont aucun document n'a été chargé
- **WHEN** l'éditeur recharge le plugin et que rien d'autre ne retient l'ancienne version
- **THEN** l'ancienne version est libérée de la mémoire

#### Scenario: Libération à la lecture suivante
- **GIVEN** un plugin dont un document a été chargé, lu ou modifié, puis un rechargement
- **WHEN** un document est lu avec le nouveau plugin, plus d'une seconde après la dernière utilisation de l'ancienne version, et que rien d'autre ne la retient
- **THEN** l'ancienne version est libérée de la mémoire

### Requirement: Changement de projet
Ouvrir ou créer un projet SHALL retirer les schémas du plugin du projet précédent, même si le nouveau projet n'a pas de plugin.

#### Scenario: Projet sans plugin
- **GIVEN** un projet ouvert dont le plugin déclare un schéma
- **WHEN** l'auteur ouvre dans le même éditeur un projet sans plugin
- **THEN** ce schéma n'est plus enregistré

### Requirement: Doublon ou erreur du plugin
Un schéma déclaré deux fois avec le même identifiant et la même version SHALL être refusé par une erreur qui les nomme. Si l'initialisation du plugin échoue, toutes ses déclarations MUST être retirées et l'erreur MUST remonter à l'appelant.

#### Scenario: Doublon dans le plugin
- **WHEN** le plugin déclare deux fois `my-game.rules` version 1
- **THEN** l'ouverture du projet échoue, le message nomme le schéma et la version, et aucune déclaration du plugin ne reste

#### Scenario: Deux versions du même schéma
- **WHEN** le plugin déclare `my-game.rules` en version 1 et en version 2
- **THEN** les deux sont acceptées

#### Scenario: Correction après une erreur
- **GIVEN** un plugin dont l'initialisation a échoué
- **WHEN** l'auteur le corrige et recharge
- **THEN** ses schémas sont acceptés sans erreur de doublon

### Requirement: Compatibilité
Les plugins existants SHALL compiler et s'initialiser sans changement. Les fichiers de données, de projet et de catalogue MUST garder leur format et leur contenu.

#### Scenario: Plugin sans contexte
- **WHEN** un projet utilise un plugin qui ne reçoit pas de contexte
- **THEN** il s'initialise comme avant

#### Scenario: Enregistrement direct par un hôte
- **WHEN** un hôte enregistre un schéma par son gestionnaire de contenu, comme avant ce changement
- **THEN** les documents de ce schéma se chargent

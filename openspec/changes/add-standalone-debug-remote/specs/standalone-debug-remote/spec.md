# Spec Delta

## Purpose

Décrit comment une ligne de commande ou un agent pilote un jeu lancé seul, l'arrête sur une erreur, en tire un constat et compare deux images.

## ADDED Requirements

### Requirement: Accès local, éteint par défaut

Un jeu lancé seul SHALL ouvrir l'accès distant seulement si la variable d'environnement `CASAENGINE_DEBUG_REMOTE` vaut 1. L'accès SHALL garder les protections de celui de l'éditeur : tuyau local, utilisateur courant, jeton, refus en administrateur. Il MUST NOT ouvrir de port réseau, ni réserver un argument du jeu.

#### Scenario: Lancement ordinaire

- **WHEN** un jeu est lancé sans la variable
- **THEN** aucun tuyau ni aucune fiche de découverte n'existe

#### Scenario: Jeu publié

- **WHEN** un jeu publié sans les outils est lancé avec la variable
- **THEN** l'accès n'existe pas et le journal le dit

### Requirement: Cible sans ambiguïté

La découverte SHALL dire si un serveur est un éditeur ou un jeu. Sans précision, la CLI et le MCP SHALL viser l'éditeur, même si un jeu plus récent tourne. S'il y a plusieurs jeux et aucun choix, la commande MUST échouer en donnant leur liste.

#### Scenario: Éditeur et jeu ouverts

- **WHEN** un jeu est lancé après l'éditeur et une commande ne précise rien
- **THEN** elle va à l'éditeur

#### Scenario: Deux jeux

- **WHEN** deux jeux tournent et la cible « jeu » est demandée sans numéro
- **THEN** la commande échoue et cite les deux numéros

### Requirement: Mêmes outils que dans l'éditeur

Un jeu seul SHALL répondre à `debug.list`, `debug.get`, `debug.set` et `debug.run` comme l'éditeur, en pause aussi.

#### Scenario: Avance image par image

- **WHEN** un agent met le jeu en pause, puis demande trois avances
- **THEN** la réponse arrive après la troisième, avec son numéro d'image

### Requirement: Pause à la première erreur

Quand l'outil est coché, une erreur journalisée, sur n'importe quel fil, SHALL mettre le jeu en pause avant l'image suivante et garder son message. Après une reprise, la même erreur MUST NOT arrêter le jeu de nouveau. L'outil SHALL être décoché par défaut.

#### Scenario: Erreur répétée

- **WHEN** un dessin échoue à chaque image et l'utilisateur reprend le jeu
- **THEN** le jeu continue, et une erreur différente l'arrête encore

#### Scenario: Erreur venue du son

- **WHEN** le fil audio journalise une erreur
- **THEN** le jeu est en pause à l'image suivante, sans interblocage

### Requirement: Pause demandée par un script

Un script SHALL pouvoir demander la pause avec une raison. Outils éteints ou retirés, la demande MUST NOT avoir d'effet.

#### Scenario: Condition d'un jeu

- **WHEN** un script demande la pause parce qu'une valeur est négative
- **THEN** le jeu s'arrête et la raison se lit à distance

### Requirement: Image du jeu

L'accès distant SHALL rendre l'image affichée par le jeu, sans le menu des outils sauf demande contraire. L'image SHALL être écrite dans le dossier prévu, jamais ailleurs.

#### Scenario: Menu ouvert

- **WHEN** une image est demandée avec le menu des outils ouvert
- **THEN** le menu n'y figure pas

### Requirement: Constat en une commande

`debug.report` SHALL rendre, pour une même image du jeu : l'image, son numéro, le monde, l'état de la pause, les valeurs des outils, les erreurs et la fin du journal. Dans l'éditeur, la commande SHALL marcher pendant le Play.

#### Scenario: Constat d'un jeu en marche

- **WHEN** un agent demande un constat sans mettre en pause
- **THEN** le numéro d'image et les valeurs sont ceux de l'image rendue

### Requirement: Comparer deux images

La comparaison SHALL donner la part de pixels qui diffèrent au-delà d'une tolérance par couleur, l'écart maximal et la zone touchée. Elle SHALL dire si le résultat est sous la limite demandée, et écrire une image de différence. Des tailles différentes MUST être un échec clair.

#### Scenario: Images identiques

- **WHEN** une image est comparée à elle-même
- **THEN** la part de pixels différents est 0

#### Scenario: Objet déplacé

- **WHEN** un objet a bougé entre les deux images
- **THEN** la comparaison échoue et donne la zone de l'objet

### Requirement: Outils éteints, tout s'arrête

Outils éteints, l'accès d'un jeu lancé seul MUST refuser toute commande à son entrée, lectures comprises, et terminer celles en attente. Seules `game.status`, `editor.hello` et `commands.list` SHALL répondre. `game.status` SHALL dire si les outils sont allumés, le nom du projet et, outils allumés, le nom du monde, sans aucun chemin. Les commandes de l'éditeur ne changent pas.

#### Scenario: Une commande outils éteints
- **WHEN** le jeu a éteint ses outils et qu'un client demande `entity.get`
- **THEN** la commande est refusée avec `The debug tools are off.`

#### Scenario: L'état outils éteints
- **WHEN** le jeu a éteint ses outils et qu'un client demande `game.status`
- **THEN** la réponse porte `tools_enabled` à faux et le nom du projet, sans nom de monde

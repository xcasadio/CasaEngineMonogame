# ui-screen-animations Specification

## Purpose

Décrire les animations nommées qu'un écran piloté par les données déclare dans son enveloppe `.uiscreen` : leur format, leur vérification au chargement, leur lecture par une action et la commande lancée à leur fin.

## Requirements

### Requirement: Animations nommées déclarées dans l'enveloppe

Le moteur SHALL lire dans l'enveloppe `.uiscreen` un tableau optionnel `ui_animations` dont chaque entrée est un objet portant un `name`, un objet `animation` et, en option, une `completed_command`. Un nom SHALL être non vide et unique dans l'écran, sans quoi le chargement de l'écran échoue. Un `.uiscreen` sans `ui_animations` se charge comme avant.

#### Scenario: Animation sans nom

- **WHEN** une entrée de `ui_animations` n'a pas de `name`
- **THEN** le chargement de l'écran échoue avec l'erreur que l'animation n'a pas de nom

#### Scenario: Animation déclarée deux fois

- **WHEN** deux entrées de `ui_animations` portent le même `name`
- **THEN** le chargement de l'écran échoue avec l'erreur que l'animation est déclarée deux fois

#### Scenario: Enveloppe sans animations

- **WHEN** un `.uiscreen` existant ne porte pas `ui_animations`
- **THEN** l'écran se charge et se comporte comme avant ce changement

### Requirement: Format de l'arbre d'animation

Le moteur SHALL lire l'objet `animation` au format de document d'animation de MGUI (`UIAnimationSerializer`) : storyboard, séquence, délai, propriété ou keyframes, imbriqués. Un nœud vise l'élément XAML que nomme son `element`, sinon celui de son parent ; la racine vise par défaut la fenêtre de l'écran. Les durées sont des temps, jamais des nombres d'images.

#### Scenario: Glissement d'un élément nommé

- **WHEN** une animation déclare un nœud propriété `RenderTransform.Translation` de `-320,0` à `0,0` sur 0,2 s, avec `element` = `logo`
- **THEN** à sa lecture, l'élément XAML `logo` glisse de 320 pixels vers sa place en 0,2 s

#### Scenario: Racine sans élément

- **WHEN** le nœud racine ne nomme aucun `element`
- **THEN** il vise la fenêtre de l'écran

### Requirement: Vérification de l'arbre au chargement

Le moteur SHALL refuser au chargement de l'écran, en nommant l'enveloppe et l'animation, une animation absente ou mal formée : version inconnue, type de nœud inconnu, propriété animable inconnue ou appliquée à un élément qui ne la porte pas, valeur illisible, ou élément nommé absent du XAML.

#### Scenario: Élément absent

- **WHEN** un nœud nomme l'élément `title` et le XAML ne déclare aucun élément de ce nom
- **THEN** le chargement de l'écran échoue avec l'erreur que l'animation vise un élément qui n'existe pas

#### Scenario: Propriété inconnue

- **WHEN** un nœud anime la propriété `Glow`
- **THEN** le chargement de l'écran échoue avec l'erreur que la propriété n'est pas animable

### Requirement: Lecture pilotée par le temps

Le moteur SHALL faire avancer une animation jouée avec le temps écoulé de l'horloge d'animation de l'interface. L'état d'une animation à un instant donné SHALL ne pas dépendre du nombre d'images affichées pendant ce temps.

#### Scenario: Cadences différentes

- **WHEN** la même animation d'une seconde est jouée une fois à 30 images par seconde et une fois à 60
- **THEN** au bout de 0,5 s les deux lectures donnent la même valeur animée

### Requirement: Relance d'une animation en cours

Le moteur SHALL, quand une action relance une animation qui tourne encore, la reprendre à son début. La commande de fin n'est lancée qu'à la fin de la dernière lecture.

#### Scenario: Relance avant la fin

- **WHEN** une animation de 2 s portant une `completed_command` est relancée au bout d'une seconde
- **THEN** sa commande de fin n'est lancée qu'une fois, 2 s après la relance

### Requirement: Commande de fin d'animation

Le moteur SHALL, quand une animation qui nomme une `completed_command` se termine, lancer cette commande selon les mêmes règles qu'un clic sur un bouton : rien n'est lancé si une autre commande tourne ou si l'écran n'est pas en haut de sa pile. Une `completed_command` qui ne désigne aucune commande déclarée SHALL faire échouer le chargement.

#### Scenario: Sortie au bout du délai

- **WHEN** une animation de 20 s nomme la commande `exit` et se termine sans interruption
- **THEN** la commande `exit` est lancée à la fin de l'animation

#### Scenario: Une autre commande tourne

- **WHEN** l'animation se termine pendant qu'une commande lancée par une entrée attend la fin d'un fondu
- **THEN** la commande de fin n'est pas lancée

#### Scenario: Commande de fin inconnue

- **WHEN** une animation nomme la commande de fin `leave` et `ui_commands` ne la déclare pas
- **THEN** le chargement de l'écran échoue avec l'erreur que l'animation nomme une commande non déclarée

### Requirement: Animations arrêtées à la fermeture de l'écran

Le moteur SHALL arrêter les animations d'un écran quand il est fermé, et SHALL ne lancer alors aucune commande de fin.

#### Scenario: Fermeture pendant la lecture

- **WHEN** un écran est fermé pendant qu'une de ses animations portant une `completed_command` tourne
- **THEN** l'animation s'arrête et sa commande de fin n'est pas lancée

### Requirement: Écriture du document par un outil

Un outil SHALL pouvoir écrire, avec le code du moteur et sans écran ouvert ni élément d'interface vivant, le document `animation` d'une entrée de `ui_animations`, en nommant les éléments XAML visés par ses nœuds. Le document écrit SHALL être celui que l'écran relit au chargement. L'écriture SHALL refuser, avec un message qui nomme le nœud fautif, ce que le format refuse et un nom d'élément vide.

#### Scenario: Animation écrite par un outil puis jouée

- **WHEN** un outil écrit une séquence dont un nœud propriété `RenderTransform.Translation` de `-320,0` à `0,0` sur 0,2 s nomme l'élément `logo`, et un écran dont le XAML déclare `logo` la déclare dans `ui_animations`
- **THEN** l'écran se charge, et la lecture de l'animation fait glisser `logo` de 320 pixels vers sa place en 0,2 s

#### Scenario: Nom d'élément vide

- **WHEN** un outil écrit un document dont un nœud reçoit un nom d'élément vide
- **THEN** l'écriture échoue avec une erreur qui nomme ce nœud par son chemin dans l'arbre

#### Scenario: Chemin de propriété inconnu

- **WHEN** un outil écrit un nœud propriété dont le chemin n'est pas un chemin animable connu
- **THEN** l'écriture échoue avec une erreur qui nomme ce nœud, comme pour un document écrit depuis un écran ouvert

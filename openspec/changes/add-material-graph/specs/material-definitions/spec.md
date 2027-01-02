# Spec Delta

## Purpose

Décrire les types de matériau qu'un projet déclare par un fichier `.matdef`, sans classe C#, et leur effet sur les matériaux, l'éditeur et la publication.

## ADDED Requirements

### Requirement: Fichier de définition

Un projet SHALL pouvoir déclarer un type de matériau par un asset `.matdef` en version 1 : un effet, une liste de réglages typés et, facultatifs, un mode de surface et les deux faces. Le moteur SHALL refuser une version plus récente, une clé en double, un type inconnu et un nom réservé au moteur, avec le fichier et le champ fautifs.

#### Scenario: Effet écrit à la main

- **WHEN** un `.fx` du projet et un `.matdef` de trois réglages sont au catalogue, et qu'un `.material` cite ce `.matdef`
- **THEN** le modèle statique est dessiné avec les trois valeurs du `.material`, sans code C#

#### Scenario: Nom réservé

- **WHEN** un réglage vise le paramètre `FogColor`
- **THEN** le `.matdef` est refusé et le message nomme le fichier et le réglage

### Requirement: Matériaux existants inchangés

Le format `.material` SHALL rester le même. Un `.material` d'un type intégré SHALL se lire, se dessiner et s'enregistrer comme avant, et SHALL toujours refuser une clé inconnue.

#### Scenario: Matériaux du dépôt

- **WHEN** chaque `.material` du dépôt est lu puis enregistré
- **THEN** ses octets sont ceux qu'écrivait la version précédente

### Requirement: Réglage retiré ou changé de type

Pour un type de projet, une clé inconnue ou une valeur du mauvais type SHALL être ignorée avec un seul avertissement par matériau et par clé, et la valeur par défaut SHALL s'appliquer.

#### Scenario: Réglage retiré

- **WHEN** un réglage est retiré du `.matdef` alors que deux matériaux lui donnent une valeur
- **THEN** les deux matériaux se dessinent avec leurs autres valeurs

#### Scenario: Réglage renommé

- **WHEN** seul le `name` d'un réglage change
- **THEN** chaque matériau garde sa valeur

### Requirement: Valeur hors bornes

Une valeur hors des bornes d'un réglage d'un type de projet SHALL être ramenée à la borne la plus proche, dans un matériau comme en valeur par objet, avec un avertissement qui nomme le fichier, le réglage, la valeur lue et la valeur retenue. L'avertissement SHALL être unique par matériau et par réglage.

#### Scenario: Matériau hors bornes

- **WHEN** un `.material` donne 12 à un réglage borné à 8
- **THEN** il est dessiné avec 8, un avertissement le dit, et l'enregistrement suivant écrit 8

#### Scenario: Valeur par objet hors bornes

- **WHEN** une entité donne 0 à un réglage dont le minimum est 0,5
- **THEN** elle est dessinée avec 0,5 et un avertissement le dit

### Requirement: Mode de surface

Quand le `.matdef` donne `surface`, il SHALL fixer la file, le mélange et la profondeur de tous ses matériaux ; quand il donne `two_sided`, il SHALL fixer leurs faces. Un état que le `.matdef` ne fixe pas SHALL venir du `.material`.

#### Scenario: Passage en Masked

- **WHEN** `surface` passe d'`Opaque` à `Masked`
- **THEN** les matériaux de ce type passent dans la file du test alpha sans être modifiés

### Requirement: Valeurs isolées et sans allocation

Chaque dessin SHALL envoyer toutes les valeurs du matériau, et SHALL ne rien allouer. Le filtrage demandé par un effet MUST ne pas rester en place pour le matériau suivant.

#### Scenario: Deux matériaux du même type

- **WHEN** un bouclier bleu et un rouge sont dessinés l'un après l'autre, dans les deux ordres
- **THEN** chacun garde ses valeurs et ses textures

#### Scenario: Matériau suivant

- **WHEN** un effet qui demande un filtrage par point est suivi d'un matériau intégré en filtrage linéaire
- **THEN** ce dernier est dessiné en linéaire

### Requirement: Valeur par objet

Une entité SHALL pouvoir changer tout réglage d'un type de projet, sauf une texture, sans modifier le matériau.

#### Scenario: Une couleur par objet

- **WHEN** deux entités partagent un matériau et que l'une change sa couleur
- **THEN** l'autre garde celle du matériau

### Requirement: Temps du monde

L'effet d'un type de projet SHALL recevoir le temps du monde qui le dessine, en secondes, échelle de temps comprise (`World.ScaledTime`).

#### Scenario: Pause

- **WHEN** le jeu est en pause
- **THEN** la surface animée s'arrête, et reprend au même point

### Requirement: Édition

L'Inspector SHALL montrer les réglages d'un type de projet avec leur nom, leurs bornes et leur annulation. L'éditeur SHALL créer un matériau depuis un `.matdef`, et SHALL prendre en compte sans rouvrir le projet un `.matdef` ou un `.fx` modifié ou ajouté.

#### Scenario: Réglage ajouté dans le fichier

- **WHEN** un réglage est ajouté à la main dans un `.matdef` utilisé par un matériau ouvert
- **THEN** sa ligne apparaît dans l'Inspector et les modèles du monde sont redessinés

#### Scenario: Fichier cassé

- **WHEN** le `.matdef` enregistré n'est plus lisible
- **THEN** l'erreur est affichée et la dernière définition valide reste utilisée

### Requirement: Publication d'une définition

Un jeu publié SHALL contenir les `.matdef` et l'effet compilé, et SHALL dessiner la même image que le projet, sans compilateur ni source d'effet.

#### Scenario: Jeu publié

- **WHEN** l'exemple est publié puis lancé hors du dépôt
- **THEN** ses matériaux s'affichent et le dossier ne contient ni `.fx` ni `.materialgraph`

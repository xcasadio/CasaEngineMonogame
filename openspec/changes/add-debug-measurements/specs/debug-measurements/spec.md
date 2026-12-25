# Spec Delta

## Purpose

Décrit comment un outil mesure le temps, les dessins et la mémoire d'un jeu, et compare deux réglages.

## ADDED Requirements

### Requirement: Mesure éteinte sans coût

La mesure SHALL être éteinte par défaut. Éteinte, elle MUST NOT allouer de mémoire pendant une image. Dans un jeu publié sans les outils, les étapes MUST NOT exister dans le code du moteur.

#### Scenario: Outils éteints

- **WHEN** un jeu tourne mille images sans mesure
- **THEN** la mesure n'a alloué aucun octet

#### Scenario: Jeu publié

- **WHEN** le launcher est publié sans les outils
- **THEN** les types des outils de mesure sont absents de la DLL du moteur

### Requirement: Temps par étape

Pendant une mesure, l'outil SHALL donner pour chaque étape son temps total, son temps propre et son nombre d'appels, avec les étapes qu'elle contient. Une étape restée ouverte à cause d'une exception MUST NOT fausser l'image suivante. Des étapes trop nombreuses SHALL être comptées et signalées.

#### Scenario: Étapes imbriquées

- **WHEN** une étape de 5 ms en contient une de 3 ms
- **THEN** son temps total est 5 ms et son temps propre 2 ms

#### Scenario: Exception dans une étape

- **WHEN** le dessin lève une exception au milieu d'une étape
- **THEN** cette image est écartée et la suivante est mesurée normalement

### Requirement: Totaux de dessin complets

L'outil SHALL donner le nombre réel de dessins, de primitives et de changements de cible de l'image, sprites, interface et post-traitement compris. Les dessins du menu des outils MUST être comptés à part.

#### Scenario: Menu ouvert

- **WHEN** le menu des outils est ouvert sur une scène immobile
- **THEN** le total du jeu ne change pas

### Requirement: Courbe et à-coups

L'outil SHALL montrer une courbe du temps des dernières images et retenir les à-coups récents, avec leur heure, leur durée et leur étape la plus lente. Le seuil d'un à-coup SHALL être réglable.

#### Scenario: Image lente

- **WHEN** une image dépasse le seuil
- **THEN** elle est retenue avec l'étape qui a pris le plus de temps

### Requirement: Mémoire

L'outil SHALL donner les octets alloués par image sur le fil du jeu, les passages du ramasse-miettes par génération et les cibles de rendu gardées.

#### Scenario: Script qui alloue

- **WHEN** un script alloue 10 000 octets à chaque image
- **THEN** la valeur affichée est d'au moins 10 000 octets par image

### Requirement: Comparer deux réglages

L'outil SHALL mesurer deux périodes, A puis B, d'une durée réglable en secondes. Il SHALL donner la médiane, le 95e centile et leur écart, au total et par étape. Il SHALL donner la dispersion de chaque période et MUST NOT juger l'écart : ni prouvé, ni significatif. Un changement de monde ou de pause pendant une période SHALL l'invalider avec sa raison.

#### Scenario: Écart réel

- **WHEN** B a une étape nettement plus courte que A
- **THEN** la comparaison donne l'écart et nomme l'étape

#### Scenario: Aucun changement

- **WHEN** A et B sont mesurées avec les mêmes réglages
- **THEN** un écart observé peut s'afficher, avec la dispersion de chaque période et sans jugement

### Requirement: Export

L'outil SHALL écrire une mesure en CSV et en JSON, avec la version du moteur, la carte graphique et la taille de l'image, dans son dossier de sortie seulement. Il SHALL rendre le chemin écrit.

#### Scenario: Export demandé par un agent

- **WHEN** un agent lance l'export par `debug.run`
- **THEN** les fichiers existent dans le dossier de sortie et leur chemin se lit par `debug.get`

### Requirement: Temps de la carte graphique

Quand la carte le permet, l'outil SHALL donner le temps de chaque passe de rendu sans bloquer le jeu. Sinon, il MUST être indisponible avec sa raison, et MUST NOT montrer une estimation.

#### Scenario: Carte sans cette fonction

- **WHEN** les fonctions d'horodatage manquent
- **THEN** l'outil est indisponible et dit pourquoi

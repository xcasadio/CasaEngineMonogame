# Spec Delta

## Purpose

Décrire comment se répète un son décrit par un `.sound` : où la boucle reprend, où elle finit, et ce qui se passe quand le réglage est invalide ou que le backend audio ne sait pas l'appliquer.

## ADDED Requirements

### Requirement: Point de reprise d'un son court en boucle

Le moteur SHALL jouer une fois en entier un son court (`is_streaming` faux) en boucle, puis répéter sans trou la partie qui va de `loop_start_sample` à la fin du fichier. La valeur SHALL être une position dans le son décodé, en échantillons par canal, à la fréquence du fichier. La même valeur SHALL donner la même boucle que pour un son en flux (`MusicPlayer.cs`, ADR-0074).

#### Scenario: Attaque jouée une seule fois

- **WHEN** un son court en boucle de 3000 échantillons a `loop_start_sample` à 1000
- **THEN** les échantillons 0 à 2999 sont joués, puis 1000 à 2999 se répètent

#### Scenario: Boucle demandée par l'appel

- **WHEN** un `.sound` court sans boucle, avec `loop_start_sample` à 1000, est joué avec la boucle demandée par l'appel
- **THEN** la boucle reprend à l'échantillon 1000

#### Scenario: Son sans boucle

- **WHEN** un son court sans boucle a `loop_start_sample` à 1000
- **THEN** il est joué une fois en entier, puis s'arrête

#### Scenario: Fichier de variation

- **WHEN** le tirage choisit un fichier de variation
- **THEN** le point de reprise s'applique à ce fichier et sa boucle finit à la fin de ce fichier

### Requirement: Fichiers existants inchangés

Un `.sound` sans `loop_start_sample`, ou avec la valeur 0, SHALL boucler depuis le début du fichier comme avant. L'enregistrement SHALL n'écrire la clé que si elle n'est pas nulle.

#### Scenario: Son sans la clé

- **WHEN** un `.sound` court en boucle sans `loop_start_sample` est joué puis enregistré
- **THEN** le fichier entier se répète, et le `.sound` enregistré ne contient pas la clé

### Requirement: Point de reprise hors du fichier

Quand `loop_start_sample` est égal ou supérieur à la longueur du fichier joué, le moteur SHALL avertir en nommant le son, puis répéter le fichier entier. Il SHALL ne pas lever d'exception.

#### Scenario: Valeur égale à la longueur

- **WHEN** un son court en boucle de 3000 échantillons a `loop_start_sample` à 3000
- **THEN** le journal reçoit un avertissement avec le nom du son, et les échantillons 0 à 2999 se répètent

### Requirement: Boucle conservée pendant la lecture

Le moteur SHALL garder le point de reprise quand la hauteur, le volume, le panoramique ou le bus change, pendant un fondu, et après une pause.

#### Scenario: Pause dans la partie répétée

- **WHEN** la voix est mise en pause dans la partie répétée, puis reprise
- **THEN** elle continue à la même position, et le tour suivant reprend à `loop_start_sample`

#### Scenario: Son joué plus aigu

- **WHEN** le même son est joué une octave plus haut
- **THEN** la même partie du fichier se répète, deux fois plus vite

### Requirement: Boucle indépendante de la cadence d'images

La suite d'échantillons produite par une voix en boucle, à partir de son départ, SHALL être la même quelle que soit la cadence des mises à jour du jeu.

#### Scenario: 30, 60 et 144 images par seconde

- **WHEN** le même son en boucle est rendu pendant 5 secondes avec des mises à jour à 30, 60, puis 144 images par seconde
- **THEN** les trois sorties sont identiques

### Requirement: Backend sans boucle partielle

Quand le backend audio ne sait pas répéter une partie d'un son court, il SHALL répéter le fichier entier et SHALL le signaler dans le journal, sans un message par lecture.

#### Scenario: Backend MonoGame

- **WHEN** un son court en boucle avec `loop_start_sample` à 1000 est joué plusieurs fois de suite avec le backend MonoGame
- **THEN** le fichier entier se répète, et le journal reçoit un seul avertissement

### Requirement: Réglage dans l'éditeur

L'Inspector d'un son SHALL montrer `loop_start_sample` en échantillons, modifiable et annulable, et actif seulement si le son est en boucle. Les commandes à distance `sound.get` et `sound.set_property` SHALL lire et modifier la même clé.

#### Scenario: Modification puis annulation

- **WHEN** l'auteur passe le début de boucle de 0 à 44100, puis annule
- **THEN** la valeur revient à 0

#### Scenario: Aperçu

- **WHEN** l'auteur lance l'aperçu d'un son court en boucle dont le début de boucle vaut 44100
- **THEN** l'aperçu répète la partie qui commence à l'échantillon 44100

#### Scenario: Valeur négative à distance

- **WHEN** `sound.set_property` reçoit -1 pour `loop_start_sample`
- **THEN** la commande est refusée et le son ne change pas

# skeletal-clip-event-editing Specification

## Purpose

Décrit comment on modifie les événements d'un clip de squelette dans sa timeline et dans l'Inspector, comment on les enregistre, et où se règle l'aperçu du clip.

## Requirements

### Requirement: Ajouter un événement dans la timeline

La timeline du clip SHALL toujours montrer une piste Events modifiable. Un événement SHALL s'ajouter par double-clic dans le vide de cette piste ou par le menu du clic droit, au curseur, et par le bouton d'ajout, le menu ou la touche Inser, à la tête de lecture. Le nouvel événement SHALL être le seul choisi.

#### Scenario: Double-clic

- **WHEN** l'utilisateur double-clique dans le vide de la piste Events à 0,5 s
- **THEN** un événement apparaît à 0,5 s, et l'Inspector montre ses champs

#### Scenario: Clip sans événement

- **WHEN** l'utilisateur ouvre un clip qui n'a aucun événement
- **THEN** la piste Events est visible et accepte un premier événement

### Requirement: Choisir et déplacer

Un clic SHALL choisir un événement, et Ctrl+clic SHALL en ajouter un au choix ou l'en retirer. Glisser un événement choisi SHALL déplacer tout le choix en gardant les écarts. Pendant le glisser, le temps et le numéro d'image SHALL être affichés. L'événement SHALL se poser sur une image de 1/60 s et être attiré par la tête de lecture et par les autres événements proches. À la souris, il MUST NOT aller avant 0 s ni après la fin du clip, et il SHALL pouvoir être posé à 0 s. Échap SHALL annuler le glisser.

#### Scenario: Déplacer un groupe contre la fin

- **WHEN** deux événements séparés de 0,2 s sont glissés au-delà de la fin
- **THEN** le second s'arrête à la fin du clip, et le premier reste 0,2 s avant

#### Scenario: Poser au début

- **WHEN** un événement est glissé avant le début du clip
- **THEN** il se pose à 0 s, et l'enregistrement garde ce temps

#### Scenario: Abandonner

- **WHEN** l'utilisateur appuie sur Échap pendant un glisser
- **THEN** l'événement garde son temps, et rien n'est ajouté à l'historique

### Requirement: Supprimer, dupliquer, copier et coller

Ces actions SHALL avoir les mêmes touches que dans l'animation 2D : Suppr ou Retour arrière, Ctrl+D, Ctrl+C, Ctrl+V, et Ctrl pendant un glisser pour dupliquer. Elles SHALL agir sur tout le choix, et une copie SHALL garder tous les paramètres. Coller dans un autre clip ouvert SHALL être possible.

#### Scenario: Coller dans un autre clip

- **WHEN** l'utilisateur copie un événement avec un son, puis colle dans la timeline d'un autre clip
- **THEN** l'événement y apparaît à la tête de lecture avec le même nom et le même son

### Requirement: Événements au même instant

Plusieurs événements SHALL pouvoir partager un instant ; leur ordre SHALL être gardé, à l'écran comme dans le fichier. Chacun SHALL rester accessible. Deux événements égaux en tout MUST NOT coexister à la suite d'un ajout, d'une copie ou d'un déplacement.

#### Scenario: Atteindre celui qui est dessous

- **WHEN** deux événements sont à 0,3 s et l'utilisateur fait un clic droit dessus
- **THEN** le menu permet de choisir l'un ou l'autre par son nom

#### Scenario: Doublon

- **WHEN** l'utilisateur colle un événement là où un événement identique existe
- **THEN** rien n'est ajouté, et un message le dit

### Requirement: L'Inspector suit le choix

Avec un événement choisi, l'Inspector SHALL montrer ses paramètres et MUST NOT montrer ceux du clip : temps, nom, son, volume, os, suivi, groupe et sons par surface. Sans choix, il SHALL montrer les informations du clip. Avec plusieurs événements choisis, il SHALL dire combien. Un bouton et Échap SHALL ramener au clip sans déplacer la tête de lecture.

#### Scenario: Passer d'un événement au clip

- **WHEN** un événement est choisi et l'utilisateur clique sur le bouton de retour
- **THEN** l'Inspector montre le clip, et aucun événement n'est choisi

#### Scenario: Événement à 0 s

- **WHEN** l'utilisateur tape 0 comme temps d'un événement
- **THEN** la valeur est acceptée, sans avertissement

### Requirement: Ne rien répéter dans l'Inspector

L'Inspector MUST NOT répéter la durée, le nombre ni la liste des événements, que la timeline montre. La période de boucle SHALL être montrée seulement quand elle dépasse la durée.

#### Scenario: Période de boucle égale à la durée

- **WHEN** rien n'est choisi et le clip boucle sur sa durée
- **THEN** l'Inspector ne montre ni la durée ni la période de boucle

### Requirement: Annuler

Chaque geste et chaque champ validé SHALL être une seule entrée de l'historique, même pour plusieurs événements. Annuler et rétablir SHALL remettre les événements et le choix. Changer de choix MUST NOT ajouter d'entrée.

#### Scenario: Annuler une suppression de groupe

- **WHEN** l'utilisateur supprime trois événements puis annule
- **THEN** les trois reviennent, avec leurs paramètres, et sont choisis

### Requirement: Enregistrer sans rien perdre

Un clip dont les événements ont changé SHALL être marqué modifié, s'enregistrer comme les autres documents et poser la question avant de se fermer. L'enregistrement SHALL ne changer que les événements du fichier, sans changement de format. Un événement que le jeu refuserait de charger SHALL empêcher l'enregistrement, avec un message qui nomme l'événement et le champ, et le fichier MUST NOT être touché.

#### Scenario: Os inconnu

- **WHEN** un événement collé cite un os absent du squelette et l'utilisateur enregistre
- **THEN** le fichier reste intact, et le message nomme l'événement et l'os

#### Scenario: Rouvrir un clip modifié

- **WHEN** l'utilisateur ouvre de nouveau, depuis le Content Browser, un clip modifié déjà ouvert
- **THEN** son onglet revient devant, avec ses changements

### Requirement: Garder les événements au réimport

Un réimport du modèle SHALL garder les événements enregistrés du clip. Il SHALL être refusé tant que le clip est modifié et non enregistré.

#### Scenario: Réimport

- **WHEN** l'utilisateur ajoute un événement, enregistre, puis réimporte le modèle
- **THEN** le mouvement suit la source, et l'événement est toujours là

#### Scenario: Clip non enregistré

- **WHEN** l'utilisateur réimporte le modèle alors que le clip est modifié
- **THEN** le réimport est refusé avec un message qui nomme le clip, et aucun fichier ne change

### Requirement: Réglages d'aperçu au-dessus du viewport

Root Motion et Blend Weight SHALL être à côté du bouton de mode, au-dessus du viewport, et MUST NOT être dans l'Inspector. Blend Weight SHALL être visible en mode mélange seulement. Ces réglages MUST NOT modifier le clip, l'historique ni l'état « modifié ».

#### Scenario: Régler le mélange

- **WHEN** l'utilisateur passe en mode mélange et bouge Blend Weight
- **THEN** le personnage suit, et l'onglet ne se marque pas « modifié »

### Requirement: Son des événements dans l'aperçu

La barre du clip SHALL avoir un bouton haut-parleur, de la hauteur des boutons de lecture, barré quand le son est coupé, et coupé à l'ouverture. Son actif, le son d'un événement franchi pendant la lecture SHALL être joué, un seul à la fois. Aucun son MUST NOT être joué en pause ni pendant le déplacement d'un événement ou de la tête de lecture. L'Inspector SHALL permettre d'écouter le son de l'événement choisi.

#### Scenario: Lecture en boucle

- **WHEN** le son est actif et le clip joue en boucle
- **THEN** le son de chaque événement s'entend à chaque tour

#### Scenario: Déplacer la tête de lecture

- **WHEN** l'utilisateur glisse dans la règle par-dessus un événement
- **THEN** aucun son n'est joué

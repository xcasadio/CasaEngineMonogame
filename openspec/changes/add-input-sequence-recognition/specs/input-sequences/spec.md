# Spec Delta

## Purpose

Permettre à un jeu de demander un double appui, une suite de directions et de boutons, une rotation ou un appui répété, déclarés dans les données et lus par joueur comme une action.

## ADDED Requirements

### Requirement: Déclaration des suites

Une mise en correspondance de touches SHALL pouvoir déclarer des suites nommées, faites d'étapes ordonnées. Une étape SHALL être un appui sur une action, des appuis répétés sur une action, ou une rotation. Tous les délais SHALL être en secondes. Un fichier sans suite SHALL se lire et se réécrire à l'identique.

#### Scenario: Aller-retour

- **WHEN** l'éditeur lit puis réécrit un fichier qui déclare un double appui, une suite et une rotation
- **THEN** les trois suites sont identiques dans le fichier réécrit

#### Scenario: Ancien fichier

- **WHEN** l'éditeur lit puis réécrit un fichier sans suite
- **THEN** aucun champ n'est ajouté

### Requirement: Refus d'une suite invalide

Une suite invalide SHALL faire refuser le fichier, avec un message qui nomme la suite, l'étape et le champ. SHALL être refusés : un nom absent, en double ou déjà pris par une action du fichier ; une action inconnue ; une étape de forme inconnue ; une suite faite d'un seul appui simple ; plus de 16 étapes.

#### Scenario: Action inconnue

- **WHEN** la deuxième étape de `Fireball` nomme l'action `Atack`, qui n'existe pas
- **THEN** le chargement échoue, et le message nomme `Fireball`, l'étape 2 et `Atack`

### Requirement: Limites des délais et des appuis répétés

Chaque délai SHALL être présent, fini, supérieur à 0 et d'au plus 10 secondes. La première étape SHALL ne pas avoir de délai `within`. Le nombre d'appuis répétés SHALL aller de 2 à 20. Un appui répété SHALL être en première étape. Une valeur hors de ces règles SHALL faire refuser le fichier.

#### Scenario: Délai absent

- **WHEN** la deuxième étape d'une suite n'a pas de délai `within`
- **THEN** le chargement échoue, et le message nomme la suite, l'étape 2 et `within`

### Requirement: Limites des directions

Une rotation SHALL être en première étape, avec un angle multiple de 45, de 90 à 720, et les quatre directions déclarées. Les quatre directions SHALL nommer quatre actions différentes du fichier. Une déclaration hors de ces règles SHALL faire refuser le fichier.

#### Scenario: Directions absentes

- **WHEN** une suite a une rotation et que le fichier ne déclare pas de directions
- **THEN** le chargement échoue, et le message nomme la suite et `directions`

### Requirement: Suite d'appuis

Une étape d'appui SHALL être franchie quand son action passe de relâchée à pressée, au plus `within` secondes après l'étape précédente. Une action tenue SHALL ne franchir qu'une étape. Les appuis sur d'autres actions SHALL être ignorés. Une suite SHALL être reconnue dès que ses derniers appuis respectent l'ordre et les délais, même si un essai plus ancien a échoué.

#### Scenario: Suite réussie

- **WHEN** `Fireball` demande `Down`, puis `Right` en 0,2 s, puis `Attack` en 0,2 s, et que le joueur presse les trois à 0,1 s d'intervalle
- **THEN** `Fireball` est signalée à l'appui sur `Attack`

#### Scenario: Trop lent

- **WHEN** le joueur attend 0,4 s entre `Right` et `Attack`
- **THEN** `Fireball` n'est pas signalée

#### Scenario: Nouvel essai aussitôt

- **WHEN** le joueur presse `Down`, attend 0,5 s, puis presse `Down`, `Right` et `Attack` à 0,1 s d'intervalle
- **THEN** `Fireball` est signalée

#### Scenario: Essais qui se chevauchent

- **WHEN** une suite demande `A`, `B` en 0,25 s, puis `C` en 0,25 s, et que le joueur presse `A` à 0 s, `B` à 0,10 s, `B` à 0,30 s et `C` à 0,34 s
- **THEN** la suite est signalée, grâce au premier appui sur `B`

### Requirement: Appuis répétés

Une étape d'appuis répétés SHALL être franchie quand l'action a été pressée `count` fois en `duration` secondes, du premier au dernier appui. Après avoir été signalée, une suite SHALL repartir de zéro.

#### Scenario: Double appui

- **WHEN** `Dash` demande deux appuis sur `Right` en 0,25 s et que le joueur presse `Right` à 0 s et à 0,2 s
- **THEN** `Dash` est signalée au second appui

#### Scenario: Triple appui

- **WHEN** le joueur presse `Right` trois fois à 0,1 s d'intervalle
- **THEN** `Dash` est signalée une seule fois, au deuxième appui

#### Scenario: Six appuis

- **WHEN** `Struggle` demande six appuis sur `Attack` en 1 s et que le joueur en fait six en 0,8 s
- **THEN** `Struggle` est signalée au sixième

### Requirement: Rotation

Une étape de rotation SHALL être franchie quand les quatre actions de direction tournent dans le sens demandé, d'au moins l'angle demandé, en `duration` secondes au plus. La direction SHALL être lue sur huit positions. Un saut de 90 degrés entre deux lectures SHALL être accepté. Un saut plus grand ou un changement de sens SHALL faire repartir la rotation. Un passage par la position neutre SHALL être ignoré.

#### Scenario: Demi-tour puis bouton

- **WHEN** une suite demande 180 degrés dans le sens horaire en 0,4 s puis `Attack` en 0,15 s, et que le joueur va de haut à bas par la droite en 0,3 s puis presse `Attack` 0,1 s après
- **THEN** la suite est signalée

#### Scenario: Mauvais sens

- **WHEN** le joueur va de haut à bas par la gauche
- **THEN** la suite n'est pas signalée

### Requirement: Appui qui termine une rotation

L'appui sur une direction qui termine une rotation SHALL ne pas franchir aussi l'étape suivante.

#### Scenario: Étape suivante sur la même direction

- **WHEN** une suite demande 180 degrés dans le sens horaire puis `Down` en 0,2 s, et que le joueur presse `Up`, `Right`, puis `Down` une seule fois
- **THEN** la suite n'est pas signalée

### Requirement: Lecture par joueur

Une suite SHALL se lire par son nom avec les mêmes lectures qu'une action, pour chaque joueur séparément. Elle SHALL être « juste pressée » pendant une seule mise à jour. Elle SHALL rester « pressée » tant que l'action de son dernier appui est tenue ; si elle finit par une rotation, pendant une seule mise à jour. Sa valeur analogique SHALL être 0. L'action du dernier appui SHALL garder son propre état.

#### Scenario: Deux joueurs

- **WHEN** le joueur 1 presse `Down` et le joueur 2 presse `Right` puis `Attack`, chacun sur sa manette
- **THEN** `Fireball` n'est signalée pour aucun des deux

#### Scenario: Courir après un double appui

- **WHEN** le joueur réussit `Dash` et garde `Right` tenu
- **THEN** `Dash` reste pressée jusqu'au relâchement de `Right`

### Requirement: Touches choisies par le joueur

Une suite SHALL suivre les touches actuelles des actions qu'elle nomme. Un bouton ignoré jusqu'à son relâchement après un échange SHALL ne franchir aucune étape avant ce relâchement.

#### Scenario: Boutons échangés

- **WHEN** le joueur 1 échange les boutons de `Attack` et de `Guard`
- **THEN** `Fireball` se termine avec le nouveau bouton de `Attack` pour le joueur 1, et avec l'ancien pour le joueur 2

#### Scenario: Bouton tenu pendant l'échange

- **WHEN** le nouveau bouton de `Attack` est tenu au moment de l'échange
- **THEN** il ne termine aucune suite avant d'être relâché puis pressé

### Requirement: Consommation d'un appui

Le jeu SHALL pouvoir prendre une action ou une suite signalée depuis moins d'un délai donné en secondes. Une prise SHALL réussir une seule fois. Elle SHALL aussi rendre indisponibles l'action de ce dernier appui et les autres suites terminées par le même appui. Un délai de 0 SHALL n'accepter que la dernière mise à jour des entrées. Prendre un nom qui n'est pas dans les touches du joueur SHALL être une erreur.

#### Scenario: Suites proches

- **WHEN** un appui sur `Attack` termine à la fois `Fireball` et `DashAttack`, et que le jeu demande d'abord `Fireball`
- **THEN** `Fireball` est prise, et ni `DashAttack` ni `Attack` ne peuvent l'être pour cet appui

#### Scenario: Appui un peu en avance

- **WHEN** `Jump` a été pressée 0,08 s plus tôt et que le jeu la demande avec 0,1 s de tolérance
- **THEN** elle est prise, et une seconde demande échoue

### Requirement: Suites qui se ressemblent

Une suite terminée SHALL être signalée tout de suite, sans attendre une suite plus longue. Plusieurs suites terminées par le même appui SHALL être toutes signalées ; l'ordre des prises du jeu SHALL décider. Signaler ou prendre une suite SHALL ne pas effacer la progression des autres.

#### Scenario: Début commun

- **WHEN** `Dash` demande deux fois `Right`, `DashAttack` demande deux fois `Right` puis `Attack`, et que le joueur fait la suite complète
- **THEN** `Dash` est signalée au second `Right`, puis `DashAttack` à `Attack`

### Requirement: Une suite par côté

Le moteur SHALL lire chaque direction telle qu'elle est déclarée, sans l'inverser selon le côté du personnage. Deux suites symétriques SHALL être reconnues séparément, pour que le jeu lise celle du côté actuel.

#### Scenario: Personnage tourné à gauche

- **WHEN** `FireballRight` demande `Down`, `Right`, `Attack`, que `FireballLeft` demande `Down`, `Left`, `Attack`, et que le joueur presse `Down`, `Left`, `Attack` dans les délais
- **THEN** seule `FireballLeft` est signalée

### Requirement: Même résultat à toute cadence

Les délais SHALL être mesurés en temps réel écoulé, sans l'échelle de temps du jeu. Des appuis et relâchements qui durent chacun au moins une mise à jour, et dont les écarts restent à plus d'une mise à jour des limites, SHALL donner les mêmes suites à 30, 60 et 144 images par seconde. Des actions différentes pressées dans la même mise à jour SHALL pouvoir franchir des étapes successives, quel que soit leur ordre.

#### Scenario: Trois cadences

- **WHEN** les mêmes appuis datés sont rejoués à 30, 60 et 144 images par seconde
- **THEN** les mêmes suites sont signalées, dans le même ordre

#### Scenario: Ralenti

- **WHEN** l'échelle de temps du jeu vaut 0,5
- **THEN** un double appui de 0,25 s garde la même limite de 0,25 s

#### Scenario: Deux actions dans la même mise à jour

- **WHEN** `Right` puis `Attack` sont pressées entre deux lectures à 30 images par seconde
- **THEN** les deux étapes sont franchies dans cette mise à jour

### Requirement: Pause, focus et entrée coupée

Une échelle de temps nulle SHALL ne pas arrêter la reconnaissance. Quand l'entrée du joueur est coupée, quand le joueur ne peut lire ni clavier ni manette, ou quand la fenêtre perd le focus, la progression et les signaux non pris SHALL être effacés, et rien ne SHALL être reconnu. Au retour, une action déjà tenue SHALL être relâchée avant de compter. Un changement de monde SHALL avoir le même effet, et le joueur du monde qui commence ou qui reprend SHALL décider seul si son entrée est coupée.

#### Scenario: Arrêt sur image

- **WHEN** l'échelle de temps vaut 0 pendant 0,1 s et que le joueur finit sa suite pendant ce temps
- **THEN** la suite est signalée

#### Scenario: Menu de pause

- **WHEN** le jeu coupe l'entrée du joueur, que celui-ci valide un menu avec le bouton de `Jump`, puis que le jeu rend l'entrée avec ce bouton encore tenu
- **THEN** `Jump` ne peut pas être prise avant un nouvel appui

#### Scenario: Nouveau monde

- **WHEN** le joueur valide un écran titre avec le bouton de `Jump` et qu'un monde commence avec ce bouton encore tenu
- **THEN** `Jump` ne peut pas être prise avant un nouvel appui

#### Scenario: Monde repris

- **WHEN** un monde coupe l'entrée du joueur, puis que le jeu reprend le monde précédent, où elle est ouverte
- **THEN** les suites et les appuis du joueur sont de nouveau reconnus

#### Scenario: Perte du focus

- **WHEN** le joueur presse `Down` et `Right`, que la fenêtre perd puis reprend le focus, et que le joueur presse `Attack`
- **THEN** `Fireball` n'est pas signalée

### Requirement: Aucune allocation pendant le jeu

Reconnaître, lire et prendre des suites SHALL n'allouer aucune mémoire après le chargement.

#### Scenario: Mesure

- **WHEN** quatre joueurs font des suites pendant 1000 mises à jour après une première passe
- **THEN** la mémoire allouée par la reconnaissance et les lectures est de 0 octet

### Requirement: Édition des suites

L'éditeur SHALL ouvrir une mise en correspondance de touches, montrer ses actions en lecture seule, et permettre d'ajouter, modifier, ordonner et supprimer ses suites et leurs étapes. Chaque modification SHALL pouvoir être annulée. Une suite invalide SHALL être signalée avec la même règle qu'au chargement, et l'enregistrement SHALL être refusé tant qu'elle le reste.

#### Scenario: Ajouter un double appui

- **WHEN** l'auteur ajoute une suite de deux appuis sur `Right` en 0,25 s, enregistre et rouvre le fichier
- **THEN** la suite est présente, et les actions du fichier n'ont pas changé

#### Scenario: Suite invalide

- **WHEN** une étape nomme une action qui n'existe pas
- **THEN** l'éditeur affiche le problème et n'enregistre pas

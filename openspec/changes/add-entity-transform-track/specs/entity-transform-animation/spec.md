## ADDED Requirements

### Requirement: Action AnimateTransform

Le moteur SHALL fournir l'action de cutscene AnimateTransform (`entity`, `tracks`, `axes`, `at_end`), avec des pistes `position`, `rotation` et `scale` en secondes, dont une au moins. L'action SHALL bloquer jusqu'à sa dernière clé et n'écrire que les propriétés qui ont une piste.

#### Scenario: Échelle seule

- **WHEN** une action n'a qu'une piste `scale` et joue en parallèle d'un MoveBy sur la même entité
- **THEN** l'entité se déplace et change de taille, sans que l'une des actions annule l'autre

#### Scenario: Aucune piste

- **WHEN** une action n'a aucune piste
- **THEN** la validation produit une erreur

### Requirement: Valeurs relatives à la pose de départ

La position SHALL être un décalage en mètres dans les axes de l'entité au départ, ou de son parent avec `axes` à `parent`. La rotation SHALL être trois angles en degrés composés avec l'orientation de départ. L'échelle SHALL être un facteur strictement positif de l'échelle de départ. Des valeurs neutres SHALL rendre la pose de départ exacte.

#### Scenario: Entité déjà agrandie

- **WHEN** une entité d'échelle 2 reçoit un facteur de 0,5 à 1
- **THEN** son échelle va de 1 à exactement 2

#### Scenario: Bascule sur un axe horizontal

- **WHEN** la piste `rotation` va de 0 à 90 degrés sur X
- **THEN** l'entité bascule autour de son propre axe X, quelle que soit son orientation de départ

#### Scenario: Facteur nul

- **WHEN** une clé d'échelle vaut 0
- **THEN** la validation produit une erreur qui nomme la clé

### Requirement: Loi par clé

Une clé de piste continue SHALL pouvoir fixer la loi du segment qu'elle ouvre : `step`, `linear`, `ease`, `accelerate` ou `decelerate`. Sans loi propre, celle de la piste SHALL s'appliquer. Les pistes `.vfx` et AnimateTransform SHALL partager ces lois. Un fichier sans loi par clé SHALL être réécrit à l'identique.

#### Scenario: Saut

- **WHEN** une piste de hauteur monte en `decelerate` puis redescend en `accelerate` sur deux durées égales
- **THEN** la trajectoire est une parabole, et l'entité finit exactement à sa hauteur de départ

### Requirement: Fin et retour

Avec `at_end` à `restore`, le moteur SHALL rendre la pose de départ des propriétés animées à la fin de l'action et à tout arrêt de la lecture, avant une lecture de remplacement. Avec `keep`, la valeur par défaut, l'entité SHALL garder sa dernière pose. Quand plusieurs actions `restore` d'une lecture animent la même propriété, la dernière à finir SHALL rendre la pose trouvée par la première.

#### Scenario: Dernière clé vue

- **WHEN** une action `restore` atteint sa dernière clé sur une horloge de rendu
- **THEN** cette clé est posée à son pas, et la pose de départ revient d'un coup au pas suivant

#### Scenario: Lecture arrêtée

- **WHEN** une action `restore` est interrompue à mi-chemin
- **THEN** l'entité retrouve aussitôt sa position, son orientation et son échelle de départ

#### Scenario: Deux retours qui se chevauchent

- **WHEN** une seconde action `restore` commence pendant une première sur la même propriété, et que l'une finit avant l'autre
- **THEN** celle qui finit d'abord ne coupe pas le mouvement de l'autre, et l'entité finit à la pose qu'elle avait avant la première

### Requirement: Horloge et rendu

L'action SHALL suivre l'horloge de la lecture, avec le même résultat à un instant donné quelle que soit la cadence. Sur une horloge du jeu, une clé placée sur un pas SHALL être atteinte exactement à ce pas. Une action dont toutes les clés sont à l'instant 0 SHALL se dessiner sans glissement.

#### Scenario: Pas retenu

- **WHEN** le jeu retient l'horloge du directeur pendant plusieurs images
- **THEN** la pose logique ne change pas

#### Scenario: Placement

- **WHEN** une action pose une échelle par une seule clé à l'instant 0, sur une horloge de rendu
- **THEN** la nouvelle taille apparaît d'un coup

### Requirement: Entité pilotée ailleurs

Le moteur SHALL refuser l'action sur une entité que la physique dynamique ou un contrôleur de personnage déplace, avec une erreur qui nomme l'entité et la cause.

#### Scenario: Corps dynamique

- **WHEN** l'action vise une entité à corps dynamique
- **THEN** la lecture échoue et la pose de l'entité n'est pas écrite

### Requirement: Édition des pistes

L'éditeur SHALL permettre d'ajouter, de déplacer, de régler et de retirer les clés, d'annuler, d'enregistrer et de prévisualiser l'action.

#### Scenario: Annulation

- **WHEN** l'auteur change la loi d'une clé puis annule
- **THEN** la loi précédente revient, et le document n'est plus marqué comme modifié

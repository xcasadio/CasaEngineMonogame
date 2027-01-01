## ADDED Requirements

### Requirement: Suivi par le décalage de l'image

Le moteur SHALL fournir un composant qui garde une entité à un point de l'image d'une caméra perspective en décalant l'image. Il SHALL ne jamais écrire `PictureOffset`, ni la transformation de la caméra, sauf pour lui rendre la pose d'avant une cutscene. Lire l'image SHALL ne changer aucun état. Sans ce composant, la projection SHALL être identique au bit près.

#### Scenario: La cible marche

- **WHEN** l'entité suivie se déplace loin des bords du décor
- **THEN** elle reste au milieu de l'image, et la caméra garde sa position et son orientation

#### Scenario: Cadrage de l'auteur

- **WHEN** `PictureOffset` vaut (0, 0,25)
- **THEN** la cible se place un quart d'image sous le milieu

#### Scenario: Sauvegarde

- **WHEN** le monde est enregistré pendant que le suivi décale l'image
- **THEN** `picture_offset` garde la valeur de l'auteur

### Requirement: Cible

Une cible donnée par le code SHALL passer avant `target_entity_name`. Une cible trouvée par son nom SHALL être gardée tant qu'elle porte ce nom et reste dans le monde, puis cherchée de nouveau. Quand le point suivi ne peut pas être calculé, l'image SHALL rester sur le dernier point gardé par la mise à jour du composant, borné pour la fenêtre actuelle ; sans aucun point gardé, le décalage SHALL valoir 0.

#### Scenario: Cible absente

- **WHEN** aucune entité ne porte le nom demandé
- **THEN** un avertissement est écrit une seule fois, et l'image reste à `PictureOffset`

#### Scenario: Cible détruite

- **WHEN** l'entité suivie est détruite
- **THEN** l'image reste sur le dernier point suivi, quel que soit le nombre de lectures de la projection

#### Scenario: Nouvelle entité du même nom

- **WHEN** une entité du même nom entre dans le monde après la destruction de la cible
- **THEN** l'image la suit à partir de la mise à jour suivante

#### Scenario: Cible derrière la caméra

- **WHEN** la cible est derrière la caméra dès l'ouverture du monde
- **THEN** l'image reste à `PictureOffset`, puis suit la cible dès qu'elle passe devant

#### Scenario: Entité cachée

- **WHEN** l'entité suivie est cachée et marche
- **THEN** l'image continue de la suivre

### Requirement: Décalage de la cible

Le composant SHALL viser la position de la cible plus `target_offset`, en unités et dans les axes du monde.

#### Scenario: Viser au-dessus du pied

- **WHEN** `target_offset` vaut un mètre vers le haut
- **THEN** le point situé un mètre au-dessus de l'origine de la cible vient au milieu de l'image

#### Scenario: La cible tourne

- **WHEN** la cible tourne sur place
- **THEN** l'image ne bouge pas

### Requirement: Bords du décor

Avec `has_bounds`, l'image SHALL rester dans le rectangle de `bounds_min` à `bounds_max`, en hauteurs d'image depuis l'axe de la caméra. Sur un axe où la fenêtre est plus grande que ce rectangle, l'image SHALL être centrée sur lui. Les valeurs par défaut SHALL former un rectangle valide. Un maximum qui n'est pas au-dessus de son minimum SHALL centrer cet axe entre les deux valeurs et écrire un avertissement, sans empêcher le chargement. Une valeur non finie SHALL être refusée au chargement.

#### Scenario: Près d'un bord

- **WHEN** la cible approche du bord gauche du décor
- **THEN** l'image s'arrête sur ce bord, et la cible continue vers le bord de l'écran

#### Scenario: Plusieurs tailles de fenêtre

- **WHEN** la même scène est montrée en 4:3 et en 16:9, à plusieurs hauteurs
- **THEN** dans chaque fenêtre, aucun point hors du rectangle n'est visible tant que le rectangle est plus grand que la fenêtre

#### Scenario: Fenêtre plus large que le décor

- **WHEN** la fenêtre montre plus large que le rectangle
- **THEN** le rectangle est centré en largeur, et la hauteur suit toujours la cible

#### Scenario: Case cochée dans l'inspecteur

- **WHEN** l'auteur coche `has_bounds` sans rien régler d'autre, enregistre et recharge le monde
- **THEN** le monde se charge, avec les bords par défaut

#### Scenario: Un bord changé avant l'autre

- **WHEN** un monde est enregistré avec un maximum sous son minimum
- **THEN** il se charge, l'axe est centré entre les deux valeurs, et un avertissement nomme l'entité et la clé

### Requirement: Changement en jeu

Le jeu SHALL pouvoir changer la cible, le décalage et les bords à tout moment. Une transition SHALL durer le temps demandé, en secondes du monde, partir de l'image montrée et arriver sur la place actuelle de la cible. Son résultat à un instant donné SHALL ne pas dépendre de la cadence.

#### Scenario: Changement immédiat

- **WHEN** le jeu donne une nouvelle cible sans durée
- **THEN** l'image suivante est cadrée sur elle

#### Scenario: Transition vers une cible qui marche

- **WHEN** une transition d'une seconde vise une entité en mouvement
- **THEN** l'image arrive sur elle au bout d'une seconde, sans saut

#### Scenario: Transition remplacée

- **WHEN** une seconde transition commence pendant la première
- **THEN** elle part de l'image montrée à cet instant

#### Scenario: Le jeu fait défiler l'image, puis la rend

- **WHEN** le jeu met `IsFollowing` à `false`, déplace `PictureOffset`, puis remet `IsFollowing` à `true`, appelle `Follow` avec une durée et remet `PictureOffset` dans la même mise à jour
- **THEN** l'image part de celle qui était montrée et arrive sur la cible, sans saut ni double décalage

### Requirement: Temps et bords d'une transition

Une transition lancée pendant une mise à jour du monde SHALL compter tout le temps de cette mise à jour, quel que soit l'ordre des mises à jour. Les bords SHALL tenir à chaque image d'une transition partie de l'intérieur.

#### Scenario: Transition lancée pendant un pas du jeu

- **WHEN** un pas du jeu lance une transition et fait partir une entité à la même vitesse
- **THEN** l'image et l'entité avancent ensemble dès cette mise à jour, que l'appel vienne avant ou après la mise à jour de la caméra

#### Scenario: Pas du jeu plus long qu'une mise à jour

- **WHEN** la logique avance à 30 pas par seconde dans un monde mis à jour 60 fois par seconde, et qu'un pas lance une transition et fait partir une entité
- **THEN** l'image garde sur l'entité un retard fixe d'environ 1/60 s pendant la transition, sans à-coup, et arrive à la bonne place

#### Scenario: Fenêtre agrandie pendant une transition

- **WHEN** une transition part d'un bord du décor et que la fenêtre passe de 4:3 à 21:9 en route
- **THEN** aucune image ne montre l'extérieur du décor

### Requirement: Une cutscene tient l'image

Une cutscene SHALL prendre l'image au premier plan ou à la première piste qu'elle joue sur la caméra, et la garder jusqu'à sa propre fin : le décalage du suivi vaut alors 0. Une piste jouée hors d'une cutscene, ou qui lui survit, SHALL garder l'image jusqu'à sa fin.

#### Scenario: Plan sur un visage

- **WHEN** un `CameraShot` cadre une entité pendant que le suivi vise le héros
- **THEN** l'image est celle du plan seul

#### Scenario: Deux pistes séparées par une attente

- **WHEN** une cutscene joue une piste, attend une seconde, puis joue une seconde piste
- **THEN** pendant l'attente, l'image reste celle de la dernière clé, sans décalage de suivi

#### Scenario: Cutscene sans caméra

- **WHEN** une cutscene ne joue ni plan ni piste sur la caméra
- **THEN** le suivi continue pendant toute la cutscene

### Requirement: La pose d'avant est rendue

Quand la dernière lecture qui tient l'image finit, quelle qu'en soit la cause, la caméra SHALL reprendre d'un coup la pose qu'elle avait à la prise, avant l'événement `Ended`, et le suivi SHALL reprendre. Une caméra sans ce composant SHALL garder sa dernière pose.

#### Scenario: Cutscene arrêtée

- **WHEN** la lecture est arrêtée avant sa fin
- **THEN** la pose d'avant et le suivi sont rendus à l'image suivante

#### Scenario: Retour après un plan

- **WHEN** un plan a déplacé la caméra et que la cutscene finit
- **THEN** la caméra est à sa pose d'avant, et l'image est bornée par le décor

#### Scenario: Le jeu choisit une autre pose

- **WHEN** le jeu écrit la pose de la caméra dans `Ended`
- **THEN** cette pose reste

### Requirement: Cutscenes enchaînées

Une cutscene qui cadre la caméra et démarre quand une autre, qui la cadrait, finit ou est remplacée SHALL repartir de la dernière image de celle-ci, sans montrer la vue de jeu. La pose d'avant, ou celle que le jeu a écrite dans `Ended`, SHALL être rendue à la fin de la dernière.

#### Scenario: Deux cutscenes enchaînées

- **WHEN** une cutscene qui cadre la caméra est lancée dans `Ended` d'une autre qui la cadrait
- **THEN** aucune image ne montre la vue de jeu entre les deux, et la pose d'avant est rendue à la fin de la seconde

#### Scenario: Suite sans caméra

- **WHEN** la cutscene lancée dans `Ended` n'a ni plan ni piste sur la caméra
- **THEN** la vue de jeu revient aussitôt

### Requirement: Rendu interpolé

Dans une portée de rendu, le décalage SHALL être calculé avec la place dessinée de la cible et de la caméra. Une transition SHALL être dessinée entre les deux derniers pas de la logique ; une coupe SHALL ne jamais être étalée entre deux pas. Le calcul SHALL ne rien allouer.

#### Scenario: Logique plus lente que l'écran

- **WHEN** la logique avance trente fois par seconde et l'écran cent vingt
- **THEN** loin des bords, la cible reste au même pixel sur toutes les images

#### Scenario: Transition, logique plus lente que l'écran

- **WHEN** une transition entre deux entités immobiles joue à trente pas par seconde sur un écran à cent vingt images
- **THEN** l'image avance à chaque image dessinée, et non par paliers de quatre

#### Scenario: Écran dont la cadence n'est pas un multiple de la logique

- **WHEN** une transition `Linear` joue à trente pas par seconde sur un écran à cent quarante-quatre images
- **THEN** l'image avance du même écart à chaque image dessinée

#### Scenario: Téléportation

- **WHEN** la cible est téléportée et que son rendu interpolé est remis à zéro
- **THEN** l'image est sur elle dès la première image dessinée, sans glisser

### Requirement: Éditeur

L'éditeur SHALL montrer les réglages dans l'inspecteur, avec annulation et enregistrement, SHALL montrer le suivi dans l'aperçu de la caméra et SHALL dessiner les bords quand la caméra est sélectionnée.

#### Scenario: Régler les bords

- **WHEN** l'auteur change `bounds_max` dans l'inspecteur
- **THEN** le rectangle et l'aperçu changent aussitôt, et l'annulation rend l'ancienne valeur

#### Scenario: Monde ouvert sans jouer

- **WHEN** la cible est listée après la caméra dans le monde, ou renommée, ou que l'auteur tape un autre nom
- **THEN** l'aperçu de la caméra montre aussitôt l'entité qui porte le nom

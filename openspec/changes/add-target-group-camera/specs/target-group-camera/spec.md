# Spec Delta

## Purpose

Cadrer un groupe d'entités avec une caméra 3D : la caméra garde le groupe à la taille et à la place voulues dans l'image, avec un mouvement amorti qui ne dépend pas de la cadence d'affichage.

## ADDED Requirements

### Requirement: Groupe de cibles

Le composant SHALL cadrer une liste d'entités du monde. Chaque cible SHALL avoir un rayon, positif ou nul, en unités du monde. Le jeu SHALL pouvoir ajouter une cible, en retirer une, vider la liste et changer un rayon à tout moment. Une même entité SHALL NOT compter deux fois.

#### Scenario: Ajout en jeu

- **WHEN** le jeu ajoute une troisième entité à un groupe de deux
- **THEN** le cadrage vise les trois entités

#### Scenario: Cible nommée dans les données

- **WHEN** un monde contient une entité dont le nom figure dans la liste
- **THEN** elle est cadrée sans code, même si elle entre dans le monde après la caméra

#### Scenario: Nom introuvable

- **WHEN** un nom de la liste ne correspond à aucune entité
- **THEN** un seul avertissement nomme le composant, l'entité de la caméra et le nom cherché, et les autres cibles restent cadrées

### Requirement: Cadrage par la taille à l'écran

La caméra SHALL se placer à la plus petite distance où la sphère de chaque cible tient dans une fenêtre de l'image. Cette fenêtre SHALL être réglée par sa largeur, sa hauteur et la place de son centre, en fractions de l'image. Le calcul SHALL tenir compte du champ de vision, de la forme de la vue, du décalage et de l'échelle d'image de la caméra. Le champ de vision SHALL NOT changer pour cadrer.

#### Scenario: Le groupe s'écarte

- **WHEN** deux cibles s'éloignent l'une de l'autre, entre les limites de distance
- **THEN** la caméra recule et les deux sphères touchent les bords opposés de la fenêtre

#### Scenario: Profondeurs différentes

- **WHEN** une cible est plus proche de la caméra que l'autre
- **THEN** les deux sphères restent dans la fenêtre

#### Scenario: Autre forme d'écran

- **WHEN** la vue passe de 4:3 à 16:9
- **THEN** le groupe tient toujours dans la fenêtre, sans nouveau réglage

### Requirement: Limites de distance

La distance entre la caméra et le plan du centre du groupe SHALL rester entre un minimum et un maximum. Le minimum SHALL être supérieur à zéro. Aux limites, le groupe SHALL rester centré dans la fenêtre, même s'il en déborde.

#### Scenario: Groupe trop étendu

- **WHEN** le cadrage demanderait une distance supérieure au maximum
- **THEN** la distance vaut le maximum

#### Scenario: Limites inversées

- **WHEN** les données donnent un maximum inférieur au minimum
- **THEN** le chargement échoue avec un message qui nomme le composant et les deux champs

### Requirement: Décalage de la cible

Un décalage dans les axes du monde SHALL s'ajouter à la position de chaque cible.

#### Scenario: Viser le buste

- **WHEN** l'origine des personnages est aux pieds et que le décalage vaut (0, 1, 0)
- **THEN** le cadrage vise un point situé une unité plus haut

### Requirement: Angle et inclinaison

L'angle et l'inclinaison SHALL être ceux de l'orbite de la caméra. Le jeu SHALL pouvoir les changer à tout moment, et le cadrage SHALL s'y adapter.

#### Scenario: Rotation autour du groupe

- **WHEN** le jeu change l'angle de l'orbite
- **THEN** la caméra tourne autour du groupe et le garde dans la fenêtre

### Requirement: Amortissement en secondes

La cible et la distance SHALL avoir chacune une demi-vie en secondes : le temps au bout duquel il reste la moitié de l'écart. Une demi-vie nulle SHALL supprimer l'amortissement. Au même instant, le résultat SHALL être le même à 30, 60 et 144 images par seconde quand le cadrage voulu varie à vitesse constante. Pour un mouvement quelconque, l'écart SHALL venir seulement de la trajectoire connue entre deux images.

#### Scenario: Demi-vie

- **WHEN** l'écart vaut 100 unités, que la cible est immobile et que la demi-vie vaut 0,05 seconde
- **THEN** il reste 50 unités après 0,05 seconde et 25 après 0,1 seconde

#### Scenario: Trois cadences

- **WHEN** une cible avance à vitesse constante pendant deux secondes, à 30, 60 et 144 images par seconde
- **THEN** la pose de la caméra est la même à chaque instant commun, à la précision des nombres flottants près

#### Scenario: Première image

- **WHEN** le composant devient actif sans transition demandée
- **THEN** la caméra prend tout de suite le cadrage voulu

### Requirement: Entrée en douceur depuis une autre caméra

Le jeu SHALL pouvoir demander une transition depuis la pose actuelle d'une caméra, avec une durée en secondes. La pose de départ SHALL être figée au moment de la demande. L'arrivée SHALL suivre le groupe en mouvement. La cible, la distance, l'angle par le chemin le plus court, l'inclinaison et le champ de vision SHALL passer d'une pose à l'autre avec un départ et une fin lents. À la fin, la pose SHALL être exactement celle du cadrage.

#### Scenario: Pas de saut

- **WHEN** le jeu demande une transition de 1 seconde depuis une caméra sans roulis
- **THEN** la première image a la pose de cette caméra, et le cadrage du groupe est atteint après 1 seconde

#### Scenario: Durée nulle

- **WHEN** la durée demandée est nulle
- **THEN** la caméra prend tout de suite le cadrage du groupe

#### Scenario: Interruption

- **WHEN** une nouvelle transition commence avant la fin de la précédente, depuis la même caméra
- **THEN** elle part de la pose affichée, sans saut

### Requirement: Changement du groupe

Quand une cible entre dans le groupe ou en sort, la caméra SHALL rejoindre le nouveau cadrage par une transition dont la durée est réglable en secondes. Une durée nulle SHALL laisser agir le seul amortissement.

#### Scenario: Une cible est détruite

- **WHEN** une des trois cibles est détruite
- **THEN** elle quitte le groupe sans erreur et la caméra rejoint sans saut le cadrage des deux autres

#### Scenario: Une cible est désactivée puis réactivée

- **WHEN** une cible est désactivée, puis réactivée
- **THEN** elle sort du groupe, puis y revient, avec une transition à chaque fois

#### Scenario: Une cible nommée réapparaît

- **WHEN** une cible nommée est détruite, puis qu'une entité du même nom entre dans le monde
- **THEN** la nouvelle entité rejoint le groupe

### Requirement: Groupe vide ou réduit à une cible

Avec une liste vide, la caméra SHALL garder sa pose, sans erreur ni message répété. Avec une seule cible, la caméra SHALL la cadrer selon son rayon et les limites de distance.

#### Scenario: Dernière cible retirée

- **WHEN** la dernière cible quitte le groupe
- **THEN** la caméra reste où elle est ; si une cible arrive plus tard, elle la rejoint par une transition

#### Scenario: Une cible sans rayon

- **WHEN** le groupe contient une seule cible de rayon nul
- **THEN** la distance vaut le minimum

### Requirement: Pause et échelle de temps

L'amortissement et les transitions SHALL suivre le temps du monde. Quand l'échelle de temps est nulle, la caméra SHALL rester immobile.

#### Scenario: Pause pendant une transition

- **WHEN** le jeu se met en pause au milieu d'une transition, puis reprend
- **THEN** la caméra ne bouge pas pendant la pause et la transition reprend où elle en était

### Requirement: Pose après les entités

La caméra SHALL être posée après la mise à jour de toutes les entités du monde. Le résultat SHALL NOT dépendre de l'ordre des entités.

#### Scenario: Caméra placée avant ses cibles dans le monde

- **WHEN** la caméra est mise à jour avant une cible qui bouge
- **THEN** le cadrage utilise la position de la cible dans cette même mise à jour

### Requirement: Priorité des cinématiques

Pendant qu'une piste de caméra joue sur la même caméra, le composant SHALL NOT écrire la pose. Un plan de cinématique actif sur la même caméra SHALL l'emporter sur le composant.

#### Scenario: Plan de cinématique

- **WHEN** une cinématique pose un plan sur la caméra de groupe
- **THEN** l'image montre le plan de la cinématique

### Requirement: Montage incomplet

Sans caméra en perspective ou sans orbite sur la même entité, le composant SHALL ne rien faire et SHALL écrire un seul avertissement qui nomme ce qui manque.

#### Scenario: Orbite absente

- **WHEN** l'entité a une caméra mais pas d'orbite
- **THEN** la caméra garde sa pose et un seul avertissement est écrit

### Requirement: Données et compatibilité

Le composant SHALL s'enregistrer dans les fichiers `.world` et `.entity`. Tous ses champs SHALL être facultatifs, avec une valeur par défaut. Une valeur invalide SHALL faire échouer le chargement avec un message qui nomme le composant et le champ. Un fichier existant SHALL se relire et se réécrire à l'identique.

#### Scenario: Aller-retour

- **WHEN** on enregistre puis recharge une caméra de groupe avec deux cibles
- **THEN** toutes les valeurs et l'ordre des cibles sont conservés

#### Scenario: Fichier existant

- **WHEN** on relit puis réécrit un monde sans ce composant
- **THEN** son contenu ne change pas

### Requirement: Édition dans l'éditeur

L'inspecteur SHALL permettre de régler le composant, et d'ajouter, retirer et choisir les cibles parmi les entités du monde. Chaque geste SHALL être une entrée de l'historique. Dans le monde édité, la caméra SHALL montrer le cadrage final, sans amortissement ni transition.

#### Scenario: Ajout puis annulation

- **WHEN** l'auteur ajoute une cible, puis annule
- **THEN** la liste retrouve son état précédent

#### Scenario: Déplacement d'une cible

- **WHEN** l'auteur déplace une cible dans le monde édité
- **THEN** l'aperçu de la caméra sélectionnée montre le nouveau cadrage

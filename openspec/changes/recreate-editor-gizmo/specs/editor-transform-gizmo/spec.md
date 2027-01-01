# Spec Delta

## Purpose

Décrit le gizmo qui déplace, tourne et met à l'échelle les objets choisis dans un viewport de l'éditeur : ce qu'il montre, ce que l'on attrape et ce qu'un geste donne. L'annulation d'un geste est dans `editor-gizmo-gestures`, les poignées de composant dans `viewport-component-handles`, le choix des objets dans `viewport-selection`.

## ADDED Requirements

### Requirement: Un geste ne dépend que de l'appui et du pointeur

Le résultat d'un geste SHALL dépendre de l'état à l'appui et de la position du pointeur, et MUST NOT dépendre du nombre d'images, de leur durée ni du trajet. Seuls le nombre de tours d'une rotation et l'usage de Maj gardent une trace du trajet.

#### Scenario: Cadence différente

- **WHEN** le même geste de rotation est fait à 30, 60, 144 et 240 images par seconde
- **THEN** l'objet tourne du même angle

#### Scenario: Retour au départ

- **WHEN** le pointeur revient à sa place de départ, sans avoir fait de tour complet ni utilisé Maj
- **THEN** chaque objet a sa pose de départ, dans les trois modes

### Requirement: Déplacement proportionné à tous les angles

Le déplacement sur un axe ou un plan SHALL suivre ADR-0433 : plan choisi à l'appui, limites de 10, 20 et 5 degrés, changement d'espace valable au geste suivant. La poignée centrale SHALL déplacer l'objet dans le plan face à la caméra.

#### Scenario: Axe rasant

- **WHEN** l'utilisateur tire de quelques pixels un axe qui pointe presque vers la caméra
- **THEN** l'objet reste à un déplacement proportionné, dans le sens de la main

#### Scenario: Poignée centrale

- **WHEN** l'utilisateur tire la poignée centrale en vue perspective
- **THEN** l'objet reste sous le pointeur, à la même profondeur

### Requirement: La rotation suit l'anneau

Un anneau SHALL entourer le gizmo pour chaque axe, et un anneau extérieur SHALL tourner autour de la direction du regard. L'objet SHALL suivre le pointeur le long de l'anneau. En espace Local, les anneaux SHALL suivre les axes du premier objet choisi.

#### Scenario: Suivre l'anneau

- **WHEN** l'utilisateur tire un anneau vu de face d'un quart de tour autour du centre
- **THEN** l'objet tourne de 90 degrés, dans le même sens, pour X, Y et Z

#### Scenario: Anneau vu par la tranche

- **WHEN** l'utilisateur tire le long d'un anneau vu par la tranche
- **THEN** l'objet tourne dans le sens de la main, d'un angle égal à la distance divisée par le rayon

#### Scenario: Plus d'un tour

- **WHEN** l'utilisateur fait un tour et 50 degrés autour du centre
- **THEN** l'objet a tourné de 410 degrés

#### Scenario: Composant imbriqué

- **WHEN** un composant sous un parent tourné est tourné autour d'un axe du monde
- **THEN** il tourne autour de cet axe du monde

#### Scenario: Parent en miroir

- **WHEN** le parent a une échelle de même grandeur sur ses trois axes et un nombre impair de signes moins
- **THEN** l'objet dessiné tourne dans le sens de la main

### Requirement: L'échelle est un facteur

L'échelle SHALL multiplier la taille de départ par un facteur, sur les axes de l'objet, quel que soit l'espace. Le facteur MUST NOT atteindre zéro ni changer de signe. La poignée centrale et le mode uniforme SHALL appliquer le même facteur à tous les axes, à X et Y seulement en vue 2D. L'objet SHALL grandir quand la main va vers le haut et la droite avec la poignée centrale, et quand elle s'éloigne le long de l'axe avec une poignée d'axe, mode uniforme compris.

#### Scenario: Distance de la caméra

- **WHEN** le même geste à l'écran est fait avec la caméra à 5 et à 2 000 unités
- **THEN** le facteur est le même

#### Scenario: Objet en miroir

- **WHEN** un objet d'échelle (-1, 1, 1) est mis à l'échelle sur n'importe quelle poignée
- **THEN** le signe moins reste et aucun axe n'est aplati

#### Scenario: Vers zéro et retour

- **WHEN** l'utilisateur tire très loin sous zéro puis revient dans le même geste
- **THEN** l'objet reprend sa taille

#### Scenario: Axe en mode uniforme

- **WHEN** en mode uniforme, l'utilisateur tire un axe vu de sorte qu'il pointe vers la gauche, dans son sens
- **THEN** l'objet grandit

#### Scenario: Échelle nulle

- **WHEN** un axe de l'objet vaut 0 au départ et l'utilisateur tire sa poignée vers l'extérieur
- **THEN** cet axe prend une taille positive

### Requirement: Plusieurs objets autour du pivot

Avec plusieurs objets, la rotation et l'échelle SHALL aussi déplacer chaque objet par rapport au pivot. Un objet dont un parent est choisi MUST NOT être transformé une seconde fois.

#### Scenario: Échelle de deux objets

- **WHEN** deux objets sont doublés autour de leur centre
- **THEN** leur taille double et leur écart aussi

#### Scenario: Parent et enfant

- **WHEN** un parent et son enfant sont choisis et déplacés
- **THEN** l'enfant suit son parent, sans déplacement en plus

### Requirement: On attrape ce que l'on voit

Une poignée SHALL être attrapée à la place où elle est dessinée, avec une marge en pixels, et nulle part ailleurs. Toute poignée visible SHALL rester utilisable à tous les angles de vue.

#### Scenario: Pointeur sur un axe

- **WHEN** le pointeur est exactement sur la ligne dessinée d'un axe, hors des zones du centre, d'un carré et d'une autre poignée
- **THEN** cet axe est pris, dans toutes les directions de vue essayées

#### Scenario: Loin de l'objet

- **WHEN** le pointeur est à plus de la marge de toute poignée, y compris près de l'origine du monde
- **THEN** aucune poignée n'est prise, dans aucun mode

#### Scenario: Axe pointé vers la caméra

- **WHEN** un axe pointe exactement vers la caméra
- **THEN** il est estompé, et se prend dans la couronne autour de la poignée centrale

#### Scenario: Carré vu par la tranche

- **WHEN** un carré de plan est vu par la tranche, sur la ligne d'un axe
- **THEN** le carré est pris sur sa longueur et l'axe sur le reste

### Requirement: Le survol est celui du moment

La poignée prise à un appui SHALL être celle qui est sous le pointeur dans cette image. Une poignée MUST NOT rester active quand le pointeur a quitté la vue, sauf celle d'un geste en cours. Une poignée du gizmo sous le pointeur SHALL passer avant la caméra et avant le choix d'un objet.

#### Scenario: Mouvement rapide

- **WHEN** le pointeur quitte une poignée et appuie loin d'elle dans la même image
- **THEN** l'objet ne bouge pas

#### Scenario: Sortie de la vue

- **WHEN** le pointeur sort de la vue depuis une poignée puis appuie sur un endroit vide de la vue
- **THEN** l'objet ne bouge pas

### Requirement: Taille constante à l'écran

La longueur d'un axe SHALL être celle du réglage, en pixels, à toute distance, à tout champ de vision et à tout zoom, en perspective comme en orthographique. Une vue moins haute que quatre fois ce réglage SHALL réduire la longueur du gizmo en proportion, et MUST NOT affiner les traits, le centre ni la largeur des têtes.

#### Scenario: Zoom de la vue 2D

- **WHEN** la vue 2D passe d'un bout à l'autre de son zoom
- **THEN** les axes gardent leur longueur en pixels

#### Scenario: Caméra sans rotation

- **WHEN** la caméra est à l'origine et regarde vers -Z
- **THEN** le gizmo se dessine sans erreur

### Requirement: Aspect des poignées

Dans une vue en lumière linéaire (ADR-0106), les poignées passent par le tonemapping de la vue comme les autres surimpressions : leurs couleurs à l'écran peuvent différer de celles d'une vue d'affichage, mais leur transparence SHALL rester juste. La poignée survolée SHALL être mise en valeur en entier. Pendant un geste, les autres SHALL être atténuées. L'arrière d'un anneau SHALL être atténué, sauf s'il est vu de face. Le gizmo SHALL se dessiner par-dessus les objets et rendre l'état de la carte graphique.

#### Scenario: Survol

- **WHEN** le pointeur survole un axe
- **THEN** sa ligne et sa pointe changent de couleur, et aucune autre poignée

### Requirement: Informations pendant le geste

Pendant un geste, la vue où l'on tire SHALL montrer sa valeur : pour un déplacement, un repère à l'ancienne place, une ligne pointillée et la distance, avec l'écart par axe pour un plan ou le centre ; pour une rotation, un secteur et l'angle total signé ; pour une échelle, le facteur. Tout SHALL disparaître à la fin du geste, annulé ou non.

#### Scenario: Déplacer sur un axe

- **WHEN** l'utilisateur a tiré l'axe X de 2,5 unités
- **THEN** le texte est `+2.50` et une ligne pointillée part de l'ancienne place

#### Scenario: Déplacer sur un plan

- **WHEN** l'utilisateur a tiré le plan XY de 2 unités en X et de -0,5 en Y
- **THEN** le texte est `X +2.00  Y -0.50`, puis `2.06`

#### Scenario: Angle au-delà d'un tour

- **WHEN** l'objet a tourné de 410 degrés
- **THEN** le texte est `+410.0°`, un disque clair montre le tour et le secteur les 50 degrés restants

#### Scenario: Facteur

- **WHEN** l'axe tiré a un facteur de 1,25
- **THEN** le texte est `x1.25`

#### Scenario: Échap

- **WHEN** Échap annule le geste
- **THEN** la ligne, le secteur et le texte disparaissent dans la même image

### Requirement: Texte lisible et stable

Le texte SHALL utiliser un point décimal quelle que soit la langue du système, garder une taille constante et rester entier dans la vue, sans couvrir la poignée tenue quand une autre place existe. Une image où la valeur écrite ne change pas MUST NOT allouer de mémoire pour lui.

#### Scenario: Coin de la vue

- **WHEN** le pointeur est dans n'importe quel coin de la vue
- **THEN** l'étiquette est entière dans la vue

#### Scenario: Système en français

- **WHEN** la culture du système est le français
- **THEN** le texte est `+2.50`

### Requirement: Accrochage réglable et visible

L'accrochage, ses trois pas, la grille et le pivot SHALL être montrés et réglables dans la barre d'outils. L'accrochage SHALL aller au pas le plus proche, pour un déplacement, une rotation et une échelle, Maj comprise ; un demi-pas va vers le pas le plus éloigné de zéro, dans les deux sens, et un facteur d'échelle MUST NOT être arrondi à zéro ou en dessous. L'accrochage SHALL être relatif au départ, ou à la grille du monde pour un déplacement en espace World quand la grille est choisie. Avec la grille, un axe SHALL rejoindre une ligne seulement quand la main l'a déplacé d'au moins un demi-pas depuis l'appui, ou depuis le dernier changement de Maj ; en deçà il garde sa valeur. Cela vaut pour un axe, un plan et la poignée centrale : l'objet MUST NOT reculer contre la main, ni avancer sur un axe que la main n'a pas vraiment déplacé. La valeur écrite SHALL être la valeur accrochée, avec des repères de pas.

#### Scenario: Pas relatif

- **WHEN** un objet en X = 1,3 est tiré avec un pas de 5
- **THEN** il passe par 6,3 et le texte est `+5.00`

#### Scenario: Pas le plus proche

- **WHEN** la main fait +2,60, puis -1,70, avec un pas de 1
- **THEN** l'objet va à +3, puis à -2

#### Scenario: Échelle tirée vers zéro

- **WHEN** l'échelle est tirée bien au-delà de zéro avec un pas de 0,25
- **THEN** le facteur reste à 0,25

#### Scenario: Grille

- **WHEN** le même objet est tiré avec la grille
- **THEN** il passe par 5

#### Scenario: Premier pixel avec la grille

- **WHEN** un objet en X = 1,3 est tiré d'un pixel sur l'axe X, dans un sens ou dans l'autre, avec la grille et un pas de 5
- **THEN** il reste en 1,3

#### Scenario: Poignée centrale de biais avec la grille

- **WHEN** la caméra est un peu de biais et la poignée centrale est tirée vers la droite d'un objet en (1,3 ; 1,3 ; 1,3)
- **THEN** les axes que la main n'a pas déplacés d'un demi-pas restent en 1,3

#### Scenario: Touche I

- **WHEN** l'utilisateur appuie sur I dans la vue
- **THEN** le bouton d'accrochage change d'état

### Requirement: Touches du gizmo

W, E, R et 4 SHALL choisir déplacer, tourner, échelle et échelle uniforme ; O l'espace, I l'accrochage, P le pivot. Toutes MUST être ignorées avec Ctrl ou pendant un geste. W, E et R MUST être ignorées avec le bouton droit. Maj SHALL rendre le geste dix fois plus fin, sans saut.

#### Scenario: Touche pendant un geste

- **WHEN** l'utilisateur appuie sur E pendant un déplacement
- **THEN** le geste reste un déplacement, avec une seule entrée d'historique

#### Scenario: Ctrl

- **WHEN** l'utilisateur appuie sur Ctrl et O, P, I ou 4
- **THEN** le gizmo ne change pas

### Requirement: Vue 2D

En vue 2D, le gizmo SHALL offrir X, Y et XY pour déplacer et mettre à l'échelle, une poignée centrale, et un seul anneau, autour de Z. Un geste MUST NOT sortir l'objet de son plan.

#### Scenario: Tourner en 2D

- **WHEN** l'utilisateur tire l'anneau en vue 2D
- **THEN** l'objet tourne autour de Z seulement

### Requirement: Gizmo absent pendant Play et le pilotage

Le gizmo MUST NOT être dessiné ni attrapé pendant Play ni pendant le pilotage d'une caméra. L'axe du haut du monde MUST NOT changer ses axes.

#### Scenario: Pilotage

- **WHEN** l'utilisateur pilote une caméra avec un objet choisi
- **THEN** aucune poignée n'est visible ni attrapée

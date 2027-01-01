# parallax-layer Specification

## Purpose

Poser dans un monde des couches d'image qui avancent seules, suivent une part du mouvement de la vue ou restent fixes devant elle, et qui se répètent pour couvrir la vue.

## ADDED Requirements

### Requirement: Composant de couche de parallaxe

Le moteur SHALL fournir `ParallaxLayerComponent`, qui agit sur le sprite statique racine de son entité par `view_share`, `scroll_speed`, `offset` et `repeat_size`, en x et en y le long des axes du sprite. Les trois derniers SHALL être en unités du monde, sans l'échelle du sprite. L'image, le mélange, la teinte et l'ordre MUST rester ceux du sprite.

Source : ADR-0612

#### Scenario: Valeurs par défaut

- **WHEN** une entité reçoit le composant sans changer ses réglages
- **THEN** son sprite est dessiné comme sans le composant, au pixel près

#### Scenario: Deux images d'une même couche

- **WHEN** deux entités posées au même point portent, l'une une image opaque, l'autre une image additive, avec les mêmes réglages de couche
- **THEN** les deux images bougent ensemble et restent superposées, après un changement de vitesse aussi

#### Scenario: Monde ouvert dans l'éditeur

- **WHEN** le composant est ajouté, puis retiré, dans un monde qui n'est pas mis à jour
- **THEN** le sprite change de place au dessin suivant, puis revient

#### Scenario: Enregistrer et relire

- **WHEN** une couche dont les quatre réglages ont changé est enregistrée, puis relue
- **THEN** elle a les mêmes réglages

#### Scenario: Second composant

- **WHEN** une entité porte deux `ParallaxLayerComponent`
- **THEN** le premier est appliqué et un avertissement nomme l'entité

### Requirement: Un seul sprite par couche

Le composant MUST ne déplacer aucun autre sprite que la racine de son entité. Quand la racine n'est pas un sprite statique, il MUST n'avoir aucun effet sur le dessin. L'inspecteur SHALL afficher un message quand la racine n'est pas un sprite statique, quand l'entité a un autre sprite statique, et quand elle a un second `ParallaxLayerComponent`.

Source : ADR-0612

#### Scenario: Racine neutre et deux sprites

- **WHEN** la racine de l'entité n'est pas un sprite et que deux sprites sont placés dessous
- **THEN** les deux sprites restent à leur place dans le monde, et l'inspecteur dit que la racine doit être un sprite statique

#### Scenario: Images écartées

- **WHEN** deux entités écartées de 20 unités ont la part 0,3 et aucun décalage
- **THEN** leurs images sont dessinées à 6 unités l'une de l'autre

### Requirement: Part du mouvement de la vue

Pour chaque vue, le moteur SHALL placer la couche pour qu'elle garde `view_share` fois le mouvement à l'écran qu'un objet du monde aurait à sa place. Elle SHALL être à sa place, `offset` et avance ajoutés, quand le milieu de la vue passe sur elle. Toute valeur finie SHALL être admise, négative comprise. Le mouvement MUST rester dans le plan du sprite.

Source : ADR-0612

#### Scenario: Couche fixe devant la vue

- **WHEN** `view_share` vaut 0 et que la caméra 2D se déplace
- **THEN** la couche ne bouge pas à l'écran

#### Scenario: Couche lointaine

- **WHEN** `view_share` vaut 0,3 et que la caméra 2D avance de 100 unités
- **THEN** la couche recule à l'écran de ce que vaut un déplacement de 30 unités

#### Scenario: Comme le monde

- **WHEN** `view_share` vaut 1
- **THEN** la couche bouge exactement comme un sprite ordinaire

#### Scenario: À contresens

- **WHEN** `view_share` vaut −0,5 et que la caméra avance
- **THEN** la couche avance à l'écran, à la moitié de la vitesse du décor

### Requirement: Caméra perspective et image décalée

Le calcul SHALL lire la vue et la projection avec lesquelles la vue est dessinée, sans cas propre à un type de caméra. Le décalage d'image d'une caméra perspective MUST compter comme un mouvement de la vue. La place MUST être définie pour tout plan, et ne dépendre d'aucune image précédente.

Source : ADR-0612

#### Scenario: Caméra fixe, image décalée

- **WHEN** une caméra perspective immobile décale son image de 100 pixels, et qu'une couche parallèle à l'image a une `view_share` de 0,3
- **THEN** la couche se déplace de 30 pixels, quelle que soit sa distance

#### Scenario: Coupe

- **WHEN** la caméra saute d'un bout à l'autre du monde
- **THEN** la première image dessinée montre la couche à sa place

#### Scenario: Deux vues

- **WHEN** deux vues montrent le même monde avec deux caméras
- **THEN** chacune montre la couche à la place que donne sa propre caméra

### Requirement: Image capturée depuis la vue

Une image capturée depuis la caméra d'une vue (ADR-0568) SHALL montrer la couche au même endroit que cette vue, quel que soit le rectangle capturé.

Source : ADR-0612, ADR-0568

#### Scenario: Rectangle décentré

- **WHEN** une capture prend un coin de la vue et que `view_share` vaut 0
- **THEN** la couche y est au même endroit que dans ce coin de la vue

### Requirement: Secousses de caméra

La place d'une couche MUST ne pas dépendre des secousses de la caméra (ADR-0417). Pendant une secousse, la vue secouée SHALL dessiner la couche comme un sprite ordinaire posé à cette place, quelle que soit `view_share`. La répétition SHALL couvrir la vue secouée.

Source : ADR-0612, ADR-0417

#### Scenario: Couche fixe pendant une secousse

- **WHEN** la caméra est secouée et que `view_share` vaut 0
- **THEN** la couche tremble à l'écran comme un sprite ordinaire à la même distance

#### Scenario: Fin de la secousse

- **WHEN** la secousse se termine
- **THEN** la couche est exactement là où elle serait sans la secousse

### Requirement: Répétition sans couture

Quand `repeat_size` est au-dessus de 0 sur un axe, le moteur SHALL répéter l'image à cette distance sur toute la partie visible d'un plan parallèle à l'image, à toute taille de fenêtre et à tout zoom. Une valeur de 0 ou moins SHALL laisser l'image seule sur cet axe. Le rendu MUST ne montrer ni trait, ni recouvrement, ni texel voisin dans une planche.

Source : ADR-0612

#### Scenario: Petite image, grande fenêtre

- **WHEN** une image de 64 × 64 se répète dans une vue de 3840 × 2160
- **THEN** toute la vue est couverte

#### Scenario: Image d'une planche

- **WHEN** une image entourée d'une autre couleur dans sa planche se répète à une échelle non entière
- **THEN** aucun pixel n'a cette autre couleur

#### Scenario: Un seul axe

- **WHEN** `repeat_size` vaut (512, 0)
- **THEN** l'image se répète en largeur et apparaît une seule fois en hauteur

#### Scenario: Case plus petite que l'image

- **WHEN** `repeat_size` est plus petit que l'image
- **THEN** l'image est coupée à la case, et un avertissement le dit une fois

### Requirement: Étendue bornée de la répétition

Le rectangle répété MUST être fini dans toute vue, y compris avec un plan lointain infini. En perspective, la répétition SHALL s'arrêter à la plus petite de deux profondeurs : le plan lointain, ou 1 000 fois la distance de la caméra au plan du sprite. Un plan vu par la tranche, ou un résultat non fini, MUST ne rien mettre en file.

Source : ADR-0612

#### Scenario: Vue 3D de l'éditeur, de face

- **WHEN** la caméra de l'éditeur, au plan lointain infini, regarde de face une couche répétée
- **THEN** toute la vue est couverte

#### Scenario: Vue 3D de l'éditeur, de biais

- **WHEN** la même caméra voit la ligne d'horizon du plan de la couche
- **THEN** la répétition s'arrête juste avant cette ligne, et le rectangle dessiné est fini

#### Scenario: Plan vu par la tranche

- **WHEN** la caméra est dans le plan de la couche
- **THEN** rien n'est mis en file

### Requirement: Coût d'une couche

Une couche SHALL coûter une seule entrée de dessin par sprite et par vue, quel que soit le nombre de copies. Son dessin et sa mise à jour MUST ne rien allouer. Une vue qui ne peut pas montrer la couche MUST ne rien mettre en file.

Source : ADR-0612

#### Scenario: Copies nombreuses

- **WHEN** la vue montre 500 copies d'une image
- **THEN** la file de sprites contient une entrée pour cette couche

#### Scenario: Place hors de la vue

- **WHEN** l'entité est posée hors de la vue et que sa couche, de part 0, est devant elle
- **THEN** la couche est dessinée

### Requirement: Ordre et mélange d'une couche

Une couche SHALL suivre le tri commun des sprites et des modèles translucides (ADR-0571), avec la clé de tri, `draw_order`, `translucent` et `blend_mode` de son sprite. Le moteur MUST ne pas lui donner d'ordre propre. Une couche répétée SHALL être triée par la place de sa copie posée.

Source : ADR-0612, ADR-0571

#### Scenario: Brume entre deux modèles

- **WHEN** une couche additive répétée est entre deux modèles translucides
- **THEN** elle est dessinée après le plus lointain et avant le plus proche

#### Scenario: Couche opaque

- **WHEN** un modèle est derrière une couche opaque
- **THEN** la couche le cache

### Requirement: Défilement continu

La couche SHALL avancer de `scroll_speed` unités par seconde du temps du monde, échelle de temps comprise, avec le même résultat à toute cadence. Changer la vitesse MUST ne pas faire sauter la couche. `StartScrollSpeed` SHALL passer à une autre vitesse en ligne droite, en un nombre de secondes donné ; une durée de 0 l'applique aussitôt.

Source : ADR-0612

#### Scenario: Arrêt

- **WHEN** le jeu met la vitesse à 0
- **THEN** la couche reste là où elle est

#### Scenario: Cadences différentes

- **WHEN** la même transition est jouée à 30 puis à 144 mises à jour par seconde
- **THEN** la couche finit à la même place

#### Scenario: Pause

- **WHEN** l'échelle de temps du monde vaut 0
- **THEN** la couche ne bouge pas

### Requirement: Action ScrollLayer

Le moteur SHALL fournir l'action `ScrollLayer` (`entity`, nom ou `$role` ; `speed` en x et en y ; `duration` en secondes, 0 par défaut). Elle change la vitesse de la couche et rend la main dans la même mise à jour. La vitesse MUST rester après la cutscene. Une entité sans couche MUST faire échouer la lecture avec son nom.

Source : ADR-0612

#### Scenario: Ralentir

- **WHEN** l'action donne une vitesse nulle et une durée de 1,5 s
- **THEN** la couche ralentit pendant 1,5 s, puis reste en place, et l'action suivante commence aussitôt

#### Scenario: Durée négative

- **WHEN** `duration` est négative
- **THEN** la validation produit une erreur

#### Scenario: Horloge avancée par le jeu

- **WHEN** la cutscene joue sur une horloge avancée par le jeu
- **THEN** l'action est acceptée sans durée et refusée avec une durée au-dessus de 0

#### Scenario: Retour en arrière dans l'aperçu

- **WHEN** l'aperçu revient avant l'action
- **THEN** la couche a la vitesse écrite dans le monde, et l'avance que donne une lecture depuis le début jusqu'à cet instant

### Requirement: Couche dans l'éditeur

La vue d'édition SHALL montrer la couche à sa place, avec son décalage et sa répétition, comme si sa part valait 1. Un bouton de la vue, éteint par défaut et gardé dans les préférences, SHALL y appliquer la part avec la caméra de la vue. L'aperçu d'une caméra, la vue pilotée, l'aperçu de cutscene et le Play MUST toujours montrer le mouvement.

Source : ADR-0612

#### Scenario: Poser une couche

- **WHEN** l'utilisateur déplace dans la vue d'édition une couche de part 0, bouton éteint
- **THEN** la couche suit le gizmo

#### Scenario: Voir le mouvement

- **WHEN** l'utilisateur allume le bouton et déplace la vue
- **THEN** la couche garde sa part du mouvement

#### Scenario: Clic dans un ciel répété

- **WHEN** l'utilisateur clique sur une copie qui n'est pas celle posée
- **THEN** la couche n'est pas désignée

#### Scenario: Entités cachées

- **WHEN** l'utilisateur éteint l'affichage des entités cachées
- **THEN** la couche reste montrée à sa place

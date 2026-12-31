# Spec Delta

## ADDED Requirements

### Requirement: Un clic choisit ce qui est dessiné sous le pointeur

Un clic simple dans la vue d'un monde SHALL choisir l'entité dont le dessin est le plus proche sous le pointeur : par les triangles visibles d'un modèle statique, par les boîtes des os d'un maillage animé, par la boîte des autres dessins. Un clic qui ne touche rien SHALL vider la sélection.

#### Scenario: Sprites de même profondeur

- **WHEN** des sprites de même Z se recouvrent et l'utilisateur clique sur eux
- **THEN** celui que le rendu dessine par-dessus est choisi

#### Scenario: Sprites translucides de profondeurs différentes

- **WHEN** deux sprites translucides se recouvrent et le plus lointain a le plus grand `DrawOrder`
- **THEN** il est choisi, comme il est dessiné par-dessus

#### Scenario: Décor en couche d'arrière-plan

- **WHEN** un modèle de la couche `Background` est plus près de la caméra qu'un objet que l'écran montre devant lui
- **THEN** l'objet est choisi

#### Scenario: À côté d'une barre tournée

- **WHEN** l'utilisateur clique dans la boîte d'un modèle statique tourné, à côté de ses triangles
- **THEN** ce modèle n'est pas choisi

#### Scenario: Maillage loin de la racine

- **WHEN** l'utilisateur clique sur un maillage placé loin de la racine de son entité, ou sous un corps physique
- **THEN** cette entité est choisie

### Requirement: Une entité désactivée ne se choisit pas dans la vue

Un clic dans la vue SHALL ignorer une entité désactivée et tout ce qui est sous elle, dessin, repère et icône compris. Elle SHALL rester choisissable dans la Hierarchy, et une entité cachée SHALL rester cliquable quand la vue la montre.

#### Scenario: Désactivée devant une visible

- **WHEN** une entité désactivée est devant une entité activée et l'utilisateur clique sur elles
- **THEN** l'entité activée est choisie

#### Scenario: Parent désactivé

- **WHEN** l'utilisateur clique sur l'enfant d'une entité désactivée
- **THEN** il n'est pas choisi

### Requirement: Les entités sans dessin restent cliquables

Une entité qui ne dessine rien SHALL rester cliquable par sa boîte de repère, et une caméra ou une lumière par son icône quand la vue la montre.

#### Scenario: Entité vide

- **WHEN** l'utilisateur clique sur le repère d'une entité vide, d'un volume, d'une lumière ou d'une caméra
- **THEN** cette entité est choisie

#### Scenario: Asset absent

- **WHEN** le modèle ou le sprite d'une entité n'a pas d'asset
- **THEN** l'entité se choisit encore, par sa boîte de repère

### Requirement: Une boîte autour de la caméra est ignorée

Une boîte qui contient le point de départ du regard MUST NOT prendre le clic.

#### Scenario: Dans un volume

- **WHEN** la caméra est dans un grand volume et l'utilisateur clique sur un objet
- **THEN** l'objet est choisi, pas le volume

### Requirement: Recliquer passe derrière

Des clics simples répétés au même endroit SHALL choisir tour à tour les objets sous le pointeur, du plus proche au plus loin, puis revenir au premier. « Au même endroit » veut dire à moins du seuil de glisser du premier clic, avec une caméra immobile. La série SHALL repartir du plus proche dès que la caméra bouge ou que la sélection change autrement.

#### Scenario: Trois objets empilés

- **WHEN** trois objets sont l'un derrière l'autre et l'utilisateur clique quatre fois au même endroit, hors du gizmo
- **THEN** le premier, le deuxième, le troisième puis le premier sont choisis

#### Scenario: Caméra bougée

- **WHEN** l'utilisateur clique, bouge la caméra, puis clique au même point de l'écran
- **THEN** l'objet le plus proche est choisi

#### Scenario: Clic sur le gizmo

- **WHEN** une poignée du gizmo est sous le pointeur
- **THEN** le clic ne change pas la sélection

### Requirement: Ctrl+clic ajoute seulement

Ctrl+clic SHALL ajouter l'objet le plus proche qui n'est pas encore choisi, et MUST NOT retirer un objet de la sélection.

#### Scenario: Sur un objet déjà choisi

- **WHEN** `a` est choisi, `b` est derrière lui, et l'utilisateur fait Ctrl+clic sur `a`
- **THEN** `a` et `b` sont choisis

### Requirement: Alt+clic retire un seul objet

Dans les vues 2D, Alt+clic SHALL retirer de la sélection l'objet choisi le plus proche sous le pointeur, et MUST NOT rien ajouter.

#### Scenario: Deux objets choisis, un troisième derrière

- **WHEN** `a` et `b` sont choisis, `c` est derrière eux, et l'utilisateur fait Alt+clic sur les trois
- **THEN** seul le plus proche de `a` et `b` quitte la sélection, et `c` n'y entre pas

#### Scenario: Rien de choisi dessous

- **WHEN** aucun objet choisi n'est sous le pointeur
- **THEN** la sélection ne change pas

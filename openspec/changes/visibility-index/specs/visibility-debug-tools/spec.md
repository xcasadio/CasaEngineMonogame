# Spec Delta

## Purpose

Décrit ce que les outils de débogage montrent de la recherche des objets visibles.

## ADDED Requirements

### Requirement: Lire les comptes de la recherche

L'outil de lecture `perf.visibility` SHALL donner, pour la dernière image mesurée : les objets indexés, ceux gardés pour les vues, ceux ajoutés pour les ombres, ceux réindexés et ceux sans place utilisable. Avec plusieurs vues, il SHALL donner leur nombre et la somme des objets gardés. Il SHALL suivre `perf.measure`.

#### Scenario: Scène immobile

- **WHEN** rien ne bouge et que la mesure est allumée
- **THEN** le nombre d'objets réindexés est 0

#### Scenario: Écran partagé

- **WHEN** deux vues montrent le même monde
- **THEN** l'outil annonce deux vues et la somme des objets gardés

#### Scenario: Mesure éteinte

- **WHEN** `perf.measure` est éteint
- **THEN** l'outil le dit et ne montre pas de chiffre ancien

### Requirement: Lire le temps de la recherche

`perf.steps` SHALL montrer le temps de la recherche de la caméra et celui de la recherche des ombres comme deux étapes du dessin du monde.

#### Scenario: Ombres coupées

- **WHEN** les ombres sont coupées
- **THEN** l'étape de la recherche des ombres n'est pas appelée

### Requirement: Voir les boîtes de l'index

`draw.spatial_index` SHALL dessiner la boîte que l'index garde pour chaque objet. Les lignes qui dépassent la limite d'une vue SHALL être comptées par `draw.lost_lines`.

#### Scenario: Objet mal placé

- **WHEN** la boîte gardée par l'index n'est pas à la place de l'objet
- **THEN** la boîte est dessinée à l'écart de l'objet

### Requirement: Sans coût quand les outils sont éteints

Mesure éteinte, un compte MUST NOT coûter plus qu'un test de null et MUST NOT allouer. Dans un jeu publié sans les outils, les appels MUST NOT être compilés.

#### Scenario: Jeu publié

- **WHEN** le jeu est construit sans `CASAENGINE_DEBUG_TOOLS`
- **THEN** ni les comptes ni la ligne `perf.visibility` n'existent

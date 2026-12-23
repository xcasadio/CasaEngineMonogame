# Spec Delta

## Purpose

Décrire comment un monde règle la force de la couleur de son brouillard, et comment un matériau peut s'en exempter.

## ADDED Requirements

### Requirement: Intensité de la couleur du brouillard

Le brouillard du monde SHALL avoir une intensité de couleur, un nombre qui vaut 1 par défaut et qui multiplie sa couleur. Une valeur au-dessus de 1 SHALL pouvoir rendre une surface plus claire que la couleur du brouillard elle-même. Une valeur négative SHALL devenir 0 et une valeur non finie SHALL devenir 1. La couleur SHALL rester une couleur d'affichage, avec des composantes entre 0 et 1.

#### Scenario: Éclaircissement

- **WHEN** un monde a un brouillard linéaire de début 0 et de fin 100, de couleur (0,4 ; 0,4 ; 0,4) et d'intensité 2, et qu'une surface non éclairée de couleur (0,4 ; 0,4 ; 0,4) est à la distance 50, sans pipeline `LinearHdr`
- **THEN** la surface est affichée avec la couleur (0,6 ; 0,6 ; 0,6)

#### Scenario: Valeur invalide

- **WHEN** l'intensité reçoit −1, puis une valeur non finie
- **THEN** elle vaut 0, puis 1

#### Scenario: Réglage par vue

- **WHEN** une vue remplace les réglages d'environnement du monde
- **THEN** elle utilise l'intensité de ses propres réglages

### Requirement: Intensité et pipeline de couleur

Dans une vue rendue en lumière linéaire (`LinearHdr`), l'intensité SHALL multiplier la couleur du brouillard après son décodage, comme l'intensité de la lumière ambiante, et une valeur au-dessus de 1 SHALL être conservée jusqu'au mappage des tons. Dans l'autre pipeline, elle SHALL multiplier la couleur d'affichage, et l'image SHALL être bornée à 1 à l'écriture.

#### Scenario: Vue en lumière linéaire

- **WHEN** la vue est en `LinearHdr`, avec une couleur de brouillard c et une intensité i
- **THEN** la surface est mélangée vers `Decode(c) × i`

#### Scenario: Vue en couleur d'affichage

- **WHEN** la vue n'est pas en `LinearHdr`, avec une couleur de brouillard c et une intensité i
- **THEN** la surface est mélangée vers `c × i`

### Requirement: Matériau sans brouillard

Les matériaux `lit-diffuse`, `lit-pbr` et `unlit-texture` SHALL avoir une propriété `disable_fog`, fausse par défaut. Quand elle est vraie, une surface dessinée avec ce matériau SHALL garder la couleur qu'elle aurait sans brouillard, à toute distance et pour tout mode de brouillard. Le réglage SHALL valoir pour les modèles statiques et pour les modèles animés, et ne SHALL PAS changer les autres surfaces du monde.

#### Scenario: Décor exempté

- **WHEN** un monde a un brouillard actif et qu'un objet a un matériau avec `disable_fog` vrai
- **THEN** l'objet a exactement les pixels du même monde sans brouillard

#### Scenario: Deux objets avec le même shader

- **WHEN** un objet avec `disable_fog` vrai est dessiné juste avant un objet du même type de matériau où la case est fausse
- **THEN** le second objet reçoit le brouillard normalement

#### Scenario: Modèle animé

- **WHEN** un modèle animé est dessiné avec un matériau `lit-pbr` où `disable_fog` est vrai
- **THEN** il ne reçoit pas le brouillard

### Requirement: Valeurs par défaut neutres

Avec une intensité de 1 et `disable_fog` faux, l'image et les fichiers enregistrés SHALL être identiques à ceux du moteur sans ces réglages. La clé `color_intensity` SHALL être écrite seulement quand l'intensité diffère de 1, et `disable_fog` seulement quand le matériau porte sa propre valeur. Un fichier sans ces clés SHALL se charger avec les valeurs par défaut.

#### Scenario: Monde existant avec brouillard

- **WHEN** un monde enregistré avec un brouillard, sans `color_intensity`, est chargé puis enregistré
- **THEN** son bloc `fog` est identique à l'octet près

#### Scenario: Image par défaut

- **WHEN** la même scène avec brouillard est rendue avant et après l'ajout des réglages, sans les utiliser
- **THEN** les deux images sont identiques

#### Scenario: Aller-retour

- **WHEN** un monde d'intensité 2 et un matériau avec `disable_fog` vrai sont enregistrés puis rechargés
- **THEN** ils gardent ces valeurs

### Requirement: Édition des réglages

L'éditeur SHALL proposer l'intensité dans la section Fog du monde et la case dans l'inspecteur des trois matériaux. Chaque changement SHALL être visible dans la vue sans recharger le monde, et SHALL pouvoir être annulé et rétabli.

#### Scenario: Changer l'intensité

- **WHEN** l'utilisateur change l'intensité dans la section Fog, puis annule
- **THEN** la vue montre le changement, puis revient à l'image d'avant

# sprite-mirror-and-size Specification

## Purpose

Définir le dessin des sprites statiques et animés en miroir et la tolérance d'un sprite statique à une échelle locale nulle.

## Requirements

### Requirement: Sprite statique en miroir dessiné
Un sprite statique dont la matrice de dessin a un déterminant négatif SHALL être dessiné en miroir, là où sont son corps et son contour de collision, trié ou non.

#### Scenario: Miroir sur un axe
- **WHEN** un sprite statique, ou son parent, porte une échelle X ou Y négative
- **THEN** son image est l'image en miroir de l'image ordinaire autour de son origine

### Requirement: Sprite animé en miroir dessiné
Un sprite animé dont `Scale.X * Scale.Y` est négatif SHALL être dessiné.

#### Scenario: Échelle X négative
- **WHEN** un sprite animé porte une échelle X négative
- **THEN** ses parties sont visibles, en miroir

### Requirement: Autres sprites inchangés
Un sprite sans miroir SHALL garder la même image, y compris invisible vu de dos, et un appel direct de `DrawSprite` SHALL garder son culling.

#### Scenario: Sprite ordinaire vu de dos
- **WHEN** un sprite sans miroir tourne d'un demi-tour autour de Y
- **THEN** il n'est pas dessiné

### Requirement: Taille nulle sans exception
Un sprite statique à volume de collision dont un axe de l'échelle locale est nul SHALL ne lever aucune exception et n'avoir aucun corps jusqu'à ce que les trois axes soient non nuls.

#### Scenario: Créé à échelle nulle puis agrandi
- **WHEN** le sprite entre dans le monde avec une échelle X nulle, puis reçoit une échelle non nulle
- **THEN** il n'a aucun corps avant, et un corps par volume après la mise à jour suivante

# Spec Delta

## Purpose

Fixer la place, le sens et le profil des volumes de collision, dans la physique et dans l'éditeur.

## ADDED Requirements

### Requirement: Axe vertical négatif d'une grille de hauteurs

Une grille de hauteurs SHALL tenir compte du signe de son axe vertical, comme un maillage de triangles. Source : `HeightGridCollisionField`, `CollisionTriangleMesh`.

#### Scenario: Axe négatif

- **WHEN** une grille a pour axe vertical `-UnitY`
- **THEN** sa surface et sa normale sont du côté négatif de Y

#### Scenario: Axe positif

- **WHEN** une grille a pour axe vertical `+UnitY`
- **THEN** son résultat est celui d'avant ce changement

### Requirement: Profil inconnu d'un volume de sprite

Un volume de sprite dont le profil de collision n'existe pas SHALL créer un corps au profil `Trigger` et signaler le nom du profil une fois à la création du corps. Source : `SpriteCollisionHelper`.

#### Scenario: Profil absent du projet

- **WHEN** un sprite nomme un profil absent des réglages
- **THEN** le corps est créé en `Trigger` et un avertissement nomme le profil

### Requirement: Cercle de collision dans l'éditeur

L'éditeur SHALL dessiner le cercle de collision d'un sprite au centre du corps créé par la physique. Source : `EditorSpriteOverlayRenderer`, `SpriteCollisionHelper`.

#### Scenario: Cercle de rayon 8

- **WHEN** un sprite porte un cercle de rayon 8
- **THEN** le centre dessiné est égal au centre du corps

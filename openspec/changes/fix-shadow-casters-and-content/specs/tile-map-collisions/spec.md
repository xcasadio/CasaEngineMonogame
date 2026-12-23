# Spec Delta

## Purpose

Décrire les corps de collision que crée une tile map : la fusion des cellules voisines et le cas des cellules que le jeu peut casser.

## ADDED Requirements

### Requirement: Un corps par cellule cassable

Le moteur SHALL créer un corps de collision propre à chaque cellule dont la tuile est cassable et porte une collision. Le `TileCollisionManager` de ce corps SHALL lire et retirer cette cellule. Les cellules non cassables voisines restent fusionnées en rectangles.

Source : `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs`

#### Scenario: Cellule du milieu

- **WHEN** trois cellules cassables se touchent et un coup atteint seulement celle du milieu
- **THEN** seule celle du milieu est retirée

#### Scenario: Coup large

- **WHEN** un coup touche deux cellules cassables à la fois
- **THEN** le jeu reçoit une collision pour chacune et peut retirer les deux

#### Scenario: Mur

- **WHEN** des cellules pleines non cassables se touchent
- **THEN** elles partagent un corps fusionné

## Purpose

Suivi, par les corps physiques d'un composant ou d'une carte de tuiles, des changements faits pendant le jeu.

## ADDED Requirements

### Requirement: La physique se coche en jeu
Changer « Simulate Physics » pendant le jeu SHALL créer ou retirer le corps (source : `CasaEngine/Framework/Scene/Entities/Components/PhysicsBaseComponent.cs`).

#### Scenario: Ragdoll préparé éteint
- **WHEN** un ragdoll chargé sans physique est activé pendant le jeu
- **THEN** ses corps existent au pas suivant et tombent

### Requirement: Une carte de tuiles emmène ses collisions
Quand une carte de tuiles ou un de ses parents est déplacé, tourné ou mis à l'échelle, ses collisions SHALL être à la nouvelle place au pas de physique suivant (source : `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs` ; décision de l'auteur du 2026-12-31).

#### Scenario: Carte déplacée
- **WHEN** une carte est déplacée de 100 unités
- **THEN** un personnage est arrêté par le mur à sa nouvelle place et traverse l'ancienne

#### Scenario: Carte immobile
- **WHEN** la carte ne bouge pas
- **THEN** aucun corps n'est refait

# physics-queries Specification

## Purpose

Valeurs rendues par une requête physique quand la forme lancée touche déjà un corps au départ.

## Requirements

### Requirement: Un balayage déjà en contact donne un point utile
Un balayage qui commence en contact SHALL rendre sa position de départ comme point de contact, dans la requête du plus proche comme dans celle de tous les contacts (source : `CasaEngine/Framework/Physics/Bepu/BepuPhysicsEngine.cs`).

#### Scenario: Tous les contacts
- **WHEN** une sphère est lancée depuis l'intérieur d'un mur, loin de l'origine du monde
- **THEN** le point rendu est la position de départ, pas l'origine du monde

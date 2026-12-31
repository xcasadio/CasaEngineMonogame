## Purpose

Dessin des calques de décor défilants et cellulaires, et des quads d'effet, par rapport aux mises à jour du jeu.

## ADDED Requirements

### Requirement: Un calque est dessiné une fois par image
Un calque de décor SHALL être dessiné une seule fois par image, quel que soit le nombre de mises à jour qui la précèdent (source : `CasaEngine/Framework/Application/Components/ScrollingLayerComponent.cs`). Exigence soumise à la réponse de l'auteur sur S18-D3 ; retirée s'il refuse.

#### Scenario: Deux mises à jour avant un dessin
- **WHEN** un calque additif reçoit deux mises à jour avant une image
- **THEN** il est mélangé une fois, à la position de la dernière mise à jour

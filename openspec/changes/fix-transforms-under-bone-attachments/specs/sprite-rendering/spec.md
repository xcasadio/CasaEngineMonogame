# Spec Delta

## ADDED Requirements

### Requirement: Grille de texels sous une attache d'os

La grille de texels d'écran d'un sprite placé sous une attache d'os SHALL être calculée à l'endroit où le sprite est dessiné, os et règle du monde de l'attache compris.

Source : `CasaEngine/Framework/Rendering/ScreenTexelGrid.cs`

#### Scenario: Os déplacé

- **WHEN** un sprite avec le calage sur les texels d'écran est tenu par un os déplacé et tourné, et reste parallèle à l'écran
- **THEN** sa grille est celle de sa matrice monde

#### Scenario: Attache dans le repère du monde

- **WHEN** l'attache prend sa rotation et son échelle dans le repère du monde sous un modèle tourné et réduit
- **THEN** la grille est celle de la matrice monde du sprite

#### Scenario: Sprite sans attache

- **WHEN** aucun parent du sprite n'est une attache d'os
- **THEN** sa grille est la même qu'avant ce changement

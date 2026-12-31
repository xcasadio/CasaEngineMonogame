# tilemap-rendering Specification

## Purpose

Décrit où et comment une carte de tuiles en miroir, tournée ou retournée est dessinée, à l'écran et hors écran, et où sont ses corps.

## Requirements

### Requirement: Cadrage hors écran d'une carte tournée
La surface hors écran SHALL cadrer une carte tournée sur la boîte englobante de ses quatre coins, étendue aux décalages en profondeur de ses calques.

#### Scenario: Demi-angle dans le plan
- **WHEN** la carte est tournée de 30 degrés autour de Z
- **THEN** ses quatre coins sont dans l'image et la boîte touche les quatre bords

### Requirement: zOffset mis à l'échelle
Le décalage Z d'un calque SHALL suivre l'échelle Z de la carte, que la carte soit alignée sur les axes ou tournée.

#### Scenario: Échelle Z de 0,05
- **WHEN** une carte alignée d'échelle Z 0,05 dessine un calque de zOffset 2
- **THEN** le calque est à 0,1 devant la carte

### Requirement: Corps d'une tuile retournée
Le volume rectangle d'une tuile retournée SHALL être retourné dans la cellule comme son image, et refait quand les drapeaux changent.

#### Scenario: Demi-mur retourné horizontalement
- **WHEN** le volume occupe la moitié gauche de la tuile et la cellule porte FlipHorizontal
- **THEN** le corps occupe la moitié droite de la cellule

### Requirement: Carte en miroir visible et complète
Une carte en miroir SHALL être visible, avec son calque trié et ses calques à tri dynamique, à l'écran et dans sa surface.

#### Scenario: Miroir sur un axe devant une caméra 2D
- **WHEN** l'échelle locale est (-1, 1, 1)
- **THEN** la carte couvre autant de pixels que la carte ordinaire

### Requirement: Ordre des calques hors écran
La surface hors écran SHALL garder l'ordre des calques après un demi-tour autour de Y.

#### Scenario: Deux calques en demi-tour
- **WHEN** la carte est tournée de 180 degrés autour de Y
- **THEN** le calque supérieur est devant le calque du sol dans l'image

### Requirement: Cartes ordinaires inchangées
Une carte ni en miroir, ni tournée, ni retournée SHALL garder la même image et les mêmes corps.

#### Scenario: Carte ordinaire
- **WHEN** une carte d'échelle positive sans rotation est dessinée
- **THEN** positions, profondeurs, états de rendu et corps sont ceux d'avant

## Context

`SpriteRendererComponent` dessine les sprites avec `CullCounterClockwise`. Une matrice à déterminant négatif inverse l'ordre des sommets : le quad est éliminé. ADR-0440 a réglé ce cas pour les cartes par un drapeau interne posé autour de la soumission.

## Decisions

- Le drapeau `TileSubmissionTwoSided` devient `SubmissionTwoSided` et sert aussi aux sprites. Il est posé par le composant, pas par les surcharges publiques de `DrawSprite` : le culling des appels directs ne change pas.
- Critère du sprite statique : `WorldMatrixWithScale.Determinant() < 0`, comme les cartes. Critère du sprite animé : `Scale.X * Scale.Y < 0`, les seules échelles que son dessin applique.
- Taille nulle : aucun corps n'est créé tant qu'un axe de `LocalScale` est sous `1e-6` ; `Update` les crée dès que les trois sont au-dessus. Un corps existant garde sa forme quand l'échelle devient nulle (comme `ResizeTurnedBodies`).

## Risks / Trade-offs

- Un sprite en miroir est visible aussi de dos, comme une carte en miroir.
- Le critère coûte un déterminant par soumission de sprite statique.

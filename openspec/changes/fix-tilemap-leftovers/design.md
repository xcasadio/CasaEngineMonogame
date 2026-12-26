## Context

Voir `proposal.md`. `TileMapComponent` a un chemin aligné et un chemin par la matrice monde ; `TileMapSurfaceComponent` cadre la carte en orthographique.

## Decisions

- **Carte en miroir : dessinée sur ses deux faces**, seulement quand le nombre d'échelles négatives de la chaîne (X, Y ou Z, signe du déterminant de la matrice monde) est impair, ou pendant la passe hors écran. Inverser le sens de culling aurait masqué des cas visibles aujourd'hui (miroir et demi-tour autour de Y). Un membre interne de `SpriteRendererComponent` porte ce choix pendant le dessin de la carte ; les autres sprites ne changent pas.
- **Cadrage hors écran** : matrice sans rotation, comme avant ; matrice tournée, boîte englobante des coins vue selon Z, la taille de la cible suivant la boîte. Quand l'axe Z de la carte pointe à l'opposé (M33 négatif), la caméra passe de l'autre côté et la largeur change de signe : même image, ordre des calques conservé.
- **Corps d'une tuile retournée** : la place du volume est retournée dans la cellule ; pas pour un auto-tile, dont l'image ignore les drapeaux (D20), ni pour le drapeau diagonal, non dessiné (D6).

## Risks / Trade-offs

- Une carte en miroir est aussi visible de dos.
- Une carte vue par la tranche hors écran (au sol, 90 degrés autour de X) a une boîte plate : comportement gardé, confirmé par l'auteur le 2026-12-24.

## Open Questions

- Répondu par l'auteur le 2026-12-24 : la rotation propre d'un volume rectangle (`Collision2d.Rotation`) pivote au centre, dans un chantier séparé ; son sens reste à préciser.
- Répondu par l'auteur le 2026-12-24 : une carte vue par la tranche hors écran reste inchangée.

## Context

`BepuShapeCache.ValidateScale` exige une échelle strictement positive sur chaque axe. Les formes (boîte, sphère, capsule, cylindre) sont symétriques : le miroir d'une fixture est le miroir de sa pose. ADR-0447 a traité le sprite statique.

## Decisions

- `ColliderFixture.Mirrored(signX, signY, signZ)`, interne : position multipliée par les signes, quaternion `(x, y, z, w)` devenu `(sy·sz·x, sx·sz·y, sx·sy·z, w)`.
- Sprite animé : le miroir est celui de l'image (`Scale.X`, `Scale.Y`). Chaque image clé garde un jeu de corps par miroir, construit à la première demande : un miroir remis réutilise les corps.
- Composant de collision : signes de sa propre échelle, lus à la construction. Aucun corps existant n'est reconstruit quand l'échelle change (comportement actuel, inchangé) : un miroir ou un zéro posé en cours de simulation sur un corps dynamique ne demande donc aucun choix.
- Carte : l'attente d'une taille est un drapeau lu par `Update`, qui reconstruit les blocs.

## Risks / Trade-offs

- Sprite animé : jusqu'à quatre jeux de corps par image clé si le jeu alterne les miroirs.
- Le miroir d'un parent ne met pas en miroir les fixtures d'un composant de collision (ADR-0432 : sa taille et ses fixtures sont les siennes) : hors périmètre.

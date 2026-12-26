## Context

`PhysicsWorldMatrix` vient de `WorldMatrixNoScale`, qui omet l'échelle des parents, donc leurs miroirs.

## Decisions

- La matrice dessinée s'écrit (|échelle| S) R', où S porte les miroirs du composant et de ses parents. Le corps prend R' et ses fixtures sont mises en miroir par S : position, angle, sur les trois axes.
- Corps dynamique : sa rotation est la chaîne exacte des rotations locales, chacune conjuguée par les miroirs au-dessus d'elle (la matrice dessinée cisaillée n'est pas inversible) ; la réécriture au parent en est l'inverse exacte.
- Seuls comptent les miroirs que porte la matrice dessinée : une attache d'os à échelle ou rotation absolue coupe ceux d'au-dessus.
- Statique et cinématique sont reconstruits quand les miroirs des parents changent en jeu, sauf si aucune fixture ne bouge (toutes à l'origine sans rotation) ; un corps dynamique garde ses fixtures et son mouvement.

## Risks / Trade-offs

- Le balayage du contrôleur de personnage ne lit aucun décalage de fixture ; seule son empreinte sur le champ de collision le lit, et il est mis en miroir comme le corps.

## Context

`PhysicsWorldMatrix` vient de `WorldMatrixNoScale`, qui omet l'échelle des parents, donc leurs miroirs.

## Decisions

- La matrice dessinée s'écrit (|échelle| S) R', où S porte les miroirs du composant et de ses parents. Le corps prend R' et ses fixtures sont mises en miroir par S : position, angle, sur les trois axes.
- Corps dynamique : la rotation du corps est réécrite au parent en retirant les mêmes miroirs (conjugaison par S).
- Statique et cinématique gardent les miroirs de leur construction ; un miroir posé en jeu les tourne sur l'image (X et Y).

## Risks / Trade-offs

- Le balayage du contrôleur de personnage lit la fixture non mise en miroir : sous un parent en miroir, il est désormais du côté opposé au corps (avant, les deux étaient du côté non miroité).

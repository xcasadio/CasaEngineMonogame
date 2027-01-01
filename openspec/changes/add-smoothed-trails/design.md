# Design

## Context

Voir `proposal.md` et les deux specs. Décision enregistrée dans l'ADR-0418. Dépend de la géométrie commune d'`add-particle-ribbons-and-stretch`.

## Goals / Non-Goals

**Goals** : un arc rond derrière un geste rapide, sans toucher à l'échantillonnage ni à l'horloge ; un coût borné.

**Non-Goals** : une pose exacte entre deux pas.

## Decisions

1. **Réglage.** `"smoothing": { "max_segment_length": 0.05, "max_subdivisions": 8 }`. La longueur est en mètres, strictement positive ; les subdivisions vont de 2 à 16 par segment. L'objet est absent par défaut.
2. **Courbe.** Catmull-Rom centripète, qui passe par chaque échantillon et ne fait pas de boucle quand les échantillons sont inégalement espacés. En mode `band`, `base` et `tip` suivent chacun leur courbe, découpée au même nombre de morceaux.
   - *Alternative :* une spline qui approche les points. *Rejetée :* le ruban ne passerait plus par la lame.
3. **Découpe au dessin.** Les échantillons ne changent pas. Le nombre de morceaux d'un segment est `ceil(longueur / max_segment_length)`, borné par `max_subdivisions`. L'âge, la largeur, la couleur et l'u de la texture sont interpolés entre les deux échantillons ; la durée de vie garde son sens.
4. **Bouts.** Le premier et le dernier segment utilisent un point prolongé par symétrie. Quand la queue est coupée par la durée de vie, la courbe garde l'échantillon périmé et celui d'avant : elle est coupée sur son tracé, qui ne bouge pas pendant qu'elle raccourcit.
5. **Texture.** `repeat_per_segment` répète par segment d'échantillon, pas par morceau : ajouter le lissage ne change pas l'échelle de l'image.
6. **Capacité.** Quads réservés à la construction : échantillons × `max_subdivisions`. Pour un émetteur, le budget de 65 536 points compte les subdivisions.
7. **Gigue.** Elle s'applique aux échantillons avant la courbe.
8. **Limites.** Une tangente fait moins de deux fois son segment : la courbe reste à moins d'une demi-longueur de segment de sa corde. Les limites d'un émetteur ajoutent cette marge.
9. **Découpage du travail.** Le ruban de particule d'abord, car il ne touche pas au format `.vfx` ; l'élément `trail` ensuite, après la partie 3 d'`add-particle-ribbons-and-stretch`.

## Risks / Trade-offs

- **Le dernier segment se redresse** quand l'échantillon suivant arrive, car sa courbe dépend de lui. L'écart est borné à ce segment, le plus récent ; la tâche 1.2 le mesure sur un arc de cercle de 1 m de rayon, avec un échantillon tous les 30 degrés ; il doit rester sous 2,5 cm.
- **Trop peu d'échantillons** : trois poses pour un demi-tour donnent une courbe lisse, pas un cercle exact.
- **Tri** : en mode `band`, un paquet par morceau grossit le tri. Un ruban lissé passe donc à un paquet pour tout le ruban ; un ruban sans lissage garde le tri d'aujourd'hui.

## Migration Plan

Additif. `smoothing` dans une version plus ancienne est refusé avec son chemin.

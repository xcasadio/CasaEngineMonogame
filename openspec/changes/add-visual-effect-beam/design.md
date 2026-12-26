# Design

## Context

Voir `proposal.md` et `specs/visual-effect-beams/spec.md`. Décision enregistrée dans l'ADR-0416.

## Goals / Non-Goals

**Goals** : un arc qui tient à ses deux bouts à chaque image, vif mais rejouable à l'identique.

**Non-Goals** : une simulation de la foudre.

## Decisions

1. **Un type d'élément, pas un mode de `trail`.** Un `trail` relie le passé d'un point ; un `beam` relie deux points au même instant. Il n'a ni durée de segment ni échantillon.
2. **Deux ancres complètes** : `anchor` et la seconde ancre. Elles peuvent désigner deux os d'une même entité, deux entités ou un point fixe. Une ancre `camera` est refusée aux deux bouts : elle n'a pas de position dans le monde. Une ancre illisible cache le faisceau et avertit une fois.
3. **Points.** `segments` (1 à 64) découpe la ligne en parts égales. `jitter` écarte chaque point intérieur, d'au plus sa valeur en mètres, dans le plan perpendiculaire à la ligne. Les deux bouts ne bougent jamais.
4. **Tirage.** `jitter_interval_seconds` est le temps entre deux formes ; 0 garde la même forme. L'écart est une fonction de la graine de l'effet, du numéro de l'élément, du tirage `floor(âge / intervalle)`, avec la tolérance `EffectTrack.StepSnapSeconds`, et du point : rien n'est stocké, pause et retour arrière redonnent la même image. La forme change d'un coup, sans interpolation, comme un éclair.
5. **Branches.** `branches` : `count` (1 à 8), `length` (minimum et maximum, en part de la longueur du faisceau), `angle_degrees` maximal, `segments`, `width_scale`. Chaque branche part d'un point intérieur tiré avec la forme, s'amincit jusqu'à 0 à son bout et prend la même gigue, à l'échelle de sa longueur. `segments` du faisceau doit alors valoir au moins 2.
6. **Aspect.** `width`, `width_over_length`, `color_over_length`, texture, `texture_mode` et `blend` (`alpha`, `additive`, `subtractive`), comme un ruban ; largeur toujours face à la caméra. Pistes : `color`, `opacity`, `blend`, `visible`. `color` peut dépasser 1, avec la loi HDR de l'ADR-0397 : un arc déclenche ainsi le bloom.
7. **Horloge.** Les deux bouts sont dessinés à leur position interpolée ; la forme est celle du pas dessiné. Quand les ancres ont deux horloges de rendu, le faisceau suit celle de la première, et chaque bout garde la sienne.
8. **Coût.** Un paquet pour le faisceau et ses branches ; quads réservés à la construction : `segments + count × segments de branche`, au plus 576.

## Risks / Trade-offs

- **Longueur nulle** : les deux bouts confondus ne dessinent rien.
- **Un trait vu de bout** : la géométrie commune évite les valeurs non finies, mais le faisceau devient très mince.
- **Clé de la seconde ancre** : c'est celle du trajet entre deux ancres de l'autre chantier, qui doit être fusionné avant (voir `proposal.md`, « Coordination »).

## Migration Plan

Additif. Un `beam` dans une version plus ancienne est refusé avec son chemin.

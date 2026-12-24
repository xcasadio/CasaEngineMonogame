# Design

## Context

Voir `proposal.md` et `specs/effect-mesh-background-layer/spec.md`. Décision enregistrée dans l'ADR-0415. Toute la passe existe (ADR-0367) : il manque deux données dans l'effet et leur copie sur le composant.

## Goals / Non-Goals

**Goals** : un ciel, un tunnel ou des étoiles d'effet derrière tous les acteurs, avec un fondu, réglés dans le `.vfx`.

**Non-Goals** : une autre passe, un autre tri, une couche pour les particules.

## Decisions

1. **Mêmes mots, même sens.** `render_layer` et `background_priority` reprennent les clés et les valeurs des composants de modèle. Un auteur n'apprend rien de nouveau.
   - *Alternative :* un booléen `behind_scene`. *Rejetée :* deux vocabulaires pour une seule passe.
2. **Constant pendant la vie de l'élément.** La couche et la priorité sont posées à la construction de l'entité.
3. **Fondu par `opacity`.** L'élément est toujours mélangé (`StaticEffectMaterial`) : à opacité 0 on voit l'arrière-plan d'origine, à opacité 1 le nouveau le remplace.
4. **Profondeur.** Un maillage mélangé n'écrit pas la profondeur dans son groupe. Une géométrie qui se recouvre elle-même (un tunnel vu de biais) se coupe en plusieurs éléments à priorités croissantes. C'est une limite, documentée.
5. **Vue sans profondeur.** La règle de l'ADR-0367 reste : refus explicite, jamais de repli silencieux.
6. **Version.** `ElementViewVersion = 12` est écrite seulement si l'asset utilise une nouveauté du chantier. Une clé nouvelle dans une version plus ancienne est refusée avec son chemin. `render_layer: default` et `background_priority: 0` ne sont pas écrits ; `background_priority` sans `background` est refusée.

## Risks / Trade-offs

- **Plusieurs fonds en même temps** : la priorité la plus haute est dessinée devant ; à priorité égale, l'ordre est celui de la profondeur. Donner des priorités distinctes.
- **Coût** : une remise à zéro de la profondeur par priorité distincte (ADR-0367).

## Migration Plan

Additif. Les fichiers 1 à 11 se lisent, se dessinent et s'écrivent à l'identique.
